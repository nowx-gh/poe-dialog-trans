# poe-dialog-trans - show Path of Exile 2 lore dialogs in your language

## BLUF

poe-dialog-trans is a Windows tool that shows the official translation of a Path of Exile 2 lore dialog next to the English dialog.
An AI assistant wrote most of the code, and the human project owner had the ideas, reviewed the changes, and tested them.
To start, do the procedure in the section Installation.

![Screenshot: a Path of Exile 2 dialog with the translation window of poe-dialog-trans](https://github.com/user-attachments/assets/c6e29a88-8a65-45d7-a6b6-1b0a97960e74)

## Usage

    poe-dialog-trans [--image <file>] [--table <file>] [--language <code>] [--any-window]
    publish.cmd
    update-dialogue.cmd

Usually you start `poe-dialog-trans.exe` with no options.
`publish.cmd` builds the program.
`update-dialogue.cmd` downloads the dialogue texts.

## Description

When an NPC lore dialog opens in the game, poe-dialog-trans shows a second window with the same text in your language.
The window looks like the dialog boxes of the game.
The text is not machine translation.
It is the official translation of the game, which the program finds in the game data.

The game must run in English.
The translation can be each other language of the game:
French, German, Japanese, Korean, Portuguese, Russian, Spanish, Thai, or Traditional Chinese.

To see a translation, talk to an NPC.
The translation window opens to the right of the dialog.
If there is not sufficient room on the right, the window opens below the dialog.
By default, the window does these things:

- It collects the pages of a dialog, with the newest page at the bottom.
- It stays open after the game dialog closes, so you can read to the end.
- It lets you scroll back with the mouse wheel after the game dialog closes, while the pointer is on the window.
- It closes when your character moves: when you press W, A, S, or D, or click in the game outside the window.
- It stays open when you click on the game dialog itself, for example on Continue.
- It lets all clicks through to the game while the game dialog is open.
- It shows in a screenshot or a recording of the whole screen. Alt+PrintScreen captures only the game window, so it does not show the window.

The program has no main window.
It shows an icon with the letter D in the system tray.
Right-click the icon to open a menu with these items:

- **Settings…** opens the settings. A double-click on the icon does the same.
- **Log…** opens the log, which shows the English text, the translation, and the match score of each dialog page since the program started. The word `part` after the score marks a text that matched by its visible part.
- **Exit** stops the program.

The program does three steps:

1. A few times each second, it takes a picture of the game window and looks for an open lore dialog.
2. It reads the English text from the picture with the text recognition of Windows.
3. It finds that text in the dialogue data of the game and shows the official translation of the same line.

Some texts, for example a proclamation at a point of interest, scroll up while the narrator reads them.
The program finds such a text by its visible part, and the window shows the whole translated text.
The window then opens at a fixed place at the bottom right of the screen, above the skill bar, and grows upward.
The place and the font size do not change until the dialog closes.
A short scrolling text that is fully visible opens beside the dialog like a normal dialog.
If the visible part fits two different texts almost equally well, no window opens.

The program reads the screen.
It does not read the memory of the game, does not change game files, and sends no keys or clicks to the game.
To notice that your character moves, it also reads if W, A, S, D, and the mouse buttons are down.
It installs no keyboard hook or mouse hook.
It stores only the time of the last movement key, and the time and position of mouse presses for up to 10 seconds.
It does not store or send the content of your screen.
The only network use is one request to the patch server of the game at start, to get the current game version.

## Requirements

You need these items:

- Windows 11.
- The English text recognition of Windows.
- Path of Exile 2 in windowed mode or windowed fullscreen mode, with English as the game language.
- [Node.js](https://nodejs.org), to download the dialogue texts.

To build the program yourself, you also need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

An English Windows has the English text recognition by default.
If it is missing, add English under **Settings > Time & language > Language & region**.
The translation window cannot show above a game in exclusive fullscreen mode.
The program is self-contained, so you do not need .NET to run it.

## Installation

1. Download `poe-dialog-trans.exe` from the [release page](https://github.com/nowx-gh/poe-dialog-trans/releases).
2. Download or clone this repository.
3. Double-click `update-dialogue.cmd` to download the dialogue texts.
4. Start `poe-dialog-trans.exe`.

The exe does not include the dialogue texts, so the exe alone is not enough.
`update-dialogue.cmd` and the folder `tools\dialogue` are in the repository.
The exe has no code signature.
At the first start, Windows SmartScreen can show the message "Windows protected your PC".
Then click **More info**, and then click **Run anyway**.

To build the exe yourself, install the .NET 10 SDK and do these steps in place of step 1:

1. Download or clone this repository.
2. Double-click `publish.cmd`.

`publish.cmd` writes the exe to `dist\poe-dialog-trans.exe`.

`update-dialogue.cmd` installs the package `pathofexile-dat` with npm.
Then it downloads the dialogue texts for all languages from the update servers of the game.
It puts the texts in `%USERPROFILE%\poe-dialog-trans`.
You can move the exe to a different folder.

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

After you update the program, run `update-dialogue.cmd` once.
A dialogue table from an older version of the program shows some lines twice, in the male and in the female form.
In that case, the program shows a notice at start.
Run `update-dialogue.cmd`, and then start the program again.

## Configuration

To change the settings, right-click the tray icon, and then click **Settings…**.

| Setting | Default | Effect |
| --- | --- | --- |
| **Translate to** | German | The language of the translation. |
| **Your character** | Male | Some languages address your character in a male or a female form. The window shows the form that you select. |
| **Close the translation together with the game dialog** | off | When on, the window closes as soon as the game dialog closes. When off, it stays until your character moves. |
| **Keep earlier pages of a dialog and allow scrolling back** | on | When off, the window shows only the current page. |
| **Start automatically after login** | on | Windows starts the program after you log in. |

A new language or a new character applies as soon as you click **Save**.
If the dialogue texts for that language are missing, the program keeps the old language.
It then tells you to run `update-dialogue.cmd`.

The program stores the settings in `%USERPROFILE%\poe-dialog-trans\config.yaml`.
It creates the file at the first start.
You can also edit the file:

    language: de
    character: male
    auto_close: false
    scrollable: true
    autostart: true

The value of `language` is one of the codes `fr`, `de`, `ja`, `ko`, `pt`, `ru`, `es`, `th`, and `zh-tw`.
The value of `character` is `male` or `female`.
The other three keys are `true` or `false`.
The program ignores unknown keys and bad values.
The program reads the file only at start, so start the program again after you edit the file.

When `autostart` is `true`, the program writes the path of the exe to the Windows registry.
The value has the name `poe-dialog-trans` and is under the `Run` key of the current user.
The program writes it at each start and each time you save the settings.
When `autostart` is `false`, the program deletes that value.

## Options

Each option is for a start from a terminal.

- `--any-window`: Watch the primary screen, also when Path of Exile 2 is not the active window. By default, the program watches the game window only while it is the active window. With this option, the translation window is hidden from screen captures, so that the program does not read it.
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
- `poe-dialog-trans.exe`: The program. You download it from the release page, or `publish.cmd` writes it to the folder `dist`.
- `LICENSE`: The MIT license of the program.

If the folder `%USERPROFILE%\poe-dialog-trans` has no dialogue table for the language, the program looks in the folder of the exe.
Then it looks in a `data` folder in the current folder, in the folder of the exe, and in each parent folder of those two.

## Caveats

The program has these limits:

- Text that is not in the dialogue data of the game shows no translation.
- A scrolling text shows no translation while fewer than 40 characters of it are visible.
- Some English lines have more than one translation, different for each person that the NPC speaks to. The window shows the first one. The setting **Your character** does not change that.
- The movement keys are fixed to W, A, S, and D. They are not a setting.
- The program does not include the font of the game. If your PC has the free font Fontin, the window uses it. You can download [Fontin](https://www.exljbris.com/fontin.html).

## How this tool is made

Claude Code, an AI coding assistant from Anthropic, wrote most of the code.
An AI agent that follows the scraibe standard wrote the documentation.
The project owner is a human.
The project owner had the ideas and decided what the tool does and how it behaves.
The project owner reviews each change and tests it in the game.
The project owner makes every commit and every release. The AI makes no commits.

## Disclaimer

poe-dialog-trans is a fan-made tool.
It has no affiliation with Grinding Gear Games, and Grinding Gear Games does not endorse it.
Grinding Gear Games does not approve third-party tools.
You use this tool at your own risk.
