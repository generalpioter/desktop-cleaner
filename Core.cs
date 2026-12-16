// Desktop Cleaner — logic: settings, categories, tidying, history, statistics, schedule, startup.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace DesktopCleaner
{
    // ───────────────────────────── Storage ─────────────────────────────
    public static class Paths
    {
        public static string AppDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopCleaner");
        public static string SettingsFile { get { return Path.Combine(AppDir, "settings.ini"); } }
        public static string CategoriesFile { get { return Path.Combine(AppDir, "categories.ini"); } }
        public static string StatsFile { get { return Path.Combine(AppDir, "stats.ini"); } }
        public static string HistoryDir { get { return Path.Combine(AppDir, "history"); } }
        public static string LegacyLog { get { return Path.Combine(AppDir, "undo.log"); } }
        public static string RulesFile { get { return Path.Combine(AppDir, "rules.ini"); } }

        // Known folders (the real locations, also when moved to OneDrive or another drive).
        public static readonly string Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        public static readonly string Documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        public static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static readonly string Downloads = KnownFolder(new Guid("374DE290-123F-4565-9164-39C4925E467B"), Path.Combine(Profile, "Downloads"));

        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStruct)] Guid id,
            uint flags, IntPtr token, out IntPtr path);

        static string KnownFolder(Guid id, string fallback)
        {
            try
            {
                IntPtr p;
                if (SHGetKnownFolderPath(id, 0, IntPtr.Zero, out p) == 0)
                {
                    var s = System.Runtime.InteropServices.Marshal.PtrToStringUni(p);
                    System.Runtime.InteropServices.Marshal.FreeCoTaskMem(p);
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            catch { }
            return fallback;
        }

        public static bool Same(string a, string b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.TrimEnd('\\'), b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        public static string FriendlyName(string folder)
        {
            if (Same(folder, Desktop)) return L.T("folderDesktop");
            if (Same(folder, Downloads)) return L.T("folderDownloads");
            if (Same(folder, Documents)) return L.T("folderDocuments");
            if (Same(folder, Profile)) return L.T("folderProfile");
            return Path.GetFileName(folder.TrimEnd('\\'));
        }
    }

    public static class Settings
    {
        // Each cleaned folder has its own main-folder name ("Uporządkowany pulpit", "Uporządkowane pobrane", …).
        static readonly Dictionary<string, string> tidyNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static string TidyName { get { return TidyNameFor(Folder); } set { tidyNames[Key(Folder)] = value; } }
        public static readonly HashSet<string> UsedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static string Folder = Paths.Desktop;
        public static readonly List<string> AutoFolders = new List<string> { Paths.Desktop };   // automatic cleaning + watching

        static string Key(string folder) { return (folder ?? "").TrimEnd('\\'); }

        public static string DefaultTidyName(string folder)
        {
            if (Paths.Same(folder, Paths.Desktop)) return L.T("tidyFolder");
            if (Paths.Same(folder, Paths.Downloads)) return L.T("tidyDownloads");
            return L.T("tidyGeneric");
        }

        public static string TidyNameFor(string folder)
        {
            string n;
            return tidyNames.TryGetValue(Key(folder), out n) ? n : DefaultTidyName(folder);
        }

        static string tidyName   // the Desktop's custom name: what older versions and exported files call "TidyName"
        {
            get { string n; return tidyNames.TryGetValue(Key(Paths.Desktop), out n) ? n : null; }
            set { tidyNames[Key(Paths.Desktop)] = value; }
        }
        public static bool KeepShortcuts = true;
        public static bool DateFolders = false;
        public static bool Watch = false;
        public static int OlderThanDays = 0;
        public static string Language = "auto";
        public static string ThemeMode = "auto";           // auto / light / dark
        public static string AutoMode = "off";             // off / daily / weekly
        public static int AutoDay = (int)DayOfWeek.Monday;
        public static TimeSpan AutoTime = new TimeSpan(18, 0, 0);
        public static int AutoOlderThan = 3;
        public static DateTime LastAutoRun = DateTime.MinValue;

        // Options that travel with Export/Import (not machine-specific ones like the folder path).
        static readonly string[] Portable = { "TidyName", "KeepShortcuts", "DateFolders", "OlderThanDays", "Watch",
                                              "AutoMode", "AutoDay", "AutoTime", "AutoOlderThan" };
        public const string ExportMarker = "[DesktopCleaner]";

        static int Clamp(string v, int min, int max, int fallback)
        {
            int n;
            return int.TryParse(v, out n) ? Math.Max(min, Math.Min(max, n)) : fallback;
        }

        static void ApplyKey(string k, string v)
        {
            switch (k)
            {
                case "TidyName": if (IsValidName(v)) tidyName = v; break;
                case "FolderName":   // <folder path>|<main folder name>
                    var fp = v.Split('|');
                    if (fp.Length == 2 && IsValidName(fp[1])) tidyNames[Key(fp[0])] = fp[1].Trim();
                    break;
                case "AutoFolders":
                    AutoFolders.Clear();
                    foreach (var p in v.Split('|')) if (p.Trim().Length > 0 && Directory.Exists(p.Trim())) AutoFolders.Add(p.Trim());
                    if (AutoFolders.Count == 0) AutoFolders.Add(Paths.Desktop);
                    break;
                case "UsedNames": foreach (var n in v.Split('|')) if (n.Trim().Length > 0) UsedNames.Add(n.Trim()); break;
                case "Folder": if (Directory.Exists(v)) Folder = v; break;
                case "KeepShortcuts": KeepShortcuts = v == "1"; break;
                case "DateFolders": DateFolders = v == "1"; break;
                case "Watch": Watch = v == "1"; break;
                case "OlderThanDays": OlderThanDays = Clamp(v, 0, 3650, 0); break;
                case "Language": Language = v; break;
                case "Theme": if (v == "auto" || v == "light" || v == "dark") ThemeMode = v; break;
                case "AutoMode": if (v == "off" || v == "daily" || v == "weekly") AutoMode = v; break;
                case "AutoDay": AutoDay = Clamp(v, 0, 6, AutoDay); break;
                case "AutoTime":
                    TimeSpan t;
                    if (TimeSpan.TryParseExact(v, @"hh\:mm", CultureInfo.InvariantCulture, out t)) AutoTime = t;
                    break;
                case "AutoOlderThan": AutoOlderThan = Clamp(v, 0, 3650, 3); break;
                case "LastAutoRun":
                    DateTime d;
                    if (DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d)) LastAutoRun = d;
                    break;
            }
        }

        static IEnumerable<KeyValuePair<string, string>> ReadPairs(IEnumerable<string> lines)
        {
            foreach (var line in lines)
            {
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                yield return new KeyValuePair<string, string>(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim());
            }
        }

        public static void Load()
        {
            foreach (var key in new[] { "tidyFolder", "tidyDownloads", "tidyGeneric" }) foreach (var n in L.All(key)) UsedNames.Add(n);
            try
            {
                // Carry over the name saved by the very first version (settings.txt: name, then earlier names).
                var oldFile = Path.Combine(Paths.AppDir, "settings.txt");
                if (!File.Exists(Paths.SettingsFile) && File.Exists(oldFile))
                {
                    var lines = File.ReadAllLines(oldFile, Encoding.UTF8).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                    if (lines.Count > 0 && IsValidName(lines[0]) && !L.All("tidyFolder").Contains(lines[0])) tidyName = lines[0];
                    foreach (var n in lines) UsedNames.Add(n);
                }
            }
            catch { }
            try
            {
                if (File.Exists(Paths.SettingsFile))
                    foreach (var kv in ReadPairs(File.ReadAllLines(Paths.SettingsFile, Encoding.UTF8))) ApplyKey(kv.Key, kv.Value);
            }
            catch { }
            if (AutoMode != "off" && LastAutoRun == DateTime.MinValue) LastAutoRun = DateTime.Now;
            L.Set(Language);
        }

        static List<string> PortableLines()
        {
            var lines = new List<string>();
            if (tidyName != null) lines.Add("TidyName=" + tidyName);
            lines.Add("KeepShortcuts=" + (KeepShortcuts ? "1" : "0"));
            lines.Add("DateFolders=" + (DateFolders ? "1" : "0"));
            lines.Add("OlderThanDays=" + OlderThanDays);
            lines.Add("Watch=" + (Watch ? "1" : "0"));
            lines.Add("AutoMode=" + AutoMode);
            lines.Add("AutoDay=" + AutoDay);
            lines.Add("AutoTime=" + AutoTime.ToString(@"hh\:mm"));
            lines.Add("AutoOlderThan=" + AutoOlderThan);
            return lines;
        }

        public static void Save()
        {
            try
            {
                foreach (var n in tidyNames.Values) UsedNames.Add(n);
                Directory.CreateDirectory(Paths.AppDir);
                var lines = PortableLines();
                lines.Add("UsedNames=" + string.Join("|", UsedNames));
                lines.Add("Folder=" + Folder);
                lines.Add("AutoFolders=" + string.Join("|", AutoFolders));
                foreach (var kv in tidyNames)
                    if (!Paths.Same(kv.Key, Paths.Desktop)) lines.Add("FolderName=" + kv.Key + "|" + kv.Value);
                lines.Add("Language=" + Language);
                lines.Add("Theme=" + ThemeMode);
                lines.Add("LastAutoRun=" + LastAutoRun.ToString("o", CultureInfo.InvariantCulture));
                File.WriteAllLines(Paths.SettingsFile, lines, Encoding.UTF8);
            }
            catch { }
        }

        public static void Export(string path)
        {
            var lines = new List<string> { ExportMarker };
            lines.AddRange(PortableLines());
            lines.AddRange(Categories.List.Select(c => "Category=" + Categories.Format(c)));
            lines.AddRange(Rules.List.Select(r => "Rule=" + Rules.Format(r)));
            File.WriteAllLines(path, lines, Encoding.UTF8);
        }

        public static bool IsExportFile(string path)
        {
            try { return File.ReadLines(path, Encoding.UTF8).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) == ExportMarker; }
            catch { return false; }
        }

        public static bool Import(string path)
        {
            if (!IsExportFile(path)) return false;
            var cats = new List<Category>();
            var rules = new List<Rule>();
            foreach (var kv in ReadPairs(File.ReadAllLines(path, Encoding.UTF8)))
            {
                if (kv.Key == "Category") { var c = Categories.Parse(kv.Value); if (c != null) cats.Add(c); }
                else if (kv.Key == "Rule") { var r = Rules.Parse(kv.Value); if (r != null) rules.Add(r); }
                else if (Portable.Contains(kv.Key)) ApplyKey(kv.Key, kv.Value);
            }
            if (cats.Count > 0) Categories.List = cats;
            if (rules.Count > 0) { Rules.List = rules; Rules.Save(); }
            LastAutoRun = DateTime.Now;   // don't fire an imported schedule straight away
            Save();
            Categories.Save();
            return true;
        }

        public static List<string> SkipNames()
        {
            return SkipNamesFor(Folder);
        }

        public static List<string> SkipNamesFor(string folder)
        {
            var l = new List<string>(UsedNames);
            l.Add(TidyNameFor(folder));
            return l;
        }

        public static bool IsValidName(string name)
        {
            if (name == null) return false;
            name = name.Trim();
            if (name.Length == 0 || name.Length > 100 || name == "." || name == "..") return false;
            if (name.EndsWith(".")) return false;
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            var reserved = new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "LPT1", "LPT2", "LPT3" };
            return !reserved.Contains(name.ToUpperInvariant());
        }
    }

    // ───────────────────────────── Categories ─────────────────────────────
    public class Category
    {
        public string Key;          // built-in category key (translated name), or null
        public string CustomName;   // the user's own name, or null
        public List<string> Exts = new List<string>();
        public string Name { get { return CustomName ?? (Key != null ? L.T(Key) : "?"); } }
    }

    public static class Categories
    {
        public static List<Category> List = Defaults();

        public static List<Category> Defaults()
        {
            return new List<Category>
            {
                Make("Images", ".jpg .jpeg .png .gif .bmp .webp .heic .tif .tiff .svg .ico .raw .psd"),
                Make("Documents", ".pdf .doc .docx .odt .rtf .txt .md .xls .xlsx .ods .csv .ppt .pptx .odp .epub"),
                Make("Videos", ".mp4 .mkv .avi .mov .wmv .webm .flv .m4v"),
                Make("Music", ".mp3 .wav .flac .ogg .m4a .aac .wma"),
                Make("Archives", ".zip .rar .7z .tar .gz .bz2 .xz .iso"),
                Make("Installers", ".exe .msi .msix .appx .bat .cmd"),
                Make("Code", ".py .js .ts .html .css .json .xml .cs .java .cpp .c .h .ps1 .sh .sql"),
                Make("Shortcuts", ".lnk .url"),
            };
        }

        static Category Make(string key, string exts)
        {
            return new Category { Key = key, Exts = ParseExts(exts) };
        }

        public static List<string> ParseExts(string s)
        {
            return (s ?? "").Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Trim().ToLowerInvariant().TrimStart('*'))
                .Select(e => e.StartsWith(".") ? e : "." + e)
                .Where(e => e.Length > 1)
                .Distinct().ToList();
        }

        public static string NameFor(string path, bool isDir)
        {
            var byRule = Rules.Match(Path.GetFileName(path));   // rules by name come first
            if (byRule != null) return byRule;
            if (isDir) return L.T("Folders");
            var ext = Path.GetExtension(path).ToLowerInvariant();
            foreach (var c in List)
                if (c.Exts.Contains(ext)) return c.Name;
            return L.T("Other");
        }

        public static string Format(Category c)
        {
            return (c.Key ?? "") + "|" + (c.CustomName ?? "") + "|" + string.Join(" ", c.Exts);
        }

        public static Category Parse(string line)
        {
            var p = line.Split('|');
            if (p.Length != 3) return null;
            var c = new Category
            {
                Key = p[0].Length > 0 ? p[0] : null,
                CustomName = p[1].Length > 0 ? p[1] : null,
                Exts = ParseExts(p[2])
            };
            if (c.Key == null && c.CustomName == null) return null;
            if (c.CustomName != null && !Settings.IsValidName(c.CustomName)) return null;
            return c;
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(Paths.CategoriesFile)) return;
                var list = File.ReadAllLines(Paths.CategoriesFile, Encoding.UTF8).Select(Parse).Where(c => c != null).ToList();
                if (list.Count > 0) List = list;
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.AppDir);
                File.WriteAllLines(Paths.CategoriesFile, List.Select(Format), Encoding.UTF8);
            }
            catch { }
        }
    }

    // ───────────────────────────── Rules by name ─────────────────────────────
    public class Rule
    {
        public List<string> Words = new List<string>();   // any of these in the name → match
        public string Target;                            // e.g. "Dokumenty\Faktury"
    }

    public static class Rules
    {
        static List<Rule> list;   // null = built-in examples (in the current language)

        public static List<Rule> List
        {
            get { return list ?? Defaults(); }
            set { list = value; }
        }

        public static List<Rule> Defaults()
        {
            return new List<Rule>
            {
                new Rule { Words = ParseWords("faktura;invoice;rachunek;rechnung;facture;factura;рахунок"),
                           Target = L.T("Documents") + "\\" + L.T("invoices") },
                new Rule { Words = ParseWords("zrzut ekranu;screenshot;bildschirmfoto;capture d'écran;captura de pantalla;знімок екрана"),
                           Target = L.T("Images") + "\\" + L.T("screenshots") },
            };
        }

        public static List<string> ParseWords(string s)
        {
            return (s ?? "").Split(';').Select(w => w.Trim()).Where(w => w.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // "Dokumenty / Faktury\" → "Dokumenty\Faktury"; null when it is not a usable relative folder.
        public static string CleanTarget(string t)
        {
            var parts = (t ?? "").Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            if (parts.Count == 0 || parts.Count > 5 || parts.Any(p => !Settings.IsValidName(p))) return null;
            return string.Join("\\", parts);
        }

        static bool Matches(string name, string word)
        {
            if (word.IndexOf('*') >= 0 || word.IndexOf('?') >= 0)
            {
                var rx = "^" + System.Text.RegularExpressions.Regex.Escape(word).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
                return System.Text.RegularExpressions.Regex.IsMatch(name, rx, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }
            return name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string Match(string fileName)
        {
            foreach (var r in List)
                if (r.Target != null && r.Words.Any(w => Matches(fileName, w))) return r.Target;
            return null;
        }

        public static string Format(Rule r) { return string.Join(";", r.Words) + "|" + r.Target; }

        public static Rule Parse(string line)
        {
            var p = line.Split('|');
            if (p.Length != 2) return null;
            var t = CleanTarget(p[1]);
            var w = ParseWords(p[0]);
            return t == null || w.Count == 0 ? null : new Rule { Words = w, Target = t };
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(Paths.RulesFile)) return;
                list = File.ReadAllLines(Paths.RulesFile, Encoding.UTF8).Select(Parse).Where(r => r != null).ToList();
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Paths.AppDir);
                File.WriteAllLines(Paths.RulesFile, List.Select(Format), Encoding.UTF8);
            }
            catch { }
        }
    }

    // ───────────────────────────── Statistics ─────────────────────────────
    public class MonthStats
    {
        public string Month;     // yyyy-MM
        public long TidiedCount, TidiedBytes, RecycledCount, RecycledBytes;
    }

    public static class Stats
    {
        static string Key(DateTime d) { return d.ToString("yyyy-MM", CultureInfo.InvariantCulture); }

        public static List<MonthStats> All()
        {
            var list = new List<MonthStats>();
            try
            {
                if (!File.Exists(Paths.StatsFile)) return list;
                foreach (var line in File.ReadAllLines(Paths.StatsFile, Encoding.UTF8))
                {
                    var p = line.Split('=');
                    if (p.Length != 2) continue;
                    var n = p[1].Split(',').Select(x => { long v; long.TryParse(x, out v); return v; }).ToArray();
                    if (n.Length != 4) continue;
                    list.Add(new MonthStats { Month = p[0], TidiedCount = n[0], TidiedBytes = n[1], RecycledCount = n[2], RecycledBytes = n[3] });
                }
            }
            catch { }
            return list.OrderByDescending(m => m.Month).ToList();
        }

        public static MonthStats Month(DateTime d)
        {
            var k = Key(d);
            return All().FirstOrDefault(m => m.Month == k) ?? new MonthStats { Month = k };
        }

        public static void Add(DateTime when, long tidiedCount, long tidiedBytes, long recycledCount, long recycledBytes)
        {
            try
            {
                var all = All();
                var k = Key(when);
                var m = all.FirstOrDefault(x => x.Month == k);
                if (m == null) { m = new MonthStats { Month = k }; all.Add(m); }
                m.TidiedCount = Math.Max(0, m.TidiedCount + tidiedCount);
                m.TidiedBytes = Math.Max(0, m.TidiedBytes + tidiedBytes);
                m.RecycledCount = Math.Max(0, m.RecycledCount + recycledCount);
                m.RecycledBytes = Math.Max(0, m.RecycledBytes + recycledBytes);
                Directory.CreateDirectory(Paths.AppDir);
                File.WriteAllLines(Paths.StatsFile, all.OrderBy(x => x.Month).Select(x =>
                    x.Month + "=" + x.TidiedCount + "," + x.TidiedBytes + "," + x.RecycledCount + "," + x.RecycledBytes), Encoding.UTF8);
            }
            catch { }
        }
    }

    // ───────────────────────────── Schedule ─────────────────────────────
    public static class Auto
    {
        public static DateTime? Next(DateTime now, string mode, int day, TimeSpan time)
        {
            if (mode == "daily")
            {
                var c = now.Date + time;
                return c > now ? c : c.AddDays(1);
            }
            if (mode == "weekly")
            {
                var c = now.Date.AddDays((day - (int)now.DayOfWeek + 7) % 7) + time;
                return c > now ? c : c.AddDays(7);
            }
            return null;
        }

        public static DateTime? LastScheduled(DateTime now, string mode, int day, TimeSpan time)
        {
            if (mode == "daily")
            {
                var c = now.Date + time;
                return c <= now ? c : c.AddDays(-1);
            }
            if (mode == "weekly")
            {
                var c = now.Date.AddDays(-(((int)now.DayOfWeek - day + 7) % 7)) + time;
                return c <= now ? c : c.AddDays(-7);
            }
            return null;
        }

        // Due when a scheduled moment has passed since the last run (this also catches up after the PC was off).
        public static bool IsDue(DateTime now)
        {
            var last = LastScheduled(now, Settings.AutoMode, Settings.AutoDay, Settings.AutoTime);
            return last.HasValue && last.Value > Settings.LastAutoRun;
        }
    }

    // ───────────────────────────── Start with Windows ─────────────────────────────
    public static class Startup
    {
        public static string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static string ValueName = "DesktopCleaner";
        public static string ExePath = System.Reflection.Assembly.GetExecutingAssembly().Location;

        static string Command { get { return "\"" + ExePath + "\" --tray"; } }

        public static bool IsEnabled()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(KeyPath))
                    return k != null && k.GetValue(ValueName) != null;
            }
            catch { return false; }
        }

        public static void Set(bool on)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                if (on) k.SetValue(ValueName, Command);
                else k.DeleteValue(ValueName, false);
            }
        }

        // If the app file was moved, point the startup entry at its new place.
        public static void Refresh()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(KeyPath))
                {
                    var v = k == null ? null : k.GetValue(ValueName) as string;
                    if (v == null || v == Command) return;
                }
                Set(true);
            }
            catch { }
        }
    }

    // ───────────────────────────── Tidying ─────────────────────────────
    public class Item
    {
        public string FullPath;
        public bool IsDir;
        public string Category;   // folder name it goes to
        public DateTime Modified;
        public long Size;         // -1 = not known yet (folders)
    }

    public class Move
    {
        public string From;
        public string To;
    }

    public class HistoryEntry
    {
        public string File;
        public DateTime When;
        public string Root;
        public int Count;
    }

    public static class Cleaner
    {
        const int MaxHistory = 30;
        static readonly string[] InstallerExts = { ".exe", ".msi", ".msix", ".appx" };
        static readonly string[] ShortcutExts = { ".lnk", ".url" };
        static readonly string[] TempExts = { ".tmp", ".crdownload", ".part", ".partial", ".download", ".opdownload" };
        static readonly string SelfPath = Path.GetFullPath(System.Reflection.Assembly.GetExecutingAssembly().Location);

        public static string LastHistoryFile;

        static bool IsHiddenOrSystem(FileAttributes a)
        {
            return (a & (FileAttributes.Hidden | FileAttributes.System)) != 0;
        }

        static bool IsSelf(string p)
        {
            return string.Equals(Path.GetFullPath(p), SelfPath, StringComparison.OrdinalIgnoreCase);
        }

        // One desktop entry → an Item, or null when it must be left alone.
        public static Item TryItem(string p, ICollection<string> skip, bool keepShortcuts)
        {
            var name = Path.GetFileName(p);
            if (skip.Contains(name) || IsSelf(p) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) return null;
            FileAttributes attr;
            try { attr = File.GetAttributes(p); } catch { return null; }
            if (IsHiddenOrSystem(attr)) return null;
            bool isDir = (attr & FileAttributes.Directory) != 0;
            if (!isDir && keepShortcuts && ShortcutExts.Contains(Path.GetExtension(p).ToLowerInvariant())) return null;
            var it = new Item { FullPath = p, IsDir = isDir, Category = Categories.NameFor(p, isDir) };
            try
            {
                it.Modified = isDir ? Directory.GetLastWriteTime(p) : File.GetLastWriteTime(p);
                it.Size = isDir ? -1 : new FileInfo(p).Length;
            }
            catch { return null; }
            return it;
        }

        public static List<Item> Scan(string folder, ICollection<string> skipNames, bool keepShortcuts, int olderThanDays)
        {
            var list = new List<Item>();
            var cutoff = DateTime.Now.AddDays(-Math.Max(0, olderThanDays));
            var skip = new HashSet<string>(skipNames, StringComparer.OrdinalIgnoreCase);
            foreach (var p in Directory.EnumerateFileSystemEntries(folder))
            {
                var it = TryItem(p, skip, keepShortcuts);
                if (it == null) continue;
                if (olderThanDays > 0 && it.Modified > cutoff) continue;
                list.Add(it);
            }
            return list;
        }

        public static bool IsTempFile(string p)
        {
            var name = Path.GetFileName(p);
            return name.StartsWith("~$") || name.StartsWith(".~") || TempExts.Contains(Path.GetExtension(p).ToLowerInvariant());
        }

        // A file that is still being written (download, copy) can't be opened exclusively yet.
        public static bool IsReady(string p)
        {
            try { using (File.Open(p, FileMode.Open, FileAccess.Read, FileShare.None)) return true; }
            catch { return false; }
        }

        public static bool IsOldInstaller(Item it)
        {
            return !it.IsDir && InstallerExts.Contains(Path.GetExtension(it.FullPath).ToLowerInvariant())
                && it.Modified < DateTime.Now.AddDays(-30);
        }

        public static string Unique(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
            var dir = Path.GetDirectoryName(path);
            var stem = Path.GetFileNameWithoutExtension(path);
            var ext = Path.GetExtension(path);
            for (int n = 2; ; n++)
            {
                var candidate = Path.Combine(dir, stem + " (" + n + ")" + ext);
                if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
            }
        }

        static void MovePath(string from, string to, bool isDir)
        {
            if (isDir) Directory.Move(from, to); else File.Move(from, to);
        }

        static long SizeOf(string p)
        {
            try { return Directory.Exists(p) ? DirSize(p) : new FileInfo(p).Length; }
            catch { return 0; }
        }

        public static string DestFolder(Item it, bool dateFolders)
        {
            return dateFolders ? Path.Combine(it.Category, it.Modified.ToString("yyyy-MM")) : it.Category;
        }

        public static List<Move> Tidy(IEnumerable<Item> items, string folder, string tidyName, bool dateFolders, List<string> errors)
        {
            var moves = new List<Move>();
            long bytes = 0;
            var root = Path.Combine(folder, tidyName);
            foreach (var it in items)
            {
                try
                {
                    if (it.IsDir && it.Size < 0) it.Size = DirSize(it.FullPath);   // for the report and statistics
                    var dest = Path.Combine(root, DestFolder(it, dateFolders));
                    Directory.CreateDirectory(dest);
                    var to = Unique(Path.Combine(dest, Path.GetFileName(it.FullPath)));
                    MovePath(it.FullPath, to, it.IsDir);
                    moves.Add(new Move { From = it.FullPath, To = to });
                    bytes += Math.Max(0, it.Size);
                }
                catch (Exception ex)
                {
                    errors.Add(Path.GetFileName(it.FullPath) + " — " + ex.Message);
                }
            }
            if (moves.Count > 0)
            {
                LastHistoryFile = WriteHistory(root, moves);
                Stats.Add(DateTime.Now, moves.Count, bytes, 0, 0);
            }
            return moves;
        }

        // ── history (multi-level undo) ──
        static string WriteHistory(string root, List<Move> moves, string fileName = null)
        {
            Directory.CreateDirectory(Paths.HistoryDir);
            var file = Path.Combine(Paths.HistoryDir, fileName ?? DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".log");
            var lines = new List<string> { "#" + root };
            lines.AddRange(moves.Select(m => m.From + "|" + m.To));
            File.WriteAllLines(file, lines, Encoding.UTF8);
            foreach (var old in Directory.GetFiles(Paths.HistoryDir, "*.log").OrderByDescending(f => f).Skip(MaxHistory))
                try { File.Delete(old); } catch { }
            return file;
        }

        public static void MigrateLegacyLog()
        {
            try
            {
                if (!File.Exists(Paths.LegacyLog)) return;
                var moves = ReadMoves(File.ReadAllLines(Paths.LegacyLog, Encoding.UTF8));
                if (moves.Count > 0)
                {
                    var root = Path.GetDirectoryName(Path.GetDirectoryName(moves[0].To));
                    WriteHistory(root, moves, File.GetLastWriteTime(Paths.LegacyLog).ToString("yyyyMMdd-HHmmss-fff") + ".log");
                }
                File.Delete(Paths.LegacyLog);
            }
            catch { }
        }

        static List<Move> ReadMoves(IEnumerable<string> lines)
        {
            var list = new List<Move>();
            foreach (var line in lines)
            {
                if (line.StartsWith("#")) continue;
                var parts = line.Split('|');
                if (parts.Length == 2) list.Add(new Move { From = parts[0], To = parts[1] });
            }
            return list;
        }

        public static List<HistoryEntry> History()
        {
            var result = new List<HistoryEntry>();
            if (!Directory.Exists(Paths.HistoryDir)) return result;
            foreach (var f in Directory.GetFiles(Paths.HistoryDir, "*.log").OrderByDescending(f => f))
            {
                try
                {
                    var lines = File.ReadAllLines(f, Encoding.UTF8);
                    DateTime when;
                    if (!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), "yyyyMMdd-HHmmss-fff",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out when))
                        when = File.GetLastWriteTime(f);
                    var root = lines.Length > 0 && lines[0].StartsWith("#") ? lines[0].Substring(1) : "";
                    var count = ReadMoves(lines).Count;
                    if (count > 0) result.Add(new HistoryEntry { File = f, When = when, Root = root, Count = count });
                }
                catch { }
            }
            return result;
        }

        public static int Undo(HistoryEntry h, List<string> errors)
        {
            var moves = ReadMoves(File.ReadAllLines(h.File, Encoding.UTF8));
            var failed = new List<Move>();
            var touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int ok = 0;
            long bytes = 0;
            for (int i = moves.Count - 1; i >= 0; i--)
            {
                var m = moves[i];
                try
                {
                    bool isDir = Directory.Exists(m.To);
                    if (!isDir && !File.Exists(m.To)) { errors.Add(Path.GetFileName(m.To) + " — " + L.T("notFound")); continue; }
                    long size = SizeOf(m.To);
                    Directory.CreateDirectory(Path.GetDirectoryName(m.From));
                    MovePath(m.To, Unique(m.From), isDir);
                    ok++;
                    bytes += size;
                    // remember the folders the tidy-up created, up to the main folder
                    var d = Path.GetDirectoryName(m.To);
                    while (!string.IsNullOrEmpty(h.Root) && d != null && d.StartsWith(h.Root, StringComparison.OrdinalIgnoreCase))
                    {
                        touched.Add(d);
                        d = Path.GetDirectoryName(d);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(Path.GetFileName(m.To) + " — " + ex.Message);
                    failed.Add(m);
                }
            }
            foreach (var d in touched.OrderByDescending(x => x.Length))
            {
                try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); }
                catch { }
            }
            try
            {
                if (failed.Count == 0) File.Delete(h.File);
                else WriteHistory(h.Root, failed, Path.GetFileName(h.File));
            }
            catch { }
            if (ok > 0) Stats.Add(h.When, -ok, -bytes, 0, 0);
            return ok;
        }

        // ── recycle bin ──
        public static int Recycle(IEnumerable<string> paths, List<string> errors)
        {
            int ok = 0;
            long bytes = 0;
            foreach (var p in paths)
            {
                try
                {
                    long size = SizeOf(p);
                    if (Directory.Exists(p))
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(p,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    else
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    ok++;
                    bytes += size;
                }
                catch (Exception ex)
                {
                    errors.Add(Path.GetFileName(p) + " — " + ex.Message);
                }
            }
            if (ok > 0) Stats.Add(DateTime.Now, 0, 0, ok, bytes);
            return ok;
        }

        // ── sizes ──
        public static long DirSize(string dir)
        {
            long total = 0;
            var stack = new Stack<string>();
            stack.Push(dir);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                try
                {
                    foreach (var f in new DirectoryInfo(d).EnumerateFiles()) total += f.Length;
                    foreach (var s in Directory.EnumerateDirectories(d))
                        if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0) stack.Push(s);
                }
                catch { }
            }
            return total;
        }

        public static string NiceSize(long b)
        {
            if (b < 0) return "…";
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            double v = b; int i = 0;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            return (i == 0 ? v.ToString("0") : v.ToString("0.#")) + " " + u[i];
        }

        // ── duplicates ──
        const int RecallOnDataAccess = 0x400000;   // OneDrive "online-only" file: reading it would download it

        static bool DupCandidate(string f)
        {
            try
            {
                var a = File.GetAttributes(f);
                if (IsHiddenOrSystem(a) || (a & FileAttributes.Offline) != 0 || ((int)a & RecallOnDataAccess) != 0) return false;
                return !IsSelf(f) && !Path.GetFileName(f).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public static List<string> DuplicateCandidates(string folder, ICollection<string> tidyNames)
        {
            var files = new List<string>();
            try { files.AddRange(Directory.EnumerateFiles(folder).Where(DupCandidate)); } catch { }
            foreach (var n in tidyNames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var root = Path.Combine(folder, n);
                if (!Directory.Exists(root)) continue;
                var stack = new Stack<string>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var d = stack.Pop();
                    try
                    {
                        files.AddRange(Directory.EnumerateFiles(d).Where(DupCandidate));
                        foreach (var s in Directory.EnumerateDirectories(d))
                            if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0) stack.Push(s);
                    }
                    catch { }
                }
            }
            return files;
        }

        // ── largest files ──
        public static List<FileInfo> LargestFiles(string root, int top, IProgress<int> progress)
        {
            var found = new List<FileInfo>();
            var stack = new Stack<string>();
            stack.Push(root);
            int seen = 0;
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                try
                {
                    foreach (var f in new DirectoryInfo(d).EnumerateFiles())
                    {
                        if (++seen % 500 == 0 && progress != null) progress.Report(seen);
                        try
                        {
                            var a = f.Attributes;
                            // online-only OneDrive files take no space on this PC; system files are left alone
                            if ((a & (FileAttributes.System | FileAttributes.Offline)) != 0 || ((int)a & RecallOnDataAccess) != 0) continue;
                            if (f.Length >= 1024 * 1024) found.Add(f);
                        }
                        catch { }
                    }
                    foreach (var s in Directory.EnumerateDirectories(d))
                    {
                        var a = File.GetAttributes(s);
                        if ((a & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) == 0 && !IsToolFolder(s)) stack.Push(s);
                    }
                }
                catch { }
            }
            return found.OrderByDescending(f => f.Length).Take(top).ToList();
        }

        // ── empty folders ──
        // Folders with no files anywhere inside (only other empty folders, desktop.ini or thumbs.db).
        // Returns the outermost ones, so a chain of nested empty folders is one entry.
        public static List<string> EmptyFolders(string root) { return EmptyFolders(root, null); }

        public static List<string> EmptyFolders(string root, IProgress<int> progress)
        {
            var result = new List<string>();
            int seen = 0;
            Visit(root, root, result, progress, ref seen);
            return result;
        }

        static readonly Environment.SpecialFolder[] Known =
        {
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyMusic,
            Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.Favorites,
            Environment.SpecialFolder.Templates, Environment.SpecialFolder.UserProfile
        };

        // Folders that programs manage themselves (.git, .gradle, node_modules, …): their insides are left alone,
        // empty folders in them are normal and needed.
        static readonly HashSet<string> ToolFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "node_modules", "node_modules_old", "__pycache__", "venv", "Library", "Temp", "obj", "bin" };

        static bool IsToolFolder(string dir)
        {
            var n = Path.GetFileName(dir.TrimEnd('\\'));
            return n.StartsWith(".") || ToolFolders.Contains(n);
        }

        static bool IsKnownFolder(string dir)
        {
            if (Paths.Same(dir, Paths.Downloads)) return true;
            foreach (var k in Known) if (Paths.Same(dir, Environment.GetFolderPath(k))) return true;
            return false;
        }

        static bool Visit(string dir, string root, List<string> result, IProgress<int> progress, ref int seen)
        {
            var emptyChildren = new List<string>();
            bool empty = true;
            try
            {
                // Windows' own folders (Contacts, Links, Saved Games, …) carry desktop.ini or a read-only/system
                // flag: those always count as "not empty", so they are never offered for removal.
                if ((File.GetAttributes(dir) & (FileAttributes.ReadOnly | FileAttributes.System)) != 0 || IsKnownFolder(dir)) empty = false;
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    if (!Path.GetFileName(f).Equals("thumbs.db", StringComparison.OrdinalIgnoreCase)) empty = false;
                }
                foreach (var s in Directory.EnumerateDirectories(dir))
                {
                    var a = File.GetAttributes(s);
                    if ((a & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0 || IsToolFolder(s)) { empty = false; continue; }
                    if (++seen % 200 == 0 && progress != null) progress.Report(seen);
                    if (Visit(s, root, result, progress, ref seen)) emptyChildren.Add(s); else empty = false;
                }
            }
            catch { return false; }   // can't look inside: treat as not empty, never touch it
            bool isRoot = Paths.Same(dir, root);
            if (!empty || isRoot) result.AddRange(emptyChildren);
            return empty && !isRoot;
        }

        public static List<List<FileInfo>> FindDuplicates(IEnumerable<string> files, IProgress<int> progress)
        {
            var infos = new List<FileInfo>();
            foreach (var f in files)
            {
                try { var fi = new FileInfo(f); if (fi.Exists && fi.Length > 0) infos.Add(fi); } catch { }
            }
            var result = new List<List<FileInfo>>();
            int done = 0;
            using (var sha = SHA256.Create())
            {
                foreach (var g in infos.GroupBy(fi => fi.Length).Where(g => g.Count() > 1))
                {
                    var byHash = new Dictionary<string, List<FileInfo>>();
                    foreach (var fi in g)
                    {
                        string h = null;
                        try { using (var s = fi.OpenRead()) h = Convert.ToBase64String(sha.ComputeHash(s)); }
                        catch { }
                        done++;
                        if (progress != null && done % 5 == 0) progress.Report(done);
                        if (h == null) continue;
                        List<FileInfo> l;
                        if (!byHash.TryGetValue(h, out l)) byHash[h] = l = new List<FileInfo>();
                        l.Add(fi);
                    }
                    foreach (var l in byHash.Values)
                        if (l.Count > 1) result.Add(l.OrderBy(x => x.CreationTime).ThenBy(x => x.FullName.Length).ToList());
                }
            }
            return result.OrderByDescending(l => l[0].Length * (l.Count - 1)).ToList();
        }
    }
}
