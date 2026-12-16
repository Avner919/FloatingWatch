using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Threading;
using FloatingWatch.Core;

namespace FloatingWatch;

internal sealed class SettingsSaveCoordinator
{
    private readonly Dispatcher _dispatcher;
    private readonly ISettingsStore _store;
    private readonly Func<SettingsLoadResult, long, WatchSettings> _mergeReloaded;
    private SettingsReadStatus _status;
    private WatchSettings? _baseline;
    private WatchSettings? _latest;
    private long _version;
    private bool _requested;
    private bool _exiting;
    private bool _changed;

    internal SettingsSaveCoordinator(Dispatcher dispatcher, ISettingsStore store,
        SettingsReadStatus status, Func<SettingsLoadResult, long, WatchSettings> mergeReloaded)
    {
        _dispatcher = dispatcher;
        _store = store;
        _status = status;
        _mergeReloaded = mergeReloaded;
    }

    internal Task PendingSave { get; private set; } = Task.CompletedTask;
    internal bool HasSaveError { get; private set; }
    internal event EventHandler? SaveErrorChanged;
    internal event Action<long>? Saved;

    internal void Initialize(WatchSettings settings)
    {
        _dispatcher.VerifyAccess();
        if (_status == SettingsReadStatus.Valid)
        {
            _baseline = settings;
        }
    }

    internal void RequestSave(WatchSettings snapshot, long version, bool changed)
    {
        _dispatcher.VerifyAccess();
        if (_exiting || version < _version)
        {
            return;
        }

        _latest = snapshot;
        _version = version;
        _changed |= changed;
        _requested = true;
        if (PendingSave.IsCompleted)
        {
            if (!HasSaveError && snapshot == _baseline)
            {
                _requested = false;
                _changed = false;
                Saved?.Invoke(version);
                return;
            }

            // Install the dispatcher synchronization context even for callers on a bare STA.
            PendingSave = _dispatcher.InvokeAsync<Task>(DrainAsync).Task.Unwrap();
        }
    }

    internal Task FlushForExitAsync()
    {
        _dispatcher.VerifyAccess();
        if (!_exiting)
        {
            _exiting = true;
            if (_latest is not null && (HasSaveError || _latest != _baseline || !PendingSave.IsCompleted))
            {
                // Replace queued work with one final attempt after any in-flight write.
                _requested = true;
                if (PendingSave.IsCompleted)
                {
                    PendingSave = _dispatcher.InvokeAsync<Task>(DrainAsync).Task.Unwrap();
                }
            }
        }

        return PendingSave;
    }

    private async Task DrainAsync()
    {
        while (_requested && _latest is not null)
        {
            _requested = false;
            try
            {
                if (_status == SettingsReadStatus.Unavailable)
                {
                    SettingsLoadResult loaded = await Task.Run(_store.Load);
                    if (loaded.Status == SettingsReadStatus.Unavailable)
                    {
                        if (_changed || HasSaveError)
                        {
                            SetError(true);
                        }

                        continue;
                    }

                    // Changes committed while the read was pending belong to this merge.
                    _requested = false;
                    _status = loaded.Status;
                    _baseline = loaded.Status == SettingsReadStatus.Valid ? loaded.Settings : null;
                    _latest = _mergeReloaded(loaded, _version);
                }

                WatchSettings snapshot = _latest;
                long version = _version;
                if (snapshot != _baseline || HasSaveError)
                {
                    await _store.SaveAsync(snapshot);
                    _baseline = snapshot;
                    _status = SettingsReadStatus.Valid;
                }

                if (version == _version || _latest == snapshot)
                {
                    _changed = false;
                    _requested = false;
                    Saved?.Invoke(_version);
                }
                else
                {
                    Saved?.Invoke(version);
                }

                SetError(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
            {
                // A failed first creation may mean another writer won the race.
                if (_status == SettingsReadStatus.Missing)
                {
                    _status = SettingsReadStatus.Unavailable;
                }

                SetError(true);
            }
        }
    }

    private void SetError(bool error)
    {
        if (HasSaveError != error)
        {
            HasSaveError = error;
            SaveErrorChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
