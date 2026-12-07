# poe-dialog-trans

A Windows companion for Path of Exile 2. It reads the screen only when the
user presses the translation key (F8 by default), one read per press. If an
NPC lore dialog is open, it shows a small window beside the original dialog
with the same text in the configured language. The window is styled like the
game's own dialog boxes. The translation quality is the point of the project;
everything else serves it.

Current version: **1.2.1**, released. It translates from English into
any other language the game ships. The key press (phase 02) is part of
version 1.2.0.

## Status

Phase 02 is done: 02a and 02b. The reason: on 2026-12-07 the rules of Grinding
Gear Games for third-party tools (https://www.pathofexile.com/developer/docs,
section "API Policies and Third-Party Requirements") said that reading the
screen "may only be performed once per manual key press". The app had captured
the game window four times a second. The Phase 01 bullets below describe that
timer-driven app. Parts of them (watching, dialog-close detection, `auto_close`,
`scrollable`) no longer exist; see Overlay and Settings for the current rules.

- **02a — done:** translation on a key press, one screen read per press. The
  key is F8 by default, F1 to F9 in the settings, more in `config.yaml`. The
  user saw it in the game: F8 translates, and changing the key in the settings
  works. Not confirmed with the key press: the Proclamation at the fixed place and
  the "No dialog found." notice.
- **02b — done:** one press shows all pages of the dialog. The user saw it in
  the game: F8 on page 2 also shows page 1.

Phase 01 is done: all slices, 01a to 01j, are done. The bullets list the parts not yet seen in the game.

- **01a — done:** captures the screen, finds an open lore dialog and reads
  its text. The user confirmed recognition works in the running game.
- **01b — done:** `tools/dialogue/build.mjs` builds the English/German
  dialogue table; the app matches recognised text against it. The exact
  match is verified; the fuzzy path matched the cut-off tomb text once and
  the random trials of 01g exercise it.
- **01c — done:** the overlay window beside the dialog. The user has seen it
  working in the game.
- **01d — done:** `config.yaml`, tray icon with a settings dialog, the
  out-of-date hint for the dialogue table, and the overlay keeping earlier
  pages and staying open until a click elsewhere. The user confirmed these
  work in the game.
- **01e — done:** all nine target languages, the single exe, the log
  window in place of the console, and autostart after login. Not seen by
  anyone yet: the log window, the autostart entry actually being written,
  and non-Latin scripts in the overlay.
- **01f — done:** male and female forms. The `character` setting, its
  drop-down in the settings dialog, `"format": 2` tables, and the start-up
  notice for older tables. The user saw the new exe start, the settings
  dialog open, and the "Your character" drop-down in it. With the setting on
  Female, the user saw the female form of Finn's greeting in the overlay.
  Not seen in the game: the old-table notice.
- **01g — done:** partial matching for scrolling texts, and a fixed
  place for them. The user saw partial matching in the game: the Proclamation
  got its translation. They reported a font much bigger than with character
  dialogs and a window that jumped between right of the dialog and below it.
  That led to the fixed place (see Overlay). The user saw the fixed place in
  the game: the Proclamation shows at the bottom right with the right font
  size.
- **01h — done:** capture with Windows.Graphics.Capture in place of GDI. The
  user saw it in the game: no frame spikes, no yellow border around the game
  window, and translations still appear.
- **01i — done:** the translation closes on movement (W, A, S, D, or a click
  outside the dialog). The user saw it in the game: closing with WASD and with
  a click works, Continue through the pages keeps the window, and the
  Proclamation window closes at once when the character walks away.
- **01j — done:** screenshots show the translation window. Not seen in the
  game yet.
- Resolution test, 2026-12-07. All game tests so far ran on the user's
  3840x2160 screen at 100% Windows scaling. The four samples
  (`dialog-doryani`, `dialog-finn-dark`, `dialog-finn-tomb`,
  `poi-proclamation`) were shrunk with high-quality bicubic scaling (factor
  height/2160) to 1440p, 1080p, 900p and 720p and run through `--image`. At
  1440p, 1080p and 900p all four matched exactly (the Proclamation as a part).
  At 720p all four matched, but the recognition made small errors ("Finn."
  for "Finn,", "Of" for "of"), and the tomb text matched at 97% through the
  fuzzy path. This is evidence, not proof: a shrunk screenshot is smoother
  than text that the game renders at that size. Not tested: Windows display
  scaling other than 100%, HDR, the game's UI scale setting, ultrawide
  screens. To repeat: shrink the samples in `samples/` and run the screenshot
  checks. A real check is the game in windowed mode at 1920x1080 and a press
  of the translation key.
- Version 1.2.1 is released: `CHANGELOG.md` carries the heading
  `v1.2.1 — 2026-12-07`. The user tags, pushes, and attaches the ZIP to the
  GitHub release.
- The folder is a git repository. The sources were imported in one commit,
  and the remote `origin` is a GitHub repository.
- scraibe is installed in `.claude/` (ignored by git), from the public
  `scuq/ai-skills` repository. `README.md`, `CHANGELOG.md` and all code
  comments had their first scraibe pass. Open questions from that pass: the
  tuned constants in the detector, the reader, the matcher and the overlay
  have no recorded source; they were set by trial on one sample screenshot.
- The project was renamed from `poe-lore-trans` to `poe-dialog-trans` before
  any release. The project folder on disk may still carry the old name; that
  is the user's to rename. There is no migration code for the old settings
  folder, because nothing was released under the old name.
- License: MIT, in `LICENSE`.
- **No console window.** The app is windowless; its output goes to an
  in-memory log (last 2000 lines) shown by "Log…" in the tray menu. The
  user wants that output kept, so write status through `AppLog.Write`, not
  `Console`. When started from a terminal or with redirected output, the
  same lines still reach it, which is how `--image` runs are checked.

## Layout

- `src/PoeDialogTrans/` — the app. `Capture/` takes one picture per key press, `Detect/` finds the
  dialog, `Ocr/` reads its text, `Match/` looks the text up in the dialogue
  table and checks the game's patch version, `Overlay/` is the translation
  window, `Input/` holds the translation key (`HotKey`), `Config/` reads and writes `config.yaml`, `Logging/` holds the log
  and its window, `Tray/` is the tray icon, `Settings/` is the settings dialog, `Program.cs` wires them
  together.
- `tools/dialogue/` — Node script that builds the dialogue table.
- `samples/` — screenshots for manual checks. Ignored by git.
- `data/` — generated dialogue tables and the export cache. Ignored by git.

## Commands

- Build the dialogue tables (once per game patch, needs Node.js 22 or later):
  `npm install --prefix tools/dialogue` then `node tools/dialogue/build.mjs`
  (all languages; pass codes such as `de fr` for a subset). With
  `--install` the tables are also copied to `%USERPROFILE%\poe-dialog-trans`.
  `update-dialogue.cmd` in the repo root does all of that in one step and is
  what the user runs. It uses an installed Node.js 22 or later. Otherwise it
  uses a portable copy in `tools/dialogue/node`, which
  `tools/dialogue/get-node.ps1` downloads once (about 30 MB, see Working
  agreements).
- `.gitattributes` sets `*.cmd text eol=crlf`: `cmd.exe` can miss jump labels
  in a batch file with LF line endings, also in a ZIP download of the repo.
- Build the single exe and the release ZIP: `publish.cmd` →
  `dist\poe-dialog-trans.exe` (self-contained, about 190 MB, needs no .NET on
  the target machine) and `dist\poe-dialog-trans.zip` (72 MB, written by
  `tools/package-release.ps1`). The ZIP holds one folder `poe-dialog-trans`
  with the exe, `update-dialogue.cmd` (CRLF), `README.md`, `LICENSE` (MIT
  needs it with each copy) and `tools\dialogue\` (`build.mjs`, `get-node.ps1`,
  `package.json`, `package-lock.json`). It holds no dialogue texts, no
  Node.js and no npm packages: each player downloads them, and `ooz-wasm`
  is GPL-3.0, so the project must not redistribute it. The script writes
  each entry with forward slashes, because the ZIP format needs them and
  `ZipFile.CreateFromDirectory` in Windows PowerShell 5.1 writes backslashes.
- If the user has the app running, the Debug exe is locked and a Debug build
  fails at the copy step. Build with `-c Release` instead of stopping their
  app.
- Build: `dotnet build src/PoeDialogTrans/PoeDialogTrans.csproj`
- Run on a screenshot:
  `dotnet run --project src/PoeDialogTrans -- --image samples/dialog-doryani.png`
  The second check is `samples/dialog-finn-dark.png` (a dark scene). It must
  read the Finn text with an exact match. The third check is
  `samples/dialog-finn-tomb.png` (a dark scene). It must match the Finn
  "wooden tomb" text exactly. The fourth check is `samples/poi-proclamation.png`
  (a point-of-interest sign). It must match `IronCountStory3Glyph` as a part,
  with the mark `part` in the log line. When the language has a different female form,
  the run prints it as a second line, `<CODE> (female): ...`.
- Run the tray app: `dotnet run --project src/PoeDialogTrans`, then press the
  translation key (F8) in the game. Nothing is read until the key is pressed.
  Add `-- --any-window` to read the primary screen at the press, whatever is
  in front.

## Dialogue table

- `build.mjs` asks the PoE2 patch server for the current version, exports the
  `NPCTextAudio` and `NPCTalkDialogueTextAudio` tables in English and German
  with `pathofexile-dat` from the patch CDN, and writes
  `data/dialogue.en-de.json`. The step-by-step lore dialogs live in
  `NPCTalkDialogueTextAudio`.
- `<continue>` in the game text marks a page break, in both languages. The
  table stores texts as pages, so page N in English maps to page N in German.
  Where the page counts differ (40 texts), the whole German text is shown.
  Texts with different page counts per language: fr 29, de 40, ja 75, ko 15,
  pt 21, ru 37, es 47, th 32, zh-tw 64.
- In de, fr, es, ru and pt, many lines come in two forms:
  `<if:MS>{male character}<elif:FS>{female character}`. `build.mjs` resolves
  the branches before the page split, because a page break can sit inside a
  branch (5 Spanish rows). It stores the male form under the language code
  and the `female` key only when it differs, and warns about an unknown
  branch condition (none exist now). The file carries `"format": 2`.
  Entries with a `female` form: de 850, es 1010, fr 1137, ru 1132, pt 527.
  The other four languages have none.
- Rows marked `[DNT` (do not translate) and rows without a translation are
  left out. About 670 English pages have more than one German version
  (mostly who is addressed); the first one wins for now.
- One table per target language, `dialogue.en-<code>.json`. The codes are
  `fr`, `de`, `ja`, `ko`, `pt`, `ru`, `es`, `th`, `zh-tw` — every language
  the game ships besides English. The source is always English, because the
  game must run in English for OCR.
- The app looks for the table at `--table <file>`, then in
  `%USERPROFILE%\poe-dialog-trans`, then next to the exe, then in `data/` under
  the current folder or the exe folder or any parent of those.
- `--language <code>` overrides the configured language for one run.

## Overlay

- One key press shows all pages of the dialog (`OverlayWindow.ShowPages`),
  from `DialogueMatch.PagesFor(female)`. The pages before the matched page
  are dimmed (opacity 0.55). If the dialog does not fit the largest height,
  the window starts at the matched page, and the mouse wheel scrolls up to
  the earlier pages. When the page counts of the two languages differ, the
  dialog has one translated page.
- Shown to the right of the dialog when there is room for at least 40% of
  the dialog's width, otherwise below it. This holds for dialogs that match
  as a whole page.
- Fixed place for a partial match (`match.Partial`, scrolling texts such as a
  Proclamation). In dark scenes the detected dialog area leaks sideways into
  the background, so its width changes from press to press, and the placement
  and the font size (dialog width / 37) would follow it. `PlaceFixed` therefore
  uses shares of the game window: width 28%, right margin 2%, bottom edge at
  85% of the height (above the skill bar), largest height 35%. The font size
  is the game window height / 66 (33 px at 2160 px height). The window grows
  upward: `OverlayWindow.ShowPages(..., growUp: true)` keeps the bottom edge at
  the given y. A short scrolling text that fits the panel matches as a whole
  page and shows beside the dialog.
- Notices: `OverlayWindow.ShowNotice` shows "No dialog found." when the
  detector finds no dialog, and "No translation found for this dialog." when
  the table has no match. They go to the fixed place and hide after 2.5 s
  (opacity 0.75; both values are chosen). When the game is not the active
  window, the app writes a log line only and reads nothing.
- Click-through, never activated, and hidden from the task bar. It is
  excluded from screen capture only with `--any-window`, because that mode
  captures the whole primary screen and would read the window. The capture
  of the game window does not contain other windows (verified by a test),
  so screenshots show the translation. This is the user's decision, with no
  setting. The background is deliberately lighter than the detector's
  "border line" threshold, so the app does not read its own window.
- No game font is bundled. The window asks for Fontin first and falls back
  to Palatino Linotype, then Georgia.
- Never commit Fontin. Its license (exljbris free font license) forbids
  redistribution without the permission of the author. A user can install it
  from https://www.exljbris.com/fontin.html, and the overlay then uses it.
- Movement hides the window. While the window is visible, a 30 ms timer
  (`CheckInput`) polls `GetAsyncKeyState` for the left, right and middle
  button and for W, A, S, D (fixed, no setting). No hook. Nothing is stored
  except whether a button was down at the last poll.
- The window is click-through, except while the mouse pointer is on it. Then
  the mouse wheel scrolls it, and a click on it does not reach the game.
- `CheckInput` hides the window when a movement key is down, or when a
  mouse button goes from up to down outside the window and outside
  `dialogArea`. `dialogArea` is the detected region plus half its height
  downward, in screen pixels (`Program.cs`). A press inside the area
  (Continue) does not count. A button that is already down when the window
  opens is not a press.
- There is no detection of a closed dialog and no lingering state. That
  needed constant capturing. The window stays until a hide rule above, the
  next key press, a notice, or a settings save (`HideAndClear`).
- A press of the key while a translation still runs is ignored (`busy` in
  `Program.cs`), so presses cannot pile up into more reads.

## Settings

- `config.yaml` is a flat `key: value` file, parsed by hand (no YAML
  package). Keys: `language` (a code from the list above, default `de`),
  `character` (`male` or `female`, case-insensitive, default `male`; written
  second, after `language`), `hotkey` (default `F8`, written third),
  `autostart` (default `true`). Unknown keys and bad values are ignored. The
  old keys `auto_close` and `scrollable` are removed; a file that has them
  still loads, and they are ignored (they needed constant capturing).
- `hotkey` is parsed by `HotKey.TryParse`: F1 to F24, a letter, or a digit,
  optionally with `Ctrl+`, `Alt+`, `Shift+` in front (for example
  `Ctrl+Shift+T`). A bad value falls back to F8. The settings dialog offers
  F1 to F9 ("Translation key"), plus the key of the config file when it is
  not one of them. The key is registered with `RegisterHotKey` (no hook) and
  `MOD_NOREPEAT`, on the handle of the overlay window. While the app runs,
  the game does not receive the key.
- A changed key applies at Save, without a restart (`HotKey.Change`). If
  another program uses the new key, the old key stays, and a message box and
  a log line say so. If the key of the config file is taken at start, a tray
  notification and a log line say to select a different translation key in
  the settings. The tray tooltip shows the key ("`<app> <version>`: F8
  translates").
- The folder comes from the `USERPROFILE` environment variable. Point it at
  a scratch folder when running the app yourself, so tests do not touch the
  user's real profile.
- `autostart` is a value named `poe-dialog-trans` under
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, pointing at the exe
  that is running. It is synced at every start and on every save, so a moved
  exe re-registers itself. Because the default is on, **running the app
  yourself would register your test build in the user's registry**: put
  `autostart: false` in the scratch profile's `config.yaml` first. With that,
  the app only removes the value if one exists.
- The tray icon is a WinForms `NotifyIcon` (hence `UseWindowsForms`); its
  picture is drawn at start-up, there is no icon file.
- A changed language or character takes effect at Save: the new table is
  loaded when the settings are saved. If that table is missing, the old
  language is kept and a message says to run `update-dialogue.cmd`. The
  overlay and the log show the selected form.
- At the start of the tray app, a table with a format below 2 gives a log
  line and a tray notification that says to run `update-dialogue.cmd` and
  restart. The older table still loads.
- At start-up the app asks the PoE2 patch server for the current version and
  shows a hint when the dialogue table was built from another patch. This
  is the app's only network use; nothing from the screen is sent.

The project targets .NET 10 and needs the .NET 10 SDK. The target is the
Windows 11 SDK projection `net10.0-windows10.0.22621.0`, with the minimum
`SupportedOSPlatformVersion` 10.0.22000.0 (restore downloads the projection).
The app needs Windows 11. This is a user decision: no Windows 10 support. At
start, the tray app shows "poe-dialog-trans needs Windows 11." and exits with 1
on an older Windows or without capture support. `--image` does not check.
An override of `TargetFramework` on the command line does not work (restore
ignores it).

## How the dialog is found

- The dialog panel is framed by two thin, near-black horizontal lines. The
  detector looks for such a pair with a mostly dark area
  between them that contains pixels in the dialog text colour. One matching
  end (left or right) is enough, because a line can continue into a dark
  scene. The region is the overlap of the two lines.
- A row joins a line only when both ends of its dark run match the ends of
  the line. In dark scenes, the rows next to a line are also dark, and
  without this rule they make a group that is too thick for a line.
- When several pairs fit, the pair with the most text-colour samples wins. Of
  the pairs with at least 99% of that text, the smallest wins. In dark
  scenes, a row between text lines also passes as a border line, and a pair
  made from it cuts through the text. The samples are the pixels at
  multiples of `SampleStep`, a grid fixed to the frame, so regions around the
  same text get the same count. They are counted once per frame in
  summed-area tables, because dark scenes give thousands of pairs (4302 in
  `samples/dialog-finn-tomb.png`).
- Only pixels in the text colour (RGB 196, 186, 143) are passed to OCR, as
  black on white. That removes the scene showing through the panel and the
  "Continue" button, which has a different colour.
- The NPC name sits above the upper line and is not read yet.
- Old known issue, no longer relevant with the key press: with constant
  reading, the log once showed the recognised text "Treacherous Ground Secrets
  in the Dark" and "Secrets in the Dark" with `(no match)` for about five
  seconds after a Proclamation box closed. The app now reads only at a press,
  so no such series can occur. The source on the screen was never confirmed
  (the user doubts that it is the quest tracker). The detector is unchanged
  (user decision, 2026-12-06).

## Stack

- C# on .NET 10, WPF (plus WinForms for the tray icon only), Windows only.
- Screen capture (`Windows.Graphics.Capture`), OCR (`Windows.Media.Ocr`) and
  the overlay window come from the platform; no third-party package is needed
  for them.
- Capture (`Capture/ScreenCapture.cs`): one picture per key press. Each call
  makes a frame pool with 1 buffer and a capture session on the capture item
  of the game window (the primary monitor with `--any-window`), starts the
  session, takes the first picture (waits at most 100 x 10 ms, 1 s as an upper
  bound; it normally arrives at once), copies it to memory, and stops the
  session. Nothing is captured between presses. The Direct3D 11 device is
  hardware and is created once, at the first press. The session has the cursor
  and the yellow border off (`IsBorderRequired = false`, after
  `GraphicsCaptureAccess.RequestAccessAsync(Borderless)`, asked once). The
  frame origin is the DWM extended frame bounds. There is no GDI fallback.
  Measured: the first press of a run takes about 0.8 s (device and the
  borderless request), later presses about 35 ms.
- Why Windows.Graphics.Capture and not GDI: a GDI `BitBlt` of the full
  screen took 44 ms at 3840x2160 (13.5 ms at 1920x1080, about 5 ms for a small
  strip). The copy out of the graphics card waits for the composition of the
  screen, so the game dropped frames when the app captured four times a
  second (120 FPS steady without the tool). The picture is the one that
  Windows composes for the game window, as in OBS window capture.
- Translation is a lookup, not machine translation: the recognised English
  text is fuzzy-matched against the game's own dialogue table and the
  official German text of the same row is shown.
- Part search (`DialogueTable.FindPart`): points of interest such as a
  "Proclamation" sign open the same dialog panel, but their text scrolls, so
  the app sees only part of a page. `Find` tries the exact match, then the
  whole-page comparison, then `FindPart`. Limits, chosen with the trials
  below: the key needs at least 40 characters (`MinPartLength`); only the 24
  pages with the most different words of the text are compared
  (`PartCandidateCount`); the score is 1 minus the edit distance to the best
  part of the page (free start and end) divided by the key length, and must
  be at least 0.8 (`MinPartScore`). Margin rule: no match when a page with
  another translation scores within 0.05 of the best (`PartMarginMin`),
  because a wrong translation is worse than none. The match has
  `Partial = true`, the overlay shows the whole page, and the log line ends
  with `, part`. Each press writes its own log lines. Measured on the German table, 1000
  random windows each: 45 characters with 4% errors matched 92.4%, no wrong
  translation; 0 of 1000 shuffled texts matched; 3 ms to 11 ms per search.
- The dialogue table is **generated locally by each user** from their own
  game files with an offline tool in this repo. Extracted dialogue text is
  never committed.
- **No fallback.** Text that does not match shows no window. Machine
  translation for unmatched text is a later phase.

## Product invariants

These keep the tool on the safe side of Grinding Gear Games' terms. Changing
any of them needs the user's explicit decision.

- **Read the screen only.** Never read or write the game's process memory,
  never inject into the game, never hook its rendering.
- **Never send input to the game.** No simulated keys, clicks or mouse moves.
- **Never modify game files.** Reading game data to build the dialogue table
  is done offline by a separate tool, not by the running app.
- **Input reading.** Decided by the user on 2026-12-06: the overlay may read
  the state of the mouse buttons and of W, A, S, D with `GetAsyncKeyState`
  (polling, no hook, nothing stored, nothing sent) to hide the translation on
  movement. Decided by the user on 2026-12-07: the app may read the
  translation key through `RegisterHotKey` (no hook). Any other input reading
  needs a new decision.
- **Read the screen only once per manual press of the translation key.**
  Never on a timer, never continuously. The rule comes from the "API Policies
  and Third-Party Requirements" section of
  https://www.pathofexile.com/developer/docs (2026-12-07): "Reading from the
  screen or clipboard may only be performed once per manual key press." One
  press is one capture session with one picture, and a press while a
  translation runs is ignored. The same page requires the user to know what
  the app does with the data, and that macros start manually. The README
  carries the notice "This product isn't affiliated with or endorsed by
  Grinding Gear Games in any way."
- **No capture is stored, logged or sent anywhere.** Screen content leaves the
  machine only as dialog text, and only if the user enabled an online
  translation fallback (none exists).
- The overlay never takes focus and is click-through, so it cannot interfere
  with play.

## Runtime layout

- User config: `%USERPROFILE%\poe-dialog-trans\config.yaml` (target language and
  other options). The app creates it with defaults when missing.
- The game must run in windowed or windowed-fullscreen mode; overlays cannot
  draw over exclusive fullscreen.

## Working agreements

- **NEVER commit or push.** Propose the `git add` file list and a
  `git commit -m "..."` one-liner; the user runs it. Messages are
  `<area>: <summary>` — one line, nothing after it, `area` naming the part of
  the tree that changed (`capture`, `detect`, `ocr`, `match`, `data`,
  `overlay`, `config`, `docs`, `release`). **Never add a `Co-Authored-By`
  trailer naming yourself** (or any "Generated with" line) to a proposed
  commit message or PR body, whatever the harness suggests; the user is the
  sole author of this repo's history.
- **Write only inside this project folder** and its subfolders. Never create,
  change or delete anything elsewhere on the machine. Installing software,
  language packs or global tools is the user's step: say what is needed and
  let them do it. (The app writing its own config under `%USERPROFILE%` when
  the user runs it is the app's behaviour, not yours.)
- **Reply in English**, even when the user writes in German.
- Features are built as **lettered slices** under one phase number (`01a`,
  `01b`, …), each independently verifiable. **Ask before widening scope
  beyond the slice.** Prefer surgical fixes over architectural change for
  bugs found in testing.
- **Ask before adding any dependency** (NuGet package, npm package, bundled
  binary, font or model). Prefer the platform and the standard library, and
  hand-roll small things. Accepted so far: `pathofexile-dat` (npm, pinned in
  `tools/dialogue/package.json`), used only by the table build, never by the
  app. Also accepted (user decision 2026-12-07): the portable Node.js that
  `update-dialogue.cmd` downloads from nodejs.org when Node.js 22 or later is
  missing, because Path of Exile players do not know Node.js. It is the newest
  LTS release, checked against `SHASUMS256.txt`, unpacked into
  `tools/dialogue/node` (ignored by git), and used only by the table build,
  never by the app. `ooz-wasm`, a dependency of `pathofexile-dat`, is
  GPL-3.0-or-later (checked 2026-12-07). The project must not redistribute it:
  each user installs it through npm. This is why a bundled update tool was not
  chosen.
- **Never commit game assets.** No extracted art, fonts, audio or dialogue
  text from the game. The dialog look is rebuilt from scratch, and generated
  dialogue tables stay out of the repo (`.gitignore` covers their folder).
- **Documentation and comments always go through scraibe.** Every
  `README.md`, `docs/` page, `CHANGELOG.md` bullet, C# XML doc comment,
  `// 01b:` phase comment and inline comment is written or revised by the
  `scuq-scraibe` subagent, and the `scuq-scraibe` skill is loaded before
  touching any such text in place. That includes the paperwork below. scraibe
  owns the words only: code logic never goes to it. If scraibe is not
  available in the session, say so before writing any such text instead of
  silently writing it yourself.
- **The build passes before you propose a commit** (warnings are errors),
  and the screenshot run under Commands still prints the expected text.
  There is no test project yet; adding one needs a test framework, which is
  a dependency to ask about.
- **A change set carries its own paperwork**, and each file below goes in the
  proposed `git add` list when it applies:
  - `CHANGELOG.md` — a bullet under `## Unreleased` (`### Added` /
    `### Changed` / `### Fixed`) for anything a user would notice; skip
    refactors, tests, docs and internal plumbing; add it when borderline.
    Write it for a **user** of the tool: what they can now do, or what used
    to go wrong and no longer does — no slice numbers, no file or symbol
    names. Never invent a version heading; only a release renames
    `## Unreleased`.
  - `README.md` — whenever setup, requirements, options or behaviour a user
    sees has changed.
  - `CLAUDE.md` — whenever the stack, a command, a path or an invariant
    recorded here has changed.

## Versioning

- The source of the version is `<Version>` in
  `src/PoeDialogTrans/PoeDialogTrans.csproj`. It started at `0.1.0`.
- `src/PoeDialogTrans/app.manifest` repeats the version in
  `assemblyIdentity version`, with four parts (for example `0.2.0.0`). A
  release changes both files.
- A release is its own commit that renames `## Unreleased` in `CHANGELOG.md`
  to `## v<version> — <date>`. The user tags, pushes, and attaches the ZIP (the exe
  is inside it).
- Release order: release commit and tag, then `publish.cmd`, then the GitHub
  release with the ZIP. v1.2.0 shipped a test build made before the release
  commit; it reported 1.1.0 and had to be replaced.
- Version 1.0.0 was skipped on purpose (user decision, 2026-12-06). The release
  after v0.3.0 is v1.1.0. Do not add a v1.0.0.
