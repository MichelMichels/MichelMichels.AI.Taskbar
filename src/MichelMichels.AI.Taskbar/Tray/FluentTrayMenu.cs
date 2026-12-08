using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using MichelMichels.AI.Taskbar.Interop;
using ContextMenu = System.Windows.Controls.ContextMenu;
using Control = System.Windows.Controls.Control;
using MenuItem = System.Windows.Controls.MenuItem;
using WpfApplication = System.Windows.Application;
using WpfFontFamily = System.Windows.Media.FontFamily;

namespace MichelMichels.AI.Taskbar.Tray;

#pragma warning disable WPF0001 // ThemeMode is still marked experimental.

/// <summary>
/// Shows a WPF context menu with the Windows 11 Fluent theme: rounded corners, roomy rows and icons,
/// like the menus of Copilot and Explorer.
/// </summary>
public sealed class FluentTrayMenu : ITrayMenu
{
    private const double IconFontSize = 12;
    private const string CheckMarkGlyph = "";

    // The Fluent theme uses 8 for the menu and 4 for the hover. The hover sits 4 px inside the menu edge,
    // so a difference of 4 keeps both corners concentric.
    private const double MenuCornerRadius = 12;
    private const double MenuItemCornerRadius = 8;

    private const string TemplateBorderName = "Border";

    private static readonly WpfFontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private static readonly Thickness IconMargin = new(0, 0, 4, 0);

    private ContextMenu? openMenu;

    public FluentTrayMenu()
    {
        // WPF reads the theme from the application object. The WinForms message loop also pumps the messages
        // WPF needs, so the WPF application only has to exist; it never runs its own loop.
        if (WpfApplication.Current is null)
            _ = new WpfApplication { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    }

    public void Show(IReadOnlyList<TrayMenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        CloseOpenMenu();

        // Match the taskbar, which follows the Windows mode rather than the app mode.
        WpfApplication.Current.ThemeMode = WindowsTheme.IsTaskbarLight() ? ThemeMode.Light : ThemeMode.Dark;

        ContextMenu menu = new() { Placement = PlacementMode.MousePoint };
        foreach (TrayMenuItem item in items)
            menu.Items.Add(CreateMenuItem(item));

        menu.Loaded += (_, _) => SetTemplateCornerRadius(menu, MenuCornerRadius);
        menu.Opened += OnMenuOpened;
        menu.Closed += OnMenuClosed;
        openMenu = menu;
        menu.IsOpen = true;
    }

    public void Dispose()
    {
        CloseOpenMenu();
    }

    private static Control CreateMenuItem(TrayMenuItem item)
    {
        if (item.IsSeparator)
            return new Separator();

        MenuItem menuItem = new()
        {
            Header = item.Text,
            IsEnabled = item.IsEnabled,
        };

        // The Fluent theme draws check marks (IsCheckable) in a column of their own, left of the icons. Drawing
        // the check mark as an icon keeps check marks and icons in one column, like the Windows 11 menus.
        string? glyph = item.IsChecked == true ? CheckMarkGlyph : item.Glyph;
        if (glyph is not null)
            menuItem.Icon = new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = IconFontSize, Margin = IconMargin };

        if (item.Click is Action click)
            menuItem.Click += (_, _) => click();

        menuItem.Loaded += (_, _) => SetTemplateCornerRadius(menuItem, MenuItemCornerRadius);

        return menuItem;
    }

    private static void SetTemplateCornerRadius(Control control, double radius)
    {
        // The Fluent theme hardcodes the corner radius in its templates instead of using a resource,
        // so the only way to change it is on the template's root border.
        if (control.Template?.FindName(TemplateBorderName, control) is Border border)
            border.CornerRadius = new CornerRadius(radius);
    }

    private void CloseOpenMenu()
    {
        if (openMenu is not null)
            openMenu.IsOpen = false;
    }

    private void OnMenuOpened(object sender, RoutedEventArgs e)
    {
        // The app has no window of its own: without taking the foreground, the menu does not close
        // when the user clicks elsewhere, and the keyboard does not reach it.
        if (sender is ContextMenu menu && PresentationSource.FromVisual(menu) is HwndSource source)
        {
            NativeMethods.SetForegroundWindow(source.Handle);
            menu.Focus();
        }
    }

    private void OnMenuClosed(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, openMenu))
            openMenu = null;
    }
}
