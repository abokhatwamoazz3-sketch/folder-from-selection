using System.Diagnostics;
using System.IO.Pipes;
using FolderFromSelection.Core;

namespace FolderFromSelection;

/// <summary>
/// Explorer starts this program once for every selected item. The first copy to start keeps a
/// named pipe open; every later copy hands its path over through the pipe and exits at once.
/// The pipe only accepts connections from the same user (PipeOptions.CurrentUserOnly).
/// </summary>
internal sealed class Gather : IDisposable
{
    private static readonly string PipeName = "folder-from-selection-" + Process.GetCurrentProcess().SessionId;
    private const string MutexName = @"Local\folder-from-selection-gather";
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stop = new();
    private bool _owner;
    public Gathered Paths { get; } = new();

    private Gather(Mutex m, bool owner) { _mutex = m; _owner = owner; }

    /// <summary>Returns a Gather when this copy is the first one, or null after handing the paths to the first copy.</summary>
    public static Gather? StartOrHandOver(IReadOnlyList<string> paths)
    {
        var deadline = DateTime.UtcNow.AddSeconds(6);
        while (true)
        {
            var m = new Mutex(true, MutexName, out var first);
            if (first)
            {
                var g = new Gather(m, true);
                foreach (var p in paths) g.Paths.Add(p);
                g.Listen();
                return g;
            }
            m.Dispose();
            if (TrySend(paths)) return null;
            // The first copy may still be starting its pipe, or may have just finished gathering.
            if (DateTime.UtcNow > deadline) throw new TimeoutException("Another folder-from-selection window is still open. Finish it, then try again.");
            Thread.Sleep(100);
        }
    }

    private static bool TrySend(IReadOnlyList<string> paths)
    {
        try
        {
            using var c = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            c.Connect(300);
            using var w = new StreamWriter(c);
            foreach (var p in paths) w.WriteLine(p);
            w.Flush();
            return true;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { return false; }
    }

    private void Listen()
    {
        // A few listeners at once, because Explorer starts many copies at nearly the same moment.
        for (var i = 0; i < 4; i++) _ = Task.Run(AcceptLoop);
    }

    private async Task AcceptLoop()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var s = new NamedPipeServerStream(PipeName, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await s.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                using var r = new StreamReader(s);
                string? line;
                while ((line = await r.ReadLineAsync(_stop.Token).ConfigureAwait(false)) != null) Paths.Add(line);
            }
            catch (OperationCanceledException) { return; }
            catch (IOException) { /* a copy that went away early: keep listening */ }
        }
    }

    /// <summary>Stops taking paths. Call on the thread that started it (it owns the mutex).</summary>
    public void Close()
    {
        if (!_owner) return;
        _stop.Cancel();
        _mutex.ReleaseMutex();
        _owner = false;
    }

    public void Dispose()
    {
        Close();
        _mutex.Dispose();
        _stop.Dispose();
    }
}
