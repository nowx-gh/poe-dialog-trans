using System.Windows;
using PoeDialogTrans.Capture;
using PoeDialogTrans.Config;
using PoeDialogTrans.Detect;
using PoeDialogTrans.Logging;
using PoeDialogTrans.Match;
using PoeDialogTrans.Ocr;
using PoeDialogTrans.Overlay;
using PoeDialogTrans.Settings;
using PoeDialogTrans.Tray;
using Windows.Graphics.Capture;

namespace PoeDialogTrans;

/// <summary>The entry point of the app, which connects capture, detection, text recognition, table search, and overlay.</summary>
internal static class Program
{
    private const string AppName = "poe-dialog-trans";
    private const string RebuildCommand = "update-dialogue.cmd";
    // The pause between two captures of the screen.
    private const int PollMilliseconds = 250;
    // The dialog counts as closed after this many captures in sequence without dialog text.
    private const int MissesBeforeHide = 2;
    // The overlay goes to the right of the dialog when the free width there is at least this share of the dialog width.
    // If not, the overlay goes below the dialog.
    private const double MinSideWidthShare = 0.4;
    // The font size of the overlay is the dialog width divided by this value, so the text follows the size of the game window.
    private const double FontWidthDivisor = 37.0;
    // The overlay is at most this many times as high as the dialog. Longer text scrolls.
    private const int MaxHeightFactor = 2;
    // A text that scrolls, for example a proclamation, has a fixed place and size, as shares of the game window.
    // In dark scenes the detected dialog area leaks into the dark background, so its width changes at each capture.
    // A place and a font size that follow that width jump. The bottom edge is above the skill bar. The window grows upward.
    private const double FixedWidthShare = 0.28;
    private const double FixedRightMarginShare = 0.02;
    private const double FixedBottomShare = 0.85;
    private const double FixedMaxHeightShare = 0.35;
    // The font size of the fixed place is the height of the game window divided by this value.
    // At a height of 2160 pixels it gives 33 pixels, the size of a dialog that is about 1210 pixels wide.
    private const double FixedFontHeightDivisor = 66.0;

    /// <summary>Runs one screenshot check when the arguments contain <c>--image</c>. If not, runs the tray app until the user exits.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>
    /// The value 0 after success. The value 2 for an argument that is not known.
    /// The value 1 when the dialogue table or the text recognition is missing, or when the picture shows no dialog.
    /// </returns>
    [STAThread]
    private static int Main(string[] args)
    {
        AppLog.AttachParentConsole();

        string? imagePath = null;
        string? tablePath = null;
        string? languageOverride = null;
        bool anyWindow = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--image" when i + 1 < args.Length:
                    imagePath = args[++i];
                    break;
                case "--table" when i + 1 < args.Length:
                    tablePath = args[++i];
                    break;
                case "--language" when i + 1 < args.Length:
                    languageOverride = args[++i].ToLowerInvariant();
                    break;
                case "--any-window":
                    anyWindow = true;
                    break;
                default:
                    Console.Error.WriteLine(
                        $"Usage: {AppName} [--image <file>] [--table <file>] [--language <code>] [--any-window]");
                    return 2;
            }
        }

        // A screenshot check uses the defaults. It reads and writes no config file and does not change the autostart entry.
        AppConfig config = imagePath is null ? AppConfig.Load() : new AppConfig();
        if (languageOverride is not null)
        {
            config = config with { Language = languageOverride };
        }

        string? located = DialogueTable.Locate(tablePath, config.Language);
        if (located is null)
        {
            string problem = MissingTable(config.Language);
            Console.Error.WriteLine(problem);
            // The tray app has no console window, so a message box shows the problem.
            if (imagePath is null)
            {
                MessageBox.Show(problem, AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            return 1;
        }

        DialogueTable table = DialogueTable.Load(located);
        AppLog.Write(
            $"Dialogue table: {AppConfig.LanguageName(table.Target)}, {table.PageCount} texts, game patch {table.Patch}");

        DialogReader reader;
        try
        {
            reader = new DialogReader();
        }
        catch (InvalidOperationException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }

        if (imagePath is not null)
        {
            return ReadImageAsync(Path.GetFullPath(imagePath), reader, table).GetAwaiter().GetResult();
        }

        // Capture without the yellow border needs Windows 11. Windows 10 is not supported.
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || !GraphicsCaptureSession.IsSupported())
        {
            string problem = $"{AppName} needs Windows 11.";
            Console.Error.WriteLine(problem);
            MessageBox.Show(problem, AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return 1;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var overlay = new OverlayWindow
        {
            AutoClose = config.AutoClose,
            Scrollable = config.Scrollable,
            // Only a capture of the whole screen (--any-window) contains the overlay, and the app must not read it.
            HiddenFromCapture = anyWindow,
        };
        using var stop = new CancellationTokenSource();
        using var tray = new TrayIcon($"{AppName} {VersionText()}");

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        tray.ExitRequested += stop.Cancel;

        LogWindow? log = null;
        tray.LogRequested += () =>
        {
            log ??= new LogWindow();
            log.Reveal();
        };

        // The tray menu stays available while the settings are open. This flag prevents a second dialog box.
        bool settingsOpen = false;
        tray.SettingsRequested += () =>
        {
            if (settingsOpen)
            {
                return;
            }

            settingsOpen = true;
            try
            {
                var window = new SettingsWindow(config);
                if (window.ShowDialog() != true)
                {
                    return;
                }

                AppConfig wanted = window.Result;
                // A new language applies immediately when its table exists. If the table is missing, the old language stays.
                if (wanted.Language != config.Language)
                {
                    string? path = DialogueTable.Locate(null, wanted.Language);
                    if (path is null)
                    {
                        string problem = MissingTable(wanted.Language);
                        AppLog.Write(problem);
                        MessageBox.Show(problem, AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
                        wanted = wanted with { Language = config.Language };
                    }
                    else
                    {
                        table = DialogueTable.Load(path);
                        AppLog.Write(
                            $"Dialogue table: {AppConfig.LanguageName(table.Target)}, {table.PageCount} texts, game patch {table.Patch}");
                    }
                }

                config = wanted;
                config.Save();
                ApplyAutostart(config.Autostart);
                overlay.AutoClose = config.AutoClose;
                overlay.Scrollable = config.Scrollable;
                overlay.HideAndClear();
                AppLog.Write($"Settings saved to {AppConfig.FilePath}");
            }
            finally
            {
                settingsOpen = false;
            }
        };

        AppLog.Write($"Settings: {AppConfig.FilePath}");
        ApplyAutostart(config.Autostart);
        if (table.Format < DialogueTable.CurrentFormat)
        {
            string hint = "The dialogue table is from an older version of the program and shows some lines twice, "
                + $"in the male and the female form. Run {RebuildCommand} and restart.";
            AppLog.Write(hint);
            tray.Notify("Dialogue table is out of date", hint);
        }
        AppLog.Write(anyWindow
            ? "Watching the primary screen. Exit from the tray icon."
            : "Watching Path of Exile 2 while it is the active window. Exit from the tray icon.");

        // The only network use of the app. It runs in the background, so a slow patch server does not delay the start.
        string builtFrom = table.Patch;
        _ = Task.Run(async () =>
        {
            string? latest = await PatchCheck.LatestAsync();
            if (latest is null || latest == builtFrom)
            {
                return;
            }

            string hint = $"The game is at patch {latest}, the dialogue table is from {builtFrom}. "
                + $"New or changed dialogs are not translated until you run {RebuildCommand} and restart.";
            AppLog.Write(hint);
            _ = app.Dispatcher.BeginInvoke(() => tray.Notify("Dialogue table is out of date", hint));
        });

        Task watcher = Task.Run(async () =>
        {
            try
            {
                // The settings handler replaces the table and the settings on the UI thread while this task reads them.
                await WatchAsync(
                    reader,
                    () => Volatile.Read(ref table),
                    () => Volatile.Read(ref config).FemaleCharacter,
                    overlay,
                    anyWindow,
                    stop.Token);
            }
            finally
            {
                _ = app.Dispatcher.BeginInvoke(new Action(app.Shutdown));
            }
        });

        app.Run();
        watcher.GetAwaiter().GetResult();
        return 0;
    }

    /// <summary>Does the screenshot check: finds the dialog in a picture file, reads it, and writes the result to the log.</summary>
    /// <returns>The value 0 when the picture shows a dialog, and 1 when it does not.</returns>
    private static async Task<int> ReadImageAsync(string path, DialogReader reader, DialogueTable table)
    {
        Frame image = await ImageFile.LoadAsync(path);
        if (DialogDetector.Find(image) is not { } region)
        {
            AppLog.Write("No dialog found.");
            return 1;
        }

        string text = await reader.ReadAsync(image, region);
        AppLog.Write($"Dialog at x={region.Left} y={region.Top} size={region.Width}x{region.Height}");
        AppLog.Write($"EN: {text}");
        DialogueMatch? match = table.Find(text);
        AppLog.Write(Describe(table, match, female: false));
        // The check shows the female form too when the language has a different one.
        if (match is not null && match.FemaleTranslation != match.Translation)
        {
            AppLog.Write($"{table.Target.ToUpperInvariant()} (female): {match.FemaleTranslation}");
        }

        return 0;
    }

    /// <summary>Captures the screen until the caller cancels <paramref name="stop"/>, and shows or hides the overlay when the dialog text changes.</summary>
    /// <param name="reader">The text recognition.</param>
    /// <param name="currentTable">Returns the table of the current language at the time of the call.</param>
    /// <param name="femaleCharacter">Returns true when the current settings select the form for a female character.</param>
    /// <param name="overlay">The translation window. All calls to it go through its dispatcher.</param>
    /// <param name="anyWindow">True to capture the primary screen. False to capture the game window only while it is in front.</param>
    /// <param name="stop">Ends the loop.</param>
    private static async Task WatchAsync(
        DialogReader reader,
        Func<DialogueTable> currentTable,
        Func<bool> femaleCharacter,
        OverlayWindow overlay,
        bool anyWindow,
        CancellationToken stop)
    {
        using var capture = new ScreenCapture();
        string? lastText = null;
        string? lastTranslation = null;
        // True from the first part match of a dialog until the dialog closes. A later full match of the same dialog must not move the window back.
        bool fixedPlace = false;
        int misses = 0;
        Frame? lastFrame = null;
        // The time of the last capture that showed the dialog, and the screen area of the dialog with its Continue button.
        // The overlay needs both to tell a movement after the dialog closed from the click that closed it.
        long lastSeenTick = 0;
        Int32Rect dialogArea = default;

        while (!stop.IsCancellationRequested)
        {
            Frame? frame = anyWindow ? await capture.CapturePrimaryScreenAsync() : await capture.CaptureGameWindowAsync();
            long captureTick = Environment.TickCount64;
            // Windows writes no new picture when the window did not change. The capture then returns the same Frame object, and the search is skipped.
            bool unchanged = frame is not null && ReferenceEquals(frame, lastFrame);
            lastFrame = frame;
            string text = "";
            DialogRegion region = default;
            if (!unchanged && frame is not null && DialogDetector.Find(frame) is { } found)
            {
                region = found;
                text = await reader.ReadAsync(frame, region);
            }

            if (unchanged)
            {
                // Nothing changed on the screen, so the dialog state and the miss count stay as they are.
            }
            else if (frame is not null && text.Length > 0)
            {
                misses = 0;
                lastSeenTick = captureTick;
                // The Continue button can be below the detected region, so the area reaches half a region height lower.
                dialogArea = new Int32Rect(
                    frame.OriginX + region.Left, frame.OriginY + region.Top, region.Width, region.Height + region.Height / 2);
                // The same page stays on the screen for many captures. The table search and the overlay run one time for each page.
                if (text != lastText)
                {
                    lastText = text;
                    DialogueTable table = currentTable();
                    bool female = femaleCharacter();
                    DialogueMatch? match = table.Find(text);
                    // A text that scrolls gives a new text at each capture, but the same page.
                    // The log shows the page one time. The check compares the translation, not the ID, because all pages of a dialog share one ID.
                    if (match is null || match.Translation != lastTranslation)
                    {
                        AppLog.Write();
                        AppLog.Write($"[{DateTime.Now:HH:mm:ss}] EN: {text}");
                        AppLog.Write(Describe(table, match, female));
                        lastTranslation = match?.Translation ?? lastTranslation;
                    }

                    if (match is null)
                    {
                        await overlay.Dispatcher.InvokeAsync(overlay.NoMatch);
                    }
                    else
                    {
                        if (match.Partial && !fixedPlace)
                        {
                            fixedPlace = true;
                            // A page shown beside the dialog has another font size, so the window starts empty.
                            // A scrolling text practically never fits the panel, so it matches as a part.
                            await overlay.Dispatcher.InvokeAsync(overlay.HideAndClear);
                        }

                        string translation = match.For(female);
                        Int32Rect area = dialogArea;
                        if (fixedPlace)
                        {
                            (int x, int bottom, int width, int maxHeight) = PlaceFixed(frame);
                            double fontPixels = frame.Height / FixedFontHeightDivisor;
                            await overlay.Dispatcher.InvokeAsync(
                                () => overlay.ShowPage(translation, x, bottom, width, fontPixels, maxHeight, growUp: true, dialog: area));
                        }
                        else
                        {
                            (int x, int y, int width, int maxHeight) = Place(frame, region);
                            double fontPixels = region.Width / FontWidthDivisor;
                            await overlay.Dispatcher.InvokeAsync(
                                () => overlay.ShowPage(translation, x, y, width, fontPixels, maxHeight, dialog: area));
                        }
                    }
                }
            }
            else if (lastText is not null && ++misses >= MissesBeforeHide)
            {
                lastText = null;
                lastTranslation = null;
                fixedPlace = false;
                long seen = lastSeenTick;
                Int32Rect area = dialogArea;
                await overlay.Dispatcher.InvokeAsync(() => overlay.DialogClosed(seen, area));
                AppLog.Write($"[{DateTime.Now:HH:mm:ss}] (dialog closed)");
            }

            try
            {
                await Task.Delay(PollMilliseconds, stop);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Calculates where the overlay goes for a dialog: to the right when there is room, and below when there is not.</summary>
    /// <returns>The left edge, the top edge, the width, and the largest height of the overlay, in screen pixels.</returns>
    private static (int X, int Y, int Width, int MaxHeight) Place(Frame frame, DialogRegion region)
    {
        int gap = region.Height / 10;
        int sideWidth = Math.Min(region.Width, frame.Width - region.Right - 2 * gap);
        int x = region.Left;
        int y = region.Bottom + region.Height * 3 / 10;
        int width = region.Width;

        if (sideWidth >= region.Width * MinSideWidthShare)
        {
            x = region.Right + gap;
            y = region.Top;
            width = sideWidth;
        }

        int maxHeight = Math.Min(region.Height * MaxHeightFactor, frame.Height - y - gap);
        // The region is in frame coordinates. The origin of the frame changes them to screen coordinates.
        return (frame.OriginX + x, frame.OriginY + y, width, maxHeight);
    }

    /// <summary>Calculates the fixed place of the overlay at the bottom right of the game window, for a text that scrolls.</summary>
    /// <returns>The left edge, the bottom edge, the width, and the largest height of the overlay, in screen pixels. The place does not depend on the detected dialog area.</returns>
    private static (int X, int Bottom, int Width, int MaxHeight) PlaceFixed(Frame frame)
    {
        int width = (int)(frame.Width * FixedWidthShare);
        int x = frame.Width - (int)(frame.Width * FixedRightMarginShare) - width;
        int bottom = (int)(frame.Height * FixedBottomShare);
        int maxHeight = (int)(frame.Height * FixedMaxHeightShare);
        return (frame.OriginX + x, frame.OriginY + bottom, width, maxHeight);
    }

    private static string Describe(DialogueTable table, DialogueMatch? match, bool female)
    {
        string label = table.Target.ToUpperInvariant();
        return match is null
            ? $"{label}: (no match)"
            : $"{label}: {match.For(female)}  [{match.Id}, {match.Score:P0}{(match.Partial ? ", part" : "")}]";
    }

    private static void ApplyAutostart(bool enabled)
    {
        if (!Autostart.Apply(enabled))
        {
            AppLog.Write("Could not change the autostart entry in the Windows registry.");
            return;
        }

        AppLog.Write(enabled ? "Autostart after login: on" : "Autostart after login: off");
    }

    private static string MissingTable(string language)
    {
        return $"No dialogue table for {AppConfig.LanguageName(language)} "
            + $"({DialogueTable.FileNameFor(language)}) was found. Run {RebuildCommand} to create it.";
    }

    private static string VersionText()
    {
        Version? version = typeof(Program).Assembly.GetName().Version;
        return version is null ? "" : $"{version.Major}.{version.Minor}";
    }
}
