using System;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PolarRun
{
    // bHaptics Player local WebSocket. Path coordinates let Player map the pulse
    // to the paired TactSuit layout, independent of its motor count.
    internal sealed class TactSuitLink : IDisposable
    {
        private static readonly Uri Player = new Uri(
            "ws://127.0.0.1:15881/v2/feedbacks?app_id=polar.run&app_name=Polar%20Run");

        private sealed class Session
        {
            public readonly CancellationTokenSource Stop = new CancellationTokenSource();
            public Task Worker;
            public PulseData Pending;
            public volatile bool Connected;
        }

        private sealed class PulseData
        {
            public readonly string Json;
            public readonly long Deadline = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 5;

            public PulseData(string json) => Json = json;
        }

        private Session session;
        private int sequence;

        public bool Connected => session?.Connected == true;

        public void Open()
        {
            if (session != null)
                return;
            var current = new Session();
            session = current;
            current.Worker = Task.Run(() => Run(current));
        }

        public void Pulse(float strength, float side, bool boost)
        {
            Session current = session;
            if (current?.Connected != true)
                return;
            float intensity = Math.Max(0f, Math.Min(1f, strength));
            float x = 0.5f + Math.Max(-1f, Math.Min(1f, side)) * 0.28f;
            int force = (int)Math.Round(75f * intensity);
            int id = ++sequence;
            string front = Frame(id, "VestFront", x, 0.34f, force, 130 + (int)(75f * intensity));
            string back = Frame(id, "VestBack", x, boost ? 0.69f : 0.53f, boost ? force : force / 3, 170);
            string frames = boost ? back : front + "," + back;
            Interlocked.Exchange(ref current.Pending, new PulseData("{\"Submit\":[" + frames + "]}"));
        }

        private static string Frame(int id, string position, float x, float y, int force, int duration)
        {
            string key = FormattableString.Invariant($"polar-{position}-{id}");
            string points = FormattableString.Invariant($"{{\"x\":{x:0.000},\"y\":{y:0.000},\"intensity\":{force}}}") + "," +
                FormattableString.Invariant($"{{\"x\":{0.25f + 0.5f * x:0.000},\"y\":{y + 0.13f:0.000},\"intensity\":{force / 2}}}");
            return $"{{\"Type\":\"frame\",\"Key\":\"{key}\",\"Frame\":{{\"Position\":\"{position}\"," +
                $"\"DotPoints\":[],\"PathPoints\":[{points}],\"DurationMillis\":{duration}}}}}";
        }

        private static async Task Run(Session current)
        {
            CancellationToken stop = current.Stop.Token;
            while (!stop.IsCancellationRequested)
            {
                using (var socket = new ClientWebSocket())
                {
                    try
                    {
                        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop))
                        {
                            deadline.CancelAfter(2000);
                            await socket.ConnectAsync(Player, deadline.Token).ConfigureAwait(false);
                        }
                        current.Connected = true;
                        await RunConnection(current, socket, stop).ConfigureAwait(false);
                    }
                    catch (WebSocketException) { }
                    catch (OperationCanceledException) { }
                    catch (System.Net.Http.HttpRequestException) { }
                    catch (PlatformNotSupportedException) { return; }
                    finally
                    {
                        current.Connected = false;
                        Interlocked.Exchange(ref current.Pending, null);
                    }
                }
                try
                {
                    await Task.Delay(3000, stop).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private static async Task RunConnection(Session current, ClientWebSocket socket, CancellationToken stop)
        {
            var buffer = new ArraySegment<byte>(new byte[4096]);
            Task<WebSocketReceiveResult> incoming = socket.ReceiveAsync(buffer, stop);
            try
            {
                while (!stop.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    if (incoming.IsCompleted)
                    {
                        if ((await incoming.ConfigureAwait(false)).MessageType == WebSocketMessageType.Close)
                            break;
                        incoming = socket.ReceiveAsync(buffer, stop);
                    }
                    PulseData data = Interlocked.Exchange(ref current.Pending, null);
                    if (data != null && data.Deadline >= Stopwatch.GetTimestamp())
                    {
                        var message = new ArraySegment<byte>(Encoding.UTF8.GetBytes(data.Json));
                        using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop))
                        {
                            deadline.CancelAfter(350);
                            await socket.SendAsync(message, WebSocketMessageType.Text, true, deadline.Token).ConfigureAwait(false);
                        }
                    }
                    await Task.Delay(20, stop).ConfigureAwait(false);
                }
            }
            finally
            {
                socket.Abort();
                try
                {
                    await incoming.ConfigureAwait(false);
                }
                catch (WebSocketException) { }
                catch (OperationCanceledException) { }
            }
        }

        public void CancelPending()
        {
            Session current = session;
            if (current != null)
                Interlocked.Exchange(ref current.Pending, null);
        }

        public void Dispose()
        {
            Session current = session;
            session = null;
            if (current == null)
                return;
            current.Stop.Cancel();
            _ = current.Worker.ContinueWith(_ => current.Stop.Dispose(), TaskScheduler.Default);
        }
    }
}
