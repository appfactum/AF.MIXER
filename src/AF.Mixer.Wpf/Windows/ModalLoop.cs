using Avalonia.Threading;

namespace System.Windows;

/// <summary>Wartet auf eine Aufgabe, ohne die Oberfläche anzuhalten (für Dialoge, die in WPF erst nach dem Schließen zurückkehren).</summary>
public static class ModalLoop
{
    /// <summary>Wartet und liefert das Ergebnis.</summary>
    public static TResult Wait<TResult>(Task<TResult> task)
    {
        Wait((Task)task);
        return task.Result;
    }

    /// <summary>Wartet.</summary>
    public static void Wait(Task task)
    {
        if (!task.IsCompleted)
        {
            DispatcherFrame frame = new();
            _ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());
            Dispatcher.UIThread.PushFrame(frame);
        }

        task.GetAwaiter().GetResult();
    }
}
