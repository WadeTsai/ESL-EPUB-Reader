# ESL ePUB Reader

A Windows desktop ePub reader designed for **ESL (English as a Second
Language) readers**, built with **C# 14**, **.NET 10**, and **WinUI 3**
(Windows App SDK). Runs on Windows 10 (1809+) and Windows 11.

## Download (portable, no installation)

Grab the single-file portable `.exe` from the
[**Releases**](https://github.com/WadeTsai/ESL-EPUB-Reader/releases) page —
one file, no installer, no runtime to install:

| File | For |
|---|---|
| `ESL-EPUB-Reader-win-x64.exe` | Windows 10/11 on Intel/AMD (most PCs) |
| `ESL-EPUB-Reader-win-arm64.exe` | Windows 11 on ARM (Surface Pro X etc.) |

> **Why no macOS build?** The app is built on WinUI 3 / Windows App SDK,
> Microsoft's Windows-only UI framework — it renders through the Windows
> compositor and has no macOS target. A Mac version would require porting
> the UI layer to a cross-platform framework (e.g. Avalonia or Uno
> Platform). The Services/ layer (ePub parsing, dictionaries, translation)
> is plain .NET and would carry over unchanged.

## The core feature: select → instant double dictionary lookup

While reading, **select any word or phrase** (drag, double-click, or
Shift+arrows). The selection is **read aloud** with Google Translate's
English voice (the Windows built-in voice takes over when offline;
toggleable from the toolbar), and the side panel
immediately shows, top to bottom (the **translation language is selectable**
from a picker in the panel header — every language Microsoft Translator
supports, ~130 of them; the default is Traditional Chinese and the last
choice is remembered across launches):

1. **Bing Translator (繁體中文)** (shown first) — a fluent machine
   translation of the whole selection. Unlike the dictionaries this also
   works for **complete sentences** (up to ~500 characters); for
   sentence-length selections the dictionaries are skipped and only the
   translation is shown.
2. **English – English** — definitions, part of speech, IPA pronunciation,
   example sentences, and synonyms (from the free
   [dictionaryapi.dev](https://dictionaryapi.dev) web API). When that
   volunteer-run service is down, lookups fall back to
   [Wiktionary](https://en.wiktionary.org)'s free REST API for a while
   (same senses and examples, minus IPA and synonyms).
3. **Bing Dict (繁體中文)** — ranked translations of the word, grouped by
   part of speech, each with English back-translations for sense-checking.
   Served by the bilingual-dictionary data behind bing.com/translator's
   word cards (`tlookupv3`), ordered by Bing's confidence. For Traditional
   Chinese the results are converted from Simplified using Windows' own
   converter, since Bing's dictionary covers zh-Hans only. No dictionary
   installation needed.

Phrases are handled too: idioms are tried whole first; if the dictionary
doesn't know the phrase, each word is decoded individually.

One click on **＋ Anki** then turns the word into an Anki flashcard (see
[Anki](#anki-anki-connect)).

> Note: translation and the bilingual dictionary use the free endpoints of
> Bing's own web translator — fine for personal reading, but unofficial.
> Bing now rejects these calls from plain HTTP clients (a bot-check cookie
> set by its page script), so the app keeps a **hidden 1×1 WebView2** on
> bing.com/translator and sends every request from inside that page
> (`BingWebViewTransport.cs`); the page's own session, token and cookies
> are used, and the page is reloaded when its token expires. For production-scale use swap
> in the official Azure Translator API (`BingTranslateService.cs` /
> `BingDictionaryService.cs` are the drop-in replacement points).

## Other features

- Full ePub 2 / ePub 3 support: chapters render with the publisher's own CSS
  and images (no third-party ePub library — the parser is ~300 commented
  lines using only `System.IO.Compression` + LINQ-to-XML).
- Chapter list from the book's table of contents (nav.xhtml or toc.ncx).
- Text zoom 50–300% for comfortable reading.
- **Font family picker** (Segoe UI, Verdana, Georgia, Times New Roman, …)
  that overrides the publisher's fonts via injected CSS — or keeps the
  book's default.
- **Line spacing control** (1.4× – 2.5×) for easier line tracking while
  decoding unfamiliar words.
- **Page margin control** — extra-narrow / narrow / default / medium /
  wide / extra-wide side margins (left and right always equal, like a book
  page).
  Each level also sets how wide the text may grow, and the column is fully
  **responsive**: hide the Chapters or Dictionary panel (or resize the
  window) and the text reflows into the freed space immediately —
  extra-narrow margins fill the whole pane.
- **Single / dual-page view** — a toolbar toggle switches between one
  continuous scrolling page and an open-book layout that always shows two
  complete pages; in dual-page mode PgDn/PgUp, Space, arrows, and the
  mouse wheel flip whole page pairs (never partial scrolling), and the
  reading position is still tracked and restored.
- **Read-aloud (text-to-speech)** — every looked-up selection is spoken
  with **Google Translate's English voice** (fetched as MP3, long sentences
  split into ≤200-character chunks, recent clips cached), so it sounds the
  same on every PC. When Google cannot be reached, the Windows built-in
  speech engine (`Windows.Media.SpeechSynthesis`, fully offline) takes
  over: an installed English voice is picked automatically (en-US
  preferred) and slowed slightly (0.9×) for learners. The toolbar
  **"Read aloud" toggle** turns the feature on/off; turning it off also
  stops any speech mid-sentence. A **speaker button** next to the selected
  text in the dictionary panel replays the pronunciation on demand — it
  works even when the automatic toggle is off.
- **Day/night theme** — a sun/moon toolbar button switches the whole app
  between light and dark instantly (persisted across launches; follows the
  Windows setting until first toggled). Dark mode also restyles the **book
  content itself** with an injected night-reading stylesheet (dark page,
  soft off-white text, dimmed images) and recolors the window caption
  buttons.
- **Modern Windows 11 look** — Mica backdrop, content extended into the
  title bar, and the three panes floating as rounded cards on the backdrop.
- **Resizable layout** — drag the gaps between the chapter list, the
  reading area, and the dictionary panel to adjust their widths (custom
  zero-dependency splitter control; each pane has sensible min/max limits).
- **Collapsible side panels** — two toolbar toggles hide/unhide the chapter
  list and the dictionary panel for distraction-free, full-width reading;
  a re-shown panel comes back at exactly the width it had.
- **Continue where you left off** — the app remembers the last opened book,
  chapter, and scroll position, plus the **font family, text size, line
  spacing, margins, theme, translation language, and Anki settings** you
  chose (saved to
  `%LOCALAPPDATA%\EslEpubReader\settings.json`) and restores everything
  automatically at the next launch. The position is stored as a scroll
  *fraction* of the chapter, so it still lands on the right paragraph after
  changing zoom, font, or window size.

## Anki (Anki Connect)

The **＋ Anki** button in the dictionary panel turns the looked-up word into
an Anki **cloze** card, the way the [Saladict](https://saladict.crimx.com/anki)
browser extension does: the sentence the word was selected in, with the
word as a `{{c1::…}}` deletion, is the question; the answer reveals the
word, its IPA, the Google Translate pronunciation clip, the Bing Translator
rendering, the English–English senses, the Bing Dict entries, and the book
and chapter it came from. The button enables once all lookups have
answered.

Setup, once:

1. In Anki: **Tools ▸ Add-ons ▸ Get Add-ons…**, enter the AnkiConnect code
   `2055492159`, restart Anki.
2. Keep Anki running (with a profile open) while you read.

Cards go to the deck **ESL EPUB Reader** using the **ESL EPUB Reader Cloze**
note type — a real cloze type with Saladict's fields, card template and
styling (Date, Text, Translation, Context, ContextCloze, Note, Title, Url,
Favicon, Audio) — both are created on first use if missing. Any existing
note type can be chosen instead; fields are filled by name, so Anki's
built-in **Cloze** (the sentence goes to *Text*, everything else to
*Back Extra*) and Saladict's own **Saladict Word** work as well. A word
already in the deck is not added twice.

The **⚙** button next to it opens the settings: deck, note type, tags
(default `esl-epub-reader`), the AnkiConnect address (default
`http://127.0.0.1:8765`) and the API key, if you set one in the add-on's
config. **Test connection** checks that Anki answers. The values live in
`settings.json` next to the reading position (same format as the
[MAUI edition](https://github.com/WadeTsai/ESL-EPUB-Reader-MAUI-edition)).

## Requirements

- Windows 11 (or Windows 10 1809+ with the
  [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) —
  preinstalled on Windows 11).
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build.
- Internet connection for the dictionary lookups, translation and the
  Google voice (all online services; read-aloud falls back to the offline
  Windows voice).
- Optional: [Anki](https://apps.ankiweb.net) with the AnkiConnect add-on
  for the **＋ Anki** button.

## Build & run

```bash
dotnet build src/EslEpubReader/EslEpubReader.csproj -p:Platform=x64
```

Then run `src\EslEpubReader\bin\x64\Debug\net10.0-windows10.0.19041.0\EslEpubReader.exe`,
or open `ESL_ePub_Reader.sln` in Visual Studio 2022 (17.14+) and press F5.
The app runs **unpackaged** and **self-contained** (the Windows App SDK
runtime is bundled), so no MSIX installation or machine-wide runtime is
needed.

## Project layout

| Path | Purpose |
|---|---|
| `src/EslEpubReader/App.xaml(.cs)` | Application entry point |
| `src/EslEpubReader/MainWindow.xaml(.cs)` | UI + the selection→lookup pipeline |
| `src/EslEpubReader/BingWebViewTransport.cs` | Sends Bing requests from a hidden translator page (WebView2) |
| `src/EslEpubReader/AnkiSettingsDialog.cs` | Anki Connect settings dialog |
| `src/EslEpubReader/Models/` | ePub & dictionary data models |
| `src/EslEpubReader/Services/EpubParserService.cs` | ZIP/OPF/TOC ePub parser |
| `src/EslEpubReader/Services/EnglishDictionaryService.cs` | English–English lookups (dictionaryapi.dev, Wiktionary fallback) |
| `src/EslEpubReader/Services/BingSession.cs` | Shared Bing web-translator session/token layer |
| `src/EslEpubReader/Services/BingDictionaryService.cs` | Bing Dict lookups (English→target language, ranked) |
| `src/EslEpubReader/Services/BingTranslateService.cs` | Whole-selection translation (words → sentences) |
| `src/EslEpubReader/Services/GoogleTtsService.cs` | Read-aloud audio (Google Translate's voice, MP3) |
| `src/EslEpubReader/Services/AnkiConnectService.cs` | "＋ Anki" cloze cards via AnkiConnect |
| `src/EslEpubReader/Services/LanguageCatalog.cs` | All ~130 Microsoft-Translator target languages (codes + names) |
| `src/EslEpubReader/Services/SettingsService.cs` | Session persistence (book / chapter / position / theme / language) |
| `src/EslEpubReader/Controls/ColumnSplitter.cs` | Draggable pane-resize handle (WinUI 3 has no built-in GridSplitter) |

## How the selection lookup works (architecture)

```
user selects text in the chapter (WebView2)
  → injected JavaScript reads window.getSelection()
  → window.chrome.webview.postMessage({type:"selection", text, context})
                                      (context = the sentence around it)
  → CoreWebView2.WebMessageReceived (C#)
  → normalize the term, cancel any stale in-flight lookup
  → Task.WhenAll( English lookup (online),        ← skipped for
                  Bing Dict lookup (online),     ← sentence selections
                  Bing Translator (online) )      ← always runs
  → side panel renders all three results
```

Every source file carries detailed comments explaining each step further.

## Licenses of data sources

- **dictionaryapi.dev**: free public API; queried at runtime.
- **Wiktionary** (fallback): free REST API; content CC BY-SA; queried at
  runtime.
- **Google Translate text-to-speech**: the voice behind
  translate.google.com's listen button (unofficial endpoint); queried at
  runtime.
- **Bing Translator / Bing Dict**: queried at runtime via the free
  endpoints of Bing's own web translator; nothing is redistributed in this
  repository.
