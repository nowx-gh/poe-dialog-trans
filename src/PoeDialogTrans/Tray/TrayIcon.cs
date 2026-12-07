using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PoeDialogTrans.Tray;

/// <summary>The icon in the system tray, with the menu of the app.</summary>
/// <remarks>The icon is a WinForms <c>NotifyIcon</c>. The app uses WinForms for nothing else.</remarks>
public sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon icon;

    /// <summary>Shows the icon.</summary>
    /// <param name="title">The tooltip of the icon.</param>
    public TrayIcon(string title)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Settings…", null, (_, _) => SettingsRequested?.Invoke());
        menu.Items.Add("Log…", null, (_, _) => LogRequested?.Invoke());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke());

        icon = new NotifyIcon
        {
            Icon = DrawIcon(),
            Text = title,
            ContextMenuStrip = menu,
            Visible = true,
        };
        icon.DoubleClick += (_, _) => SettingsRequested?.Invoke();
    }

    /// <summary>Occurs when the user selects the settings in the menu or double-clicks the icon.</summary>
    public event Action? SettingsRequested;

    public event Action? LogRequested;

    public event Action? ExitRequested;

    /// <summary>The tooltip of the icon. The app shows the translation key in it.</summary>
    public string Title
    {
        set => icon.Text = value;
    }

    /// <summary>Shows a notification at the icon.</summary>
    /// <param name="title">The title of the notification.</param>
    /// <param name="text">The body of the notification.</param>
    public void Notify(string title, string text)
    {
        icon.ShowBalloonTip(10000, title, text, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
    }

    /// <summary>Draws the icon, the letter D in the colors of the overlay, because the app has no icon file.</summary>
    private static Icon DrawIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(Color.FromArgb(30, 28, 26));

            using var frame = new Pen(Color.FromArgb(107, 85, 58), 2);
            g.DrawRectangle(frame, 1, 1, 29, 29);

            using var font = new Font("Georgia", 19, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(Color.FromArgb(196, 186, 143));
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("D", font, brush, new RectangleF(0, 1, 32, 32), format);
        }

        return Icon.FromHandle(bitmap.GetHicon());
    }
}
