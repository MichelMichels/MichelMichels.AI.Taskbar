using System.Runtime.InteropServices;

namespace MichelMichels.AI.Taskbar.Tray;

/// <summary>
/// Raises an event when Explorer (re)creates the taskbar, f.e. after an Explorer restart. Windows broadcasts
/// the registered "TaskbarCreated" message to every top-level window for exactly this purpose.
/// </summary>
public sealed class TaskbarCreatedListener : NativeWindow, IDisposable
{
    private readonly uint taskbarCreatedMessage;

    public TaskbarCreatedListener()
    {
        taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
        CreateHandle(new CreateParams());
    }

    public event EventHandler? TaskbarCreated;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == taskbarCreatedMessage)
            TaskbarCreated?.Invoke(this, EventArgs.Empty);

        base.WndProc(ref m);
    }

    public void Dispose()
    {
        DestroyHandle();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);
}
