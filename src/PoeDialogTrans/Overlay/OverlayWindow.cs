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
    // The window finds movement with a timer that reads the state of the mouse buttons and of W, A, S, and D.
    // The app installs no mouse or keyboard hook and sends nothing to the game.
    private const int InputPollMilliseconds = 30;
    // The window keeps the mouse presses of this many milliseconds.
    // DialogClosed needs only the presses since the dialog was last seen, and the app notices a closed dialog about half a second later.
    private const int PressMemoryMilliseconds = 10_000;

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
    private readonly DispatcherTimer inputTimer;
    private readonly IntPtr handle;
    // The mouse presses while the window is visible: the time (Environment.TickCount64) and the screen position.
    private readonly List<(long Tick, int X, int Y)> presses = [];

    private string? lastPage;
    private bool buttonWasDown;
    // True while the window stays after the game dialog closed.
    private bool lingering;
    // The last time a movement key was down, as Environment.TickCount64.
    private long lastKeyTick = long.MinValue;
    // The screen area of the open game dialog with its Continue button. A click there does not move the character.
    private Int32Rect dialogArea;
    // The page that a movement hid while the app still saw the dialog. It does not come back until the dialog closes.
    private string? dismissedPage;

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

        inputTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(InputPollMilliseconds) };
        inputTimer.Tick += (_, _) => CheckInput();

        // EnsureHandle makes the window handle before the first Show, so the styles apply from the start.
        // WS_EX_TRANSPARENT lets clicks through to the game.
        // WS_EX_NOACTIVATE keeps the focus in the game.
        // WS_EX_TOOLWINDOW hides the window from the taskbar.
        handle = new WindowInteropHelper(this).EnsureHandle();
        int style = GetWindowLong(handle, GwlExStyle);
        SetWindowLong(handle, GwlExStyle, style | WsExTransparent | WsExNoActivate | WsExToolWindow);
    }

    /// <summary>When true, screen captures do not contain this window.</summary>
    /// <remarks>
    /// Set this to true only when the app captures the whole screen (<c>--any-window</c>). Then the app does not read its own text.
    /// A capture of the game window does not contain other windows, so a screenshot shows the translation.
    /// </remarks>
    public bool HiddenFromCapture
    {
        set => SetWindowDisplayAffinity(handle, value ? WdaExcludeFromCapture : WdaNone);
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
    /// <param name="dialog">The screen area of the game dialog with its Continue button, in screen pixels. A mouse press inside it does not hide the window.</param>
    public void ShowPage(
        string text, int screenX, int screenY, int width, double fontPixels, int maxHeight, bool growUp = false, Int32Rect dialog = default)
    {
        // The app can still see the text of a dialog for some seconds after the character walked away.
        // A page that a movement hid must not open the window again.
        if (text == dismissedPage)
        {
            return;
        }

        dismissedPage = null;
        dialogArea = dialog;
        StopLingering();
        if (!inputTimer.IsEnabled)
        {
            // A button that is already down when the window opens is not a new press.
            buttonWasDown = AnyButtonDown();
            inputTimer.Start();
        }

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

    /// <summary>Hides the window after the game dialog closed, or keeps it until the character moves.</summary>
    /// <param name="lastSeenTick">The time (Environment.TickCount64) of the last capture that showed the dialog.</param>
    /// <param name="dialog">The screen area of the dialog with its Continue button, in screen pixels.</param>
    /// <remarks>
    /// The app notices the closed dialog only some captures later.
    /// A movement in that time hides the window at once, so the user does not have to move a second time.
    /// A press inside <paramref name="dialog"/>, for example on the Continue button that closed the dialog, is not a movement.
    /// </remarks>
    public void DialogClosed(long lastSeenTick, Int32Rect dialog)
    {
        dismissedPage = null;
        if (!IsVisible)
        {
            return;
        }

        if (AutoClose || MovedSince(lastSeenTick, dialog))
        {
            HideAndClear();
            return;
        }

        // From here the window accepts the mouse, so that the mouse wheel can scroll the pages.
        lingering = true;
        SetClickThrough(false);
    }

    /// <summary>Hides the window and deletes all pages.</summary>
    public void HideAndClear()
    {
        StopLingering();
        inputTimer.Stop();
        presses.Clear();
        lastKeyTick = long.MinValue;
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
        lingering = false;
        SetClickThrough(true);
    }

    /// <summary>Returns true when a movement key was down, or a mouse button went down outside the dialog, after a time.</summary>
    private bool MovedSince(long tick, Int32Rect dialog)
    {
        if (lastKeyTick > tick)
        {
            return true;
        }

        // A press on the dialog, for example on its Continue button, closes the dialog but does not move the character.
        return presses.Any(press => press.Tick > tick && !Contains(dialog, press.X, press.Y));
    }

    private static bool Contains(Int32Rect area, int x, int y)
    {
        return x >= area.X && x < area.X + area.Width && y >= area.Y && y < area.Y + area.Height;
    }

    private void CheckInput()
    {
        long now = Environment.TickCount64;
        bool keyDown = AnyMovementKeyDown();
        if (keyDown)
        {
            lastKeyTick = now;
        }

        bool down = AnyButtonDown();
        // Only the change from up to down is a press.
        bool pressOutsideDialog = false;
        if (down && !buttonWasDown && GetCursorPos(out POINT cursor))
        {
            presses.Add((now, cursor.X, cursor.Y));
            presses.RemoveAll(press => now - press.Tick > PressMemoryMilliseconds);
            pressOutsideDialog = !Contains(dialogArea, cursor.X, cursor.Y);
        }

        buttonWasDown = down;

        if (lingering)
        {
            // After the game dialog closed, each movement hides the window: a movement key, or a mouse button down outside the window.
            // A held button counts too, because click-to-move keeps the button down while the character walks.
            if (keyDown || (down && !CursorInside()))
            {
                HideAndClear();
            }
        }
        else if (IsVisible && (keyDown || pressOutsideDialog))
        {
            // While the app still sees the dialog, a movement hides the window too: in the game, moving closes the dialog.
            // The window lets clicks through here, so a click on it reaches the game and counts like any other click.
            string? page = lastPage;
            HideAndClear();
            dismissedPage = page;
        }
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

    /// <summary>Returns true when W, A, S, or D is down, the movement keys of the game with WASD control.</summary>
    private static bool AnyMovementKeyDown()
    {
        return (GetAsyncKeyState(VkW) & 0x8000) != 0
            || (GetAsyncKeyState(VkA) & 0x8000) != 0
            || (GetAsyncKeyState(VkS) & 0x8000) != 0
            || (GetAsyncKeyState(VkD) & 0x8000) != 0;
    }

    // GWL_EXSTYLE, WS_EX_TRANSPARENT, WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE, WDA_NONE, WDA_EXCLUDEFROMCAPTURE, VK_LBUTTON, VK_RBUTTON,
    // and VK_MBUTTON from the Windows headers. WDA_EXCLUDEFROMCAPTURE needs Windows 10 version 2004 or later.
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const uint WdaNone = 0x00000000;
    private const uint WdaExcludeFromCapture = 0x00000011;
    private const int VkLeftButton = 0x01;
    private const int VkRightButton = 0x02;
    private const int VkMiddleButton = 0x04;
    // The movement keys of the game with WASD control. They are fixed, not a setting.
    // The virtual-key codes of the letter keys are their uppercase ASCII codes.
    private const int VkW = 'W';
    private const int VkA = 'A';
    private const int VkS = 'S';
    private const int VkD = 'D';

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
