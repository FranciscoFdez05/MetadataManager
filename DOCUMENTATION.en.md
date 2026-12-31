# MetadataManager documentation

Technical and configuration details. To install the app and get started, see the [README](README.en.md). [Leer en español](DOCUMENTACION.md).

- [Architecture](#architecture)
- [How it works](#how-it-works)
- [Configuration](#configuration)
- [Command line](#command-line)
- [Report formats](#report-formats)
- [Performance](#performance)
- [Building](#building)
- [Tests](#tests)
- [Publishing a version](#publishing-a-version)

This documentation describes the code on the `main` branch. Changes that aren't in any release yet are listed under "Sin publicar" (unreleased) in the [changelog](CHANGELOG.md), which is written in Spanish.

## Architecture

The solution has four projects. The logic lives in `MetadataManager.Core`, which doesn't depend on Windows Forms: it is tested separately and shared by the app and the command line.

```text
MetadataManager/
├── src/
│   ├── MetadataManager.Core/      Library with no Windows Forms dependencies
│   │   ├── Models/                MetadataEntry (property) and FileEntry (list item)
│   │   ├── Resources/             Service texts (neutral Spanish and English)
│   │   └── Services/              Reading, editing, cleaning, exporting and preview
│   ├── MetadataManager/           Desktop app (WinForms)
│   │   ├── Forms/                 Main window, split by area, and dialogs
│   │   ├── UI/                    Icons, colours, columns and Explorer menu
│   │   ├── Resources/             Interface texts (neutral Spanish and English)
│   │   └── Assets/                App icon
│   └── MetadataManager.Cli/       Command line
├── tests/MetadataManager.Tests/   xUnit tests
├── instalador/                    Installer (Inno Setup), package checks and winget
├── assets/                        README screenshots
├── docs/images/                   Icon for the documentation
├── .github/workflows/             Continuous integration and publishing
├── Directory.Build.props          Shared settings and product version
├── Directory.Packages.props       Central NuGet package versions
├── compilar.cmd, compilar.ps1     Build, test and publish in one step
├── empaquetar.ps1                 Generates the files of a release
├── global.json                    Required .NET SDK
└── THIRD-PARTY-NOTICES.txt        Licenses of the bundled components
```

### `MetadataManager.Core` services

| File | Contents |
| --- | --- |
| `MetadataService.cs` | Reading metadata (one file or in parallel) and computing the SHA-256 |
| `DocumentMetadataReader.cs`, `MediaMetadataReader.cs` | Reading PDF and Office files, and video and audio tags and GPS tracks |
| `PrivacyAnalyzer.cs` | Detecting personal data and the risk level |
| `MetadataEditor.cs`, `QuickEditFields.cs`, `ExifWritableTags.cs` | Validating and writing properties, quick edit fields and tags that can be written back |
| `BatchTagEditor.cs`, `BatchRenamer.cs` | Batch tag editing, date adjustment and renaming |
| `MetadataCleaner.cs`, `CleanBatch.cs`, `CleanOptions.cs` | Removal strategies, output modes and cleaning several files |
| `LosslessImageStripper.cs` | Removal without recompression in JPEG, PNG, GIF and WebP |
| `BmffCleaner.cs`, `BmffReader.cs` | Removal without recompression in MP4, MOV, HEIC and AVIF |
| `OpenXmlCleaner.cs`, `PdfCleaner.cs` | Cleaning Office documents and PDFs |
| `SelectiveJpegCleaner.cs`, `CleanProfile.cs` | Selective clean for JPEG and saved profiles |
| `MetadataComparer.cs` | Differences between the metadata before and after |
| `UndoHistory.cs` | Undo history and temporary copies |
| `ExifTool.cs`, `ExifToolSession.cs` | External tool: persistent processes and classic mode |
| `MetadataExporter.cs` | Single and batch export to CSV, JSON and TXT |
| `FileScanner.cs`, `FileTypes.cs` | Folder scanning and file types |
| `SafeFileWriter.cs`, `SharedFile.cs` | Atomic content replacement, and reading without locking out other programs |
| `PreviewService.cs`, `ShellThumbnail.cs` | Preview of images, text and Windows thumbnails |
| `AppSettings.cs`, `Localization.cs`, `ErrorLog.cs` | Preferences, language and error log |
| `UpdateChecker.cs`, `UpdateInstaller.cs` | Checking the latest published version, downloading and installing it |

### Desktop app

| File | Contents |
| --- | --- |
| `Forms/MainForm.*.cs` | Main window: `Files`, `Metadata`, `Preview`, `Privacy`, `Editing`, `Batch`, `Renaming`, `Cleaning`, `Profiles`, `Updates` and `Export` |
| `Forms/SelectiveCleanForm.cs`, `CleanResultForm.cs` | Selective clean, and the result with the comparison |
| `Forms/BatchEditForm.cs`, `ShiftDatesForm.cs`, `RenameForm.cs` | Batch operations |
| `Forms/PreviewForm.cs`, `OptionsForm.cs`, `LicensesForm.cs` | Enlarged preview, options and licenses |
| `UI/ExplorerMenu.cs`, `UI/PathCollector.cs`, `Forms/QuickCleanForm.cs` | Cleaning from Explorer |
| `UI/Palette.cs`, `UI/Glyphs.cs` | Light and dark theme colours, and icons |
| `UI/FlatRenderer.cs`, `UI/FlatList.cs`, `UI/FlatField.cs`, `UI/FlatCard.cs`, `UI/FlatPaint.cs` | Look of bars and menus, lists, fields and cards |
| `UI/FlatDialog.cs` | Applies that look to the dialogs |
| `UI/ThemeSwitch.cs` | Theme change while the window is open |

### Dependencies

| Package | Version | Use |
| --- | --- | --- |
| MetadataExtractor | 2.9.0 | Reading embedded metadata |
| PDFsharp | 6.2.4 | Reading and cleaning PDFs. Kept on 6.2.x: its license is no longer MIT from 6.5.0 |
| System.Drawing.Common | 10.0.0 | Images and preview |
| System.Security.Cryptography.Pkcs | 10.0.13 | PDFsharp dependency, pinned for security |

## How it works

### Privacy analysis

A file's risk is the highest among the data it contains. If the format doesn't allow metadata to be read, no level is shown.

| Risk | Data |
| --- | --- |
| High | Location: coordinates, city, country |
| Medium | People and organisations, serial numbers, comments and descriptions |
| Low | Device, software and dates |

### Editing

- File system properties are changed directly. Changing the path moves the file to another folder.
- Embedded tags are written with ExifTool:
  - **EXIF:** author, copyright, description, software, comments, camera make and model, lens, serial numbers, rating, Windows XP tags, dates and ISO.
  - **IPTC:** author, headline, caption, keywords, city, country, credit, source, instructions and others.
  - **XMP:** any simple property. `dc:title` is written as `XMP-dc:Title`.
  - **Coordinates:** in the "Summary → Coordinates" row, in `latitude, longitude` format.
- An empty value removes the tag.
- Values displayed in their own format (`1/125 sec`, `f/2.8`, `Top, left side`) are read-only: writing them back as they are would fail.
- The "Quick edit" category appears whenever ExifTool is available, even if the file doesn't have those fields yet.

### Batch rename

The initial pattern is `{fecha}_{hora}_{nombre}`. The result is shown before it is applied, and another file is never overwritten: if the name is taken, a number is added.

| Field | Also | Value |
| --- | --- | --- |
| `{date}` | `{fecha}` | Capture date or, if there is none, modification date (`2026-06-14`) |
| `{time}` | `{hora}` | Time of that same date (`21-32-10`) |
| `{camera}` | `{camara}` | Camera |
| `{name}` | `{nombre}` | Current name, without the extension |
| `{n}` | | Counter, with at least three digits |

### Cleaning

1. The target file is prepared according to the mode: the original, the original with a `.bak` copy, or a `name_clean.ext` copy (`name_limpio.ext` in Spanish). If the name exists, a number is added.
2. The metadata is removed with the method that suits the format.
3. The file dates are normalised or restored, depending on the chosen option.
4. The result is read again. If medium or high risk personal data remains, it becomes "partial" and the message says which.

| Format | Preferred method |
| --- | --- |
| PDF and Office | Built-in. ExifTool doesn't write to Office files, and in PDFs it leaves the removed data recoverable |
| MP4, M4V, MOV, M4A, 3GP, 3G2, HEIC, HEIF and AVIF | Built-in, which also removes the dates of each track and the tracks with GPS |
| Other images and formats | ExifTool, if available. If it fails, the built-in method |

- In video formats and HEIC, blocks with metadata are replaced by empty blocks of the same size: nothing moves and the file doesn't shrink.
- When the EXIF data is removed from an image, a minimal block with the orientation tag is put back. If the image is redrawn, the rotation is applied to the pixels.
- Video subtitles are kept. Some drones store their position there; in that case the result is partial.
- Writes go to a temporary file that then replaces the original.

**Selective clean** works without ExifTool for JPEG, PDF and Office. Other formats require it.

### Profiles

A profile is a named selective clean. Profiles are saved and deleted in the selective clean dialog and applied from Tools, the context menu, Explorer or the command line. There are two to start with:

| Profile | Removes |
| --- | --- |
| Location only | Location |
| For social media | Location, people, serial numbers, comments and device |

The name can have up to 40 characters, and can't start with a hyphen or contain double quotes, `\` or `%`.

### Undo

The history lasts until you close the app. A file modified afterwards isn't overwritten. Copies for batch edits are stored in `%LOCALAPPDATA%\MetadataManager\deshacer` and deleted on exit; any left by a forced shutdown are deleted at the next start.

### ExifTool

It is searched for, in this order, at the path connected by hand, next to the executable (`exiftool.exe` or `exiftool(-k).exe`) and in the `PATH`. It is kept open with `-stay_open`, with up to four processes. If that mode fails, one process per command is used. A command that doesn't respond is considered failed after two minutes.

### Explorer menu

It is registered only for the current user, in `HKCU\Software\Classes\*\shell\MetadataManager.Limpiar`, with the profiles in `MetadataManager.Limpiar.Perfiles`. It is removed when you turn the option off or uninstall the app. It uses these arguments of the executable:

```powershell
MetadataManager.exe --limpiar "photo.jpg"
MetadataManager.exe --limpiar-perfil "Location only" "photo.jpg"
```

Without those arguments, any paths passed to the app are added to the list.

### Privacy and connections

- The app only connects to the internet to check the latest version through the GitHub API, if you turn the notice on or choose **Help → Check for updates**. The request carries no data about you or your files.
- If you agree to update, it downloads the file from the release and checks it against its `SHA256SUMS`; if they don't match, it is discarded. An installed copy is updated with the new installer. A portable one is replaced by the new one and keeps its file name. If the folder isn't writable, the download page is offered instead.
- **View in Google Maps** opens the coordinates in the browser, only when you ask for it.
- Executables and scripts aren't previewed until you allow it, because Windows would have to open them.

## Configuration

Preferences are stored in `%APPDATA%\MetadataManager\settings.ini`. You can edit the file by hand while the app is closed; any comments you add are lost. A key that is missing or can't be understood takes its default value.

| Section | Key | Default | Values |
| --- | --- | --- | --- |
| `General` | `Language` | `auto` | `auto`, `es`, `en` |
| `General` | `Theme` | `Auto` | `Auto`, `Light`, `Dark` |
| `General` | `CheckUpdates` | `false` | Checks GitHub at most once a day |
| `General` | `LastUpdateCheck` | empty | Day of the last check |
| `General` | `ShowThumbnail` | `true` | Shows the preview |
| `General` | `LastFolder` | empty | Last folder used |
| `General` | `RenamePattern` | `{fecha}_{hora}_{nombre}` | Last rename pattern |
| `Limpieza` | `NormalizationDate` | `2000-01-01 00:00:00` | `yyyy-MM-dd HH:mm:ss` |
| `Limpieza` | `OutputMode` | `Backup` | `Backup`, `Copy`, `Overwrite` |
| `Limpieza` | `PreserveOrientation` | `true` | Preserves image orientation |
| `Limpieza` | `ResetFileDates` | `true` | Normalises file system dates |
| `Perfiles` | `ProfileCount`, `Profile1`… | The two initial ones | `Location,Person\|Name` |
| `ExifTool` | `UseExifTool` | `true` | Uses ExifTool for cleaning |
| `ExifTool` | `ExifToolPath` | empty | Path chosen by hand |
| `Ventana` | `Width`, `Height` | `1100`, `650` | Size in pixels |
| `Ventana` | `Maximized` | `false` | Maximised window |
| `Ventana` | `SplitterDistance` | `340` | Width of the list |

The data kinds in a profile are `Location`, `Person`, `SerialNumber`, `Comment`, `Device`, `Software` and `Date`. The `settings.json` file from versions before 1.4.0 is converted on the first start.

Language changes apply after restarting; theme changes apply immediately. Unexpected errors are logged to `errores.log`, in the same folder, and only on your computer.

## Command line

The command line doesn't use the mode or date chosen in Options: it always starts from copy mode. It does take the language, the ExifTool path and the profiles from the preferences.

| Command | In Spanish | What it does |
| --- | --- | --- |
| `analyze <paths>` | `analizar` | Shows what each file gives away |
| `clean <paths>` | `limpiar` | Removes the metadata |
| `licenses` | `licencias` | Shows the licenses |
| `help` | `ayuda` | Shows all the options |
| `--version` | `--version` | Shows the version |

| Option | In Spanish | For | What it does |
| --- | --- | --- | --- |
| `-r`, `--recursive` | `--recursivo` | Both | Includes subfolders |
| `--json` | `--json` | Both | Writes the result as JSON |
| `--mode` | `--modo` | `clean` | `copy` (default), `bak` or `overwrite`; in Spanish, `copia`, `bak` or `sobrescribir` |
| `--profile` | `--perfil` | `clean` | Removes only the data in a profile |
| `--kinds` | `--tipos` | `clean` | Removes only those kinds of data, separated by commas |
| `--date` | `--fecha` | `clean` | Neutral date to write (`2000-01-01` by default) |
| `--keep-dates` | `--conservar-fechas` | `clean` | Leaves the file dates on disk unchanged |
| `--no-exiftool` | `--sin-exiftool` | `clean` | Doesn't use ExifTool |

- The kinds are `location`, `people`, `serial`, `comments`, `device`, `software` and `dates`; in Spanish, `ubicacion`, `personas`, `serie`, `comentarios`, `dispositivo`, `programa` and `fechas`. `--profile` and `--kinds` can't be combined.
- In a folder, only supported formats are cleaned, and copy mode skips copies that are already clean.
- Use `--` before a path that starts with a hyphen.

| Exit code | Meaning |
| --- | --- |
| 0 | Everything went well |
| 1 | Some file wasn't found or wasn't fully cleaned |
| 2 | Wrong usage |
| 130 | Cancelled with `Ctrl+C` |

### JSON output

Keys and fixed values are always in Spanish, whatever the language. `analyze --json`:

```json
[
  {
    "archivo": "C:\\Photos\\valley.jpg",
    "riesgo": "bajo",
    "datos": [
      { "tipo": "dispositivo", "propiedad": "Exif IFD0 - Make", "valor": "NIKON" }
    ]
  }
]
```

`riesgo` (risk) is `alto` (high), `medio` (medium), `bajo` (low), `ninguno` (none), or `null` if the format can't be read. `clean --json`:

```json
[
  {
    "archivo": "C:\\Photos\\valley.jpg",
    "resultado": "C:\\Photos\\valley.jpg",
    "copia_seguridad": "C:\\Photos\\valley.jpg.bak",
    "estado": "completo",
    "mensaje": "Metadata removed without recompressing the image."
  }
]
```

`estado` (status) is `completo` (complete), `parcial` (partial), `solo_fechas` (dates only) or `error`. On failure, `resultado` is `null`.

## Report formats

| Format | One file | Whole list |
| --- | --- | --- |
| CSV | `Category;Property;Value` | `File;Category;Property;Value` |
| JSON | `archivo`, `generado` and `propiedades` | `generado` and `archivos`, each with `archivo` and `propiedades` |
| TXT | Properties grouped by category | One block per file |

- Each item in `propiedades` has `categoria`, `propiedad` and `valor`.
- The CSV uses semicolons and UTF-8 with BOM so Excel opens it correctly. With the Spanish interface, the header is in Spanish.
- Values that Excel would run as a formula are prefixed with an apostrophe.

## Performance

- ExifTool is kept open between commands. In the project's measurements, ten consecutive edits went from about 4.6 s to about 60 ms.
- Cleaning processes up to four files at once, depending on the available cores, and batch export reads in parallel while keeping the list order.
- Added paths are checked in the background and each file's size is read only once.
- Reports are written straight to disk, without building them in memory.
- The table is built in one go with shared styles, and the filter is applied when you stop typing.
- The SHA-256 is computed in 1 MB blocks in the background and can be cancelled. The EXIF orientation comes from the data already loaded.
- Batch cleaning and export can be cancelled: whatever has finished is kept.

## Building

You need the .NET 10 SDK or later.

```powershell
.\compilar.cmd                                                  # build, test and publish
.\compilar.ps1 -SinPublicar                                     # build and test only
dotnet build                                                    # build the solution
dotnet run --project src/MetadataManager                        # open the app
dotnet run --project src/MetadataManager -- "C:\path\photo.jpg" # open it with files already loaded
dotnet run --project src/MetadataManager.Cli -- help            # command line
```

To generate a single executable that doesn't need .NET installed:

```powershell
dotnet publish src/MetadataManager -c Release -r win-x64 -p:PublishSingleFile=true
```

In VS Code, `Ctrl+Shift+B` builds and `F5` debugs.

## Tests

```powershell
dotnet test
```

There are 330 xUnit tests. Eight use the real ExifTool and are skipped unless `EXIFTOOL_PATH` points to the executable:

```powershell
$env:EXIFTOOL_PATH = 'C:\tools\exiftool.exe'; dotnet test
```

On every change to `main` and every pull request, `build.yml` builds with warnings as errors, runs the tests and generates the packages. It then installs, updates and uninstalls each one on a clean machine of its architecture with `instalador\comprobar.ps1`.

## Publishing a version

1. Change `<Version>` in `Directory.Build.props`.
2. In `CHANGELOG.md`, move whatever is under "Sin publicar" to a `## [X.Y.Z] - YYYY-MM-DD` section. Publishing fails without it.
3. Update the badge and download links in `README.md` and `README.en.md`.
4. Push the `vX.Y.Z` tag, which must match the version.
5. `release.yml` repeats all the checks and creates the release **as a draft** with the changelog text and the installation instructions. Review it and publish it by hand.
6. Optional: `.\instalador\winget.ps1` generates the winget manifests in `publish\winget\`, ready to submit to [winget-pkgs](https://github.com/microsoft/winget-pkgs).

To generate the same files locally:

```powershell
.\empaquetar.ps1
```

It leaves them in `publish\X.Y.Z\`: installer, portable and command line for x64, x86 and ARM64, plus `SHA256SUMS`. Unless you specify another one with `-Iscc`, it downloads Inno Setup 7.1.1 and checks its hash.

| Parameter | Use |
| --- | --- |
| `-Arquitecturas x64` | Generates only the ones listed |
| `-Iscc <path>` | Uses an Inno Setup compiler that is already installed |
| `-Certificado <thumbprint>` | Signs the executables with a code signing certificate of the current user |
| `-SelloDeTiempo <url>` | Timestamp server for the signature |

The installer doesn't ask for administrator rights, can create a desktop icon, and keeps your preferences when updating and uninstalling.
