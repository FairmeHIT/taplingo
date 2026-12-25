<div align="center">

# TapLingo

**Tap twice. Understand everything.**

**A 102 KB tray-sized English coach for Windows: one-hotkey correction with explanations while you chat, global double-Ctrl translation in any app, and an automatic wordbook for the words you misspell.**

[![Single EXE](https://img.shields.io/badge/single%20exe-102%20KB-2ea44f?style=flat-square)](#lightweight) [![Dependencies](https://img.shields.io/badge/dependencies-0%20third--party-2ea44f?style=flat-square)](#lightweight) [![Platform](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-0078D4?style=flat-square&logo=windows&logoColor=white)](#requirements) [![Runtime](https://img.shields.io/badge/.NET%20Framework-4.8%20built--in-512BD4?style=flat-square)](#requirements) [![License](https://img.shields.io/badge/license-MIT-blue?style=flat-square)](LICENSE)

[![Download](https://img.shields.io/badge/download-Windows%20exe-2563EB?style=flat-square&logo=windows&logoColor=white)](https://github.com/FairmeHIT/taplingo/releases/latest)

[English](README.md) | [简体中文](README.zh-CN.md)

[Features](#features) · [Quick start](#quick-start) · [Super lightweight](#lightweight) · [Privacy & boundaries](#privacy) · [Build](#build)

</div>

<a id="features"></a>
## One sentence, all of it

**TapLingo packs the two most common English-chat chores into one tiny tray app: write your English in WeChat, press `Ctrl+Alt+E` once to fix it in place with a Chinese explanation; select text in any app and tap `Ctrl` twice to translate between English and Chinese; every misspelled word lands automatically in your wordbook.**

`Write English → Ctrl+Alt+E → fix + explain in place → hit send`

`Select text → tap Ctrl twice → translation popup`

No confirmation dialogs or extra steps, no stolen focus; hit `Ctrl+Z` to undo. Hotkey correction defaults to WeChat windows, while translation is **global** — it works in browsers, documents, chat windows, Notepad, anywhere.

[![TapLingo preview: Ctrl+Alt+E correction on the left, double-Ctrl global translation on the right](docs/preview.en.svg)](docs/preview.en.svg)

## One scenario, all three helpers

You just typed `I recieve teh package.` in WeChat and haven't hit send:

| What you do | What TapLingo does | Why it feels effortless |
| --- | --- | --- |
| Press `Ctrl+Alt+E` once | The input turns into `I receive the package.` in place; an overlay near the caret highlights `recieve → receive` and `teh → the` in red / green with Chinese explanations | Zero confirmation, zero buttons — just hit send; `Ctrl+Z` undoes it |
| Select `你好 世界` in any app and tap `Ctrl` twice | A popup near the caret shows `划词翻译 · 中 → 英` + source + `Hello world` | Works globally; original text untouched, focus not stolen, clipboard restored; stays until outside click / **×** / `Esc` — select text + `Ctrl+C`, or **复制** for all |
| Right-click tray → Wordbook | Misspelled words are collected, ranked by frequency, filterable, with a self-test mode and CSV export | `recieve → receive` and `teh → the` are tracked automatically; import the CSV into Anki / Excel |

## Pick your entry point

| I want to… | Do this |
| --- | --- |
| Fix my English before sending | Type in a WeChat input box and press `Ctrl+Alt+E` |
| Understand English or Chinese on screen | Select text in any app and tap `Ctrl` twice |
| Remember the words I keep misspelling | Right-click tray → **Wordbook** |
| See which mistakes I make most | Right-click tray → **History & stats** |
| Start TapLingo automatically at login | Right-click tray → **Settings** → tick 「开机自启」→ **Save** |

<a id="quick-start"></a>
## Quick start in 30 seconds

1. **Download & run**: grab the latest single `WeChatCoach.exe` from [GitHub Releases](https://github.com/FairmeHIT/taplingo/releases/latest) and double-click it (or build it yourself with `.\scripts\build.ps1`, see [Build](#build)). On first launch a settings window opens: paste your own DeepSeek API key, click **Save**, and keep everything else at defaults. No API key is bundled with the download.
2. **Fix your English with one `Ctrl+Alt+E`**: type in a WeChat input box (don't send yet) and press `Ctrl+Alt+E`. The input is replaced in place; a review popup shows each change (red original → green replacement), its error type, and a Chinese explanation. It **stays until you click outside or close it**: it never steals focus on show, click inside to select text and press `Ctrl+C` (or `Ctrl+A` then `Ctrl+C`), use the top-right **复制** button to copy everything, or close with **×** / `Esc`. If the text is already correct, nothing is replaced — you'll see 「没有发现明显错误」.
3. **Translate: select first, then tap `Ctrl` twice**: in any app, drag-select / double-click a word / select all, then quickly tap and release `Ctrl`, and tap it again (within ~0.5 s). English → Chinese, Chinese → English; the translation popup appears near the caret and stays until you click outside, press `Esc`, or close it. Click inside to select text and press `Ctrl+C`, or use the top-right **复制** button to copy everything.
4. **Wordbook fills itself**: after each successful correction, word-level mistakes are written automatically and the overlay adds 「已记入单词本 · recieve → receive」.
5. **Start with Windows (optional)**: tray right-click → **Settings** → tick 「开机自启」→ **Save**. Next login TapLingo runs quietly in the tray; it only writes the per-user `HKCU\...\Run` entry (no admin rights), and repairs the path automatically if you move the exe.

### Double-Ctrl boundaries

- **Only two clean Ctrl taps count**: pressing another key in between (e.g. `Ctrl+C` twice), holding Ctrl, or a gap longer than the system double-click time (~0.5 s default) will not trigger.
- **Global by design**: ignores 「仅微信窗口触发」 and 「允许进程」 (those settings only constrain `Ctrl+Alt+E` correction); only TapLingo's own windows are skipped.
- Empty selection shows a toast 「没有读到选中的文字」; selections over 800 characters are not translated; digits / punctuation only are ignored silently.
- Translates exactly what is currently selected (word-boundary behavior differs by app; some apps select only one Chinese character), copying only the selection and never expanding it.
- The tray menu 「暂停热键与划词」 pauses both `Ctrl+Alt+E` and double-Ctrl translation.

<a id="lightweight"></a>
## ⚡ Super lightweight

> **One exe: 102 KB. Zero third-party dependencies. Zero installation. Zero background polling.**

| Item | Fact |
| --- | --- |
| Binary size | **103,936 bytes (101.5 KB)**; the build script enforces a 300 KB hard budget |
| Distribution | A single exe — no DLLs, no installer, no updater, no background service |
| Third-party dependencies | **0**; only the built-in .NET Framework 4.8 and Win32 / WinForms that ship with Windows |
| Codebase | 19 C# files, ~4,400 lines; compiled directly by the system `csc.exe`, no SDK / NuGet |
| Runtime model | Lives in the system tray, no main window; fully event-driven, no polling threads, ~0% idle CPU |
| Runtimes | No bundled WebView / Electron / Node / Python; runs out of the box on Windows 10 / 11 |
| Build time | One `scripts\build.ps1`; reproducible output in seconds |

<a id="requirements"></a>
## Requirements

- Windows 10 / 11 (x64; .NET Framework 4.8 ships with Windows)
- An OpenAI-compatible model endpoint: DeepSeek API by default (`https://api.deepseek.com/v1`), or point the Base URL at local Ollama (e.g. `http://127.0.0.1:11434/v1`).

## Feature details

<details>
<summary><b>Ctrl+Alt+E: one-hotkey correction + Chinese explanation</b></summary>

- By default, only responds when `weixin.exe` / `wechat.exe` is in the foreground; turn off 「仅微信窗口触发」 or edit the 「允许进程」 list in settings.
- Reads the current input text → DeepSeek returns a JSON correction → local checks on length and rewrite distance → automatic `Ctrl+A` / `Ctrl+V` replacement in place.
- The review overlay shows without stealing focus and never auto-closes: click inside to select text (`Ctrl+C` / `Ctrl+A`), use **复制** to copy everything, or close with **×**, `Esc`, or a click outside; it shows a summary, each edit (original / replacement / error type / Chinese explanation), and up to two more natural alternatives.
- On failure, timeout, 401, or an invalid response, your original text is never modified; if focus cannot be restored, the corrected text stays on the clipboard with a prompt to press `Ctrl+V`.
- Hotkey conflicts: if saving settings fails, the previous hotkey is kept with a warning; at startup it falls back to `ctrl+alt+e` automatically.
- History is stored locally in `history.jsonl`; open 「历史与统计」 to see the top 10 error types, export CSV, or clear it.
</details>

<details>
<summary><b>Automatic wordbook: collect the words you misspell</b></summary>

- After every validated correction, word-level mistakes go into `wordbook.jsonl`: a corrected word (`recieve → receive`, `teh → the`, `alot → a lot`, `spll → spelling`), or a 2–3 word phrase with a single changed word (`input done → type done` yields `input → type`); whole-sentence rewrites, reordering, and case-only edits are skipped.
- Identical `wrong → right` pairs are deduplicated and counted across sentences (case-insensitive), keeping the first example and first / last seen timestamps.
- Tray → 「单词本」: sorted by frequency, showing wrong spelling / correct spelling / count / type / last seen / Chinese note; supports filtering, a self-test mode (hides answers), CSV export, and clearing.
- On first launch it backfills once from existing `history.jsonl`; clearing the wordbook prevents future backfills.
</details>

<details>
<summary><b>Global double-Ctrl selection translation</b></summary>

- A low-level keyboard hook only observes the rhythm of Ctrl key presses; it never blocks keys, never records key contents, and accepts left / right Ctrl mixed.
- On trigger it sends exactly one `Ctrl+C` to read the selection and immediately restores the clipboard; it never edits the original text, writes history, or touches the wordbook.
- Direction is detected automatically: any Chinese → English; otherwise any English letter → Chinese.
- A new selection cancels the previous in-flight request; the ~380 px translation popup follows the caret, never steals focus, and stays until you click outside, press **×**, or press `Esc`; click inside to select text / `Ctrl+C`, or use **复制** to copy everything.
</details>

<details>
<summary><b>Tray and settings</b></summary>

- Tray menu: Settings, History & stats, Wordbook, Pause / resume hotkeys & translation, Exit.
- Settings: API key (encrypted with DPAPI), Base URL, model, hotkey, timeout, WeChat-only hotkey trigger, start with Windows toggle (per-user `HKCU\...\Run`, no admin), allowed processes, save history toggle; plus 「测试连接」 and 「打开数据目录」.
- Startup flags: `--settings` opens settings; `--history` / `--stats` opens history & stats; `--wordbook` opens the wordbook; `--debug` logs stack traces.
</details>

<a id="privacy"></a>
## Privacy & boundaries

- **Only necessary text leaves the machine**: correction sends just the current English message; translation sends just the current selection. No chat context, contacts, or history are attached.
- **Key safety**: the API key is encrypted for the current Windows user with DPAPI in `secret.dat`; it is never written to `config.json`, logs, or the repository.
- **Local data**: written only to `%LOCALAPPDATA%\WeChatEnglishCoach\`: `config.json`, `secret.dat`, `history.jsonl`, `wordbook.jsonl`, `app.log`. Logs record timing, character counts, error codes, and process names — never source text, translations, or keys.
- **Keyboard hook**: used solely to detect "tap Ctrl twice"; it observes only Ctrl down / up timing, never blocks or records other keys, and does no typing surveillance or auto-suggestions.
- **WeChat untouched**: no client injection, no reading or writing its install directory, no network or memory hooking; relies only on system hotkeys, the clipboard, and simulated user key presses.
- **Limits**: clipboard backup is plain text only — an image / file clipboard will be cleared; always review the model's output before sending.
- **Independent project**: TapLingo is a third-party open-source tool, not affiliated with Tencent or WeChat.

<a id="build"></a>
## Build & run

```powershell
git clone https://github.com/FairmeHIT/taplingo.git
cd taplingo
.\scripts\build.ps1
.\dist\WeChatCoach.exe
```

- Requires only the system `csc.exe` from .NET Framework 4.x — no .NET SDK or NuGet.
- Output is a single `dist\WeChatCoach.exe`, about 102 KB; the build script fails if it exceeds the 300 KB budget.
- The executable filename, data directory (`WeChatEnglishCoach`), and some environment variables keep their earlier internal names for compatibility with existing user data; the repository and product brand are **TapLingo**.
- Optional environment variables: `WECHAT_COACH_DATA_DIR` sets a separate data directory (portable / isolated tests); `DEEPSEEK_API_KEY` or `WECHAT_COACH_API_KEY` supplies the key.

<details>
<summary><b>Repository layout</b></summary>

```text
taplingo/
  src/                 19 C# 5 source files, flat layout
    Program.cs            entry point, single instance, global exception guard
    TrayApplicationContext.cs  tray menu, main flows, translation flow, lifecycle
    HotkeyManager.cs     RegisterHotKey registration and message dispatch
    KeyboardDoubleTapWatcher.cs / DoubleCtrlDetector.cs  double-Ctrl detection
    TextCapture.cs       clipboard capture, selection copy, and write-back
    DeepSeekClient.cs    OpenAI-compatible HTTP calls (correction / translation)
    Prompt.cs            correction prompt and response validation
    OverlayForm.cs / TranslateOverlay.cs  non-activating explanation / translation overlays
    WordbookStore.cs / WordbookForm.cs    automatic wordbook
    HistoryStore.cs / HistoryForm.cs      history and stats
    SettingsForm.cs      settings window
    AutoStart.cs         per-user startup registry entry (HKCU Run)
    AppConfig.cs         config and DPAPI key storage
    NativeMethods.cs     Win32 P/Invoke
    Translator.cs        translation direction and result cleanup
  assets/              app.ico, app.manifest
  scripts/build.ps1    csc build + 300 KB size budget check
  tests/cases.json     11 correction regression cases
  docs/preview.en.svg  English README preview (docs/preview.svg for Chinese)
```

</details>

## License

[MIT](LICENSE) © 2026 FairmeHIT