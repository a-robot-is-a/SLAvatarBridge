using System;
using LibreMetaverse;

namespace SLAvatarBridge
{
    public enum AgentAction
    {
        Stop = 0,
        Forward = 1,
        TurnLeft = 2,
        TurnRight = 3
    }

    internal class MovementActions
    {
        private readonly GridClient _client;
        private AgentAction _currentAction = AgentAction.Stop;

        // Drehwinkel pro Tick in Radiant (0.26f rad ≈ 15 Grad; bei 10 Hz = 150 Grad/Sekunde)
        private const float TurnStepRad = 0.26f;

        public MovementActions(GridClient client)
        {
            _client = client;
        }

        public void ExecuteAction(int actionId)
        {
            if (!Enum.IsDefined(typeof(AgentAction), actionId))
            {
                actionId = (int)AgentAction.Stop;
            }

            AgentAction nextAction = (AgentAction)actionId;

            // Bei Drehungen NICHT abbrechen, wenn nextAction == _currentAction,
            // damit er sich bei wiederholtem Befehl weiterdreht!
            if (nextAction == _currentAction && nextAction != AgentAction.TurnLeft && nextAction != AgentAction.TurnRight)
                return;

            ResetAllFlags();

            switch (nextAction)
            {
                case AgentAction.Stop:
                    break;

                case AgentAction.Forward:
                    _client.Self.Movement.AtPos = true;
                    break;

                case AgentAction.TurnLeft:
                    _client.Self.Movement.TurnLeft = true;
                    RotateAvatar(TurnStepRad); // Gegen den Uhrzeigersinn (+Yaw)
                    break;

                case AgentAction.TurnRight:
                    _client.Self.Movement.TurnRight = true;
                    RotateAvatar(-TurnStepRad); // Im Uhrzeigersinn (-Yaw)
                    break;
            }

            _client.Self.Movement.SendUpdate();
            _currentAction = nextAction;

            Console.WriteLine($"[MOVE] Action: {nextAction}");
        }

        private void RotateAvatar(float deltaYawRad)
        {
            // Aktuellen Yaw-Winkel aus der Avatar-Rotation auslesen
            _client.Self.SimRotation.GetEulerAngles(out _, out _, out float currentYaw);

            // Neuen Winkel berechnen und als Quaternion setzen
            float newYaw = currentYaw + deltaYawRad;
            Quaternion newRot = Quaternion.CreateFromEulers(0f, 0f, newYaw);

            _client.Self.Movement.BodyRotation = newRot;
            _client.Self.Movement.HeadRotation = newRot;
        }

        public void EmergencyStop()
        {
            ResetAllFlags();
            _client.Self.Movement.SendUpdate();
            _currentAction = AgentAction.Stop;
            Console.WriteLine("[MOVE] Emergency Stop");
        }

        private void ResetAllFlags()
        {
            _client.Self.Movement.AtPos = false;
            _client.Self.Movement.AtNeg = false;
            _client.Self.Movement.TurnLeft = false;
            _client.Self.Movement.TurnRight = false;
        }
    }
}
