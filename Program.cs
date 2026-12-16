using System.Text;
using LibreMetaverse;
using SLAvatarBridge.Perception;

namespace SLAvatarBridge
{
    class SimpleChatBot
    {
        static readonly GridClient client = new GridClient();
        static readonly TaskCompletionSource<bool> disconnectedTcs =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        static int cleanedUp = 0;

        static string lastMessage = "";
        static DateTime lastTime = DateTime.MinValue;

        static async Task Main(string[] args)
        {
            using var shutdownCts = new CancellationTokenSource();

            client.Network.Disconnected += (sender, e) =>
            {
                disconnectedTcs.TrySetResult(true);
            };

            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                shutdownCts.Cancel();
            };

            AppDomain.CurrentDomain.ProcessExit += (s, e) =>
            {
                CleanUpAsync().GetAwaiter().GetResult();
            };

            Console.WriteLine("========================================");
            Console.WriteLine("       WELCOME TO CHAT BOT              ");
            Console.WriteLine("========================================");
            Console.WriteLine("Please enter your credentials");

            Console.WriteLine("\n[INPUT] Please type your Username and press Enter:");
            string firstName = Console.ReadLine() ?? "";

            string lastName = "Resident";

            Console.WriteLine("\n[INPUT] Please type your Password and press Enter:");
            string password = ReadPassword();
            Console.WriteLine();

            client.Self.ChatFromSimulator += OnChat;

            var login = client.Network.DefaultLoginParams(
                firstName,
                lastName,
                password,
                "SimpleChatBot",
                "1.0"
            );

            Console.WriteLine("\n[STATUS] Attempting to log in... Please wait.");

            client.Self.ChatFromSimulator += OnChat;
            var perception = new SimplePerceptionSensor(client);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            bool ok = await client.Network.LoginAsync(login, timeout.Token);

            if (!ok)
            {
                Console.WriteLine($"\n[ERROR] Login failed. {client.Network.LoginMessage}");
                Console.WriteLine("Press any key to exit.");
                Console.ReadKey();
                return;
            }

            Console.WriteLine("\n[SUCCESS] Connected to the grid.");
            Console.WriteLine("Instructions: Type your message and press Enter to send.");
            Console.WriteLine("To exit, press Enter on an empty line or Ctrl+C.");
            Console.WriteLine("----------------------------------------\n");
            Console.WriteLine("[STATUS] Chat active.");

            // connecting the movements
            var movement = new MovementActions(client);

            try
            {
                while (!shutdownCts.IsCancellationRequested)
                {
                    string? line = await ReadLineAsync(shutdownCts.Token);

                    if (line == null || string.IsNullOrWhiteSpace(line))
                        break;

                    //client.Self.Chat(line, 0, ChatType.Normal);
                    // movements test
                    if (line.Equals("forward", StringComparison.OrdinalIgnoreCase))
                    {
                        movement.Forward();
                    }
                    else if (line.Equals("back", StringComparison.OrdinalIgnoreCase))
                    {
                        movement.Backward();
                    }
                    else if (line.Equals("stop", StringComparison.OrdinalIgnoreCase))
                    {
                        movement.Stop();
                    }
                    else if (line.Equals("scan", StringComparison.OrdinalIgnoreCase))
                    {
                        var result = perception.Scan("AI_Target");
                        Console.WriteLine($"[LIDAR] Objekte im Speicher: {perception.TrackedObjectCount}");
                        Console.WriteLine($"[LIDAR] Ziel 'AI_Target' gefunden: {result.TargetFound} | Distanz: {result.TargetDistance:F2} | Winkel: {result.TargetAngle:F2}");
                        Console.WriteLine($"[LIDAR] Strahlen (0=Vorne, 4=Links, 8=Hinten, 12=Rechts):");
                        Console.WriteLine("        " + string.Join(" | ", result.RayDistances.Select((d, i) => $"{i}:{d:F2}")));
                    }
                    else
                    {
                        client.Self.Chat(line, 0, ChatType.Normal);
                    }
                }
            }
            finally
            {
                await CleanUpAsync();
            }
        }

        static async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await Task.Run(() => Console.ReadLine(), cancellationToken)
                    .WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
        }

        static string ReadPassword()
        {
            StringBuilder sb = new StringBuilder();

            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);

                if (key.Key == ConsoleKey.Enter)
                    break;

                if (key.Key == ConsoleKey.Backspace && sb.Length > 0)
                {
                    sb.Remove(sb.Length - 1, 1);
                    Console.Write("\b \b");
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    sb.Append(key.KeyChar);
                    Console.Write("*");
                }
            }

            return sb.ToString();
        }

        static async Task CleanUpAsync()
        {
            if (Interlocked.Exchange(ref cleanedUp, 1) == 1)
                return;

            if (!client.Network.Connected)
                return;

            Console.WriteLine("\n[STATUS] Logging out and closing application...");
            client.Network.Logout();

            await Task.WhenAny(
                disconnectedTcs.Task,
                Task.Delay(TimeSpan.FromSeconds(10))
            );
        }

        static void OnChat(object? sender, ChatEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.Message))
                return;

            if (e.Message == lastMessage &&
                (DateTime.Now - lastTime).TotalSeconds < 1)
                return;

            lastMessage = e.Message;
            lastTime = DateTime.Now;

            if (e.SourceID != client.Self.AgentID &&
                e.SourceType == ChatSourceType.Agent)
            {
                string cleanName = (e.FromName ?? "").Replace("Resident", "").Trim();
                Console.WriteLine($"[CHAT] {cleanName} says: {e.Message}");
            }
        }
    }
}
