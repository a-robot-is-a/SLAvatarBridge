using System.Text;
using LibreMetaverse;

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
        Console.WriteLine("       CHATBOT ACCESSIBILITY MODE       ");
        Console.WriteLine("========================================");
        Console.WriteLine("Welcome to Chat Bot. Please enter your credentials.");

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

        try
        {
            while (!shutdownCts.IsCancellationRequested)
            {
                string? line = await ReadLineAsync(shutdownCts.Token);

                if (line == null || string.IsNullOrWhiteSpace(line))
                    break;

                client.Self.Chat(line, 0, ChatType.Normal);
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
