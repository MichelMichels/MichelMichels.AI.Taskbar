using System.Drawing.Drawing2D;
using MichelMichels.AI.Taskbar.Interop;

namespace MichelMichels.AI.Taskbar.Tray;

/// <summary>
/// Draws the tray icon: a screen outline with a highlighted bar at the bottom, the taskbar.
/// Gray when the translucent taskbar is off, blue when it is on.
/// </summary>
public static class TrayIconRenderer
{
    private static readonly Color ActiveColor = Color.FromArgb(53, 132, 228);
    private static readonly Color InactiveColor = Color.FromArgb(140, 140, 140);

    public static Icon Create(bool isActive, Size size)
    {
        Color color = isActive ? ActiveColor : InactiveColor;
        float side = Math.Min(size.Width, size.Height);
        float strokeWidth = Math.Max(1.5f, side / 12f);
        float margin = side * 0.08f + strokeWidth / 2f;
        RectangleF frame = new(margin, margin, side - 2 * margin, side - 2 * margin);
        float cornerRadius = side * 0.18f;
        float barHeight = frame.Height * 0.28f;

        using Bitmap bitmap = new(size.Width, size.Height);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);

            using Pen pen = new(color, strokeWidth);
            graphics.DrawRoundedRectangle(pen, frame, new SizeF(cornerRadius, cornerRadius));

            using GraphicsPath clip = new();
            clip.AddRoundedRectangle(frame, new SizeF(cornerRadius, cornerRadius));
            graphics.SetClip(clip);
            using SolidBrush brush = new(color);
            graphics.FillRectangle(brush, frame.Left, frame.Bottom - barHeight, frame.Width, barHeight);
        }

        nint iconHandle = bitmap.GetHicon();
        try
        {
            using Icon temporaryIcon = Icon.FromHandle(iconHandle);
            return (Icon)temporaryIcon.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(iconHandle);
        }
    }
}
