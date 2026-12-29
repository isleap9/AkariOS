using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;

namespace AkariOS.App.Tests;

/// <summary>
/// One STA thread for every WPF test: WPF allows one Application per process, and every element must be made on its
/// thread. The Application exists without a window ever being shown (rule 12). Actions run in order and wait.
/// </summary>
internal static class Wpf
{
    private static readonly BlockingCollection<Action> Queue = new();
    private static readonly Thread Worker;

    static Wpf()
    {
        Worker = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            _ = new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher);
            Look.AppLook.Load(app);
            foreach (var action in Queue.GetConsumingEnumerable()) action();
        })
        {
            IsBackground = true,
            Name = "AkariOS WPF tests",
        };
        Worker.SetApartmentState(ApartmentState.STA);
        Worker.Start();
    }

    public static void Run(Action action)
    {
        if (Thread.CurrentThread == Worker)
        {
            action();
            return;
        }

        Exception? error = null;
        using var done = new ManualResetEventSlim(false);
        Queue.Add(() =>
        {
            try { action(); }
            catch (Exception e) { error = e; }
            finally { done.Set(); }
        });
        done.Wait();
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }
}
