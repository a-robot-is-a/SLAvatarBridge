using System;
using System.Threading;
using System.Threading.Tasks;
using SLAvatarBridge.Perception;

namespace SLAvatarBridge
{
    internal class AiController
    {
        private readonly SimplePerceptionSensor _sensor;
        private readonly MovementActions _movement;
        private readonly string _ip;
        private readonly int _port;

        public AiController(
            SimplePerceptionSensor sensor,
            MovementActions movement,
            string ip = "127.0.0.1",
            int port = 5005)
        {
            _sensor = sensor;
            _movement = movement;
            _ip = ip;
            _port = port;
        }

        public async Task RunAsync(CancellationToken token)
        {
            using var brain = new UdpBrainClient(_ip, _port);

            float previousTargetDist = -1f;
            const float targetReachedNorm = 0.10f; // 1.5 m / 15.0f MaxRange
            const float collisionNorm = 0.04f;     // 0.6 m / 15.0f MaxRange

            while (!token.IsCancellationRequested)
            {
                var tickStart = DateTime.UtcNow;

                var scan = _sensor.Scan("AI_Target");
                float[] obs19 = BuildObservationVector(scan);

                float minFrontNorm = MathF.Min(obs19[0], MathF.Min(obs19[1], obs19[15]));

                float reward = -0.05f;
                bool done = false;

                // 1. Hindernis-Check
                if (minFrontNorm < collisionNorm)
                {
                    reward -= 2.0f;
                }

                // 2. Ziel-Check
                if (scan.TargetFound)
                {
                    if (scan.TargetDistance <= targetReachedNorm)
                    {
                        reward += 10.0f;
                        done = true;
                        previousTargetDist = -1f;
                        Console.WriteLine("[AI] AI_Target erreicht! (+10.0 Reward)");
                    }
                    else if (previousTargetDist >= 0f)
                    {
                        float deltaMeters = (previousTargetDist - scan.TargetDistance) * 15.0f;
                        reward += deltaMeters * 1.5f;
                    }

                    if (!done)
                        previousTargetDist = scan.TargetDistance;
                }
                else
                {
                    previousTargetDist = -1f;
                }

                // 3. An PyTorch senden & Action-ID abrufen
                int actionId = brain.Step(obs19, reward, done);

                // 4. Bewegung ausführen
                _movement.ExecuteAction(actionId);

                // 5. Auf 10 Hz (100 ms) takten
                int elapsed = (int)(DateTime.UtcNow - tickStart).TotalMilliseconds;
                int delay = Math.Max(1, 100 - elapsed);
                try
                {
                    await Task.Delay(delay, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        public static float[] BuildObservationVector(LidarScanResult scan)
        {
            float[] obs = new float[19];
            Array.Copy(scan.RayDistances, 0, obs, 0, 16);
            obs[16] = scan.TargetAngle;
            obs[17] = scan.TargetDistance;
            obs[18] = scan.TargetFound ? 1.0f : 0.0f;
            return obs;
        }
    }
}
