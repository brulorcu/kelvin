namespace Kelvin.App.Services;

/// <summary>Named mutex guarding a single running copy; a second copy signals the first to show its window.</summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Global\Kelvin";
    private const string ShowEventName = @"Global\Kelvin.Goster";
    private const string ExitEventName = @"Global\Kelvin.Cik";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private EventWaitHandle? _exitEvent;
    private readonly CancellationTokenSource _cts = new();
    private bool _owned;

    /// <summary>True when this process is the first instance.</summary>
    public bool TryAcquire()
    {
        _mutex = new Mutex(false, MutexName);
        try { _owned = _mutex.WaitOne(0, false); }
        catch (AbandonedMutexException) { _owned = true; } // previous instance crashed: we own it now
        return _owned;
    }

    /// <summary>Called by a second copy: asks the first copy to show itself.</summary>
    public static void SignalFirst()
    {
        try
        {
            using var handle = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            handle.Set();
        }
        catch (Exception ex) { Log.Error(ex, "SignalFirst"); }
    }

    /// <summary>Called by the installer switch (--cik): asks the running copy to exit cleanly. No-op when none runs.</summary>
    public static void SignalExit()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ExitEventName, out var handle))
            {
                using (handle) handle.Set();
            }
        }
        catch (Exception ex) { Log.Error(ex, "SignalExit"); }
    }

    /// <summary>Called by the first copy: runs <paramref name="onExit"/> once when --cik signals.</summary>
    public void ListenForExit(Action onExit)
    {
        _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        var token = _cts.Token;
        var thread = new Thread(() =>
        {
            var handles = new[] { _exitEvent, token.WaitHandle };
            if (WaitHandle.WaitAny(handles) != 0) return;
            try { onExit(); } catch (Exception ex) { Log.Error(ex, "ExitSignal"); }
        })
        { IsBackground = true, Name = "Kelvin.ExitListener" };
        thread.Start();
    }

    /// <summary>Called by the first copy: runs <paramref name="onShow"/> on a background thread whenever a second copy signals.</summary>
    public void ListenForShow(Action onShow)
    {
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var token = _cts.Token;
        var thread = new Thread(() =>
        {
            var handles = new[] { _showEvent, token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0)
            {
                try { onShow(); } catch (Exception ex) { Log.Error(ex, "ShowSignal"); }
            }
        })
        { IsBackground = true, Name = "Kelvin.ShowListener" };
        thread.Start();
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (_owned) { try { _mutex?.ReleaseMutex(); } catch { } }
        _mutex?.Dispose();
    }
}
