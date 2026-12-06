# Changelog

This file lists all notable changes to poe-dialog-trans, newest first.

## v1.1.0 — 2026-12-06

### Changed

- Screenshots and screen recordings now show the translation window. PrintScreen and Win+Shift+S capture it. Alt+PrintScreen captures only the game window, so it does not show it. With the option `--any-window`, the window stays hidden from captures.

## v0.3.0 — 2026-12-06

### Changed

- The program now needs Windows 11. On an older Windows, it shows the message "poe-dialog-trans needs Windows 11." and stops.
- The translation window now closes as soon as your character moves, with W, A, S, or D, or with a mouse click in the game.
- A click on the game dialog itself, for example on Continue, does not close the window. Reading and scrolling without a move keep it open.

### Fixed

- The game no longer stutters while the program runs. Before, the game dropped frames several times each second.
- Closing the translation window with a click often needed several clicks or several seconds.
- The translation window did not close when you moved with W, A, S, or D.
- After a proclamation, the translation window stayed open for some seconds while your character walked.

## v0.2.0 — 2026-12-06

### Added

- Texts that scroll while the narrator reads them, for example proclamations at points of interest, now get a translation. The window shows the whole translated text.
- The translation of such a scrolling text appears at a fixed place at the bottom right of the screen, with a fixed size. The window does not jump between the right of the dialog and the place below it.
- You can choose in the settings dialog if your character is male or female. In German, French, Spanish, Russian, and Portuguese, the translation window then shows the matching form of each line.

### Changed

- After this update, run `update-dialogue.cmd` once to download the dialogue texts again. At start, the program shows a notice if the texts are from an older version.

### Fixed

- In some dark scenes, the translation window did not open. The program did not find the dialog, or it read only part of the text. The program now finds the dialog and reads the full text.
- In German, French, Spanish, Russian, and Portuguese, the window showed many lines twice, in the male form and then in the female form. The window now shows one form.

## v0.1.0 — 2026-11-29

### Added

- The program shows the official translation of a lore dialog in a window next to the dialog, while the game stays in English.
- The translation window looks like the dialog boxes of the game.
- You can select each other language of the game for the translation: French, German, Japanese, Korean, Portuguese, Russian, Spanish, Thai, and Traditional Chinese.
- The translation window keeps the earlier pages of a dialog, and you can scroll back with the mouse wheel after the game dialog closes.
- The translation window stays open until you click outside it.
- A tray icon opens a settings dialog with four settings: the language, close with the game dialog, keep earlier pages, and start after login.
- The tray menu opens a log window that lists each dialog page with its translation.
- The program saves the settings in `%USERPROFILE%\poe-dialog-trans\config.yaml`.
- At start, the program shows a notice if the game got a patch after you downloaded the dialogue texts.
- `update-dialogue.cmd` downloads the dialogue texts again in one step.
- `publish.cmd` builds one `poe-dialog-trans.exe` that runs without an installed .NET.
