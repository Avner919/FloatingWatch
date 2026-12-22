using System.Text;

namespace FloatingWatch.Watcher;

internal static class Program
{
    private const int ExitOk = 0;
    private const int ExitUnexpected = 1;
    private const int ExitUsageOrConfiguration = 2;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
            // Redirected pipes have no console code page; the writer still emits UTF-8 bytes.
        }

        try
        {
            return await RunAsync(args).ConfigureAwait(false);
        }
        catch (WatcherConfigurationException exception)
        {
            Console.Error.WriteLine($"CONFIGURATION ERROR: {exception.Message}");
            return ExitUsageOrConfiguration;
        }
        catch (EpisodeStateException exception)
        {
            Console.Error.WriteLine($"STATE ERROR: {exception.Message}");
            return ExitUsageOrConfiguration;
        }
        catch (WatcherAlreadyRunningException)
        {
            Console.Error.WriteLine("WATCHER ALREADY RUNNING");
            return ExitUsageOrConfiguration;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return ExitUsageOrConfiguration;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"unexpected error: {exception}");
            return ExitUnexpected;
        }
    }

    private static async Task<int> RunAsync(string[] args)
    {
        if (!TryParseArguments(args, out string? configPath))
        {
            Console.Error.WriteLine("usage: FloatingWatch.Watcher watch [--config <path>]");
            return ExitUsageOrConfiguration;
        }

        configPath ??= Path.Combine(Environment.CurrentDirectory, "watcher.json");
        WatcherConfiguration configuration = await WatcherConfiguration.LoadAsync(configPath).ConfigureAwait(false);

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += handler;
        try
        {
            return await RunWatcherAsync(configuration, cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }

    internal static async Task<int> RunWatcherAsync(WatcherConfiguration configuration,
        CancellationToken cancellationToken, Action? beforeLock = null)
    {
        string stateDirectory = configuration.StateDirectory;
        try
        {
            Directory.CreateDirectory(stateDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new EpisodeStateException($"cannot create state directory '{stateDirectory}': {exception.Message}");
        }

        beforeLock?.Invoke();
        using WatcherProcessLock processLock = WatcherProcessLock.Acquire(stateDirectory);
        var stateStore = new EpisodeStateStore(stateDirectory, configuration.Root);
        bool stateExisted = stateStore.Exists;
        EpisodeState initialState = stateStore.Load();
        using var loop = new WatcherLoop(configuration, TimeProvider.System, stateStore, initialState, stateExisted);
        await loop.RunAsync(cancellationToken).ConfigureAwait(false);
        return ExitOk;
    }

    private static bool TryParseArguments(string[] args, out string? configPath)
    {
        configPath = null;
        if (args.Length == 0 || !string.Equals(args[0], "watch", StringComparison.Ordinal))
        {
            return false;
        }

        for (int index = 1; index < args.Length; index++)
        {
            if (!string.Equals(args[index], "--config", StringComparison.Ordinal) ||
                index + 1 >= args.Length || configPath is not null ||
                string.IsNullOrWhiteSpace(args[index + 1]))
            {
                return false;
            }

            configPath = args[++index];
        }

        return true;
    }
}
