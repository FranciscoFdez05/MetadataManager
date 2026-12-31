<p align="center">
	<a href="README.md"><img src="https://img.shields.io/badge/Espa%C3%B1ol-30363D?style=for-the-badge" alt="Leer en español" /></a>
	<a href="README.en.md"><img src="https://img.shields.io/badge/English-238636?style=for-the-badge" alt="English (current language)" /></a>
</p>

<p align="center">
	<img src="docs/images/icon.png" alt="MetadataManager logo" width="140" />
</p>

<h1 align="center">MetadataManager</h1>

<p align="center">
	<a href="https://github.com/FranciscoFdez05/MetadataManager/releases/latest"><img src="https://img.shields.io/badge/version-2.4.0-3DDC97" alt="Version 2.4.0" /></a>
	<a href="https://github.com/FranciscoFdez05/MetadataManager/actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/FranciscoFdez05/MetadataManager/build.yml?branch=main&label=CI&logo=github" alt="CI status" /></a>
	<a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license" /></a>
</p>

<p align="center">
	<img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4" alt="Windows 10 and 11" />
	<img src="https://img.shields.io/badge/architecture-x64%20%7C%20x86%20%7C%20ARM64-6E7681" alt="x64, x86 and ARM64 architectures" />
	<img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10" />
	<img src="https://img.shields.io/badge/ExifTool-compatible-3DDC97" alt="Compatible with ExifTool" />
</p>

MetadataManager is a desktop app for reading, editing, exporting and removing metadata from photos, videos, PDFs and Office documents. It is for anyone who wants to know what a file gives away (location, author, camera, dates) and remove it before sharing.

> [!NOTE]
> MetadataManager is an independent project. It is not an official Microsoft product and is not endorsed by that company.

<p align="center">
	<img src="assets/preview.en.png" alt="MetadataManager main window" width="840" />
</p>

## ✨ Features ✨

### Reading

- File details, a summary (camera, capture date, resolution, coordinates) and all the embedded metadata [MetadataExtractor](https://github.com/drewnoakes/metadata-extractor-dotnet) recognises, in collapsible categories.
- **Privacy analysis**: a risk level for each file and what causes it, with a column in the list and a filter by level.
- **PDF and Office without ExifTool**: title, author, company, dates, custom properties and the names of anyone who commented on or reviewed the document.
- **MP4, MOV and M4A**: title, author, location, device, and a warning if there is a track with the GPS route.
- Actual format based on the content, with a warning if it doesn't match the extension, and SHA-256 hash.
- **Preview** of images, text and Windows thumbnails, which you can enlarge, rotate and copy.
- Export to CSV, JSON or TXT, for one file or the whole list.

### Editing

- Name, path, dates, attributes and read-only flag, with no extra software.
- **EXIF, IPTC and XMP tags** with ExifTool. Quick edit lets you add a title, author, description, copyright, keywords, comment, capture date and coordinates to files that have none.
- **In batches**: rename with a pattern, edit the tags of several files and adjust the capture date.
- **Undo** the last cleaning, batch edit or batch rename.

### Removing metadata

| Format | Result without ExifTool |
| --- | --- |
| JPEG, PNG, GIF, WebP | Complete, with no recompression and animations preserved |
| MP4, MOV, M4A, 3GP | Complete, with no recompression: tags, dates, track names and data tracks with GPS |
| HEIC, AVIF | Complete, with no recompression: EXIF, XMP and descriptions |
| PDF | Complete: `/Info` dictionary and XMP block |
| DOCX, XLSX, PPTX | Complete: author, company, dates and custom properties |
| BMP, TIFF | The image is redrawn, which means recompressing it. Multi-page TIFFs require ExifTool |
| Others | Only the dates are normalised; ExifTool is required |

- **Selective clean**: remove only the location, people, serial numbers, comments, device, software or dates.
- **Profiles**: save a selective clean under a name so you can repeat it.
- **Verification**: the cleaned file is read again and the result warns you if personal data remains. It also compares the metadata before and after.
- Photo orientation is preserved so pictures don't appear rotated.
- Optional **Explorer menu** entry and a **command line** for scripts.

### Interface

- Spanish and English, including reports and error messages.
- Light or dark theme, screen reader support and keyboard navigation.
- Drag and drop, multiple selection, and long operations you can cancel.
- New version notice, off by default. With your permission, it downloads the new one, checks its hash and installs it. It doesn't send any of your data.

## 🖥 Requirements

| To | You need |
| --- | --- |
| Use it | Windows 10 or 11 (x64, x86 or ARM64). Downloads include .NET |
| Edit EXIF, IPTC and XMP tags | [ExifTool](https://exiftool.org/), optional for everything else |
| Build it | .NET 10 SDK or later |
| Run an unpublished build | [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), already included in the .NET 10 SDK |

## 📦 Installation guide ⚙

### Installer

1. Download the installer for your computer:

   | Computer | Installer | Portable | CLI |
   | --- | --- | --- | --- |
   | x64 (most common) | [Installer](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x64-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x64-portable.exe) | [CLI](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/metadatamanager-cli-2.4.0-win-x64.exe) |
   | x86 (32-bit) | [Installer](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x86-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-x86-portable.exe) | [CLI](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/metadatamanager-cli-2.4.0-win-x86.exe) |
   | ARM64 | [Installer](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-arm64-setup.exe) | [Portable](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/MetadataManager-2.4.0-win-arm64-portable.exe) | [CLI](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/metadatamanager-cli-2.4.0-win-arm64.exe) |

2. Open it and follow the steps. It doesn't ask for administrator rights.
3. Open MetadataManager from the Start menu.

To update, use **Help → Check for updates** (since 2.4.0) or install the new version over the old one. Your preferences are kept.

### Portable

It is a single file: download it from the table above and open it.

### Check the download

Compare the result with the [SHA256SUMS](https://github.com/FranciscoFdez05/MetadataManager/releases/download/v2.4.0/SHA256SUMS) file:

```powershell
Get-FileHash .\MetadataManager-2.4.0-win-x64-setup.exe -Algorithm SHA256
```

### Build from source

```powershell
git clone https://github.com/FranciscoFdez05/MetadataManager.git
cd MetadataManager
.\compilar.cmd
```

This builds, runs the tests and leaves the executable in `publish\MetadataManager.exe`. Run the command line with `dotnet run --project src/MetadataManager.Cli -- help`.

## 📋 User guide 🕹

### Getting started

1. Drag files into the window or click **Add files**.
2. Select one to see its metadata and risk level.
3. To change a value, double-click a value marked with a pencil.
4. To remove metadata, select the files and click **Clean metadata**.
5. Check the result: it shows what each file had before and what is left.

<p align="center">
	<img src="assets/result.en.png" alt="Result of cleaning five files, with the metadata before and after" width="620" />
</p>

### What happens to the original

It depends on the mode chosen in **Tools → Options**:

| Mode | Original | Can it be undone? |
| --- | --- | --- |
| Backup (default) | Cleaned, after saving a `.bak` copy | Yes: with `Ctrl+Z` until you close the app and, after that, with the `.bak` file |
| Clean copy | Left untouched | Yes: `Ctrl+Z` deletes the copy that was created |
| Overwrite | Cleaned without saving any copy | **No** |

The `.bak` copy keeps all the metadata: don't share it.

### Shortcuts

| Key | Action |
| --- | --- |
| `Ctrl+O` | Add files |
| `Ctrl+S` | Save the metadata to a report |
| `Ctrl+L` | Clean metadata |
| `Ctrl+Shift+L` | Selective clean |
| `Ctrl+E` | Batch edit |
| `Ctrl+R` | Batch rename |
| `Ctrl+Z` | Undo (in the list) |
| `Ctrl+A` | Select the whole list |
| `F5` | Reload |
| `Delete` | Remove from list |
| `Esc` | Cancel the current operation |

### Options

| Setting | Default |
| --- | --- |
| Original files | Create a `.bak` backup |
| Normalisation date | `2000-01-01 00:00:00` |
| Preserve image orientation | Yes |
| Also normalise file system dates | Yes |
| Use ExifTool when available | Yes |
| Language | System language |
| Theme | Same as Windows |
| Show file preview | Yes |
| "Clean metadata" in the Explorer menu | No |
| Notify me of new versions | No |

They are stored in `%APPDATA%\MetadataManager\settings.ini`. On Windows 11, the Explorer entry is under "Show more options".

### Connecting ExifTool

The app looks for it next to its own executable and in the `PATH`. If it can't find it, click **ExifTool** on the toolbar and choose `exiftool.exe`: the path is remembered.

### Command line

A separate executable, in the CLI column of the [downloads](#installer), that analyses and cleans without a window. In the examples it has been renamed to `metadatamanager-cli.exe`. By default it leaves the originals alone: it creates a clean copy of each one.

```powershell
metadatamanager-cli analyze C:\Photos --json
metadatamanager-cli clean C:\Photos --recursive
metadatamanager-cli clean photo.jpg --profile "Location only" --mode bak
metadatamanager-cli help
```

### Limitations and common problems

| Situation | Explanation |
| --- | --- |
| Tags can't be edited | ExifTool is required |
| A value is read-only | It is displayed in a format (`1/125 sec`, `f/2.8`) that can't be written back |
| Selective clean fails on a format | Without ExifTool it only works with JPEG, PDF and Office |
| A cleaned video warns that data remains | Subtitles are kept, and some drones store their position there |
| Data is still visible in the picture | Anything the camera burned into the image or video is left alone |
| No preview for an executable | It is blocked for safety until you allow it |
| Windows shows a warning when opening the download | The published executables aren't signed. Check their hash |
| Unexpected error | The details are in `%APPDATA%\MetadataManager\errores.log` |

### Documentation

- [Full documentation](DOCUMENTATION.en.md)
- [Changelog](CHANGELOG.md)

## 🤝 Contributing 🤝

1. Open an [issue](https://github.com/FranciscoFdez05/MetadataManager/issues) describing the bug or improvement.
2. Make the change in a fork, with tests and with texts in both Spanish and English.
3. Check that it builds without warnings and passes the tests, as in CI:

   ```powershell
   dotnet build -c Release -warnaserror
   dotnet test -c Release --no-build
   ```

4. Open a pull request against `main`.

Tests that use ExifTool are skipped unless the `EXIFTOOL_PATH` variable points to the executable.

To publish a version, change the number in `Directory.Build.props`, describe it in `CHANGELOG.md` and push the `vX.Y.Z` tag. GitHub Actions tests the packages and leaves the release as a draft. The full process is in the [documentation](DOCUMENTATION.en.md#publishing-a-version).

## 📜 License

[MIT](LICENSE). The licenses of the bundled components are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) and, inside the app, in **Help → Licenses**.

---

<p align="center">Developed with ❤ by <a href="https://github.com/FranciscoFdez05">Francisco</a></p>
