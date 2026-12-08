using System.IO;
using System.Runtime.InteropServices;
using MichelMichels.AI.Taskbar.Interop;

namespace MichelMichels.AI.Taskbar.Transparency;

/// <summary>
/// Turns the translucent taskbar on and off. It sets a transparent backdrop on the taskbar windows and
/// drives the native tap, which makes the taskbar's XAML background see-through.
///
/// This is experimental: on recent Windows 11 builds the taskbar may paint its background in a way the tap
/// cannot reach, so the toggle can succeed without a visible change. The result says what actually happened.
/// </summary>
public sealed class TaskbarTransparencyController
{
    private static readonly TimeSpan InjectSettleStep = TimeSpan.FromMilliseconds(250);
    private const int InjectSettleAttempts = 16;

    private readonly string tapDllPath;
    private readonly TaskbarTapInjector injector;

    public TaskbarTransparencyController()
    {
        tapDllPath = Path.Combine(AppContext.BaseDirectory, "MichelMichels.AI.Taskbar.Tap.dll");
        injector = new TaskbarTapInjector(tapDllPath);
    }

    /// <summary>
    /// False when the native tap DLL is missing, f.e. in a plain build without the native project.
    /// </summary>
    public bool IsSupported => File.Exists(tapDllPath);

    /// <summary>
    /// Applies or removes the translucent taskbar. Safe to call again, f.e. after the taskbar is recreated.
    /// </summary>
    public async Task<TransparencyResult> Apply(bool enabled, CancellationToken cancellationToken)
    {
        if (!IsSupported)
            return TransparencyResult.Unsupported;

        List<nint> windows = TaskbarWindows.FindAll();
        foreach (nint window in windows)
            SetBackdrop(window, enabled);

        if (!enabled)
        {
            int restored = injector.SetBackgroundTransparent(false);
            return new TransparencyResult(windows.Count, Injected: false, InjectHResult: 0, TapsAnswered: restored);
        }

        uint explorerProcessId = TaskbarWindows.GetExplorerProcessId();
        int injectResult = explorerProcessId != 0 ? injector.EnsureInjected(explorerProcessId) : -1;

        // The tap creates its control window on explorer's UI thread shortly after the attach, so the first
        // message may arrive before it exists. Retry briefly until a tap answers.
        int answered = 0;
        for (int attempt = 0; attempt < InjectSettleAttempts && answered == 0; attempt++)
        {
            answered = injector.SetBackgroundTransparent(true);
            if (answered == 0)
                await Task.Delay(InjectSettleStep, cancellationToken);
        }

        return new TransparencyResult(windows.Count, Injected: injectResult >= 0, injectResult, answered);
    }

    /// <summary>
    /// Call after an explorer restart: the tap has to be injected again into the new explorer.
    /// </summary>
    public void OnTaskbarRecreated()
    {
        injector.Reset();
    }

    private static void SetBackdrop(nint window, bool transparent)
    {
        NativeMethods.AccentPolicy policy = new()
        {
            AccentState = transparent ? NativeMethods.AccentState.EnableTransparentGradient : NativeMethods.AccentState.Disabled,
            GradientColor = 0x00000000,
        };

        nint buffer = Marshal.AllocHGlobal(Marshal.SizeOf<NativeMethods.AccentPolicy>());
        try
        {
            Marshal.StructureToPtr(policy, buffer, false);
            NativeMethods.WindowCompositionAttributeData data = new()
            {
                Attribute = NativeMethods.WCA_ACCENT_POLICY,
                Data = buffer,
                SizeOfData = Marshal.SizeOf<NativeMethods.AccentPolicy>(),
            };
            NativeMethods.SetWindowCompositionAttribute(window, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}

/// <summary>
/// What Apply actually did, so the UI can tell the user honestly.
/// </summary>
public readonly record struct TransparencyResult(int TaskbarWindows, bool Injected, int InjectHResult, int TapsAnswered)
{
    public static TransparencyResult Unsupported { get; } = new(0, false, 0, 0);

    public bool HadVisibleTarget => TapsAnswered > 0;
}
