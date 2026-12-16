using LibreMetaverse;

namespace SLAvatarBridge
{
    internal class MovementActions
    {
        private readonly GridClient _client;

        public MovementActions(GridClient client)
        {
            _client = client;
        }

        public void Forward()
        {
            _client.Self.Movement.AtPos = true;
            _client.Self.Movement.SendUpdate();

            Console.WriteLine("[MOVE] Walking forward");
        }
        public void Backward()
        {
            _client.Self.Movement.AtNeg = true;
            _client.Self.Movement.SendUpdate();

            Console.WriteLine("[MOVE] Walking backward");
        }

        public void Stop()
        {
            _client.Self.Movement.AtPos = false;
            _client.Self.Movement.AtNeg = false;

            _client.Self.Movement.SendUpdate();

            Console.WriteLine("[MOVE] Stopped");
        }

        public void TurnLeft()
        {
            _client.Self.Movement.TurnLeft = true;
            _client.Self.Movement.SendUpdate();

            Console.WriteLine("[MOVE] Turning left");
        }

        public void TurnRight()
        {
            _client.Self.Movement.TurnRight = true;
            _client.Self.Movement.SendUpdate();

            Console.WriteLine("[MOVE] Turning right");
        }

        public void StopTurning()
        {
            _client.Self.Movement.TurnLeft = false;
            _client.Self.Movement.TurnRight = false;
            _client.Self.Movement.SendUpdate();

            Console.WriteLine("[MOVE] Stop turning");
        }
    }
}