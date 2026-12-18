using System;
using System.Net;
using System.Net.Sockets;

namespace SLAvatarBridge
{
    public class UdpBrainClient : IDisposable
    {
        private readonly UdpClient _udpClient;
        private readonly IPEndPoint _jetsonEndPoint;
        private readonly byte[] _sendBuffer = new byte[21 * sizeof(float)]; // 84 Bytes (19 Obs + Reward + Done)

        public UdpBrainClient(string ip = "127.0.0.1", int port = 5005)
        {
            _udpClient = new UdpClient();
            _udpClient.Client.ReceiveTimeout = 50; // 50 ms Timeout, damit die 10-Hz-Schleife nicht hängt
            _jetsonEndPoint = new IPEndPoint(IPAddress.Parse(ip), port);
        }

        public int Step(float[] observation19, float reward, bool done)
        {
            if (observation19.Length != 19)
                throw new ArgumentException("Observation array must have length 19.");

            // 1. 19 Sensor-Floats kopieren
            Buffer.BlockCopy(observation19, 0, _sendBuffer, 0, 19 * sizeof(float));

            // 2. Reward (Index 19) und Done (Index 20) anhängen
            Buffer.BlockCopy(BitConverter.GetBytes(reward), 0, _sendBuffer, 19 * sizeof(float), sizeof(float));
            Buffer.BlockCopy(BitConverter.GetBytes(done ? 1.0f : 0.0f), 0, _sendBuffer, 20 * sizeof(float), sizeof(float));

            // 3. Paket an das Python-Skript senden
            _udpClient.Send(_sendBuffer, _sendBuffer.Length, _jetsonEndPoint);

            try
            {
                IPEndPoint remoteEndPoint = null!;
                byte[] receiveBytes = _udpClient.Receive(ref remoteEndPoint);

                if (receiveBytes.Length >= 4)
                {
                    return BitConverter.ToInt32(receiveBytes, 0);
                }
            }
            catch (SocketException)
            {
                // Falls Python noch nicht läuft oder zu lange braucht -> sicher anhalten (Action 0)
                return 0;
            }

            return 0;
        }

        public void Dispose() => _udpClient.Dispose();
    }
}
