using System;
using System.Net;
using System.Net.Sockets;

namespace PolarRun
{
    // FutuRift Controller/Emulator packet, sent only to the local machine.
    public sealed class FuturiftEmulatorLink : IDisposable
    {
        private const byte Escape = 253;
        private readonly byte[] frame = new byte[33];
        private UdpClient client;

        public bool Enabled => client != null;

        public void Open(int port)
        {
            Dispose();
            var connection = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                connection.Connect(IPAddress.Loopback, port);
                client = connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        public void Send(float pitch, float roll)
        {
            if (client == null)
                return;

            Array.Clear(frame, 0, frame.Length);
            frame[0] = 255;
            frame[1] = (byte)frame.Length;
            frame[2] = 12;
            frame[3] = 3;
            ushort crc = 58005;
            int index = 4;
            for (int header = 1; header < index; header++)
                crc = UpdateCrc(crc, frame[header]);

            WriteAngle(ref index, ref crc, Limit(pitch, -15f, 21f));
            WriteAngle(ref index, ref crc, Limit(roll, -18f, 18f));
            for (int i = 0; i < 4; i++)
            {
                frame[index++] = 0;
                crc = UpdateCrc(crc, 0);
            }
            WriteEscaped(ref index, (byte)(crc & 255));
            WriteEscaped(ref index, (byte)(crc >> 8));
            frame[index] = 254;
            client.Send(frame, frame.Length);
        }

        public void Dispose()
        {
            client?.Dispose();
            client = null;
        }

        private void WriteAngle(ref int index, ref ushort crc, float angle)
        {
            byte[] bytes = BitConverter.GetBytes(angle);
            if (!BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            foreach (byte value in bytes)
            {
                WriteEscaped(ref index, value);
                crc = UpdateCrc(crc, value);
            }
        }

        private void WriteEscaped(ref int index, byte value)
        {
            if (value >= Escape)
            {
                frame[index++] = Escape;
                value -= Escape;
            }
            frame[index++] = value;
        }

        private static float Limit(float value, float min, float max)
        {
            return float.IsNaN(value) ? 0f : Math.Max(min, Math.Min(max, value));
        }

        private static ushort UpdateCrc(ushort crc, byte value)
        {
            int mixed = ((crc >> 8) ^ value) & 255;
            mixed ^= mixed >> 4;
            return (ushort)(((crc ^ (mixed << 4) ^ (mixed >> 3)) << 8) ^ ((mixed ^ (mixed << 5)) & 255));
        }
    }
}
