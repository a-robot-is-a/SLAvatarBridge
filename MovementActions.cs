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
        private double _currentYaw = 0.0;
        private bool _yawInitialized = false;

        // 0.785 rad = exakt 45 Grad (8 Schritte = 360°, überwindet sofort die Simulator-Schwelle)
        private const double TurnStepRad = 0.785398;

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

            if (!_yawInitialized && _client.Self.SimRotation != Quaternion.Identity)
            {
                _client.Self.SimRotation.GetEulerAngles(out _, out _, out float initialYaw);
                _currentYaw = initialYaw;
                _yawInitialized = true;
            }

            AgentAction nextAction = (AgentAction)actionId;

            if (nextAction == _currentAction &&
                nextAction != AgentAction.TurnLeft &&
                nextAction != AgentAction.TurnRight)
            {
                return;
            }

            ResetAllFlags();

            switch (nextAction)
            {
                case AgentAction.Stop:
                    _client.Self.Movement.SendUpdate();
                    break;

                case AgentAction.Forward:
                    _client.Self.Movement.AtPos = true;
                    _client.Self.Movement.SendUpdate();
                    break;

                case AgentAction.TurnLeft:
                    _client.Self.Movement.TurnLeft = true;
                    _currentYaw = NormalizeAngle(_currentYaw + TurnStepRad);
                    _client.Self.Movement.UpdateFromHeading(_currentYaw, true);
                    break;

                case AgentAction.TurnRight:
                    _client.Self.Movement.TurnRight = true;
                    _currentYaw = NormalizeAngle(_currentYaw - TurnStepRad);
                    _client.Self.Movement.UpdateFromHeading(_currentYaw, true);
                    break;
            }

            _currentAction = nextAction;
            Console.WriteLine($"[MOVE] Action: {nextAction} | Yaw: {_currentYaw:F2} rad ({_currentYaw * 180 / Math.PI:F0}°)");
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

        private static double NormalizeAngle(double angle)
        {
            while (angle > Math.PI) angle -= 2 * Math.PI;
            while (angle < -Math.PI) angle += 2 * Math.PI;
            return angle;
        }
    }
}
