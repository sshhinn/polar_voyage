using System;
using System.Diagnostics;
using System.Collections.Generic;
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
            public readonly Queue<PulseData> Pending = new Queue<PulseData>(8);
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

        internal const int EffectCount = 7;

        public void PlayEncounter(FlightFeedback feedback, float impactStrength, float impactSide)
        {
            switch (feedback)
            {
                case FlightFeedback.Impact: Play(0, impactSide, impactStrength); break;
                case FlightFeedback.Boost: Play(1); break;
                case FlightFeedback.Ice: Play(2); break;
                case FlightFeedback.ShieldActivated: Play(3); break;
                case FlightFeedback.ShieldBlocked: Play(4, impactSide); break;
                case FlightFeedback.CellCollected: Play(5); break;
            }
        }

        public void PlayGate() => Play(6);

        public string Preview(int effect)
        {
            Play(effect, 0.65f, 0.5f, 0.55f);
            string[] names = { "Удар", "Форсаж", "Наледь", "Включение щита", "Блок щитом", "Энергоячейка", "Ворота" };
            return $"{effect + 1}/{EffectCount} · {names[effect]}";
        }

        private void Play(int effect, float side = 0f, float strength = 1f, float previewGain = 1f)
        {
            Session current = session;
            if (current?.Connected != true)
                return;
            float x = 0.5f + Math.Max(-1f, Math.Min(1f, side)) * 0.28f;
            int force = (int)Math.Round(75f * Math.Max(0f, Math.Min(1f, strength)));
            int id = ++sequence;
            int channel = 0;
            string Front(int duration, params (float x, float y, int force)[] points) =>
                Frame(id, channel++, "VestFront", duration, previewGain, points);
            string Back(int duration, params (float x, float y, int force)[] points) =>
                Frame(id, channel++, "VestBack", duration, previewGain, points);

            string frames = effect switch
            {
                0 => Front(165, (x, 0.35f, force), (x, 0.49f, force / 2)) + "," +
                     Back(130, (x, 0.50f, force / 3)),
                1 => Back(320, (0.32f, 0.72f, 45), (0.68f, 0.72f, 45)),
                2 => Back(115, (0.20f, 0.88f, 31), (0.80f, 0.88f, 31)),
                3 => Front(280, (0.16f, 0.28f, 34), (0.84f, 0.28f, 34), (0.50f, 0.56f, 24)),
                4 => Front(90, (x, 0.18f, 48)),
                5 => Front(105, (0.50f, 0.80f, 42)),
                6 => Back(90, (0.50f, 0.16f, 46)),
                _ => throw new ArgumentOutOfRangeException(nameof(effect))
            };
            lock (current.Pending)
            {
                if (current.Pending.Count == 8)
                    current.Pending.Dequeue();
                current.Pending.Enqueue(new PulseData("{\"Submit\":[" + frames + "]}"));
            }
        }

        private static string Frame(int id, int channel, string position, int duration, float gain,
            (float x, float y, int force)[] points)
        {
            var path = new string[points.Length];
            for (int i = 0; i < path.Length; i++)
            {
                var point = points[i];
                path[i] = FormattableString.Invariant(
                    $"{{\"x\":{point.x:0.000},\"y\":{point.y:0.000},\"intensity\":{(int)Math.Round(point.force * gain)}}}");
            }
            return $"{{\"Type\":\"frame\",\"Key\":\"polar-{id}-{channel}\",\"Frame\":{{\"Position\":\"{position}\"," +
                $"\"DotPoints\":[],\"PathPoints\":[{string.Join(",", path)}],\"DurationMillis\":{duration}}}}}";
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
                        lock (current.Pending) current.Pending.Clear();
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
                    PulseData data;
                    lock (current.Pending)
                        data = current.Pending.Count > 0 ? current.Pending.Dequeue() : null;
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
                lock (current.Pending) current.Pending.Clear();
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
