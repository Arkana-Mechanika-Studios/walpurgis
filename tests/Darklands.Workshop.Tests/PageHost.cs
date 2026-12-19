using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records, Pictures, Sounds and Cards pages are pages of the mod shell since release 1.3 (WSUI-2), no longer windows of their
/// own. The tests still show one page alone: <c>page.Show()</c> puts it in a window of its size (its Width and Height), as the
/// windows were; <c>page.CaptureRenderedFrame()</c> draws that window; <c>page.Close()</c> closes it.
/// </summary>
internal static class PageHost
{
    private static readonly ConditionalWeakTable<Control, Window> Hosts = [];

    /// <summary>Shows the page alone in a window of its size.</summary>
    public static void Show(this UserControl page)
    {
        if (Hosts.TryGetValue(page, out var shown))
        {
            shown.Show();
            return;
        }
        var window = new Window
        {
            Width = double.IsNaN(page.Width) ? 1360 : page.Width,
            Height = double.IsNaN(page.Height) ? 860 : page.Height,
            Content = page,
        };
        Hosts.Add(page, window);
        window.Show();
    }

    /// <summary>The window the page is shown in (null: not shown).</summary>
    public static Window? Host(this UserControl page) => Hosts.TryGetValue(page, out var window) ? window : null;

    /// <summary>Draws the page's window as it stands.</summary>
    public static WriteableBitmap? CaptureRenderedFrame(this UserControl page) => page.Host()?.CaptureRenderedFrame();

    /// <summary>Closes the page's window.</summary>
    public static void Close(this UserControl page)
    {
        if (Hosts.TryGetValue(page, out var window))
        {
            window.Close();
            Hosts.Remove(page);
        }
    }
}
