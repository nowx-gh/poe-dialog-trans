using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PoeDialogTrans.Logging;

/// <summary>The window that shows the log, which the user opens from the tray menu.</summary>
public sealed class LogWindow : Window
{
    // Above this line count, Append loads the text again from AppLog, which keeps fewer lines.
    private const int MaxLinesShown = 3000;

    private readonly TextBox output;

    public LogWindow()
    {
        Title = "poe-dialog-trans log";
        Width = 900;
        Height = 520;
        MinWidth = 400;
        MinHeight = 200;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1C, 0x1A));

        output = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12),
            Background = Background,
            Foreground = new SolidColorBrush(Color.FromRgb(0xC4, 0xBA, 0x8F)),
            FontFamily = new FontFamily("Cascadia Mono, Consolas, Segoe UI"),
            FontSize = 14,
            Text = AppLog.Snapshot(),
        };
        Content = output;

        // AppLog raises Added on the thread of the writer, so the line goes to the UI thread here.
        AppLog.Added += line => Dispatcher.BeginInvoke(() => Append(line));
        Loaded += (_, _) => output.ScrollToEnd();
    }

    /// <summary>Shows the window in front, restores it from the minimized state, and scrolls to the newest line.</summary>
    public void Reveal()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        output.ScrollToEnd();
    }

    /// <summary>Hides the window and cancels the close, because the app uses one log window until it stops.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }

    private void Append(string line)
    {
        if (output.LineCount > MaxLinesShown)
        {
            output.Text = AppLog.Snapshot();
        }
        else
        {
            output.AppendText(line + Environment.NewLine);
        }

        output.ScrollToEnd();
    }
}
