using System;
using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace FloatingWatch;

/// <summary>
/// Session-scoped single-instance guard for the clock. The named mutex lives in the
/// Local namespace and includes the Windows session id and the current user's SID, so
/// another session or another user can still run their own clock. Its existence is the
/// guard: the first process keeps the handle for its lifetime and the OS removes the
/// name when the process exits or crashes.
/// </summary>
internal sealed class SingleInstanceLock : IDisposable
{
    private const string NamePrefix = @"Local\FloatingWatch.Instance.";
#if DEBUG
    private const string DebugTestScopeVariable = "FLOATINGWATCH_TEST_INSTANCE_SCOPE";
    private const int MaxDebugTestScopeLength = 64;
#endif
    private Mutex? _mutex;

    private SingleInstanceLock(Mutex mutex)
    {
        _mutex = mutex;
    }

    internal static bool TryAcquireCurrent(out SingleInstanceLock? instanceLock) =>
        TryAcquire(CurrentName(), out instanceLock);

    internal static bool TryAcquire(string name, out SingleInstanceLock? instanceLock)
    {
        Mutex mutex = new(initiallyOwned: true, name, out bool createdNew);
        if (!createdNew)
        {
            // Another process already holds the name. Do not wait for it and do not
            // keep a handle: closing ours lets the name disappear with the owner.
            mutex.Dispose();
            instanceLock = null;
            return false;
        }

        instanceLock = new SingleInstanceLock(mutex);
        return true;
    }

    /// <summary>
    /// Builds the production lock name from explicit values. This overload never reads
    /// the environment; it exists so the session/user scope can be unit-tested.
    /// </summary>
    internal static string BuildName(int sessionId, string userScope)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userScope);
        foreach (char character in userScope)
        {
            if (character is '\\' or '/')
            {
                throw new ArgumentException("The user scope must not contain path separators.", nameof(userScope));
            }
        }

        return $"{NamePrefix}{sessionId}.{userScope}";
    }

    internal static string CurrentName()
    {
        string name = BuildName(Process.GetCurrentProcess().SessionId, GetCurrentUserScope());
#if DEBUG
        // Test-only isolation. Release builds never read this variable.
        string? testScope = NormalizeDebugTestScope(Environment.GetEnvironmentVariable(DebugTestScopeVariable));
        if (testScope is not null)
        {
            name += "." + testScope;
        }
#endif
        return name;
    }

    private static string GetCurrentUserScope()
    {
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            string? sid = identity.User?.Value;
            if (!string.IsNullOrWhiteSpace(sid))
            {
                return sid;
            }
        }
        catch (Exception exception) when (exception is PlatformNotSupportedException or UnauthorizedAccessException
                                              or System.Security.SecurityException or InvalidOperationException)
        {
            // Fall back to the account name below; the name stays session-scoped.
        }

        return "user-" + Sanitize(Environment.UserDomainName + "-" + Environment.UserName);
    }

#if DEBUG
    private static string? NormalizeDebugTestScope(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > MaxDebugTestScopeLength)
        {
            return null;
        }

        foreach (char character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '-')
            {
                return null;
            }
        }

        return value;
    }
#endif

    private static string Sanitize(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            if (char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.')
            {
                builder.Append(character);
            }
            else
            {
                builder.Append('_');
            }
        }

        return builder.Length == 0 ? "unknown" : builder.ToString();
    }

    public void Dispose()
    {
        Mutex? mutex = Interlocked.Exchange(ref _mutex, null);
        if (mutex is null)
        {
            return;
        }

        try
        {
            // The mutex is owned by the UI thread that acquired it; Dispose is called
            // from that same thread on Exit.
            mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Already released or owned by another thread; closing the handle is enough.
        }
        finally
        {
            mutex.Dispose();
        }
    }
}
