using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace PoeDialogTrans.Overlay;

/// <summary>The window that shows the translation next to the game dialog.</summary>
/// <remarks>
/// The window never gets the focus. It lets clicks through to the game, except while the mouse pointer is on it,
/// so that the mouse wheel can scroll it.
/// It hides when W, A, S, or D is down, or when a mouse button is pressed outside the window and outside the dialog.
/// </remarks>
public sealed class OverlayWindow : Window
{
    // The space between two pages, as a share of the font size. The value is chosen.
    private const double PageGap = 0.9;
    // The pages before the page on the screen are dimmed. The value is chosen.
    private const double EarlierPageOpacity = 0.55;
    // While the window is visible, a timer reads the state of the mouse buttons and of W, A, S, and D.
    // The app installs no mouse or keyboard hook and sends nothing to the game.
    private const int InputPollMilliseconds = 30;
    // A notice, for example that no dialog was found, hides after 2.5 s. The time is chosen.
    private const int NoticeMilliseconds = 2500;
    // A notice is fainter than a translation. The value is chosen.
    private const double NoticeOpacity = 0.75;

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
    private readonly TextBlock moreBelow;
    private readonly Border panel;
    private readonly DispatcherTimer inputTimer;
    private readonly DispatcherTimer noticeTimer;
    private readonly IntPtr handle;

    // True when a mouse button was down at the last poll. A press is a change from up to down.
    private bool buttonWasDown;
    // The screen area of the game dialog with its Continue button. A click there does not move the character.
    private Int32Rect dialogArea;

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
        // Marks in the right corners, visible while more text is above or below the visible part.
        moreAbove = Mark("▲", VerticalAlignment.Top);
        moreBelow = Mark("▼", VerticalAlignment.Bottom);
        scroller.ScrollChanged += (_, _) =>
        {
            moreAbove.Visibility = scroller.VerticalOffset > 0.5 ? Visibility.Visible : Visibility.Collapsed;
            moreBelow.Visibility = scroller.VerticalOffset < scroller.ScrollableHeight - 0.5 ? Visibility.Visible : Visibility.Collapsed;
        };

        var layers = new Grid();
        layers.Children.Add(scroller);
        layers.Children.Add(moreAbove);
        layers.Children.Add(moreBelow);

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
        noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(NoticeMilliseconds) };
        noticeTimer.Tick += (_, _) => HideAndClear();

        // EnsureHandle makes the window handle before the first Show, so the styles apply from the start.
        // WS_EX_TRANSPARENT lets clicks through to the game.
        // WS_EX_NOACTIVATE keeps the focus in the game.
        // WS_EX_TOOLWINDOW hides the window from the taskbar.
        handle = new WindowInteropHelper(this).EnsureHandle();
        int style = GetWindowLong(handle, GwlExStyle);
        SetWindowLong(handle, GwlExStyle, style | WsExTransparent | WsExNoActivate | WsExToolWindow);
    }

    /// <summary>The window handle, which exists from the constructor on. The hotkey of the app uses it.</summary>
    public IntPtr Handle => handle;

    /// <summary>When true, screen captures do not contain this window.</summary>
    /// <remarks>
    /// Set this to true only when the app captures the whole screen (<c>--any-window</c>). Then the app does not read its own text.
    /// A capture of the game window does not contain other windows, so a screenshot shows the translation.
    /// </remarks>
    public bool HiddenFromCapture
    {
        set => SetWindowDisplayAffinity(handle, value ? WdaExcludeFromCapture : WdaNone);
    }

    /// <summary>Shows all translated pages of a dialog and moves the window to a screen position.</summary>
    /// <param name="texts">The translated pages of the dialog.</param>
    /// <param name="current">The index of the page on the screen. The earlier pages are dimmed, and the window starts at this page.</param>
    /// <param name="screenX">The left edge of the window, in screen pixels.</param>
    /// <param name="screenY">The top edge of the window, in screen pixels. If <paramref name="growUp"/> is true, the bottom edge.</param>
    /// <param name="width">The width of the window, in screen pixels.</param>
    /// <param name="fontPixels">The font size, in screen pixels.</param>
    /// <param name="maxHeight">The largest height of the window, in screen pixels. Longer text scrolls.</param>
    /// <param name="growUp">True to keep the bottom edge at <paramref name="screenY"/>. A longer text then moves the top edge up.</param>
    /// <param name="dialog">The screen area of the game dialog with its Continue button, in screen pixels. A mouse press inside it does not hide the window.</param>
    public void ShowPages(
        IReadOnlyList<string> texts,
        int current,
        int screenX,
        int screenY,
        int width,
        double fontPixels,
        int maxHeight,
        bool growUp,
        Int32Rect dialog)
    {
        noticeTimer.Stop();
        dialogArea = dialog;
        double fontSize = fontPixels / Scale();
        pages.Children.Clear();
        for (int i = 0; i < texts.Count; i++)
        {
            TextBlock page = Text(texts[i], fontSize, i == 0 ? 0 : fontSize * PageGap);
            if (i < current)
            {
                page.Opacity = EarlierPageOpacity;
            }

            pages.Children.Add(page);
        }

        Present(screenX, screenY, width, fontSize, maxHeight, growUp);
        // When the dialog does not fit, the window starts at the page on the screen. The earlier pages are above it.
        double offset = current > 0 && current < pages.Children.Count
            ? pages.Children[current].TranslatePoint(new Point(0, 0), pages).Y
            : 0;
        scroller.ScrollToVerticalOffset(offset);
    }

    /// <summary>Shows a short notice that hides by itself, for example that no dialog was found.</summary>
    /// <param name="text">The notice.</param>
    /// <param name="screenX">The left edge of the window, in screen pixels.</param>
    /// <param name="screenBottom">The bottom edge of the window, in screen pixels.</param>
    /// <param name="width">The width of the window, in screen pixels.</param>
    /// <param name="fontPixels">The font size, in screen pixels.</param>
    public void ShowNotice(string text, int screenX, int screenBottom, int width, double fontPixels)
    {
        dialogArea = default;
        double fontSize = fontPixels / Scale();
        pages.Children.Clear();
        TextBlock notice = Text(text, fontSize, 0);
        notice.Opacity = NoticeOpacity;
        pages.Children.Add(notice);
        Present(screenX, screenBottom, width, fontSize, int.MaxValue, growUp: true);
        noticeTimer.Stop();
        noticeTimer.Start();
    }

    /// <summary>Hides the window and deletes its text.</summary>
    public void HideAndClear()
    {
        inputTimer.Stop();
        noticeTimer.Stop();
        SetClickThrough(true);
        pages.Children.Clear();
        dialogArea = default;
        if (IsVisible)
        {
            Hide();
        }
    }

    /// <summary>Sets the size and the place of the window for its text, shows it, and starts the input timer.</summary>
    private void Present(int screenX, int screenY, int width, double fontSize, int maxHeight, bool growUp)
    {
        // WPF sizes are in units of 1/96 inch, so each pixel value is divided by the DPI scale.
        double scale = Scale();
        double padding = fontSize * 0.8;
        moreAbove.FontSize = fontSize * 0.6;
        moreBelow.FontSize = fontSize * 0.6;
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

        SetClickThrough(true);
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();
        if (growUp)
        {
            Top = (screenY / scale) - ActualHeight;
        }

        if (!inputTimer.IsEnabled)
        {
            // A button that is already down when the window opens is not a new press.
            buttonWasDown = AnyButtonDown();
            inputTimer.Start();
        }
    }

    // Runs each InputPollMilliseconds while the window is visible.
    private void CheckInput()
    {
        bool inside = CursorInside(out POINT cursor);
        // The window takes the mouse only while the pointer is on it. Then the mouse wheel scrolls it, and a click on it does not reach the game.
        SetClickThrough(!inside);

        bool down = AnyButtonDown();
        bool press = down && !buttonWasDown;
        buttonWasDown = down;

        // A movement hides the window: a movement key, or a click in the game outside the dialog.
        // A click on the dialog, for example on its Continue button, does not move the character.
        if (AnyMovementKeyDown() || (press && !inside && !Contains(dialogArea, cursor.X, cursor.Y)))
        {
            HideAndClear();
        }
    }

    private double Scale()
    {
        return VisualTreeHelper.GetDpi(this).DpiScaleX;
    }

    private static TextBlock Text(string text, double fontSize, double top)
    {
        return new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(TextColor),
            FontFamily = TextFont,
            FontSize = fontSize,
            LineHeight = fontSize * 1.35,
            Margin = new Thickness(0, top, 0, 0),
        };
    }

    private static TextBlock Mark(string symbol, VerticalAlignment edge)
    {
        return new TextBlock
        {
            Text = symbol,
            Foreground = new SolidColorBrush(FrameColor),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = edge,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };
    }

    private static bool Contains(Int32Rect area, int x, int y)
    {
        return x >= area.X && x < area.X + area.Width && y >= area.Y && y < area.Y + area.Height;
    }

    private bool CursorInside(out POINT cursor)
    {
        return GetCursorPos(out cursor)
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
