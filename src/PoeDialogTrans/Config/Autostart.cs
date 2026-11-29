using Microsoft.Win32;

namespace PoeDialogTrans.Config;

/// <summary>The registry value that starts the app after login, under the <c>Run</c> key of the current user.</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "poe-dialog-trans";

    /// <summary>Makes the registry agree with the setting, and writes only when the registry differs.</summary>
    /// <param name="enabled">True to set the value to the path of the exe that runs. False to delete the value.</param>
    /// <returns>False when the <c>Run</c> key or the path of the exe is not available.</returns>
    /// <remarks>The app calls this at each start and after each save, so an exe that the user moved registers its new path.</remarks>
    public static bool Apply(bool enabled)
    {
        string? exe = Environment.ProcessPath;
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key is null || exe is null)
        {
            return false;
        }

        string? current = key.GetValue(ValueName) as string;
        if (!enabled)
        {
            if (current is not null)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }

        // The quotation marks keep a path that contains spaces in one piece.
        string wanted = $"\"{exe}\"";
        if (!string.Equals(current, wanted, StringComparison.OrdinalIgnoreCase))
        {
            key.SetValue(ValueName, wanted, RegistryValueKind.String);
        }

        return true;
    }
}
