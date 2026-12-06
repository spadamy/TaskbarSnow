using System;
using System.Globalization;

namespace TaskbarSnow
{
    internal enum AppLanguage
    {
        Pl = 0,
        En = 1,
        Ru = 2,
        Uk = 3,
        De = 4,
        Fr = 5,
        Es = 6,
        Pt = 7,
        ZhCn = 8,
        ZhTw = 9,
        Ja = 10,
        Hi = 11
    }

    internal sealed class LangStrings
    {
        public string Code;
        public string NativeName;
        public string FontFace;
        public int FontAdjust; // subtle size adjustment for CJK/Devanagari legibility

        public string WindowTitle;
        public string HeaderTitle;
        public string SecLanguage;
        public string SecMode;
        public string ModeSnow;
        public string ModeLights;
        public string ModeBoth;
        public string TabSnowOpts;
        public string TabLightsOpts;

        // Lights settings labels
        public string SecLightsPalette;
        public string PalClassic;
        public string PalWarm;
        public string PalIcy;
        public string PalNeon;
        public string SecLightsAnim;
        public string AnimTwinkle;
        public string AnimWave;
        public string AnimAlt;
        public string AnimSteady;
        public string SecLightsGlow;
        public string SecLightsDensity;
        public string SecLightsSpeed;

        public string SecPlacement;
        public string HintInTaskbar;
        public string HintOnTaskbar;
        public string PlaceIn;
        public string PlaceOn;

        public string SecStyle;
        public string StyleSoft;
        public string StylePixel;
        public string StyleCrystal;
        public string StylePowder;

        public string SecIntensity;
        public string IntLight;
        public string IntNormal;
        public string IntHeavy;
        public string IntBlizzard;

        public string SecDrift;
        public string OffTag;

        public string SecFallHeight;
        public string FallAuto;
        public string FallFull;

        public string SecFrost;

        public string SecFps;
        public string FpsEco;
        public string FpsBalanced;
        public string FpsSmooth;

        public string SecOptions;
        public string OptBreeze;
        public string OptFullscreen;
        public string OptMultiMon;
        public string OptEcoBattery;
        public string OptStartup;

        public string BtnClear;
        public string BtnPause;
        public string BtnResume;
        public string BtnClose;

        // Tray strings
        public string TrayTipActive;
        public string TrayTipPaused;
        public string TraySettings;
        public string TrayMode;
        public string TrayPlacement;
        public string TrayStyle;
        public string TrayLanguage;
        public string TrayExit;
    }

    /// <summary>
    /// Built-in zero-dependency localization tables for 12 languages:
    /// PL, EN, RU, UK, DE, FR, ES, PT, ZH-CN, ZH-TW, JA, HI.
    /// </summary>
    internal static class Localization
    {
        public static readonly string[] ButtonCodes = new string[]
        {
            "PL", "EN", "RU", "UK", "DE", "FR",
            "ES", "PT", "CN", "TW", "JP", "HI"
        };

        private static readonly LangStrings[] Tables = BuildTables();

        public static LangStrings Get(AppLanguage lang)
        {
            int idx = (int)lang;
            if (idx < 0 || idx >= Tables.Length) idx = (int)AppLanguage.En;
            return Tables[idx];
        }

        public static AppLanguage DetectSystemLanguage()
        {
            try
            {
                string name = CultureInfo.CurrentUICulture.Name;
                if (string.IsNullOrEmpty(name))
                    return AppLanguage.En;
                return ParseCode(name, AppLanguage.En);
            }
            catch
            {
                return AppLanguage.En;
            }
        }

        public static AppLanguage ParseCode(string val, AppLanguage fallback)
        {
            if (string.IsNullOrEmpty(val)) return fallback;
            string s = val.Trim().ToLowerInvariant().Replace('_', '-');

            if (s.StartsWith("pl")) return AppLanguage.Pl;
            if (s.StartsWith("en")) return AppLanguage.En;
            if (s.StartsWith("ru")) return AppLanguage.Ru;
            if (s.StartsWith("uk") || s.StartsWith("ua")) return AppLanguage.Uk;
            if (s.StartsWith("de")) return AppLanguage.De;
            if (s.StartsWith("fr")) return AppLanguage.Fr;
            if (s.StartsWith("es")) return AppLanguage.Es;
            if (s.StartsWith("pt")) return AppLanguage.Pt;
            if (s == "tw" || s.StartsWith("zh-tw") || s.StartsWith("zh-hk") || s.StartsWith("zh-mo") || s.StartsWith("zh-hant"))
                return AppLanguage.ZhTw;
            if (s == "cn" || s.StartsWith("zh")) return AppLanguage.ZhCn;
            if (s.StartsWith("ja") || s == "jp") return AppLanguage.Ja;
            if (s.StartsWith("hi") || s == "in") return AppLanguage.Hi;

            return fallback;
        }

        public static string ToConfigCode(AppLanguage lang)
        {
            return Get(lang).Code;
        }

        public static string GetPaletteName(LangStrings t, LightsPalette pal)
        {
            switch (pal)
            {
                case LightsPalette.WarmWhite: return t.PalWarm;
                case LightsPalette.Icy: return t.PalIcy;
                case LightsPalette.Neon: return t.PalNeon;
                default: return t.PalClassic;
            }
        }

        public static string GetAnimName(LangStrings t, LightsAnimation anim)
        {
            switch (anim)
            {
                case LightsAnimation.Wave: return t.AnimWave;
                case LightsAnimation.Alternate: return t.AnimAlt;
                case LightsAnimation.Steady: return t.AnimSteady;
                default: return t.AnimTwinkle;
            }
        }

        public static string GetModeName(LangStrings t, EffectMode mode)
        {
            switch (mode)
            {
                case EffectMode.Lights: return t.ModeLights;
                case EffectMode.Both: return t.ModeBoth;
                default: return t.ModeSnow;
            }
        }

        public static string GetStyleName(LangStrings t, SnowStyle style)
        {
            switch (style)
            {
                case SnowStyle.Pixel: return t.StylePixel;
                case SnowStyle.Crystal: return t.StyleCrystal;
                case SnowStyle.Powder: return t.StylePowder;
                default: return t.StyleSoft;
            }
        }

        public static string GetIntensityName(LangStrings t, SnowIntensity intensity)
        {
            switch (intensity)
            {
                case SnowIntensity.Light: return t.IntLight;
                case SnowIntensity.Heavy: return t.IntHeavy;
                case SnowIntensity.Blizzard: return t.IntBlizzard;
                default: return t.IntNormal;
            }
        }

        private static LangStrings[] BuildTables()
        {
            LangStrings[] arr = new LangStrings[12];

            // 0: Polish (PL)
            arr[(int)AppLanguage.Pl] = new LangStrings
            {
                Code = "pl",
                NativeName = "POLSKI",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // USTAWIENIA",
                HeaderTitle = "TASKBARSNOW // KONFIGURACJA",
                SecLanguage = "00 / JĘZYK",
                SecMode = "01 / TRYB EFEKTU",
                ModeSnow = "ŚNIEG",
                ModeLights = "LAMPKI",
                ModeBoth = "OBA",
                TabSnowOpts = "OPCJE ŚNIEGU",
                TabLightsOpts = "OPCJE LAMPEK",
                SecLightsPalette = "02 / KOLORY LAMPEK",
                PalClassic = "KLASYK",
                PalWarm = "CIEPŁE",
                PalIcy = "ZIMOWE",
                PalNeon = "NEON",
                SecLightsAnim = "03 / ANIMACJA LAMPEK",
                AnimTwinkle = "BŁYSKI",
                AnimWave = "FALA",
                AnimAlt = "ZMIENNE",
                AnimSteady = "STAŁE",
                SecLightsGlow = "04 / MOC ŚWIATŁA",
                SecLightsDensity = "05 / ILOŚĆ LAMPEK",
                SecLightsSpeed = "06 / SZYBKOŚĆ ANIMACJI",
                SecPlacement = "02 / POŁOŻENIE ŚNIEGU",
                HintInTaskbar = "WEWNĄTRZ PASKA",
                HintOnTaskbar = "NA GÓRNEJ KRAWĘDZI",
                PlaceIn = "W PASKU",
                PlaceOn = "NA PASKU",
                SecStyle = "03 / STYL ŚNIEGU",
                StyleSoft = "MIĘKKI",
                StylePixel = "PIKSEL",
                StyleCrystal = "KRYSZTAŁ",
                StylePowder = "PYŁEK",
                SecIntensity = "04 / INTENSYWNOŚĆ OPADÓW",
                IntLight = "LEKKI",
                IntNormal = "NORMALNY",
                IntHeavy = "GĘSTY",
                IntBlizzard = "ZAMIEĆ",
                SecDrift = "05 / GRUBOŚĆ ZASP",
                OffTag = "WYŁ.",
                SecFallHeight = "06 / WYSOKOŚĆ OPADU",
                FallAuto = "AUTO [PASEK]",
                FallFull = "PEŁNY EKRAN",
                SecFrost = "07 / ZAMROŻENIE PASKA",
                SecFps = "08 / PŁYNNOŚĆ (FPS)",
                FpsEco = "ECO",
                FpsBalanced = "ZBALANS.",
                FpsSmooth = "PŁYNNY",
                SecOptions = "09 / OPCJE SYSTEMOWE",
                OptBreeze = "Podmuch kursora",
                OptFullscreen = "Pauza fullscreen",
                OptMultiMon = "Wszystkie monitory",
                OptEcoBattery = "Eco 20 FPS bateria",
                OptStartup = "Uruchamiaj z Windows",
                BtnClear = "WYCZYŚĆ ZASPY",
                BtnPause = "PAUZA",
                BtnResume = "WZNÓW",
                BtnClose = "ZAMKNIJ",
                TrayTipActive = "TaskbarSnow - Kliknij dla ustawień",
                TrayTipPaused = "TaskbarSnow (Pauza) - Kliknij dla ustawień",
                TraySettings = "Ustawienia...",
                TrayMode = "Tryb efektu",
                TrayPlacement = "Położenie śniegu",
                TrayStyle = "Styl śniegu",
                TrayLanguage = "Język / Language",
                TrayExit = "Zakończ TaskbarSnow"
            };

            // 1: English (EN)
            arr[(int)AppLanguage.En] = new LangStrings
            {
                Code = "en",
                NativeName = "ENGLISH",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // SETTINGS",
                HeaderTitle = "TASKBARSNOW // CONFIGURATION",
                SecLanguage = "00 / LANGUAGE",
                SecMode = "01 / EFFECT MODE",
                ModeSnow = "SNOW",
                ModeLights = "LIGHTS",
                ModeBoth = "BOTH",
                TabSnowOpts = "SNOW OPTIONS",
                TabLightsOpts = "LIGHTS OPTIONS",
                SecLightsPalette = "02 / LIGHT COLORS",
                PalClassic = "CLASSIC",
                PalWarm = "WARM",
                PalIcy = "ICY",
                PalNeon = "NEON",
                SecLightsAnim = "03 / LIGHT ANIMATION",
                AnimTwinkle = "TWINKLE",
                AnimWave = "WAVE",
                AnimAlt = "ALTERNATE",
                AnimSteady = "STEADY",
                SecLightsGlow = "04 / LIGHT BRIGHTNESS",
                SecLightsDensity = "05 / BULB DENSITY",
                SecLightsSpeed = "06 / ANIMATION SPEED",
                SecPlacement = "02 / SNOW PLACEMENT",
                HintInTaskbar = "INSIDE TASKBAR",
                HintOnTaskbar = "ON TOP EDGE",
                PlaceIn = "IN TASKBAR",
                PlaceOn = "ON TASKBAR",
                SecStyle = "03 / SNOW STYLE",
                StyleSoft = "SOFT",
                StylePixel = "PIXEL",
                StyleCrystal = "CRYSTAL",
                StylePowder = "POWDER",
                SecIntensity = "04 / SNOWFALL INTENSITY",
                IntLight = "LIGHT",
                IntNormal = "NORMAL",
                IntHeavy = "HEAVY",
                IntBlizzard = "BLIZZARD",
                SecDrift = "05 / DRIFT THICKNESS",
                OffTag = "OFF",
                SecFallHeight = "06 / FALL HEIGHT",
                FallAuto = "AUTO [BAR]",
                FallFull = "FULL SCREEN",
                SecFrost = "07 / TASKBAR FROST",
                SecFps = "08 / SMOOTHNESS (FPS)",
                FpsEco = "ECO",
                FpsBalanced = "BALANCED",
                FpsSmooth = "SMOOTH",
                SecOptions = "09 / SYSTEM OPTIONS",
                OptBreeze = "Cursor breeze",
                OptFullscreen = "Fullscreen pause",
                OptMultiMon = "All monitors",
                OptEcoBattery = "Eco 20 FPS battery",
                OptStartup = "Start with Windows",
                BtnClear = "CLEAR DRIFTS",
                BtnPause = "PAUSE",
                BtnResume = "RESUME",
                BtnClose = "CLOSE",
                TrayTipActive = "TaskbarSnow - Click for settings",
                TrayTipPaused = "TaskbarSnow (Paused) - Click for settings",
                TraySettings = "Settings...",
                TrayMode = "Effect mode",
                TrayPlacement = "Snow placement",
                TrayStyle = "Snow style",
                TrayLanguage = "Language",
                TrayExit = "Exit TaskbarSnow"
            };

            // 2: Russian (RU)
            arr[(int)AppLanguage.Ru] = new LangStrings
            {
                Code = "ru",
                NativeName = "РУССКИЙ",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // НАСТРОЙКИ",
                HeaderTitle = "TASKBARSNOW // КОНФИГУРАЦИЯ",
                SecLanguage = "00 / ЯЗЫК",
                SecMode = "01 / РЕЖИМ ЭФФЕКТА",
                ModeSnow = "СНЕГ",
                ModeLights = "ГИРЛЯНДА",
                ModeBoth = "ОБА",
                TabSnowOpts = "ОПЦИИ СНЕГА",
                TabLightsOpts = "ОПЦИИ ГИРЛЯНДЫ",
                SecLightsPalette = "02 / ЦВЕТА ЛАМП",
                PalClassic = "КЛАССИК",
                PalWarm = "ТЁПЛЫЕ",
                PalIcy = "ЛЕДЯНЫЕ",
                PalNeon = "НЕОН",
                SecLightsAnim = "03 / АНИМАЦИЯ ЛАМП",
                AnimTwinkle = "ВСПЫШКИ",
                AnimWave = "ВОЛНА",
                AnimAlt = "ЧЕРЕДОВ.",
                AnimSteady = "РОВНЫЙ",
                SecLightsGlow = "04 / ЯРКОСТЬ СВЕТА",
                SecLightsDensity = "05 / ЧИСЛО ЛАМП",
                SecLightsSpeed = "06 / СКОРОСТЬ АНИМАЦИИ",
                SecPlacement = "02 / РАСПОЛОЖЕНИЕ СНЕГА",
                HintInTaskbar = "ВНУТРИ ПАНЕЛИ",
                HintOnTaskbar = "НА ВЕРХНЕМ КРАЕ",
                PlaceIn = "В ПАНЕЛИ",
                PlaceOn = "НА ПАНЕЛИ",
                SecStyle = "03 / СТИЛЬ СНЕГА",
                StyleSoft = "МЯГКИЙ",
                StylePixel = "ПИКСЕЛЬ",
                StyleCrystal = "КРИСТАЛЛ",
                StylePowder = "ПЫЛЬЦА",
                SecIntensity = "04 / ИНТЕНСИВНОСТЬ",
                IntLight = "ЛЕГКИЙ",
                IntNormal = "ОБЫЧНЫЙ",
                IntHeavy = "СИЛЬНЫЙ",
                IntBlizzard = "МЕТЕЛЬ",
                SecDrift = "05 / ВЫСОТА СУГРОБОВ",
                OffTag = "ВЫКЛ.",
                SecFallHeight = "06 / ВЫСОТА ПАДЕНИЯ",
                FallAuto = "АВТО [ПАНЕЛЬ]",
                FallFull = "ВЕСЬ ЭКРАН",
                SecFrost = "07 / ИНЕЙ НА ПАНЕЛИ",
                SecFps = "08 / ПЛАВНОСТЬ (FPS)",
                FpsEco = "ЭКО",
                FpsBalanced = "БАЛАНС",
                FpsSmooth = "ПЛАВНО",
                SecOptions = "09 / СИСТЕМНЫЕ ОПЦИИ",
                OptBreeze = "Ветер от курсора",
                OptFullscreen = "Пауза в полноэкр.",
                OptMultiMon = "Все мониторы",
                OptEcoBattery = "Эко 20 FPS батарея",
                OptStartup = "Запуск с Windows",
                BtnClear = "УБРАТЬ СУГРОБЫ",
                BtnPause = "ПАУЗА",
                BtnResume = "ПРОДОЛЖИТЬ",
                BtnClose = "ЗАКРЫТЬ",
                TrayTipActive = "TaskbarSnow - Нажмите для настроек",
                TrayTipPaused = "TaskbarSnow (Пауза) - Нажмите для настроек",
                TraySettings = "Настройки...",
                TrayMode = "Режим эффекта",
                TrayPlacement = "Расположение снега",
                TrayStyle = "Стиль снега",
                TrayLanguage = "Язык / Language",
                TrayExit = "Выйти из TaskbarSnow"
            };

            // 3: Ukrainian (UK)
            arr[(int)AppLanguage.Uk] = new LangStrings
            {
                Code = "uk",
                NativeName = "УКРАЇНСЬКА",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // НАЛАШТУВАННЯ",
                HeaderTitle = "TASKBARSNOW // КОНФІГУРАЦІЯ",
                SecLanguage = "00 / МОВА",
                SecMode = "01 / РЕЖИМ ЕФЕКТУ",
                ModeSnow = "СНІГ",
                ModeLights = "ГІРЛЯНДА",
                ModeBoth = "ОБИДВА",
                TabSnowOpts = "ОПЦІЇ СНІГУ",
                TabLightsOpts = "ОПЦІЇ ГІРЛЯНДИ",
                SecLightsPalette = "02 / КОЛЬОРИ ЛАМП",
                PalClassic = "КЛАСИК",
                PalWarm = "ТЕПЛІ",
                PalIcy = "КРИЖАНІ",
                PalNeon = "НЕОН",
                SecLightsAnim = "03 / АНІМАЦІЯ ЛАМП",
                AnimTwinkle = "СПАЛАХИ",
                AnimWave = "ХВИЛЯ",
                AnimAlt = "ПО ЧЕРЗІ",
                AnimSteady = "РІВНИЙ",
                SecLightsGlow = "04 / ЯСКРАВІСТЬ СВІТЛА",
                SecLightsDensity = "05 / КІЛЬКІСТЬ ЛАМП",
                SecLightsSpeed = "06 / ШВИДКІСТЬ АНІМАЦІЇ",
                SecPlacement = "02 / РОЗТАШУВАННЯ СНІГУ",
                HintInTaskbar = "ВСЕРЕДИНІ ПАНЕЛІ",
                HintOnTaskbar = "НА ВЕРХНЬОМУ КРАЇ",
                PlaceIn = "У ПАНЕЛІ",
                PlaceOn = "НА ПАНЕЛІ",
                SecStyle = "03 / СТИЛЬ СНІГУ",
                StyleSoft = "М'ЯКИЙ",
                StylePixel = "ПІКСЕЛЬ",
                StyleCrystal = "КРИСТАЛ",
                StylePowder = "ПИЛОК",
                SecIntensity = "04 / ІНТЕНСИВНІСТЬ",
                IntLight = "ЛЕГКИЙ",
                IntNormal = "ЗВИЧАЙНИЙ",
                IntHeavy = "ГУСТИЙ",
                IntBlizzard = "ХУРТОВИНА",
                SecDrift = "05 / ВИСОТА ЗАМЕТІВ",
                OffTag = "ВИМК.",
                SecFallHeight = "06 / ВИСОТА ПАДІННЯ",
                FallAuto = "АВТО [ПАНЕЛЬ]",
                FallFull = "ВЕСЬ ЕКРАН",
                SecFrost = "07 / МОРОЗ НА ПАНЕЛІ",
                SecFps = "08 / ПЛАВНІСТЬ (FPS)",
                FpsEco = "ЕКО",
                FpsBalanced = "БАЛАНС",
                FpsSmooth = "ПЛАВНО",
                SecOptions = "09 / СИСТЕМНІ ОПЦІЇ",
                OptBreeze = "Подих курсора",
                OptFullscreen = "Пауза повний екран",
                OptMultiMon = "Усі монітори",
                OptEcoBattery = "Еко 20 FPS батарея",
                OptStartup = "Запуск із Windows",
                BtnClear = "ОЧИСТИТИ ЗАМЕТИ",
                BtnPause = "ПАУЗА",
                BtnResume = "ПРОДОВЖИТИ",
                BtnClose = "ЗАКРИТИ",
                TrayTipActive = "TaskbarSnow - Натисніть для налаштувань",
                TrayTipPaused = "TaskbarSnow (Пауза) - Налаштування",
                TraySettings = "Налаштування...",
                TrayMode = "Режим ефекту",
                TrayPlacement = "Розташування снігу",
                TrayStyle = "Стиль снігу",
                TrayLanguage = "Мова / Language",
                TrayExit = "Вийти з TaskbarSnow"
            };

            // 4: German (DE)
            arr[(int)AppLanguage.De] = new LangStrings
            {
                Code = "de",
                NativeName = "DEUTSCH",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // EINSTELLUNGEN",
                HeaderTitle = "TASKBARSNOW // KONFIGURATION",
                SecLanguage = "00 / SPRACHE",
                SecMode = "01 / EFFEKTMODUS",
                ModeSnow = "SCHNEE",
                ModeLights = "LICHTER",
                ModeBoth = "BEIDE",
                TabSnowOpts = "SCHNEE-OPTIONEN",
                TabLightsOpts = "LICHTER-OPTIONEN",
                SecLightsPalette = "02 / LICHTFARBEN",
                PalClassic = "KLASSIK",
                PalWarm = "WARM",
                PalIcy = "EISIG",
                PalNeon = "NEON",
                SecLightsAnim = "03 / LICHT-ANIMATION",
                AnimTwinkle = "FUNKELN",
                AnimWave = "WELLE",
                AnimAlt = "WECHSEL",
                AnimSteady = "STETIG",
                SecLightsGlow = "04 / LEUCHTKRAFT",
                SecLightsDensity = "05 / LAMPENDICHTE",
                SecLightsSpeed = "06 / TEMPO",
                SecPlacement = "02 / POSITION DES SCHNEES",
                HintInTaskbar = "IN DER TASKLEISTE",
                HintOnTaskbar = "AUF DER OBERKANTE",
                PlaceIn = "IN LEISTE",
                PlaceOn = "AUF LEISTE",
                SecStyle = "03 / SCHNEESTIL",
                StyleSoft = "WEICH",
                StylePixel = "PIXEL",
                StyleCrystal = "KRISTALL",
                StylePowder = "PULVER",
                SecIntensity = "04 / SCHNEEFALLSTÄRKE",
                IntLight = "LEICHT",
                IntNormal = "NORMAL",
                IntHeavy = "STARK",
                IntBlizzard = "STURM",
                SecDrift = "05 / SCHNEEWEHEN-DICKE",
                OffTag = "AUS",
                SecFallHeight = "06 / FALLHÖHE",
                FallAuto = "AUTO [LEISTE]",
                FallFull = "VOLLBILD",
                SecFrost = "07 / TASKLEISTEN-FROST",
                SecFps = "08 / FLÜSSIGKEIT (FPS)",
                FpsEco = "ECO",
                FpsBalanced = "STANDARD",
                FpsSmooth = "FLÜSSIG",
                SecOptions = "09 / SYSTEMOPTIONEN",
                OptBreeze = "Maus-Windhauch",
                OptFullscreen = "Vollbild-Pause",
                OptMultiMon = "Alle Monitore",
                OptEcoBattery = "Eco 20 FPS Akku",
                OptStartup = "Mit Windows starten",
                BtnClear = "SCHNEE LEEREN",
                BtnPause = "PAUSE",
                BtnResume = "FORTSETZEN",
                BtnClose = "SCHLIESSEN",
                TrayTipActive = "TaskbarSnow - Klick für Einstellungen",
                TrayTipPaused = "TaskbarSnow (Pausiert) - Einstellungen",
                TraySettings = "Einstellungen...",
                TrayMode = "Effektmodus",
                TrayPlacement = "Schnee-Position",
                TrayStyle = "Schneestil",
                TrayLanguage = "Sprache / Language",
                TrayExit = "TaskbarSnow beenden"
            };

            // 5: French (FR)
            arr[(int)AppLanguage.Fr] = new LangStrings
            {
                Code = "fr",
                NativeName = "FRANÇAIS",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // PARAMÈTRES",
                HeaderTitle = "TASKBARSNOW // CONFIGURATION",
                SecLanguage = "00 / LANGUE",
                SecMode = "01 / MODE D'EFFET",
                ModeSnow = "NEIGE",
                ModeLights = "GUIRLANDE",
                ModeBoth = "LES DEUX",
                TabSnowOpts = "OPTIONS NEIGE",
                TabLightsOpts = "OPTIONS GUIRLANDE",
                SecLightsPalette = "02 / COULEURS",
                PalClassic = "CLASSIQUE",
                PalWarm = "CHAUD",
                PalIcy = "GLACIAL",
                PalNeon = "NÉON",
                SecLightsAnim = "03 / ANIMATION",
                AnimTwinkle = "SCINTIL.",
                AnimWave = "VAGUE",
                AnimAlt = "ALTERNÉ",
                AnimSteady = "FIXE",
                SecLightsGlow = "04 / LUMINOSITÉ",
                SecLightsDensity = "05 / DENSITÉ AMPOULES",
                SecLightsSpeed = "06 / VITESSE ANIMATION",
                SecPlacement = "02 / POSITION DE LA NEIGE",
                HintInTaskbar = "DANS LA BARRE",
                HintOnTaskbar = "SUR LE BORD HAUT",
                PlaceIn = "DANS BARRE",
                PlaceOn = "SUR BARRE",
                SecStyle = "03 / STYLE DE NEIGE",
                StyleSoft = "DOUX",
                StylePixel = "PIXEL",
                StyleCrystal = "CRISTAL",
                StylePowder = "POUDRE",
                SecIntensity = "04 / INTENSITÉ DES FLOCONS",
                IntLight = "LÉGER",
                IntNormal = "NORMAL",
                IntHeavy = "DENSE",
                IntBlizzard = "BLIZZARD",
                SecDrift = "05 / ÉPAISSEUR DES CONGÈRES",
                OffTag = "DÉSACT.",
                SecFallHeight = "06 / HAUTEUR DE CHUTE",
                FallAuto = "AUTO [BARRE]",
                FallFull = "PLEIN ÉCRAN",
                SecFrost = "07 / GIVRE DE LA BARRE",
                SecFps = "08 / FLUIDITÉ (FPS)",
                FpsEco = "ÉCO",
                FpsBalanced = "ÉQUIL.",
                FpsSmooth = "FLUIDE",
                SecOptions = "09 / OPTIONS SYSTÈME",
                OptBreeze = "Brise du curseur",
                OptFullscreen = "Pause plein écran",
                OptMultiMon = "Tous les écrans",
                OptEcoBattery = "Éco 20 FPS batterie",
                OptStartup = "Lancer avec Windows",
                BtnClear = "EFFACER NEIGE",
                BtnPause = "PAUSE",
                BtnResume = "REPRENDRE",
                BtnClose = "FERMER",
                TrayTipActive = "TaskbarSnow - Cliquer pour paramètres",
                TrayTipPaused = "TaskbarSnow (En pause) - Paramètres",
                TraySettings = "Paramètres...",
                TrayMode = "Mode d'effet",
                TrayPlacement = "Position de la neige",
                TrayStyle = "Style de neige",
                TrayLanguage = "Langue / Language",
                TrayExit = "Quitter TaskbarSnow"
            };

            // 6: Spanish (ES)
            arr[(int)AppLanguage.Es] = new LangStrings
            {
                Code = "es",
                NativeName = "ESPAÑOL",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // AJUSTES",
                HeaderTitle = "TASKBARSNOW // CONFIGURACIÓN",
                SecLanguage = "00 / IDIOMA",
                SecMode = "01 / MODO DE EFECTO",
                ModeSnow = "NIEVE",
                ModeLights = "LUCES",
                ModeBoth = "AMBOS",
                TabSnowOpts = "OPCIONES NIEVE",
                TabLightsOpts = "OPCIONES LUCES",
                SecLightsPalette = "02 / COLORES DE LUCES",
                PalClassic = "CLÁSICO",
                PalWarm = "CÁLIDO",
                PalIcy = "HELADO",
                PalNeon = "NEÓN",
                SecLightsAnim = "03 / ANIMACIÓN DE LUCES",
                AnimTwinkle = "DESTELLO",
                AnimWave = "OLA",
                AnimAlt = "ALTERNO",
                AnimSteady = "FIJO",
                SecLightsGlow = "04 / POTENCIA DE LUZ",
                SecLightsDensity = "05 / DENSIDAD BOMBILLAS",
                SecLightsSpeed = "06 / VELOCIDAD",
                SecPlacement = "02 / POSICIÓN DE LA NIEVE",
                HintInTaskbar = "DENTRO DE LA BARRA",
                HintOnTaskbar = "SOBRE EL BORDE",
                PlaceIn = "EN LA BARRA",
                PlaceOn = "SOBRE BARRA",
                SecStyle = "03 / ESTILO DE NIEVE",
                StyleSoft = "SUAVE",
                StylePixel = "PÍXEL",
                StyleCrystal = "CRISTAL",
                StylePowder = "POLVO",
                SecIntensity = "04 / INTENSIDAD DE NIEVE",
                IntLight = "SUAVE",
                IntNormal = "NORMAL",
                IntHeavy = "DENSA",
                IntBlizzard = "VENTISCA",
                SecDrift = "05 / GROSOR DE MONTONES",
                OffTag = "NO",
                SecFallHeight = "06 / ALTURA DE CAÍDA",
                FallAuto = "AUTO [BARRA]",
                FallFull = "PANT. COMPL.",
                SecFrost = "07 / ESCARCHA EN BARRA",
                SecFps = "08 / FLUIDEZ (FPS)",
                FpsEco = "ECO",
                FpsBalanced = "EQUIL.",
                FpsSmooth = "FLUIDO",
                SecOptions = "09 / OPCIONES DEL SISTEMA",
                OptBreeze = "Brisa del cursor",
                OptFullscreen = "Pausa pant. compl.",
                OptMultiMon = "Todos los monitores",
                OptEcoBattery = "Eco 20 FPS batería",
                OptStartup = "Iniciar con Windows",
                BtnClear = "LIMPIAR NIEVE",
                BtnPause = "PAUSA",
                BtnResume = "REANUDAR",
                BtnClose = "CERRAR",
                TrayTipActive = "TaskbarSnow - Clic para ajustes",
                TrayTipPaused = "TaskbarSnow (Pausado) - Ajustes",
                TraySettings = "Ajustes...",
                TrayMode = "Modo de efecto",
                TrayPlacement = "Posición de nieve",
                TrayStyle = "Estilo de nieve",
                TrayLanguage = "Idioma / Language",
                TrayExit = "Salir de TaskbarSnow"
            };

            // 7: Portuguese (PT)
            arr[(int)AppLanguage.Pt] = new LangStrings
            {
                Code = "pt",
                NativeName = "PORTUGUÊS",
                FontFace = "Consolas",
                FontAdjust = 0,
                WindowTitle = "TASKBARSNOW // DEFINIÇÕES",
                HeaderTitle = "TASKBARSNOW // CONFIGURAÇÃO",
                SecLanguage = "00 / IDIOMA",
                SecMode = "01 / MODO DE EFEITO",
                ModeSnow = "NEVE",
                ModeLights = "LUZES",
                ModeBoth = "AMBOS",
                TabSnowOpts = "OPÇÕES NEVE",
                TabLightsOpts = "OPÇÕES LUZES",
                SecLightsPalette = "02 / CORES DAS LUZES",
                PalClassic = "CLÁSSICO",
                PalWarm = "QUENTE",
                PalIcy = "GELADO",
                PalNeon = "NEON",
                SecLightsAnim = "03 / ANIMAÇÃO DAS LUZES",
                AnimTwinkle = "BRILHO",
                AnimWave = "ONDA",
                AnimAlt = "ALTERN.",
                AnimSteady = "FIXO",
                SecLightsGlow = "04 / INTENSIDADE DA LUZ",
                SecLightsDensity = "05 / DENSIDADE LÂMPADAS",
                SecLightsSpeed = "06 / VELOCIDADE",
                SecPlacement = "02 / POSIÇÃO DA NEVE",
                HintInTaskbar = "DENTRO DA BARRA",
                HintOnTaskbar = "NA BORDA SUPERIOR",
                PlaceIn = "NA BARRA",
                PlaceOn = "SOBRE BARRA",
                SecStyle = "03 / ESTILO DA NEVE",
                StyleSoft = "SUAVE",
                StylePixel = "PIXEL",
                StyleCrystal = "CRISTAL",
                StylePowder = "PÓ",
                SecIntensity = "04 / INTENSIDADE DA NEVE",
                IntLight = "LEVE",
                IntNormal = "NORMAL",
                IntHeavy = "FORTE",
                IntBlizzard = "NEVASCA",
                SecDrift = "05 / ESPESSURA DOS MONTES",
                OffTag = "DESL.",
                SecFallHeight = "06 / ALTURA DE QUEDA",
                FallAuto = "AUTO [BARRA]",
                FallFull = "TELA CHEIA",
                SecFrost = "07 / GEADA NA BARRA",
                SecFps = "08 / FLUIDEZ (FPS)",
                FpsEco = "ECO",
                FpsBalanced = "EQUIL.",
                FpsSmooth = "FLUIDO",
                SecOptions = "09 / OPÇÕES DO SISTEMA",
                OptBreeze = "Brisa do cursor",
                OptFullscreen = "Pausa tela cheia",
                OptMultiMon = "Todos os monitores",
                OptEcoBattery = "Eco 20 FPS bateria",
                OptStartup = "Iniciar com Windows",
                BtnClear = "LIMPAR NEVE",
                BtnPause = "PAUSAR",
                BtnResume = "RETOMAR",
                BtnClose = "FECHAR",
                TrayTipActive = "TaskbarSnow - Clique para ajustes",
                TrayTipPaused = "TaskbarSnow (Pausado) - Ajustes",
                TraySettings = "Definições...",
                TrayMode = "Modo de efeito",
                TrayPlacement = "Posição da neve",
                TrayStyle = "Estilo da neve",
                TrayLanguage = "Idioma / Language",
                TrayExit = "Sair do TaskbarSnow"
            };

            // 8: Chinese Simplified (ZH-CN)
            arr[(int)AppLanguage.ZhCn] = new LangStrings
            {
                Code = "zh-CN",
                NativeName = "简体中文",
                FontFace = "Microsoft YaHei UI",
                FontAdjust = 1,
                WindowTitle = "TASKBARSNOW // 设置",
                HeaderTitle = "TASKBARSNOW // 系统配置",
                SecLanguage = "00 / 语言",
                SecMode = "01 / 效果模式",
                ModeSnow = "下雪",
                ModeLights = "彩灯",
                ModeBoth = "两者",
                TabSnowOpts = "降雪选项",
                TabLightsOpts = "彩灯选项",
                SecLightsPalette = "02 / 彩灯配色",
                PalClassic = "经典",
                PalWarm = "暖白",
                PalIcy = "冰蓝",
                PalNeon = "霓虹",
                SecLightsAnim = "03 / 灯光动画",
                AnimTwinkle = "闪烁",
                AnimWave = "波浪",
                AnimAlt = "交替",
                AnimSteady = "常亮",
                SecLightsGlow = "04 / 发光亮度",
                SecLightsDensity = "05 / 灯泡密度",
                SecLightsSpeed = "06 / 动画速度",
                SecPlacement = "02 / 降雪位置",
                HintInTaskbar = "任务栏内部",
                HintOnTaskbar = "落在任务栏上方",
                PlaceIn = "任务栏内",
                PlaceOn = "任务栏上",
                SecStyle = "03 / 雪花样式",
                StyleSoft = "柔和",
                StylePixel = "像素",
                StyleCrystal = "结晶",
                StylePowder = "细雪",
                SecIntensity = "04 / 降雪强度",
                IntLight = "小雪",
                IntNormal = "中雪",
                IntHeavy = "大雪",
                IntBlizzard = "暴雪",
                SecDrift = "05 / 积雪厚度",
                OffTag = "关闭",
                SecFallHeight = "06 / 飘落高度",
                FallAuto = "自动 [任务栏]",
                FallFull = "全屏高度",
                SecFrost = "07 / 任务栏结霜效果",
                SecFps = "08 / 流畅度 (FPS)",
                FpsEco = "省电",
                FpsBalanced = "均衡",
                FpsSmooth = "流畅",
                SecOptions = "09 / 系统选项",
                OptBreeze = "鼠标微风交互",
                OptFullscreen = "全屏自动暂停",
                OptMultiMon = "支持多显示器",
                OptEcoBattery = "电池省电 20 FPS",
                OptStartup = "随 Windows 开机启动",
                BtnClear = "清除积雪",
                BtnPause = "暂停",
                BtnResume = "继续",
                BtnClose = "关闭",
                TrayTipActive = "TaskbarSnow - 点击打开设置",
                TrayTipPaused = "TaskbarSnow (已暂停) - 点击打开设置",
                TraySettings = "设置...",
                TrayMode = "效果模式",
                TrayPlacement = "降雪位置",
                TrayStyle = "雪花样式",
                TrayLanguage = "语言 / Language",
                TrayExit = "退出 TaskbarSnow"
            };

            // 9: Taiwanese / Traditional Chinese (ZH-TW)
            arr[(int)AppLanguage.ZhTw] = new LangStrings
            {
                Code = "zh-TW",
                NativeName = "繁體中文 (台灣)",
                FontFace = "Microsoft JhengHei UI",
                FontAdjust = 1,
                WindowTitle = "TASKBARSNOW // 設定",
                HeaderTitle = "TASKBARSNOW // 系統設定",
                SecLanguage = "00 / 語言",
                SecMode = "01 / 效果模式",
                ModeSnow = "下雪",
                ModeLights = "彩燈",
                ModeBoth = "兩者",
                TabSnowOpts = "降雪選項",
                TabLightsOpts = "彩燈選項",
                SecLightsPalette = "02 / 彩燈配色",
                PalClassic = "經典",
                PalWarm = "暖白",
                PalIcy = "冰藍",
                PalNeon = "霓虹",
                SecLightsAnim = "03 / 燈光動畫",
                AnimTwinkle = "閃爍",
                AnimWave = "波浪",
                AnimAlt = "交替",
                AnimSteady = "常亮",
                SecLightsGlow = "04 / 發光亮度",
                SecLightsDensity = "05 / 燈泡密度",
                SecLightsSpeed = "06 / 動畫速度",
                SecPlacement = "02 / 降雪位置",
                HintInTaskbar = "工作列內部",
                HintOnTaskbar = "落在工作列上方",
                PlaceIn = "工作列內",
                PlaceOn = "工作列上",
                SecStyle = "03 / 雪花樣式",
                StyleSoft = "柔和",
                StylePixel = "像素",
                StyleCrystal = "結晶",
                StylePowder = "細雪",
                SecIntensity = "04 / 降雪強度",
                IntLight = "小雪",
                IntNormal = "中雪",
                IntHeavy = "大雪",
                IntBlizzard = "暴風雪",
                SecDrift = "05 / 積雪厚度",
                OffTag = "關閉",
                SecFallHeight = "06 / 飄落高度",
                FallAuto = "自動 [工作列]",
                FallFull = "全螢幕高度",
                SecFrost = "07 / 工作列結霜效果",
                SecFps = "08 / 流暢度 (FPS)",
                FpsEco = "省電",
                FpsBalanced = "均衡",
                FpsSmooth = "流暢",
                SecOptions = "09 / 系統選項",
                OptBreeze = "游標微風互動",
                OptFullscreen = "全螢幕自動暫停",
                OptMultiMon = "所有螢幕工作列",
                OptEcoBattery = "電池省電 20 FPS",
                OptStartup = "隨 Windows 自動啟動",
                BtnClear = "清除積雪",
                BtnPause = "暫停",
                BtnResume = "繼續",
                BtnClose = "關閉",
                TrayTipActive = "TaskbarSnow - 點擊開啟設定",
                TrayTipPaused = "TaskbarSnow (已暫停) - 點擊開啟設定",
                TraySettings = "設定...",
                TrayMode = "效果模式",
                TrayPlacement = "降雪位置",
                TrayStyle = "雪花樣式",
                TrayLanguage = "語言 / Language",
                TrayExit = "結束 TaskbarSnow"
            };

            // 10: Japanese (JA)
            arr[(int)AppLanguage.Ja] = new LangStrings
            {
                Code = "ja",
                NativeName = "日本語",
                FontFace = "Yu Gothic UI",
                FontAdjust = 1,
                WindowTitle = "TASKBARSNOW // 設定",
                HeaderTitle = "TASKBARSNOW // 設定パネル",
                SecLanguage = "00 / 言語",
                SecMode = "01 / モード",
                ModeSnow = "雪",
                ModeLights = "ライト",
                ModeBoth = "両方",
                TabSnowOpts = "雪の設定",
                TabLightsOpts = "ライト設定",
                SecLightsPalette = "02 / ライトの色",
                PalClassic = "クラシック",
                PalWarm = "暖色",
                PalIcy = "アイス",
                PalNeon = "ネオン",
                SecLightsAnim = "03 / アニメーション",
                AnimTwinkle = "きらめき",
                AnimWave = "ウェーブ",
                AnimAlt = "交互",
                AnimSteady = "常時点灯",
                SecLightsGlow = "04 / 光の強さ",
                SecLightsDensity = "05 / 電球の密度",
                SecLightsSpeed = "06 / 速度",
                SecPlacement = "02 / 雪の降る位置",
                HintInTaskbar = "タスクバー内部",
                HintOnTaskbar = "タスクバーの上端",
                PlaceIn = "バーの中",
                PlaceOn = "バーの上",
                SecStyle = "03 / 雪のスタイル",
                StyleSoft = "ソフト",
                StylePixel = "ピクセル",
                StyleCrystal = "結晶",
                StylePowder = "粉雪",
                SecIntensity = "04 / 降雪量",
                IntLight = "弱",
                IntNormal = "標準",
                IntHeavy = "強",
                IntBlizzard = "吹雪",
                SecDrift = "05 / 積雪の厚み",
                OffTag = "オフ",
                SecFallHeight = "06 / 降雪の高さ",
                FallAuto = "自動 [バー]",
                FallFull = "全画面",
                SecFrost = "07 / タスクバーの霜効果",
                SecFps = "08 / 滑らかさ (FPS)",
                FpsEco = "省電力",
                FpsBalanced = "標準",
                FpsSmooth = "滑らか",
                SecOptions = "09 / システム設定",
                OptBreeze = "カーソル風効果",
                OptFullscreen = "全画面で一時停止",
                OptMultiMon = "全モニター対応",
                OptEcoBattery = "バッテリー時 20 FPS",
                OptStartup = "Windows 起動時に開始",
                BtnClear = "積雪をクリア",
                BtnPause = "一時停止",
                BtnResume = "再開",
                BtnClose = "閉じる",
                TrayTipActive = "TaskbarSnow - クリックで設定",
                TrayTipPaused = "TaskbarSnow (停止中) - 設定",
                TraySettings = "設定...",
                TrayMode = "モード",
                TrayPlacement = "雪の降る位置",
                TrayStyle = "雪のスタイル",
                TrayLanguage = "言語 / Language",
                TrayExit = "TaskbarSnow を終了"
            };

            // 11: Hindi (HI)
            arr[(int)AppLanguage.Hi] = new LangStrings
            {
                Code = "hi",
                NativeName = "हिन्दी",
                FontFace = "Nirmala UI",
                FontAdjust = 1,
                WindowTitle = "TASKBARSNOW // सेटिंग्स",
                HeaderTitle = "TASKBARSNOW // विन्यास",
                SecLanguage = "00 / भाषा",
                SecMode = "01 / प्रभाव मोड",
                ModeSnow = "बर्फ",
                ModeLights = "लाइट्स",
                ModeBoth = "दोनों",
                TabSnowOpts = "बर्फ विकल्प",
                TabLightsOpts = "लाइट्स विकल्प",
                SecLightsPalette = "02 / लाइट्स के रंग",
                PalClassic = "क्लासिक",
                PalWarm = "वार्म",
                PalIcy = "बर्फीला",
                PalNeon = "नियॉन",
                SecLightsAnim = "03 / लाइट एनीमेशन",
                AnimTwinkle = "चमक",
                AnimWave = "लहर",
                AnimAlt = "बारी-बारी",
                AnimSteady = "स्थिर",
                SecLightsGlow = "04 / रोशनी की चमक",
                SecLightsDensity = "05 / बल्ब घनत्व",
                SecLightsSpeed = "06 / गति",
                SecPlacement = "02 / बर्फ की स्थिति",
                HintInTaskbar = "टास्कबार के अंदर",
                HintOnTaskbar = "टास्कबार के ऊपर",
                PlaceIn = "बार के अंदर",
                PlaceOn = "बार के ऊपर",
                SecStyle = "03 / बर्फ की शैली",
                StyleSoft = "मुलायम",
                StylePixel = "पिक्सेल",
                StyleCrystal = "क्रिस्टल",
                StylePowder = "बारीक",
                SecIntensity = "04 / बर्फबारी की तीव्रता",
                IntLight = "हल्की",
                IntNormal = "सामान्य",
                IntHeavy = "तेज",
                IntBlizzard = "तूफान",
                SecDrift = "05 / बर्फ की परत",
                OffTag = "बंद",
                SecFallHeight = "06 / गिरने की ऊंचाई",
                FallAuto = "ऑटो [बार]",
                FallFull = "पूरी स्क्रीन",
                SecFrost = "07 / टास्कबार फ्रॉस्ट",
                SecFps = "08 / गति और स्मूथनेस (FPS)",
                FpsEco = "इको",
                FpsBalanced = "संतुलित",
                FpsSmooth = "स्मूथ",
                SecOptions = "09 / सिस्टम विकल्प",
                OptBreeze = "माउस हवा प्रभाव",
                OptFullscreen = "फुलस्क्रीन में रोकें",
                OptMultiMon = "सभी मॉनिटर",
                OptEcoBattery = "बैटरी पर 20 FPS",
                OptStartup = "Windows के साथ चलाएं",
                BtnClear = "बर्फ साफ़ करें",
                BtnPause = "रोकें",
                BtnResume = "चलाएं",
                BtnClose = "बंद करें",
                TrayTipActive = "TaskbarSnow - सेटिंग्स के लिए क्लिक करें",
                TrayTipPaused = "TaskbarSnow (रुका हुआ) - सेटिंग्स",
                TraySettings = "सेटिंग्स...",
                TrayMode = "प्रभाव मोड",
                TrayPlacement = "बर्फ की स्थिति",
                TrayStyle = "बर्फ की शैली",
                TrayLanguage = "भाषा / Language",
                TrayExit = "TaskbarSnow बंद करें"
            };

            return arr;
        }
    }
}
