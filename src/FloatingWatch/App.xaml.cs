using System;
using System.Threading;
using System.Windows;

namespace FloatingWatch;

public partial class App : Application
{
    private SingleInstanceLock? _instanceLock;

    protected override void OnStartup(StartupEventArgs e)
    {
        // This guard must run before any window is created or settings are touched.
        if (!SingleInstanceLock.TryAcquireCurrent(out SingleInstanceLock? instanceLock))
        {
            // Silent exit for an already running copy: no window, no message, code 0.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(0);
            return;
        }

        _instanceLock = instanceLock;
        try
        {
            base.OnStartup(e);
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch
        {
            ReleaseInstanceLock();
            throw;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ReleaseInstanceLock();
        base.OnExit(e);
    }

    private void ReleaseInstanceLock()
    {
        SingleInstanceLock? instanceLock = Interlocked.Exchange(ref _instanceLock, null);
        instanceLock?.Dispose();
    }
}
