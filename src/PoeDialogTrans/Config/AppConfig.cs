using System.Text;

namespace PoeDialogTrans.Config;

/// <summary>The settings of the user, which the app keeps in <c>config.yaml</c>.</summary>
public sealed record AppConfig
{
    public const string FolderName = "poe-dialog-trans";
    public const string FileName = "config.yaml";

    /// <summary>The target languages: each language of the game except English, with the code that the table filename uses.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Languages =
    [
        ("fr", "French"),
        ("de", "German"),
        ("ja", "Japanese"),
        ("ko", "Korean"),
        ("pt", "Portuguese"),
        ("ru", "Russian"),
        ("es", "Spanish"),
        ("th", "Thai"),
        ("zh-tw", "Traditional Chinese"),
    ];

    /// <summary>Returns the English name of a language code, or the code when it is not in <see cref="Languages"/>.</summary>
    public static string LanguageName(string code)
    {
        return Languages.FirstOrDefault(language => language.Code == code).Name ?? code;
    }

    /// <summary>The values of the key <c>character</c>, with the name that the settings dialog shows.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Characters =
    [
        ("male", "Male"),
        ("female", "Female"),
    ];

    /// <summary>Key <c>language</c>: the code of the target language. The source language is always English.</summary>
    public string Language { get; init; } = "de";

    /// <summary>
    /// Key <c>character</c>: <c>male</c> or <c>female</c>, the gender of the character of the player.
    /// Some languages give a line in a male form and a female form. The translation shows the form that matches.
    /// </summary>
    public string Character { get; init; } = "male";

    /// <summary>True when the translation uses the form for a female character.</summary>
    public bool FemaleCharacter => Character == "female";

    /// <summary>Key <c>auto_close</c>: when true, the translation closes together with the game dialog.</summary>
    public bool AutoClose { get; init; }

    /// <summary>Key <c>scrollable</c>: when true, the translation keeps the earlier pages of a dialog.</summary>
    public bool Scrollable { get; init; } = true;

    /// <summary>Key <c>autostart</c>: when true, Windows starts the app after login.</summary>
    public bool Autostart { get; init; } = true;

    /// <summary>The folder <c>poe-dialog-trans</c> in the user profile, which holds the config file and the installed dialogue tables.</summary>
    public static string Folder
    {
        get
        {
            // The environment variable comes first, so that a test run can use a different folder than the real profile.
            string? profile = Environment.GetEnvironmentVariable("USERPROFILE");
            if (string.IsNullOrWhiteSpace(profile))
            {
                profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            }

            return Path.Combine(profile, FolderName);
        }
    }

    public static string FilePath => Path.Combine(Folder, FileName);

    /// <summary>Reads the config file, or writes a file with the defaults when none exists.</summary>
    /// <returns>The settings. An unknown key or a bad value changes nothing, so its setting keeps the default.</returns>
    /// <remarks>
    /// The file is not full YAML, because the app uses no YAML package.
    /// The parser reads flat <c>key: value</c> lines and ignores each line that starts with <c>#</c>.
    /// </remarks>
    public static AppConfig Load()
    {
        if (!File.Exists(FilePath))
        {
            var defaults = new AppConfig();
            defaults.Save();
            return defaults;
        }

        var config = new AppConfig();
        foreach (string raw in File.ReadAllLines(FilePath))
        {
            string line = raw.Trim();
            int colon = line.IndexOf(':');
            if (line.Length == 0 || line[0] == '#' || colon <= 0)
            {
                continue;
            }

            string key = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim().Trim('"', '\'');

            switch (key)
            {
                case "language" when Languages.Any(language => language.Code == value.ToLowerInvariant()):
                    config = config with { Language = value.ToLowerInvariant() };
                    break;
                case "character" when Characters.Any(character => character.Code == value.ToLowerInvariant()):
                    config = config with { Character = value.ToLowerInvariant() };
                    break;
                case "auto_close" when ParseBool(value) is { } autoClose:
                    config = config with { AutoClose = autoClose };
                    break;
                case "scrollable" when ParseBool(value) is { } scrollable:
                    config = config with { Scrollable = scrollable };
                    break;
                case "autostart" when ParseBool(value) is { } autostart:
                    config = config with { Autostart = autostart };
                    break;
            }
        }

        return config;
    }

    /// <summary>Writes all five keys to the config file, and creates the folder when it does not exist.</summary>
    public void Save()
    {
        Directory.CreateDirectory(Folder);
        var text = new StringBuilder();
        text.Append("language: ").AppendLine(Language);
        text.Append("character: ").AppendLine(Character);
        text.Append("auto_close: ").AppendLine(AutoClose ? "true" : "false");
        text.Append("scrollable: ").AppendLine(Scrollable ? "true" : "false");
        text.Append("autostart: ").AppendLine(Autostart ? "true" : "false");
        File.WriteAllText(FilePath, text.ToString());
    }

    private static bool? ParseBool(string value)
    {
        return value.ToLowerInvariant() switch
        {
            "true" or "yes" or "on" => true,
            "false" or "no" or "off" => false,
            _ => null,
        };
    }
}
