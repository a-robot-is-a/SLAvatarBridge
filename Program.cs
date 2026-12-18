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

            client.Network.Disconnected += (sender, e) => disconnectedTcs.TrySetResult(true);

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
            Console.WriteLine("       WELCOME TO SL AVATAR BRIDGE      ");
            Console.WriteLine("========================================");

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
                "SLAvatarBridge",
                "1.0"
            );

            Console.WriteLine("\n[STATUS] Attempting to log in... Please wait.");

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            bool ok = await client.Network.LoginAsync(login, timeout.Token);

            if (!ok)
            {
                Console.WriteLine($"\n[ERROR] Login failed. {client.Network.LoginMessage}");
                return;
            }

            Console.WriteLine("\n[SUCCESS] Connected to the grid.");
            Console.WriteLine("Commands: '0'=Stop, '1'=Forward, '2'=Left, '3'=Right, 'scan'=Test Lidar, 'ai'=Start AI (Press Space/Enter/Esc to stop)");
            Console.WriteLine("To exit, press Enter on an empty line or Ctrl+C.");
            Console.WriteLine("----------------------------------------\n");

            // Initialisierung von Bewegung, Sensor & KI-Controller
            var movement = new MovementActions(client);
            var sensor = new SimplePerceptionSensor(client);
            var aiController = new AiController(sensor, movement);

            CancellationTokenSource? aiLoopCts = null;
            Task? aiLoopTask = null;

            try
            {
                while (!shutdownCts.IsCancellationRequested)
                {
                    string? line = await ReadLineAsync(shutdownCts.Token);

                    if (line == null || string.IsNullOrWhiteSpace(line))
                        break;

                    string cmd = line.Trim();

                    // 1. Bewegungstest über Action-IDs (0..3)
                    if (int.TryParse(cmd, out int actionId) && actionId >= 0 && actionId <= 3)
                    {
                        movement.ExecuteAction(actionId);
                    }
                    // 2. Sensor-Test (zeigt Lidar + Target-Werte an)
                    else if (cmd.Equals("scan", StringComparison.OrdinalIgnoreCase))
                    {
                        var scan = sensor.Scan("AI_Target");
                        float[] obs = AiController.BuildObservationVector(scan);
                        Console.WriteLine($"[LIDAR] Tracked Objects: {sensor.TrackedObjectCount} | TargetFound: {scan.TargetFound} | Angle: {scan.TargetAngle:F2} | Dist: {scan.TargetDistance:F2}");
                        Console.WriteLine($"[OBS19] FrontRay: {obs[0]:F2} | LeftRay: {obs[4]:F2} | BackRay: {obs[8]:F2} | RightRay: {obs[12]:F2}");
                    }
                    // 3. KI-Steuerung starten (mit Ein-Tasten-Stopp)
                    else if (cmd.Equals("ai", StringComparison.OrdinalIgnoreCase))
                    {
                        if (aiLoopTask != null && !aiLoopTask.IsCompleted)
                        {
                            Console.WriteLine("[AI] Loop läuft bereits.");
                            continue;
                        }

                        aiLoopCts = CancellationTokenSource.CreateLinkedTokenSource(shutdownCts.Token);
                        aiLoopTask = Task.Run(() => aiController.RunAsync(aiLoopCts.Token));
                        Console.WriteLine("[AI] KI-Steuerung (10 Hz) gestartet! Drücke [LEERTASTE], [ENTER] oder [ESC] zum sofortigen Stoppen...");

                        // Wartet auf einen einzelnen Tastendruck ohne blinde Texteingabe
                        await Task.Run(() =>
                        {
                            while (!shutdownCts.IsCancellationRequested)
                            {
                                if (Console.KeyAvailable)
                                {
                                    var key = Console.ReadKey(intercept: true).Key;
                                    if (key == ConsoleKey.Enter || key == ConsoleKey.Spacebar || key == ConsoleKey.Escape)
                                        break;
                                }
                                Thread.Sleep(50);
                            }
                        }, shutdownCts.Token);

                        // Nach Tastendruck sofort sauber anhalten
                        aiLoopCts.Cancel();
                        await aiLoopTask;
                        aiLoopCts.Dispose();
                        aiLoopCts = null;
                        aiLoopTask = null;

                        movement.EmergencyStop();
                        Console.WriteLine("[AI] KI-Steuerung gestoppt. Bereit für neue Befehle.");
                    }
                    // 4. Normaler Chat
                    else
                    {
                        // keep it calm for a moment
                        //self.chat(line, 0, ChatType.Normal);
                    }
                }
            }
            finally
            {
                if (aiLoopCts != null)
                {
                    aiLoopCts.Cancel();
                    if (aiLoopTask != null) await aiLoopTask;
                    aiLoopCts.Dispose();
                }

                movement.EmergencyStop();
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
                if (key.Key == ConsoleKey.Enter) break;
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
            if (Interlocked.Exchange(ref cleanedUp, 1) == 1) return;
            if (!client.Network.Connected) return;

            Console.WriteLine("\n[STATUS] Logging out and closing application...");
            client.Network.Logout();
            await Task.WhenAny(disconnectedTcs.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        }

        static void OnChat(object? sender, ChatEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.Message)) return;
            if (e.Message == lastMessage && (DateTime.Now - lastTime).TotalSeconds < 1) return;

            lastMessage = e.Message;
            lastTime = DateTime.Now;

            if (e.SourceID != client.Self.AgentID && e.SourceType == ChatSourceType.Agent)
            {
                string cleanName = (e.FromName ?? "").Replace("Resident", "").Trim();
                Console.WriteLine($"[CHAT] {cleanName} says: {e.Message}");
            }
        }
    }
}
