using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace PoeDialogTrans.Overlay;

/// <summary>The window that shows the translation next to the game dialog.</summary>
/// <remarks>
/// The window never gets the focus, and it lets all clicks through while the game dialog is open.
/// It accepts the mouse only after the game dialog closed, when <see cref="AutoClose"/> is false.
/// </remarks>
public sealed class OverlayWindow : Window
{
    private const double EarlierPageOpacity = 0.55;
    // The window finds a mouse press outside it with a timer that reads the button state. The app installs no mouse hook.
    private const int ClickPollMilliseconds = 30;

    // The panel color is lighter than the limit for a border line in DialogDetector.
    // Thus the detector does not find the overlay as a dialog.
    private static readonly Color PanelColor = Color.FromArgb(0xEB, 0x1E, 0x1C, 0x1A);
    private static readonly Color FrameColor = Color.FromRgb(0x6B, 0x55, 0x3A);
    // The color of the dialog text in the game.
    private static readonly Color TextColor = Color.FromRgb(0xC4, 0xBA, 0x8F);
    // The app contains no font of the game. WPF uses the first font in this list that it finds on the PC.
    private static readonly FontFamily TextFont = new("Fontin, Palatino Linotype, Georgia");

    private readonly StackPanel pages;
    private readonly ScrollViewer scroller;
    private readonly TextBlock moreAbove;
    private readonly Border panel;
    private readonly DispatcherTimer clickTimer;
    private readonly IntPtr handle;

    private string? lastPage;
    private bool buttonWasDown;

    public OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.Manual;

        pages = new StackPanel();
        scroller = new ScrollViewer
        {
            Content = pages,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        // A mark in the top right corner, visible while more text is above the visible part.
        moreAbove = new TextBlock
        {
            Text = "▲",
            Foreground = new SolidColorBrush(FrameColor),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
        scroller.ScrollChanged += (_, _) =>
            moreAbove.Visibility = scroller.VerticalOffset > 0.5 ? Visibility.Visible : Visibility.Collapsed;

        var layers = new Grid();
        layers.Children.Add(scroller);
        layers.Children.Add(moreAbove);

        panel = new Border
        {
            Background = new SolidColorBrush(PanelColor),
            BorderBrush = new SolidColorBrush(FrameColor),
            BorderThickness = new Thickness(0, 2, 0, 2),
            Child = layers,
        };
        Content = panel;

        clickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ClickPollMilliseconds) };
        clickTimer.Tick += (_, _) => CheckClickOutside();

        // EnsureHandle makes the window handle before the first Show, so the styles apply from the start.
        // WS_EX_TRANSPARENT lets clicks through to the game.
        // WS_EX_NOACTIVATE keeps the focus in the game.
        // WS_EX_TOOLWINDOW hides the window from the taskbar.
        handle = new WindowInteropHelper(this).EnsureHandle();
        int style = GetWindowLong(handle, GwlExStyle);
        SetWindowLong(handle, GwlExStyle, style | WsExTransparent | WsExNoActivate | WsExToolWindow);
        // Screen capture does not contain this window, so the app does not read its own text.
        SetWindowDisplayAffinity(handle, WdaExcludeFromCapture);
    }

    /// <summary>When true, the window hides as soon as the game dialog closes.</summary>
    public bool AutoClose { get; set; }

    /// <summary>When true, the window keeps the earlier pages of a dialog above the newest page.</summary>
    public bool Scrollable { get; set; } = true;

    /// <summary>Shows one page of translation and moves the window to a screen position.</summary>
    /// <param name="text">The translation of the page.</param>
    /// <param name="screenX">The left edge of the window, in screen pixels.</param>
    /// <param name="screenY">The top edge of the window, in screen pixels. If <paramref name="growUp"/> is true, the bottom edge.</param>
    /// <param name="width">The width of the window, in screen pixels.</param>
    /// <param name="fontPixels">The font size, in screen pixels.</param>
    /// <param name="maxHeight">The largest height of the window, in screen pixels. Longer text scrolls.</param>
    /// <param name="growUp">True to keep the bottom edge at <paramref name="screenY"/>. A longer text then moves the top edge up.</param>
    public void ShowPage(string text, int screenX, int screenY, int width, double fontPixels, int maxHeight, bool growUp = false)
    {
        StopLingering();

        // WPF sizes are in units of 1/96 inch, so the method divides each pixel value by the DPI scale.
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double fontSize = fontPixels / scale;
        double padding = fontSize * 0.8;

        if (!Scrollable)
        {
            pages.Children.Clear();
            lastPage = null;
        }

        // The same page comes again when the user opens the dialog again while the window still shows it.
        if (text != lastPage)
        {
            foreach (UIElement earlier in pages.Children)
            {
                earlier.Opacity = EarlierPageOpacity;
            }

            pages.Children.Add(new TextBlock
            {
                Text = text,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(TextColor),
                FontFamily = TextFont,
                FontSize = fontSize,
                LineHeight = fontSize * 1.35,
                Margin = new Thickness(0, pages.Children.Count == 0 ? 0 : fontSize * 0.7, 0, 0),
            });
            lastPage = text;
        }

        moreAbove.FontSize = fontSize * 0.6;
        panel.Padding = new Thickness(fontSize * 1.2, padding, fontSize * 1.2, padding);
        // The 4 is the thickness of the top and the bottom frame line together.
        scroller.MaxHeight = Math.Max(fontSize * 3, maxHeight / scale - 2 * padding - 4);

        Left = screenX / scale;
        Width = width / scale;
        if (growUp)
        {
            // A hidden window has no layout, so the panel is measured before the first Show.
            // The window has no frame, so its height is the height of the panel.
            panel.Measure(new Size(Width, double.PositiveInfinity));
            Top = (screenY / scale) - panel.DesiredSize.Height;
        }
        else
        {
            Top = screenY / scale;
        }

        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        if (growUp)
        {
            Top = (screenY / scale) - ActualHeight;
        }

        scroller.ScrollToEnd();
    }

    /// <summary>Hides the window for a page that has no translation, unless <see cref="Scrollable"/> keeps the earlier pages.</summary>
    public void NoMatch()
    {
        if (!Scrollable)
        {
            HideAndClear();
        }
    }

    /// <summary>Hides the window after the game dialog closed, or keeps it until a mouse press outside it.</summary>
    public void DialogClosed()
    {
        if (!IsVisible)
        {
            return;
        }

        if (AutoClose)
        {
            HideAndClear();
            return;
        }

        // From here the window accepts the mouse, so that the mouse wheel can scroll the pages.
        SetClickThrough(false);
        // A button that is down at this moment is not a press that closes the window.
        buttonWasDown = AnyButtonDown();
        clickTimer.Start();
    }

    /// <summary>Hides the window and deletes all pages.</summary>
    public void HideAndClear()
    {
        StopLingering();
        pages.Children.Clear();
        lastPage = null;
        if (IsVisible)
        {
            Hide();
        }
    }

    /// <summary>Stops the state in which the window stays after the game dialog closed, and lets clicks through again.</summary>
    private void StopLingering()
    {
        clickTimer.Stop();
        SetClickThrough(true);
    }

    private void CheckClickOutside()
    {
        bool down = AnyButtonDown();
        // Only the change from up to down is a press. A button that the user holds does not hide the window again.
        if (down && !buttonWasDown && !CursorInside())
        {
            HideAndClear();
        }

        buttonWasDown = down;
    }

    private bool CursorInside()
    {
        return GetCursorPos(out POINT cursor)
            && GetWindowRect(handle, out RECT rect)
            && cursor.X >= rect.Left && cursor.X < rect.Right
            && cursor.Y >= rect.Top && cursor.Y < rect.Bottom;
    }

    private void SetClickThrough(bool enabled)
    {
        int style = GetWindowLong(handle, GwlExStyle);
        int wanted = enabled ? style | WsExTransparent : style & ~WsExTransparent;
        if (wanted != style)
        {
            SetWindowLong(handle, GwlExStyle, wanted);
        }
    }

    /// <summary>Returns true when the left, right, or middle mouse button is down.</summary>
    /// <remarks>GetAsyncKeyState sets the high bit (0x8000) while the button is down.</remarks>
    private static bool AnyButtonDown()
    {
        return (GetAsyncKeyState(VkLeftButton) & 0x8000) != 0
            || (GetAsyncKeyState(VkRightButton) & 0x8000) != 0
            || (GetAsyncKeyState(VkMiddleButton) & 0x8000) != 0;
    }

    // GWL_EXSTYLE, WS_EX_TRANSPARENT, WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE, WDA_EXCLUDEFROMCAPTURE, VK_LBUTTON, VK_RBUTTON,
    // and VK_MBUTTON from the Windows headers. WDA_EXCLUDEFROMCAPTURE needs Windows 10 version 2004 or later.
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const uint WdaExcludeFromCapture = 0x00000011;
    private const int VkLeftButton = 0x01;
    private const int VkRightButton = 0x02;
    private const int VkMiddleButton = 0x04;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr window, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out RECT rect);
}
