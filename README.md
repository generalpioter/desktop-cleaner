# Desktop Cleaner

A small Windows app that tidies a messy Desktop (or Downloads, or any folder) in one click.
Files are sorted into folders by type (Images, Documents, Videos, Installers…), and every
clean-up can be undone.

**[⬇ Download the latest version](../../releases/latest)**: one file, `DesktopCleaner.exe`, no installation needed.

*[Polski opis niżej ↓](#po-polsku)*

![Main window](docs/main-light.png)

## Features

- **One-click tidy-up** of the Desktop, Downloads, Documents or any folder you choose, each with its own main folder name.
- **Undo:** full history of clean-ups; each one can be reversed.
- **Your own categories** and **rules by name** (e.g. everything with "invoice" in the name → `Documents\Invoices`, `*` and `?` work as wildcards).
- **Automatic cleaning** daily or weekly, with an option to start with Windows (runs quietly next to the clock). Missed runs are caught up when the PC is turned on.
- **Watch for new files:** a small pop-up offers to tidy new downloads as soon as they finish.
- **Cleaning report** after every tidy-up, plus monthly statistics.
- **Finders:** duplicates, largest files, empty folders. All of them go to the Recycle Bin, never deleted permanently.
- Hints about **old installers**, sorting by size and date, optional **month folders**.
- **Dark mode**, 6 languages (English, Polski, Deutsch, Français, Español, Українська).
- **Export / import settings** to share your setup with someone else.

| Cleaning report | Rules by name | Dark mode |
|---|---|---|
| ![Report](docs/report.png) | ![Rules](docs/rules.png) | ![Dark mode](docs/main-dark.png) |

## Safety

- Files are only **moved** inside the folder you clean, never uploaded anywhere. The app makes no network connections.
- Anything removed goes to the **Recycle Bin**.
- Shortcuts can be left on the desktop; folders that programs manage themselves (`.git`, `node_modules`, Windows' own folders…) are left alone by the finders.

## Requirements

Windows 10 or 11. Nothing else to install (it uses .NET Framework 4.8, which is part of Windows).

## "Windows protected your PC"

The app is not signed with a paid code-signing certificate, so Windows SmartScreen may warn you the first time.
Click **More info → Run anyway**. You can check the source code here and build the app yourself (below).

## Where settings are kept

`%LOCALAPPDATA%\DesktopCleaner` holds the settings, categories, rules, history and statistics.
To remove the app completely: turn off *Start with Windows* in the app, delete `DesktopCleaner.exe` and that folder.

## Build it yourself

No Visual Studio needed. The C# compiler that ships with Windows is enough:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This creates `DesktopCleaner.exe` next to the sources (`Strings.cs`, `Core.cs`, `MainUi.cs`, `Dialogs.cs`).

---

## Po polsku

**Sprzątacz Pulpitu** porządkuje zabałaganiony pulpit (albo Pobrane czy dowolny folder) jednym kliknięciem.
Pliki trafiają do folderów według typu (Obrazy, Dokumenty, Filmy, Instalatory…), a każde sprzątanie można cofnąć.

**[⬇ Pobierz najnowszą wersję](../../releases/latest)**: jeden plik `DesktopCleaner.exe`, bez instalacji.

- Sprzątanie pulpitu, Pobranych, Dokumentów lub dowolnego folderu, **historia i cofanie**.
- **Własne kategorie** i **reguły według nazwy** (np. „faktura” → `Dokumenty\Faktury`).
- **Automatyczne sprzątanie** codziennie lub co tydzień, uruchamianie z Windows, **pilnowanie nowych plików**.
- **Raport** po sprzątaniu i statystyki miesięczne.
- Wyszukiwanie **duplikatów**, **największych plików** i **pustych folderów**. Wszystko trafia do Kosza.
- **Tryb ciemny**, 6 języków, **eksport/import ustawień**.

Jeśli pojawi się komunikat „System Windows ochronił ten komputer”, kliknij **Więcej informacji → Uruchom mimo to**
(aplikacja nie ma płatnego podpisu cyfrowego).

## License

[MIT](LICENSE): free to use, change and share.
