# TaskbarSnow

[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#wymagania)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Zero Dependencies](https://img.shields.io/badge/Zale%C5%BCno%C5%9Bci-Brak-brightgreen)](#dlaczego-tak-ma%C5%82o-obci%C4%85%C5%BCa-komputer)
[![Size](https://img.shields.io/badge/Plik%20EXE-~57%20KB-informational)](#wydajno%C5%9B%C4%87-i-obci%C4%85%C5%BCenie)

> 🌐 **Język:** [English (README.md)](README.md) | **Polski**

**TaskbarSnow** to ultralekki program dla systemu Windows, który wyświetla delikatnie padający śnieg bezpośrednio na pasku zadań — płatki stopniowo układają się w **malutkie, organiczne zaspy** przy dolnej krawędzi paska. Program przepuszcza wszystkie kliknięcia i niemal w ogóle nie obciąża komputera.

![Podgląd TaskbarSnow na ciemnym i jasnym pasku zadań Windows 11](assets/preview.png)

---

## Funkcje

- **Delikatnie padający śnieg w 3 planach głębi** — wygładzone (anti-aliased) płatki śniegu z łagodnym powiewem wiatru, płynnym kołysaniem i miękkim pojawianiem się przy górnej krawędzi paska zadań.
- **Malutkie zaspy śnieżne** — opadające płatki odkładają się z wygładzaniem Gaussa i naturalnym osypywaniem zboczy, tworząc przytulne, niskie zaspki, które nie zasłaniają ikon na pasku. Świetnie wyglądają zarówno na **ciemnym**, jak i **jasnym** motywie Windows.
- **W 100% klikalny przez spód (click-through)** — okno warstwowe Win32 (`WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`) nigdy nie przechwytuje kliknięć ani fokusu i nie pojawia się w `Alt+Tab`.
- **Opcjonalny podmuch kursora** — ruch myszką po pasku zadań delikatnie zawirowuje pobliskie płatki i lekko zdmuchuje śnieg z zasp.
- **Inteligentne oszczędzanie zasobów**:
  - Automatycznie wstrzymuje się i chowa podczas gier, filmów i aplikacji pełnoekranowych.
  - Automatycznie wstrzymuje się po zablokowaniu ekranu (`Win+L`) lub uśpieniu komputera.
  - Automatycznie chowa się, gdy pasek zadań ma włączone autoukrywanie.
  - Na baterii laptopa automatycznie przechodzi w tryb 20 FPS.
  - Automatycznie odtwarza nakładkę po restarcie `explorer.exe`.
- **Obsługa wielu monitorów i HiDPI** — działa na głównym (`Shell_TrayWnd`) i dodatkowych (`Shell_SecondaryTrayWnd`) paskach zadań z pełną obsługą Per-Monitor DPI V2.
- **Lekka ikona w zasobniku systemowym (System Tray)** — szybkie menu kontekstowe pod prawym przyciskiem myszy, zapis konfiguracji w `%APPDATA%\TaskbarSnow\config.ini`.

---

## Wydajność i obciążenie

Program rysuje **wyłącznie** wąski pasek o wymiarach paska zadań (np. `1920 × 48` pikseli zamiast całego ekranu), zapisując piksele bezpośrednio do bufora Win32 `CreateDIBSection` + `UpdateLayeredWindow` przy **zerowych alokacjach pamięci w trakcie animacji**:

| Parametr (pasek 1920 × 48, tryb Normal) | Zmierzony wynik |
| --- | --- |
| Rozmiar pliku `TaskbarSnow.exe` | **~57 KB** (pojedynczy plik z ikoną) |
| Średni czas generowania klatki (`Update` + `Render`) | **0,11 ms** (~112 µs na klatkę) |
| Zużycie CPU przy 30 FPS (1 rdzeń / 8-rdzeniowy CPU) | **~0,34% / ~0,04%** |
| Zużycie CPU przy 20 FPS Ultra-Eco (1 rdzeń / 8 rdzeni) | **~0,22% / ~0,03%** |
| Cykle Garbage Collectora (przez 2400 klatek) | **0** |
| Alokacje pamięci na klatkę | **0 bajtów** |
| Zużycie pamięci RAM (Private Bytes) | **~10 MB** (czyste Win32, bez WPF/WinForms) |

---

## Jak uruchomić lub zbudować

### Opcja 1: Gotowy plik EXE
Pobierz `TaskbarSnow.exe` z zakładki [Releases](../../releases) i uruchom podwójnym kliknięciem. Brak instalatora i dodatkowych bibliotek.

### Opcja 2: Kompilacja ze źródeł (bez instalowania czegokolwiek!)
Każdy system Windows 10 i Windows 11 ma już wbudowany kompilator `csc.exe` — nie trzeba instalować Visual Studio ani żadnego SDK:

```powershell
git clone https://github.com/<twoj-nick>/TaskbarSnow.git
cd TaskbarSnow
.\build.ps1
```

Możesz też po prostu kliknąć dwukrotnie plik `build.bat`.
Gotowy program pojawi się w `dist\TaskbarSnow.exe`.

---

## Sterowanie (ikona w zasobniku systemowym)

Kliknij prawym przyciskiem ikonę płatka śniegu przy zegarze (lub **kliknij dwukrotnie**, aby szybko wstrzymać/wznowić śnieg):

- **Pause / Resume Snow** — wstrzymuje animację i ukrywa śnieg (0% CPU)
- **Clear Snowdrifts** — czyści zgromadzone zaspy
- **Snow Intensity** — intensywność opadów: `Light` / `Normal` / `Blizzard`
- **Snowdrift Height** — wysokość zasp: `Tiny` / `Small` / `Medium`
- **Performance Mode** — limit klatek: `20 FPS (Ultra-Eco)` / `30 FPS (Balanced)`
- **Cursor Breeze Effect** — włącza/wyłącza podmuch kursora
- **Auto-Pause on Fullscreen** — automatyczna pauza w trybie pełnoekranowym
- **All Monitor Taskbars** — śnieg na wszystkich monitorach
- **Start with Windows** — automatyczne uruchamianie wraz z systemem Windows
- **Exit TaskbarSnow** — bezpieczne zamknięcie programu

---

## Dlaczego tak mało obciąża komputer?

- **Bezpośrednie renderowanie Win32**: bufor ARGB32 z `CreateDIBSection` aktualizowany przez `UpdateLayeredWindow`.
- **Brak ciężkich frameworków**: zero Electrona, WPF, WinForms czy GDI+.
- **Stała pula cząsteczek**: płaska tablica struktur `Snowflake[]` bez żadnego tworzenia obiektów podczas działania pętli.
- **Tylko powierzchnia paska zadań**: ok. 25× mniej pikseli niż przy pełnoekranowej nakładce.

---

## Wymagania

- **System:** Windows 10 lub Windows 11
- **Środowisko:** wbudowany w Windows .NET Framework 4.x (nie wymaga instalacji)

---

## Licencja

Projekt udostępniony na licencji [MIT](LICENSE).
