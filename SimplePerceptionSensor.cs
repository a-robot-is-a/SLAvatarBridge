using System.Collections.Concurrent;
using LibreMetaverse;

namespace SLAvatarBridge.Perception
{
    public record LidarScanResult(
        float[] RayDistances,    // 16 Werte: 0.0 (Wand/Hindernis nah) bis 1.0 (frei bis maxRange)
        float TargetAngle,       // -1.0 (links) bis +1.0 (rechts), 0.0 = direkt voraus
        float TargetDistance,    // 0.0 (am Ziel) bis 1.0 (weit weg)
        bool TargetFound         // Wurde ein Objekt mit dem Zielnamen gefunden?
    );

    public class SimplePerceptionSensor
    {
        private readonly GridClient _client;
        private readonly ConcurrentDictionary<uint, Primitive> _objects = new();
        private readonly ConcurrentDictionary<UUID, string> _objectNames = new();

        private const float AvatarHeight = 1.9f;
        private const float StepHeight = 0.35f;
        private const int RayCount = 16;
        private const float MaxRange = 15.0f;

        public SimplePerceptionSensor(GridClient client)
        {
            _client = client;

            // Sichtweite begrenzen, um den Jetson Nano zu entlasten
            _client.Self.Movement.Camera.Far = 32.0f;

            // Neue und aktualisierte Objekte speichern
            _client.Objects.ObjectUpdate += (s, e) =>
            {
                if (e.Prim.ParentID == 0) // Nur einfache Root-Objekte
                {
                    _objects[e.Prim.LocalID] = e.Prim;

                    if (!_objectNames.ContainsKey(e.Prim.ID))
                    {
                        _objectNames[e.Prim.ID] = string.Empty;
                        _client.Objects.SelectObject(e.Simulator, e.Prim.LocalID);
                    }
                }
            };

            // Objektnamen empfangen (wichtig, um den Ziel-Würfel zu erkennen)
            _client.Objects.ObjectProperties += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Properties.Name))
                {
                    _objectNames[e.Properties.ObjectID] = e.Properties.Name;
                }
            };

            // Gelöschte Objekte entfernen
            _client.Objects.KillObject += (s, e) =>
            {
                _objects.TryRemove(e.ObjectLocalID, out _);
            };
        }

        public int TrackedObjectCount => _objects.Count;

        public LidarScanResult Scan(string targetObjectName = "AI_Target")
        {
            float[] rays = new float[RayCount];
            Array.Fill(rays, 1.0f);

            float targetAngle = 0.0f;
            float targetDistance = 1.0f;
            bool targetFound = false;

            Vector3 avatarPos = _client.Self.SimPosition;
            _client.Self.SimRotation.GetEulerAngles(out _, out _, out float avatarYaw);

            foreach (var prim in _objects.Values)
            {
                Vector2 delta2D = new Vector2(prim.Position.X - avatarPos.X, prim.Position.Y - avatarPos.Y);
                float centerDist = delta2D.Length();
                float objectRadius = MathF.Max(prim.Scale.X, prim.Scale.Y) / 2.0f;
                float edgeDist = MathF.Max(0.0f, centerDist - objectRadius);

                if (edgeDist > MaxRange) continue;

                // Prüfen, ob dieses Objekt unser Ziel-Würfel ist
                if (_objectNames.TryGetValue(prim.ID, out string? name) &&
                    name.Equals(targetObjectName, StringComparison.OrdinalIgnoreCase))
                {
                    targetFound = true;
                    targetDistance = Math.Clamp(edgeDist / MaxRange, 0.0f, 1.0f);
                    targetAngle = GetNormalizedRelativeAngle(delta2D, avatarYaw);
                    continue; // Ziel nicht als Hindernis werten
                }

                // Prüfen, ob das Objekt ein relevantes Hindernis für einen laufenden Avatar ist
                if (IsObstacle(prim, avatarPos))
                {
                    UpdateRaySector(rays, delta2D, avatarYaw, edgeDist);
                }
            }

            return new LidarScanResult(rays, targetAngle, targetDistance, targetFound);
        }

        private bool IsObstacle(Primitive prim, Vector3 avatarPos)
        {
            if ((prim.Flags & PrimFlags.Phantom) != 0)
                return false;

            float halfHeight = prim.Scale.Z / 2.0f;
            float objectBottom = prim.Position.Z - halfHeight;
            float objectTop = prim.Position.Z + halfHeight;

            float avatarFeet = avatarPos.Z - (AvatarHeight / 2.0f);
            float avatarHead = avatarPos.Z + (AvatarHeight / 2.0f);

            if (objectBottom > avatarHead) return false;
            if (objectTop <= avatarFeet + StepHeight) return false;

            return true;
        }

        private void UpdateRaySector(float[] rays, Vector2 delta2D, float avatarYaw, float distance)
        {
            float worldAngle = MathF.Atan2(delta2D.Y, delta2D.X);
            float relAngle = NormalizeAngle(worldAngle - avatarYaw);

            float positiveAngle = relAngle < 0 ? relAngle + (2 * MathF.PI) : relAngle;
            float sectorSize = (2 * MathF.PI) / RayCount;
            int sectorIndex = (int)MathF.Round(positiveAngle / sectorSize) % RayCount;

            float normalizedDist = Math.Clamp(distance / MaxRange, 0.0f, 1.0f);
            if (normalizedDist < rays[sectorIndex])
            {
                rays[sectorIndex] = normalizedDist;
            }
        }

        private float GetNormalizedRelativeAngle(Vector2 delta2D, float avatarYaw)
        {
            float worldAngle = MathF.Atan2(delta2D.Y, delta2D.X);
            float relAngle = NormalizeAngle(worldAngle - avatarYaw);
            return Math.Clamp(-relAngle / MathF.PI, -1.0f, 1.0f);
        }

        private static float NormalizeAngle(float angle)
        {
            while (angle > MathF.PI) angle -= 2 * MathF.PI;
            while (angle < -MathF.PI) angle += 2 * MathF.PI;
            return angle;
        }
    }
}
