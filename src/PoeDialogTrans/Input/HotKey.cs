using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace PoeDialogTrans.Input;

/// <summary>One global key that Windows reports to a window of the app.</summary>
/// <remarks>
/// The class uses RegisterHotKey, which is not a keyboard hook: Windows tells the app only about this one key.
/// While the key is registered, the game does not receive it.
/// Each press of the key raises <see cref="Pressed"/> one time. A key that the user holds down does not repeat.
/// </remarks>
public sealed class HotKey : IDisposable
{
    // The class registers one key, so one ID is enough.
    private const int Id = 1;
    // WM_HOTKEY, MOD_ALT, MOD_CONTROL, MOD_SHIFT, MOD_NOREPEAT, and VK_F1 from the Windows headers.
    private const int WmHotKey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModNoRepeat = 0x4000;
    private const uint VkF1 = 0x70;

    private readonly IntPtr window;
    private readonly HwndSource source;
    private bool registered;
    private string? current;

    /// <summary>Connects the hotkey to a window of the app, which receives the message from Windows.</summary>
    /// <param name="window">The handle of a WPF window. The window can be hidden.</param>
    public HotKey(IntPtr window)
    {
        this.window = window;
        source = HwndSource.FromHwnd(window);
        source.AddHook(Hook);
    }

    /// <summary>Occurs on the thread of the window, one time for each press of the key.</summary>
    public event Action? Pressed;

    /// <summary>Returns true when a text names a key that <see cref="Register"/> accepts.</summary>
    /// <param name="text">A key such as <c>F8</c>, <c>T</c>, or <c>7</c>, optionally after <c>Ctrl+</c>, <c>Alt+</c>, and <c>Shift+</c>.</param>
    /// <param name="modifiers">The MOD_* flags of the modifier keys.</param>
    /// <param name="key">The virtual-key code of the key.</param>
    public static bool TryParse(string text, out uint modifiers, out uint key)
    {
        modifiers = 0;
        key = 0;
        string[] parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        foreach (string part in parts[..^1])
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    modifiers |= ModControl;
                    break;
                case "alt":
                    modifiers |= ModAlt;
                    break;
                case "shift":
                    modifiers |= ModShift;
                    break;
                default:
                    return false;
            }
        }

        string name = parts[^1].ToUpperInvariant();
        if (name.Length > 1 && name[0] == 'F' && int.TryParse(name[1..], out int number) && number is >= 1 and <= 24)
        {
            key = VkF1 + (uint)(number - 1);
            return true;
        }

        // The virtual-key codes of the letter and digit keys are their uppercase ASCII codes.
        if (name.Length == 1 && (char.IsAsciiLetterUpper(name[0]) || char.IsAsciiDigit(name[0])))
        {
            key = name[0];
            return true;
        }

        return false;
    }

    /// <summary>Asks Windows for the key.</summary>
    /// <param name="text">The key, as <see cref="TryParse"/> reads it.</param>
    /// <returns>
    /// False when the text names no key, when this object has a key already, or when another program has the key.
    /// Use <see cref="Change"/> to replace a key.
    /// </returns>
    public bool Register(string text)
    {
        if (registered || !TryParse(text, out uint modifiers, out uint key))
        {
            return false;
        }

        registered = RegisterHotKey(window, Id, modifiers | ModNoRepeat, key);
        current = registered ? text : null;
        return registered;
    }

    /// <summary>Replaces the key with a different key.</summary>
    /// <param name="text">The new key, as <see cref="TryParse"/> reads it.</param>
    /// <returns>False when the new key cannot be registered. The old key then stays registered.</returns>
    public bool Change(string text)
    {
        string? old = current;
        Unregister();
        if (Register(text))
        {
            return true;
        }

        if (old is not null)
        {
            Register(old);
        }

        return false;
    }

    /// <summary>Gives the key back to Windows and removes the message hook.</summary>
    public void Dispose()
    {
        Unregister();
        source.RemoveHook(Hook);
    }

    private void Unregister()
    {
        if (registered)
        {
            UnregisterHotKey(window, Id);
            registered = false;
            current = null;
        }
    }

    // Windows sends WM_HOTKEY to the window. The wParam of the message is the ID of the key.
    private IntPtr Hook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotKey && wParam.ToInt32() == Id)
        {
            handled = true;
            Pressed?.Invoke();
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
