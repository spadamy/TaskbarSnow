# TaskbarSnow

[![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#wymagania)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Free to Use](https://img.shields.io/badge/Free%20to%20Use-100%25%20Darmowy-success)](LICENSE)
[![Zero Dependencies](https://img.shields.io/badge/Zale%C5%BCno%C5%9Bci-Brak-brightgreen)](#dlaczego-tak-ma%C5%82o-obci%C4%85%C5%BCa-komputer)
[![Size](https://img.shields.io/badge/Plik%20EXE-~130%20KB-informational)](#wydajno%C5%9B%C4%87-i-obci%C4%85%C5%BCenie)

> 🌐 **Język:** [English (README.md)](README.md) | **Polski**

**TaskbarSnow** to ultralekki program dla systemu Windows, który wyświetla delikatnie padający śnieg bezpośrednio na pasku zadań — płatki stopniowo układają się w **malutkie, organiczne zaspy** przy dolnej krawędzi paska. Program przepuszcza wszystkie kliknięcia i niemal w ogóle nie obciąża komputera.

![Podgląd TaskbarSnow na ciemnym i jasnym pasku zadań Windows 11](assets/preview.png)

---

## Funkcje

- **Tryb lampek świątecznych (`Śnieg` / `Lampki` / `Oba`)** — łańcuszek z żarówkami rzucającymi realistyczną, szeroką poświatę światła na pasek zadań (tone-mapping Reinharda + błyski gwiazdkowe), z **4 paletami kolorów** (`Klasyk`, `Ciepłe`, `Zimowe`, `Neon`), **4 animacjami** (`Błyski`, `Fala`, `Zmienne`, `Stałe`) oraz suwakami **Mocy światła**, **Ilości lampek** i **Szybkości animacji**!
- **Efekt zamrożenia paska zadań (0% CPU)** — proceduralny szron, drobny kryształowy pył i gałązki lodu wpełzające organicznie z rogów i krawędzi paska zadań (suwak `0% – 100%` co 1%). Generowany raz na statycznej warstwie — **0,00 ms/klatkę** w trakcie animacji!
- **4 style śniegu** — przełączane na żywo: **Miękki** (puszyste wygładzone płatki), **Piksel** (ostre kwadratowe piksele i schodkowe zaspy retro), **Kryształ** (błyszczące gwiazdki) oraz **Pyłek** (drobny, szybki kurz śnieżny).
- **Położenie: W pasku lub NA pasku** — wybierz, czy śnieg ma padać **wewnątrz paska zadań** (zaspy na dole paska), czy **spadać z góry NA pasek** (zaspy układające się na górnej krawędzi paska).
- **Dynamiczne dopasowanie do rozmiaru paska** — nakładka, płatki i zaspy płynnie skalują się zawsze, gdy pasek zadań zmieni wysokość (większy/mniejszy, zmiana DPI, wiele wierszy).
- **12 wbudowanych języków** — automatyczne wykrywanie języka systemu oraz przełączanie na żywo: **Polski, Angielski, Rosyjski, Ukraiński, Niemiecki, Francuski, Hiszpański, Portugalski, Chiński (uproszczony), Tajwański (chiński tradycyjny), Japoński oraz Indyjski (Hindi)**.
- **Minimalistyczne okno ustawień bez zaokrągleń** — natywne okno Win32 o ostrych krawędziach (z wyłączonym zaokrąglaniem rogów Windows 11 `DWMWCP_DONOTROUND`), z suwakami **Grubości zasp (0–100%)**, **Wysokości opadu (Auto – 100% pełny ekran)**, **Zamrożenia paska (0–100%)** oraz **Płynności (10–120 FPS)** i podglądem na żywo.
- **W 100% klikalny przez spód (click-through)** — okno warstwowe Win32 (`WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`) nigdy nie przechwytuje kliknięć ani fokusu i nie pojawia się w `Alt+Tab`.
- **Opcjonalny podmuch kursora** — ruch myszką delikatnie zawirowuje pobliskie płatki i lekko zdmuchuje śnieg z zasp.
- **Inteligentne oszczędzanie zasobów**:
  - Automatyczna pauza w aplikacjach/grach pełnoekranowych, po blokadzie ekranu (`Win+L`), uśpieniu i przy autoukrywaniu paska.
  - Opcjonalne automatyczne zejście do 20 FPS na baterii laptopa.
  - Automatyczne odtwarzanie po restarcie `explorer.exe`.
- **Obsługa wielu monitorów i HiDPI** — główny (`Shell_TrayWnd`) i dodatkowe (`Shell_SecondaryTrayWnd`) paski zadań z obsługą Per-Monitor DPI V2.

### Tryb lampek świątecznych i pełny zestaw zimowy

Łańcuszek lampek z losowymi błyskami (sam tryb `Lampki` oraz połączenie `Oba` ze śniegiem i szronem):

![Tryb lampek świątecznych w TaskbarSnow](assets/lights-preview.png)

### Efekt zamrożenia paska (szron)

Proceduralny szron i gałązki lodu renderowane raz na statycznej warstwie (przykład `45%` i `85%` zamrożenia razem ze śniegiem):

![Efekt zamrożenia paska zadań w TaskbarSnow](assets/frost-preview.png)

### Okno ustawień

Kliknij lewym przyciskiem ikonę płatka w zasobniku (lub uruchom ponownie `TaskbarSnow.exe`), aby otworzyć ustawienia:

<p align="center">
  <img src="assets/settings-preview.png" alt="Okno ustawień TaskbarSnow" width="380" />
</p>

---

## Wydajność i obciążenie

Program rysuje **wyłącznie** wąski pasek o wymiarach paska zadań (np. `1920 × 48` pikseli zamiast całego ekranu), zapisując piksele bezpośrednio do bufora Win32 `CreateDIBSection` + `UpdateLayeredWindow` przy **zerowych alokacjach pamięci w trakcie animacji**:

| Parametr (1920 × 48 W pasku / 1920 × 96 NA pasku) | Zmierzony wynik |
| --- | --- |
| Rozmiar pliku `TaskbarSnow.exe` | **~130 KB** (pojedynczy plik z ikoną, UI, śniegiem, lampkami, szronem i 12 językami) |
| Średni czas generowania klatki (`Śnieg` / `Piksel` / `Lampki glow` / `100%`) | **0,11–0,18 ms** / **0,07 ms** / **0,97 ms** / **0,11 ms** |
| Zużycie CPU przy 30 FPS (1 rdzeń / 8 rdzeni) | **~0,34–0,53% / ~0,04–0,07%** |
| Cykle Garbage Collectora w trakcie animacji | **0** |
| Alokacje pamięci na klatkę | **0 bajtów** |
| Zużycie pamięci RAM (Private Bytes) | **~10 MB** (czyste Win32, bez WPF/WinForms) |

---

## Jak uruchomić lub zbudować

### Opcja 1: Gotowy plik EXE
Pobierz `TaskbarSnow.exe` z zakładki [Releases](../../releases) i uruchom podwójnym kliknięciem. Brak instalatora i dodatkowych bibliotek.

### Opcja 2: Kompilacja ze źródeł (bez instalowania czegokolwiek!)
Każdy system Windows 10 i Windows 11 ma już wbudowany kompilator `csc.exe` — nie trzeba instalować Visual Studio ani żadnego SDK:

```powershell
git clone https://github.com/spadamy/TaskbarSnow.git
cd TaskbarSnow
.\build.ps1
```

Możesz też po prostu kliknąć dwukrotnie plik `build.bat`.
Gotowy program pojawi się w `dist\TaskbarSnow.exe`.

---

## Jak otworzyć ustawienia i sterować programem

Domyślnie po uruchomieniu odpala się **sam śnieg**. Okno **Ustawień** otworzysz na 3 sposoby:

1. **Kliknij lewym przyciskiem myszy** niebieską ikonę płatka śniegu w zasobniku systemowym przy zegarze (jeśli jest schowana, kliknij najpierw strzałkę `^`).
2. **Kliknij prawym przyciskiem myszy** ikonę płatka śniegu → **Ustawienia...**
3. **Uruchom ponownie `TaskbarSnow.exe`**, gdy program już działa w tle (albo uruchom z flagą `TaskbarSnow.exe --settings`).

> Wszystkie zmiany działają **na żywo** i zapisują się automatycznie w `%APPDATA%\TaskbarSnow\config.ini`. Zamknięcie okna ustawień (`X`, `ZAMKNIJ` lub `Esc`) tylko chowa panel — aby całkowicie wyłączyć program, kliknij prawym ikonę w zasobniku i wybierz **Zakończ TaskbarSnow**.

### Co zmienisz w ustawieniach

- **Język:** 12 wbudowanych języków (`PL`, `EN`, `RU`, `UK`, `DE`, `FR`, `ES`, `PT`, `CN`, `TW`, `JP`, `HI`)
- **Tryb efektu:** `Śnieg` (domyślny) · `Lampki` · `Oba` (z osobnymi zakładkami dla opcji śniegu i lampek)
- **Opcje śniegu:** położenie (`W pasku` / `Na pasku`), styl (`Miękki` / `Piksel` / `Kryształ` / `Pyłek`), intensywność, grubość zasp (`0–100%`) i wysokość opadu (`Auto – 100% ekranu`)
- **Opcje lampek:** kolory (`Klasyk` / `Ciepłe` / `Zimowe` / `Neon`), animacja (`Błyski` / `Fala` / `Zmienne` / `Stałe`), moc światła, ilość lampek i szybkość animacji
- **Zamrożenie paska:** `0–100%` (szron na krawędziach i rogach, `0%` CPU w trakcie działania)
- **Płynność:** `10 – 120 FPS` (precyzja co 1 jednostkę — suwak, przyciski `[-]`/`[+]` lub kółko myszy)
- **Opcje systemowe:** podmuch kursora, pauza w pełnym ekranie, wszystkie monitory, Eco 20 FPS na baterii, uruchamianie z Windows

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

**TaskbarSnow jest w 100% darmowy do użytku, modyfikacji i udostępniania** (bez reklam, płatnych funkcji i telemetrii) na licencji [MIT](LICENSE).
