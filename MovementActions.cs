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

            if (nextAction == _currentAction)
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
                    break;
                case AgentAction.TurnRight:
                    _client.Self.Movement.TurnRight = true;
                    break;
            }

            _client.Self.Movement.SendUpdate();
            _currentAction = nextAction;

            Console.WriteLine($"[MOVE] Action: {nextAction}");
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
