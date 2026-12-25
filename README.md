# Flick 1.2.5

![Flick settings](assets/screenshots/settings-preview.png)

Flick is a small, local Windows file converter and media editor. It is designed around a radial menu in Explorer: drag a file, hold a modifier, choose an action, and release. Originals stay intact. No account, upload, cloud service or monthly fee is required.

[Русская инструкция](docs/README.ru.md)

## Getting started

[Download the latest Windows release](https://github.com/asaptolya/Flick/releases/latest)

- Download/build the Windows application and keep its `app` files together. Run **Flick.exe**. The primary window is Settings; a single left click on Flick's tray icon also opens Settings. Right-click the tray icon for the secondary manual queue or Quit. A running quick conversion can be cancelled from the tray; its compact progress window is display-only.
- **Drag + Shift**: select an output format or Edit. **Drag + Ctrl**: apply a template or compression tool. **Drag + Alt**: copy paths or reveal files. Hold the modifier until releasing the mouse. Release in the center, release the modifier first, or press Esc to cancel.
- The wheel filters options for selected files. Hover over **MORE** for 750 ms to switch pages, then move to the desired sector.
- **Ctrl+Shift+F8** opens the manual queue using the active Explorer selection. Drag files directly into that queue or add them via a file picker. Enable **Convert with Flick…** from Settings; on Windows 11 the entry may appear beneath **Show more options**.
- Settings are saved immediately. The default language is English; Russian and system language are available. Choose dark graphite (red accent by default), light or system theme, wheel size, output location, progress window and optional launch at login. Existing preferences are retained when upgrading; legacy default mint becomes red.
- Explorer gestures are scoped to actual local file drag-and-drop. The app returns a no-action drop effect, and independently writes new outputs. It never substitutes file renaming for conversion and does not overwrite originals or existing results.

![Radial menu settings](assets/screenshots/settings-radial-preview.png)

## Settings

| Page | Function |
|---|---|
| General | Language, theme, accent, output folder, reveal result, progress, login launch, Explorer integration. |
| Gestures & shortcuts | Enable the Shift, Ctrl and Alt wheels and queue shortcut individually. |
| Radial menus | Preview wheel, resize it and enable/disable output formats per supported source category. Unsupported categories are marked unavailable. |
| Templates | Web-ready JPG 1920, WebP 1280, half-size image, compact MP4, MP3 128 kbps, custom templates. Ctrl-wheel applies them. |
| Watched folders | Explicitly choose an input folder, separate output folder and format/template. Only new arrivals are processed; no recursive scan, no deletion, no overwrites. Existing files are not processed. Rules that could cause feedback loops are rejected. |
| Quality | JPG/WebP/AVIF quality, Compress quality, video CRF and audio bitrate. No PDF DPI control without a verified PDF renderer. |
| Dependencies | Local FFmpeg/FFprobe status and built-in document/archive support. |
| About | Version, repository and manual queue. |

## Formats and editing

| Source | Actual outputs |
|---|---|
| Images | PNG, JPG, WebP, BMP, TIFF, GIF, AVIF |
| Video | MP4, MKV, WebM, MOV; audio extraction; animated GIF/WebP |
| Audio | MP3, WAV (PCM 16-bit), FLAC, M4A (AAC), AAC, OGG Vorbis, Opus, AIFF |
| CSV, TSV, tabular JSON, XLSX | CSV, TSV, JSON, XLSX |
| TXT, DOCX | TXT ↔ DOCX (plain document text) |
| Any ordinary file | ZIP/GZIP packaging; single GZIP extraction |

Input aliases include JPEG/JPE, TIF, APNG, AVIF, HEIC/HEIF, ICO, PPM/PGM/PBM, DDS, EXR, HDR, JXL, QOI, many audio formats (including APE), and numerous video containers. Decode support depends on the installed FFmpeg build. No arbitrary format renaming, HEIC output, PDF conversion, RAR/7z, old binary Office files or unsupported document/presentation/subtitle translations are implied.

**Edit** is available for a single supported image, video or audio file. It opens a borderless, resizable editor with actual preview, spatial crop, handles, and in/out trimming on a timeline for timed media. Seek on the timeline or play a preview with sound through the default Windows playback device. Silent clips and GIFs remain silent; pausing, seeking or closing stops playback; export a new PNG or MP4 (H.264 with available original audio encoded as AAC). For both video and audio, adjust Volume from 0% to 400%; the slider affects playback live and the saved copy. 100% is the original level; high gain may clip loud audio. Audio-only editing supports trim and a live playback-level meter, preserving common formats (MP3, M4A, AAC, FLAC, OGG, Opus, AIFF, WAV) or exporting WAV for other sources. The editor never changes the source. It does not invent audio or missing frames.

**Quality and conversion details.** Video converters keep the first video/audio streams, not subtitles, secondary tracks or original metadata. Static image conversion from animated input uses the first frame. GIF and animated WebP preserve timed frames; GIF is palette-limited. Odd video dimensions may be padded by one pixel. Lossless formats do not obey lossy quality sliders. Template resizing does not enlarge images beyond their original dimensions.

**Documents.** TXT is UTF-8 or Unicode with BOM. DOCX → TXT extracts document body text without visual layout, images, footnotes or headers. TXT → DOCX creates a plain document. CSV uses commas; TSV tabs. Quoted and multiline fields are accepted; entirely empty text rows are skipped. JSON table input is an array of arrays of strings, e.g. `[["Item","Price"],["Tea","150"]]`. XLSX exports the first visible sheet's stored values without styling or formula recalculation (dates may be serial numbers); XLSX output stores strings as text to preserve leading zeros and avoid formula execution. 32 MiB/one million cell limits apply.

**Archives.** ZIP/GZIP package each input separately. GZIP extraction creates a new file and is limited to 2 GiB. No general archive extraction or password handling. Original and existing filenames are never overwritten: duplicate names receive a free numbered suffix.

## Repository structure

- [src/Flick/](src/Flick/) — Windows app source, project and icon.
- [tests/](tests/) — automated conversion, settings and feature verification.
- [assets/screenshots/](assets/screenshots/) — app previews.
- [docs/](docs/) — [Russian documentation](docs/README.ru.md) and [changelog](docs/CHANGELOG.md).
- [tools/](tools/) — helper script to regenerate the app icon.

## Requirements, build and verification

Windows + .NET 8 Desktop Runtime x64; media features require `ffmpeg.exe` and `ffprobe.exe` locally on PATH. FFmpeg is not bundled. No administrator account is required. Build using .NET SDK 8.0.424 (or compatible patch), with the included NuGet config:

```powershell
dotnet build .\src\Flick\Flick.csproj -c Release -o .\app --configfile .\NuGet.Config
.\tests\verify.ps1 -AppFolder app
```

Run the optional audio-device regression with `-AudioPreview` (plays a very quiet synthetic tone and verifies doubled and muted audio exports). Tests generate tiny synthetic solid-colour pictures, silence and test patterns; check format conversion, source hashes, collisions, error cases, cancellation, settings persistence and wheel geometry. The optional feature test verifies actual template dimensions, Edit/format choices and watched-folder new-only behaviour. No personal files or online media are needed.

CLI: `Flick.exe --convert <format> <file> <existing_output_folder> <new_report.json>`. Return codes 0 success, 2 conversion failure, 3 report creation failure, 64 invalid syntax.

Before moving or uninstalling Flick, turn off context integration and login launch in Settings, then Quit from the tray. Re-enable any desired options after relocation. The app uses the same per-user registry keys and configuration directory as Converter Tools 1.1, so settings and single-instance behavior migrate instead of duplicating applications.
