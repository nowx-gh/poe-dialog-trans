# poe-dialog-trans - show Path of Exile 2 lore dialogs in your language

## BLUF

poe-dialog-trans is a Windows tool for Path of Exile 2.
When you press a key, it shows the official translation of a lore dialog next to the English dialog.
An AI assistant wrote most of the code, and the human project owner had the ideas, reviewed the changes, and tested them.
To start, do the procedure in the section Installation.

![Screenshot: a Path of Exile 2 dialog with the translation window of poe-dialog-trans](https://github.com/user-attachments/assets/bfbb3822-4c65-4b81-84cf-ebeb449fc8cd)

## Usage

    poe-dialog-trans [--image <file>] [--table <file>] [--language <code>] [--any-window]
    publish.cmd
    update-dialogue.cmd

Usually you start `poe-dialog-trans.exe` with no options.
`publish.cmd` builds the program and the ZIP for the release page.
`update-dialogue.cmd` downloads the dialogue texts.

## Description

When you press the translation key in the game, poe-dialog-trans shows a second window.
The window has the text of the NPC lore dialog in your language.
The key is F8 by default.
The window looks like the dialog boxes of the game.
The text is not machine translation.
It is the official translation of the game, which the program finds in the game data.

The game must run in English.
The translation can be each other language of the game:
French, German, Japanese, Korean, Portuguese, Russian, Spanish, Thai, or Traditional Chinese.

To see a translation, talk to an NPC, and press the translation key while the dialog is open.
The translation window opens to the right of the dialog.
If there is not sufficient room on the right, the window opens below the dialog.
The window shows all pages of the dialog, also the pages before the page on the screen, which are dimmed.
If the dialog does not fit in the window, the window starts at the page on the screen.
Scroll up with the mouse wheel to read the earlier pages.
The window has these behaviors:

- It lets all clicks through to the game, except while the mouse pointer is on it. Then the mouse wheel scrolls it, and a click on it does not reach the game.
- It hides when you press W, A, S, or D, or press a mouse button outside the window and outside the game dialog.
- It stays open when you click on the game dialog itself, for example on Continue.
- It does not know when the game dialog closes. It stays open until one of the hide actions above, or until the next key press replaces it.
- It shows in a screenshot or a recording of the whole screen. Alt+PrintScreen captures only the game window, so it does not show the window.

The program has no main window.
It shows an icon with the letter D in the system tray.
The tooltip of the icon shows the translation key.
Right-click the icon to open a menu with these items:

- **Settings…** opens the settings. A double-click on the icon does the same.
- **Log…** opens the log, which shows the English text, the translation, and the match score of each translation since the program started. The word `part` after the score marks a text that matched by its visible part.
- **Exit** stops the program.

At each press of the translation key, the program does these steps:

1. It takes one picture of the game window and looks for an open lore dialog.
2. It reads the English text from the picture with the text recognition of Windows.
3. It finds that text in the dialogue data of the game and shows the official translation of the same dialog.

The program takes no picture at other times.
If the game is not the active window, the program reads nothing and writes a line to the log.
If the program finds no dialog, the window shows the notice "No dialog found." for 2.5 seconds.
If it finds the dialog but no translation, the window shows the notice "No translation found for this dialog." for 2.5 seconds.

Some texts, for example a proclamation at a point of interest, scroll up while the narrator reads them.
The program finds such a text by its visible part, and the window shows the whole translated text.
The window then opens at a fixed place at the bottom right of the screen, above the skill bar, and grows upward.
A short scrolling text that is fully visible opens beside the dialog like a normal dialog.
If the visible part fits two different texts almost equally well, no translation shows.

The program reads the screen only after you press the translation key, one time for each press.
It does not read the memory of the game, does not change game files, and sends no keys or clicks to the game.
It registers the translation key with Windows, so the game does not get that key while the program runs.
While the translation window is visible, the program also reads if W, A, S, D, and the mouse buttons are down, to hide the window.
It installs no keyboard hook or mouse hook, and it does not keep a record of the presses.
It does not store or send the content of your screen.
The only network use is one request to the patch server of the game at start, to get the current game version.

## Requirements

You need these items:

- Windows 11.
- The English text recognition of Windows.
- Path of Exile 2 in windowed mode or windowed fullscreen mode, with English as the game language.

To build the program yourself, you also need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

An English Windows has the English text recognition by default.
If it is missing, add English under **Settings > Time & language > Language & region**.
The translation window cannot show above a game in exclusive fullscreen mode.
The program is self-contained, so you do not need .NET to run it.

## Installation

1. On the [release page](https://github.com/nowx-gh/poe-dialog-trans/releases), download `poe-dialog-trans.zip`. Unzip it, for example onto the desktop: right-click the file, then click **Extract All**.
2. In the folder `poe-dialog-trans`, double-click `update-dialogue.cmd`. If Windows asks if you want to run the file, click **Run**. The first run downloads a portable Node.js, if needed, and the dialogue texts of the game. Wait for the text `Done`, then press a key.
3. Double-click `poe-dialog-trans.exe`. If Windows shows "Windows protected your PC", click **More info**, then click **Run anyway**. An icon with the letter D appears in the system tray.
4. Right-click the icon, then click **Settings…**. Select your language and your character, then click **Save**. The default language is German.
5. Start Path of Exile 2 in English, in windowed mode or windowed fullscreen mode. When an NPC dialog is open, press F8.

The exe has no code signature, so Windows shows the message "Windows protected your PC" at the first start.
The ZIP has no dialogue texts, so the exe alone is not enough.

`update-dialogue.cmd` uses an installed Node.js 22 or later, or else the portable copy in `tools\dialogue
ode`.
If Node.js 22 or later is missing, it downloads a portable copy from nodejs.org one time.
The download is about 30 MB, and it installs nothing in Windows.
It installs the package `pathofexile-dat` with npm.
Then it downloads the dialogue texts for all languages from the update servers of the game.
It puts the texts in `%USERPROFILE%\poe-dialog-trans`.
You can move the exe to a different folder.
The first run of `update-dialogue.cmd` can take longer if it must download the portable Node.js.
Later runs use the copy again.

### Update the program

To update the program, download the new ZIP and replace the old folder with it.
The settings and the dialogue texts stay, because they are in `%USERPROFILE%\poe-dialog-trans`.
If the program shows a notice at start, run `update-dialogue.cmd`, and then start the program again.
Dialogue texts from an older version of the program show some lines twice, in the male and in the female form.
If the new folder is in another place, the next start of the exe registers the new path for autostart.

### Build the program yourself

To build the program yourself, do these steps in place of step 1:

1. Download the source code. On GitHub, click **Code**, then click **Download ZIP**. You can also clone the repository.
2. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
3. Double-click `publish.cmd`.

`publish.cmd` writes `dist\poe-dialog-trans.exe` and `dist\poe-dialog-trans.zip`.
The repository has `update-dialogue.cmd`, so do steps 2 to 5 with the folder of the repository.
Start the exe from the folder `dist`.

## Update after a game patch

At start, the program tells you if the game got a patch after you downloaded the dialogue texts.
Then do these steps:

1. Double-click `update-dialogue.cmd`.
2. Wait for the text `Done`.
3. Start poe-dialog-trans again.

If you do not update the dialogue texts, the dialogs that did not change still work.
New dialogs and changed dialogs show no translation.
Directly after a large patch, the download can fail for a day, until the community data that it uses is current.
If the download fails, try again later.

## Configuration

To change the settings, right-click the tray icon, and then click **Settings…**.

| Setting | Default | Effect |
| --- | --- | --- |
| **Translate to** | German | The language of the translation. |
| **Your character** | Male | Some languages address your character in a male or a female form. The window shows the form that you select. |
| **Translation key** | F8 | The key that translates the dialog on the screen. The list offers F1 to F9. |
| **Start automatically after login** | on | Windows starts the program after you log in. |

A new language, a new character, or a new translation key applies as soon as you click **Save**.
If the dialogue texts for that language are missing, the program keeps the old language.
It then tells you to run `update-dialogue.cmd`.
If another program already uses the new key, the program keeps the old key and shows a message.
While the program runs, the game does not get the translation key.

The program stores the settings in `%USERPROFILE%\poe-dialog-trans\config.yaml`.
It creates the file at the first start.
You can also edit the file:

    language: de
    character: male
    hotkey: F8
    autostart: true

The value of `language` is one of the codes `fr`, `de`, `ja`, `ko`, `pt`, `ru`, `es`, `th`, and `zh-tw`.
The value of `character` is `male` or `female`.
The value of `hotkey` is a key from F1 to F24, a letter, or a digit, optionally after `Ctrl+`, `Alt+`, or `Shift+`, for example `Ctrl+Shift+T`.
The value of `autostart` is `true` or `false`.
The program ignores unknown keys and bad values, so a bad `hotkey` stays F8.
The keys `auto_close` and `scrollable` of earlier versions have no effect.
The program reads the file only at start, so start the program again after you edit the file.

When `autostart` is `true`, the program writes the path of the exe to the Windows registry.
The value has the name `poe-dialog-trans` and is under the `Run` key of the current user.
The program writes it at each start and each time you save the settings.
When `autostart` is `false`, the program deletes that value.

## Options

Each option is for a start from a terminal.

- `--any-window`: At a press of the translation key, read the primary screen, also when Path of Exile 2 is not the active window. By default, the program reads the game window only while it is the active window. With this option, the translation window is hidden from screen captures, so that the program does not read it.
- `--image <file>`: Read one screenshot file and not the screen, write the English text and the translation to the terminal, and then stop. The program uses the default settings and does not read or write `config.yaml`.
- `--language <code>`: Use this language for one run, and ignore the language in the settings.
- `--table <file>`: Use this file as the dialogue table.

## Exit status

The program stops with one of these values:

| Value | Meaning |
| --- | --- |
| 0 | The program stopped through **Exit**, or the screenshot file showed a dialog. |
| 1 | The dialogue table or the English text recognition is missing, Windows is older than Windows 11, or the screenshot file showed no dialog. |
| 2 | The command line has an unknown option. |

## Files

The program uses these files:

- `%USERPROFILE%\poe-dialog-trans\config.yaml`: The settings.
- `%USERPROFILE%\poe-dialog-trans\dialogue.en-<code>.json`: The dialogue table, one file for each language.
- `poe-dialog-trans.zip`: The program, `update-dialogue.cmd`, and the files that it needs. You download it from the release page, or `publish.cmd` writes it to the folder `dist`.
- `poe-dialog-trans.exe`: The program. It is in the ZIP, and `publish.cmd` also writes it to the folder `dist`.
- `LICENSE`: The MIT license of the program.

If the folder `%USERPROFILE%\poe-dialog-trans` has no dialogue table for the language, the program looks in the folder of the exe.
Then it looks in a `data` folder in the current folder, in the folder of the exe, and in each parent folder of those two.

## Caveats

The program has these limits:

- Text that is not in the dialogue data of the game shows no translation.
- A scrolling text shows no translation while fewer than 40 characters of it are visible.
- Some English lines have more than one translation, different for each person that the NPC speaks to. The window shows the first one. The setting **Your character** does not change that.
- The program translates the dialog that is on the screen at the key press. It does not notice a new page or a closed dialog, so press the key again for a new dialog.
- The movement keys are fixed to W, A, S, and D. They are not a setting.
- The program does not include the font of the game. If your PC has the free font Fontin, the window uses it. You can download [Fontin](https://www.exljbris.com/fontin.html).

## Rules of Grinding Gear Games

The program follows the rules for third-party tools on the [developer page of Grinding Gear Games](https://www.pathofexile.com/developer/docs), section "API Policies and Third-Party Requirements".
These rules apply to this program:

- The rule "Reading from the screen or clipboard may only be performed once per manual key press."
  The program reads the screen one time for each press of the translation key.
  It starts a capture, takes one picture, and stops the capture.
  It never reads on a timer and never continuously.
  A press while a translation still runs does nothing.
- The rule "You may only read this information as long as the user is aware of what you are doing with that data."
  The program reads one picture of the game window.
  It finds the dialog text in the picture, looks the text up in the local dialogue table, and shows the translation.
  It does not store or send the picture.
- The rule "Macros must be invoked manually by the user".
  The program starts a translation only through a press of the translation key.
  It does not start a translation through a timer, a file change, or reading the screen.
- The program does not read the memory of the game, does not inject code into the game, and does not change game files.
  It sends no input to the game.
- The program reads the translation key, which it registers with Windows.
  It also reads W, A, S, D, and the mouse buttons while the translation window is visible, to hide the window.
  It installs no hook.

## How this tool is made

Claude Code, an AI coding assistant from Anthropic, wrote most of the code.
An AI agent that follows the scraibe standard wrote the documentation.
The project owner is a human.
The project owner had the ideas and decided what the tool does and how it behaves.
The project owner reviews each change and tests it in the game.
The project owner makes every commit and every release. The AI makes no commits.

## Disclaimer

poe-dialog-trans is a fan-made tool.
<!-- ste-lint: disable-next-line contraction -->
This product isn't affiliated with or endorsed by Grinding Gear Games in any way.
You use this tool at your own risk.
