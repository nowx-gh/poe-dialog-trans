using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PoeDialogTrans.Config;

namespace PoeDialogTrans.Settings;

/// <summary>The dialog box for the four settings, which the user opens from the tray icon.</summary>
/// <remarks>The dialog box does not write the config file. The caller saves <see cref="Result"/>.</remarks>
public sealed class SettingsWindow : Window
{
    // The panel color and the text color of the overlay, and a dimmed color for the notes.
    private static readonly Brush PanelBrush = new SolidColorBrush(Color.FromRgb(0x1E, 0x1C, 0x1A));
    private static readonly Brush TextBrush = new SolidColorBrush(Color.FromRgb(0xC4, 0xBA, 0x8F));
    private static readonly Brush NoteBrush = new SolidColorBrush(Color.FromRgb(0x8C, 0x84, 0x6C));

    private readonly ComboBox language;
    private readonly ComboBox character;
    private readonly ComboBox hotkey;
    private readonly CheckBox autostart;

    /// <summary>Makes the dialog box with the current settings selected.</summary>
    /// <param name="config">The current settings.</param>
    public SettingsWindow(AppConfig config)
    {
        Title = "poe-dialog-trans settings";
        Background = PanelBrush;
        Foreground = TextBrush;
        FontSize = 14;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        Result = config;

        language = Choice(AppConfig.Languages, config.Language);
        character = Choice(AppConfig.Characters, config.Character);
        // The list offers F1 to F9. A key from the config file that is not in the list, for example Ctrl+Shift+T, is added, so the list shows the key in use.
        IEnumerable<string> keys = AppConfig.HotkeyChoices.Contains(config.Hotkey, StringComparer.OrdinalIgnoreCase)
            ? AppConfig.HotkeyChoices
            : AppConfig.HotkeyChoices.Append(config.Hotkey);
        hotkey = Choice(
            [.. keys.Select(key => (key, key))],
            AppConfig.HotkeyChoices.FirstOrDefault(key => key.Equals(config.Hotkey, StringComparison.OrdinalIgnoreCase)) ?? config.Hotkey);

        autostart = new CheckBox
        {
            Content = "Start automatically after login",
            IsChecked = config.Autostart,
            Foreground = TextBrush,
        };

        var save = new Button { Content = "Save", MinWidth = 90, Padding = new Thickness(8, 4, 8, 4), IsDefault = true };
        var cancel = new Button
        {
            Content = "Cancel",
            MinWidth = 90,
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(10, 0, 0, 0),
            IsCancel = true,
        };
        save.Click += (_, _) =>
        {
            Result = config with
            {
                Language = (language.SelectedItem as ComboBoxItem)?.Tag as string ?? config.Language,
                Character = (character.SelectedItem as ComboBoxItem)?.Tag as string ?? config.Character,
                Hotkey = (hotkey.SelectedItem as ComboBoxItem)?.Tag as string ?? config.Hotkey,
                Autostart = autostart.IsChecked == true,
            };
            DialogResult = true;
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 24, 0, 0),
        };
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);

        var layout = new StackPanel { Margin = new Thickness(24) };
        layout.Children.Add(new TextBlock { Text = "Translate to", Margin = new Thickness(0, 0, 0, 6) });
        layout.Children.Add(language);
        layout.Children.Add(new TextBlock { Text = "Your character", Margin = new Thickness(0, 18, 0, 6) });
        layout.Children.Add(character);
        layout.Children.Add(Note("Some languages address your character as a man or a woman."));
        layout.Children.Add(new TextBlock { Text = "Translation key", Margin = new Thickness(0, 18, 0, 6) });
        layout.Children.Add(hotkey);
        layout.Children.Add(Note("Press this key in the game to translate the dialog on the screen."));
        layout.Children.Add(Spaced(autostart, 22));
        layout.Children.Add(buttons);
        Content = layout;
    }

    /// <summary>The settings to use: the selection of the user after Save, or the settings from the constructor after Cancel.</summary>
    public AppConfig Result { get; private set; }

    /// <summary>Makes a drop-down list of the values, with the current value selected.</summary>
    private static ComboBox Choice(IReadOnlyList<(string Code, string Name)> values, string current)
    {
        var box = new ComboBox { MinWidth = 180, HorizontalAlignment = HorizontalAlignment.Left };
        foreach ((string code, string name) in values)
        {
            box.Items.Add(new ComboBoxItem { Content = name, Tag = code });
            if (code == current)
            {
                box.SelectedIndex = box.Items.Count - 1;
            }
        }

        return box;
    }

    private static FrameworkElement Spaced(FrameworkElement element, double top)
    {
        element.Margin = new Thickness(0, top, 0, 0);
        return element;
    }

    private static TextBlock Note(string text)
    {
        return new TextBlock
        {
            Text = text,
            Foreground = NoteBrush,
            FontSize = 12,
            Margin = new Thickness(22, 4, 0, 0),
        };
    }
}
