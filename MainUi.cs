// Desktop Cleaner — main window, theme (light/dark), tray, desktop watching, new-file popup.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace DesktopCleaner
{
    static class Native
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
    }

    // ───────────────────────────── Light / dark theme ─────────────────────────────
    static class Theme
    {
        public static bool Dark;

        public static void Init()
        {
            Dark = Settings.ThemeMode == "dark" || (Settings.ThemeMode == "auto" && WindowsIsDark());
        }

        static bool WindowsIsDark()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
        public static Color Back { get { return Dark ? C(32, 32, 32) : Color.White; } }
        public static Color Fore { get { return Dark ? C(235, 235, 235) : C(25, 25, 25); } }
        public static Color Field { get { return Dark ? C(43, 43, 43) : Color.White; } }
        public static Color Muted { get { return Dark ? C(165, 165, 165) : C(90, 90, 90); } }
        public static Color ButtonBack { get { return Dark ? C(55, 55, 58) : C(248, 248, 248); } }
        public static Color ButtonBorder { get { return Dark ? C(90, 90, 95) : C(200, 200, 200); } }
        public static Color Border { get { return Dark ? C(70, 70, 70) : C(210, 210, 210); } }
        public static Color HeaderBack { get { return Dark ? C(50, 50, 52) : C(240, 240, 240); } }
        public static Color BannerBack { get { return Dark ? C(66, 50, 18) : C(254, 243, 199); } }
        public static Color Warn { get { return Dark ? C(251, 170, 90) : C(180, 83, 9); } }

        public static void Apply(Control c)
        {
            if (c is Form) { c.BackColor = Back; c.ForeColor = Fore; }
            else if (c is TextBox || c is NumericUpDown || c is ListView) { c.BackColor = Field; c.ForeColor = Fore; }
            else if (c is ComboBox)
            {
                c.BackColor = Field; c.ForeColor = Fore;
                if (Dark) ((ComboBox)c).FlatStyle = FlatStyle.Flat;
            }
            else if (c is DataGridView)
            {
                var g = (DataGridView)c;
                g.BackgroundColor = Field;
                g.GridColor = Border;
                g.DefaultCellStyle.BackColor = Field;
                g.DefaultCellStyle.ForeColor = Fore;
                g.DefaultCellStyle.SelectionBackColor = UI.Accent;
                g.DefaultCellStyle.SelectionForeColor = Color.White;
                if (Dark)
                {
                    g.EnableHeadersVisualStyles = false;
                    g.ColumnHeadersDefaultCellStyle.BackColor = HeaderBack;
                    g.ColumnHeadersDefaultCellStyle.ForeColor = Fore;
                    g.RowHeadersDefaultCellStyle.BackColor = HeaderBack;
                    g.RowHeadersDefaultCellStyle.ForeColor = Fore;
                }
            }
            var lv = c as ListView;
            if (lv != null && Dark && !lv.OwnerDraw)
            {
                // Windows draws list headers dark-on-dark in dark mode, so the headers are drawn here;
                // rows keep the normal drawing.
                lv.OwnerDraw = true;
                lv.DrawColumnHeader += DrawHeader;
                lv.DrawItem += (s, e) => e.DrawDefault = true;
                lv.DrawSubItem += (s, e) => e.DrawDefault = true;
                if (lv.IsHandleCreated) DarkList(lv);
                else lv.HandleCreated += (s, e) => DarkList(lv);
            }
            foreach (Control ch in c.Controls) Apply(ch);
        }

        static void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var back = new SolidBrush(HeaderBack)) e.Graphics.FillRectangle(back, e.Bounds);
            using (var line = new Pen(Border))
            {
                e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + 4, e.Bounds.Right - 1, e.Bounds.Bottom - 5);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            }
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine |
                        (e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left);
            var r = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, r, Fore, flags);
        }

        static void DarkList(ListView lv)
        {
            try
            {
                Native.SetWindowTheme(lv.Handle, "DarkMode_Explorer", null);
                var header = Native.SendMessage(lv.Handle, 0x101F /* LVM_GETHEADER */, IntPtr.Zero, IntPtr.Zero);
                if (header != IntPtr.Zero) Native.SetWindowTheme(header, "DarkMode_ItemsView", null);
            }
            catch { }
        }

        public static void PrepareForm(Form f)
        {
            Apply(f);
            if (!Dark) return;
            EventHandler title = (s, e) =>
            {
                try { int on = 1; Native.DwmSetWindowAttribute(f.Handle, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref on, 4); } catch { }
            };
            if (f.IsHandleCreated) title(f, EventArgs.Empty); else f.HandleCreated += title;
        }

        public static void Menu(ContextMenuStrip m)
        {
            if (!Dark) return;
            m.RenderMode = ToolStripRenderMode.System;
            m.BackColor = Field;
            m.ForeColor = Fore;
        }
    }

    // ───────────────────────────── UI helpers ─────────────────────────────
    static class UI
    {
        // "C:\Users\Anna\AppData\…\Projects\Pulpit": keeps the start and the end of a long path.
        public static string ShortPath(string p, int max)
        {
            if (p == null || p.Length <= max) return p;
            int tail = Math.Min(p.Length - p.LastIndexOf('\\'), max / 2);
            tail = Math.Max(tail, max / 2);
            return p.Substring(0, max - tail - 1) + "…" + p.Substring(p.Length - tail);
        }

        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Font Normal = new Font("Segoe UI", 10f);
        public static readonly Font Bold = new Font("Segoe UI", 10f, FontStyle.Bold);
        static Icon big, small;

        public static Icon AppIcon(bool smallSize)
        {
            if (big == null)
            {
                try
                {
                    var asm = typeof(UI).Assembly;
                    using (var s = asm.GetManifestResourceStream("app.ico")) big = new Icon(s, 32, 32);
                    using (var s = asm.GetManifestResourceStream("app.ico")) small = new Icon(s, 16, 16);
                }
                catch { big = small = SystemIcons.Application; }
            }
            return smallSize ? small : big;
        }

        public static Button Btn(string text, EventHandler onClick, bool primary)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, MinimumSize = new Size(0, 34), Margin = new Padding(0, 0, 8, 6),
                Padding = new Padding(8, 0, 8, 0), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = primary ? Accent : Theme.ButtonBorder;
            b.BackColor = primary ? Accent : Theme.ButtonBack;
            b.ForeColor = primary ? Color.White : Theme.Fore;
            if (primary) b.Font = Bold;
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(0, 8, 6, 0) };
        }

        public static FlowLayoutPanel Row(DockStyle dock)
        {
            return new FlowLayoutPanel
            {
                Dock = dock, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                Padding = new Padding(12, 6, 12, 2)
            };
        }

        public static void SetupDialog(Form f, string title, Size size)
        {
            f.Text = title;
            f.Font = Normal;
            f.Size = size;
            f.MinimumSize = new Size(Math.Min(size.Width, 520), Math.Min(size.Height, 360));
            f.StartPosition = FormStartPosition.CenterParent;
            f.Icon = AppIcon(false);
            f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.Load += (s, e) => Theme.PrepareForm(f);
        }

        public static void ShowResult(IWin32Window owner, string message, List<string> errors)
        {
            if (errors.Count > 0)
                message += "\n\n" + L.F("failed", errors.Count) + "\n" + string.Join("\n", errors.Take(15));
            MessageBox.Show(owner, message, L.T("title"), MessageBoxButtons.OK,
                errors.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        public static string MonthLine()
        {
            var m = Stats.Month(DateTime.Now);
            return L.F("reportMonth", m.TidiedCount, Cleaner.NiceSize(m.TidiedBytes), m.RecycledCount, Cleaner.NiceSize(m.RecycledBytes));
        }
    }

    class Sorter : System.Collections.IComparer
    {
        public int Col = 1;
        public bool Desc;

        static string N(Item i) { return Path.GetFileName(i.FullPath); }

        public int Compare(object a, object b)
        {
            var x = (Item)((ListViewItem)a).Tag;
            var y = (Item)((ListViewItem)b).Tag;
            int r;
            switch (Col)
            {
                case 0: r = string.Compare(N(x), N(y), StringComparison.CurrentCultureIgnoreCase); break;
                case 2: r = x.Modified.CompareTo(y.Modified); break;
                case 3: r = x.Size.CompareTo(y.Size); break;
                default:
                    r = string.Compare(x.Category, y.Category, StringComparison.CurrentCultureIgnoreCase);
                    if (r == 0) r = string.Compare(N(x), N(y), StringComparison.CurrentCultureIgnoreCase);
                    break;
            }
            return Desc ? -r : r;
        }
    }

    // ───────────────────────────── Main window ─────────────────────────────
    public class MainForm : Form
    {
        public static bool RestartRequested;
        public static MainForm Current;

        readonly Label pathLabel = new Label();
        readonly ComboBox langBox = new ComboBox();
        readonly ComboBox themeBox = new ComboBox();
        readonly TextBox nameBox = new TextBox();
        readonly CheckBox dateFolders = new CheckBox();
        readonly CheckBox keepShortcuts = new CheckBox();
        readonly CheckBox watchBox = new CheckBox();
        readonly NumericUpDown olderThan = new NumericUpDown();
        readonly ListView list = new ListView();
        readonly LinkLabel banner = new LinkLabel();
        readonly Label status = new Label();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Sorter sorter = new Sorter();
        readonly Timer comboTimer = new Timer { Interval = 300 };
        readonly Timer autoTimer = new Timer { Interval = 30000 };
        readonly Timer watchTimer = new Timer { Interval = 3000 };
        readonly Dictionary<string, int> pending = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
        ToastForm toast;
        bool startHidden, initialized, loading = true, bulkChecking, balloonShown, closeHintShown, exiting, dialogOpen;
        DateTime watchPausedUntil = DateTime.MinValue;
        int loadGen;
        const long BigFile = 100L * 1024 * 1024;

        public MainForm(bool startHidden)
        {
            this.startHidden = startHidden;
            Current = this;
            Text = L.T("title");
            Font = UI.Normal;
            Size = new Size(1200, 760);
            MinimumSize = new Size(840, 560);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = UI.AppIcon(false);

            // Row 1: folder + "More" menu
            var top = UI.Row(DockStyle.Top);
            top.Padding = new Padding(12, 10, 12, 2);
            top.Controls.Add(UI.Lbl(L.T("folder")));
            pathLabel.AutoSize = false;
            pathLabel.AutoEllipsis = true;
            pathLabel.Size = new Size(500, 26);
            pathLabel.Font = UI.Bold;
            pathLabel.Margin = new Padding(0, 8, 12, 0);
            top.Controls.Add(pathLabel);
            var folderMenu = new ContextMenuStrip();
            foreach (var p in new[] { Paths.Desktop, Paths.Downloads, Paths.Documents })
            {
                var path = p;
                folderMenu.Items.Add(Paths.FriendlyName(path), null, (s, e) => SwitchFolder(path));
            }
            folderMenu.Items.Add(new ToolStripSeparator());
            folderMenu.Items.Add(L.T("folderOther"), null, (s, e) => PickFolder());
            Theme.Menu(folderMenu);
            Button changeBtn = null;
            changeBtn = UI.Btn(L.T("changeMenu"), (s, e) => folderMenu.Show(changeBtn, new Point(0, changeBtn.Height)), false);
            top.Controls.Add(changeBtn);
            top.Controls.Add(UI.Btn(L.T("refresh"), (s, e) => Reload(), false));
            var moreMenu = new ContextMenuStrip();
            moreMenu.Items.Add(L.T("autoMenu"), null, (s, e) => OpenAuto());
            moreMenu.Items.Add(L.T("reportMenu"), null, (s, e) => OpenStats());
            moreMenu.Items.Add(new ToolStripSeparator());
            moreMenu.Items.Add(L.T("bigMenu"), null, (s, e) => OpenTool(new BigFilesForm(Settings.Folder)));
            moreMenu.Items.Add(L.T("emptyMenu"), null, (s, e) => OpenTool(new EmptyFoldersForm(Settings.Folder)));
            moreMenu.Items.Add(new ToolStripSeparator());
            moreMenu.Items.Add(L.T("exportMenu"), null, (s, e) => DoExport());
            moreMenu.Items.Add(L.T("importMenu"), null, (s, e) => DoImport());
            Theme.Menu(moreMenu);
            Button moreBtn = null;
            moreBtn = UI.Btn(L.T("more"), (s, e) => moreMenu.Show(moreBtn, new Point(0, moreBtn.Height)), false);
            moreBtn.Margin = new Padding(20, 0, 8, 6);
            top.Controls.Add(moreBtn);

            // Row 2: main folder name, month folders, categories, watching
            var nameRow = UI.Row(DockStyle.Top);
            nameRow.Controls.Add(UI.Lbl(L.T("folderName")));
            nameBox.Text = Settings.TidyName;
            nameBox.Width = 230;
            nameBox.Margin = new Padding(0, 5, 18, 0);
            nameBox.Leave += (s, e) => ApplyName();
            nameBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ApplyName(); } };
            nameRow.Controls.Add(nameBox);
            dateFolders.Text = L.F("dateFolders", DateTime.Now.ToString("yyyy-MM"));
            dateFolders.AutoSize = true;
            dateFolders.Checked = Settings.DateFolders;
            dateFolders.Margin = new Padding(0, 7, 18, 0);
            dateFolders.CheckedChanged += (s, e) => { if (loading) return; Settings.DateFolders = dateFolders.Checked; Settings.Save(); Reload(); };
            nameRow.Controls.Add(dateFolders);
            nameRow.Controls.Add(UI.Btn(L.T("categories"), (s, e) => OpenCategories(), false));
            nameRow.Controls.Add(UI.Btn(L.T("rules"), (s, e) => OpenRules(), false));
            watchBox.Text = L.T("watch");
            watchBox.AutoSize = true;
            watchBox.Checked = Settings.Watch;
            watchBox.Margin = new Padding(10, 7, 0, 0);
            watchBox.CheckedChanged += (s, e) => { if (loading) return; Settings.Watch = watchBox.Checked; Settings.Save(); StartWatcher(); };
            nameRow.Controls.Add(watchBox);

            // Row 3: filters, language, theme
            var opts = UI.Row(DockStyle.Top);
            keepShortcuts.Text = L.T("keepShortcuts");
            keepShortcuts.Checked = Settings.KeepShortcuts;
            keepShortcuts.AutoSize = true;
            keepShortcuts.Margin = new Padding(0, 7, 24, 6);
            keepShortcuts.CheckedChanged += (s, e) => { if (loading) return; Settings.KeepShortcuts = keepShortcuts.Checked; Settings.Save(); Reload(); };
            opts.Controls.Add(keepShortcuts);
            opts.Controls.Add(UI.Lbl(L.T("olderThan")));
            olderThan.Minimum = 0;
            olderThan.Maximum = 3650;
            olderThan.Width = 70;
            olderThan.Value = Settings.OlderThanDays;
            olderThan.Margin = new Padding(0, 5, 0, 6);
            olderThan.ValueChanged += (s, e) => { if (loading) return; Settings.OlderThanDays = (int)olderThan.Value; Settings.Save(); Reload(); };
            opts.Controls.Add(olderThan);

            var langLbl = UI.Lbl(L.T("language"));
            langLbl.Margin = new Padding(24, 8, 6, 0);
            opts.Controls.Add(langLbl);
            langBox.DropDownStyle = ComboBoxStyle.DropDownList;
            langBox.Width = 140;
            langBox.Margin = new Padding(0, 5, 0, 0);
            langBox.Items.Add(L.T("langAuto"));
            foreach (var n in L.Names) langBox.Items.Add(n);
            int li = Array.IndexOf(L.Codes, Settings.Language);
            langBox.SelectedIndex = li < 0 ? 0 : li + 1;
            opts.Controls.Add(langBox);

            var themeLbl = UI.Lbl(L.T("theme"));
            themeLbl.Margin = new Padding(18, 8, 6, 0);
            opts.Controls.Add(themeLbl);
            themeBox.DropDownStyle = ComboBoxStyle.DropDownList;
            themeBox.Width = 140;
            themeBox.Margin = new Padding(0, 5, 0, 0);
            themeBox.Items.AddRange(new object[] { L.T("themeAuto"), L.T("themeLight"), L.T("themeDark") });
            themeBox.SelectedIndex = Settings.ThemeMode == "light" ? 1 : Settings.ThemeMode == "dark" ? 2 : 0;
            opts.Controls.Add(themeBox);

            // Language and theme are applied a moment after the choice is final (list closed), never from
            // inside the list's own click handling: closing the window there crashed the app.
            comboTimer.Tick += (s, e) => { comboTimer.Stop(); ApplyCombos(); };
            foreach (var cb in new[] { langBox, themeBox })
            {
                var box = cb;
                box.SelectedIndexChanged += (s, e) => { if (!loading && !RestartRequested && !box.DroppedDown) { comboTimer.Stop(); comboTimer.Start(); } };
                box.DropDownClosed += (s, e) => { if (!loading && !RestartRequested) { comboTimer.Stop(); comboTimer.Start(); } };
            }

            // List
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Columns.Add(L.T("colName"), 420);
            list.Columns.Add(L.T("colCat"), 220);
            list.Columns.Add(L.T("colMod"), 160);
            list.Columns.Add(L.T("colSize"), 110, HorizontalAlignment.Right);
            list.ListViewItemSorter = sorter;
            list.ColumnClick += (s, e) =>
            {
                if (sorter.Col == e.Column) sorter.Desc = !sorter.Desc;
                else { sorter.Col = e.Column; sorter.Desc = e.Column >= 2; }
                list.Sort();
            };
            list.ItemChecked += (s, e) => { if (!bulkChecking) UpdateStatus(); };
            list.DoubleClick += (s, e) => OpenSelected();
            var listWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            listWrap.Controls.Add(list);

            // Old-installer hint
            banner.Dock = DockStyle.Bottom;
            banner.Height = 34;
            banner.Padding = new Padding(14, 8, 12, 4);
            banner.BackColor = Theme.BannerBack;
            banner.LinkColor = Theme.Warn;
            banner.ActiveLinkColor = Theme.Warn;
            banner.Visible = false;
            banner.LinkClicked += (s, e) => SelectOldInstallers();

            // Actions
            var actions = UI.Row(DockStyle.Bottom);
            actions.Padding = new Padding(12, 8, 12, 2);
            actions.Controls.Add(UI.Btn(L.T("selAll"), (s, e) => CheckAll(true), false));
            actions.Controls.Add(UI.Btn(L.T("selNone"), (s, e) => CheckAll(false), false));
            actions.Controls.Add(UI.Btn(L.T("tidy"), (s, e) => DoTidy(), true));
            actions.Controls.Add(UI.Btn(L.T("recycle"), (s, e) => DoRecycle(), false));
            actions.Controls.Add(UI.Btn(L.T("history"), (s, e) => OpenHistory(), false));
            actions.Controls.Add(UI.Btn(L.T("duplicates"), (s, e) => OpenDuplicates(), false));
            actions.Controls.Add(UI.Btn(L.T("open"), (s, e) => OpenTidied(), false));

            status.Dock = DockStyle.Bottom;
            status.Height = 30;
            status.Padding = new Padding(14, 4, 12, 4);

            Controls.Add(listWrap);
            Controls.Add(banner);
            Controls.Add(opts);
            Controls.Add(nameRow);
            Controls.Add(top);
            Controls.Add(actions);
            Controls.Add(status);
            Theme.PrepareForm(this);
            status.ForeColor = Theme.Muted;

            // Tray icon
            var menu = new ContextMenuStrip();
            menu.Items.Add(L.T("trayOpen"), null, (s, e) => ShowFromTray());
            menu.Items.Add(L.T("trayTidy"), null, (s, e) => TidyNow(false));
            menu.Items.Add(L.T("autoMenu"), null, (s, e) => { ShowFromTray(); OpenAuto(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("trayExit"), null, (s, e) => { exiting = true; Close(); });
            Theme.Menu(menu);
            tray.Icon = UI.AppIcon(true);
            var tip = L.T("title");
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            tray.BalloonTipClicked += (s, e) => ShowFromTray();
            tray.Visible = true;

            autoTimer.Tick += (s, e) => CheckAuto();
            watchTimer.Tick += (s, e) => ProcessPending();

            Resize += (s, e) =>
            {
                if (WindowState != FormWindowState.Minimized) return;
                Hide();
                if (!balloonShown) { tray.ShowBalloonTip(4000, L.T("title"), L.T("trayStill"), ToolTipIcon.Info); balloonShown = true; }
            };
            FormClosing += (s, e) =>
            {
                if (RestartRequested || exiting || e.CloseReason != CloseReason.UserClosing || !BackgroundActive()) return;
                // Keep working next to the clock while automatic cleaning or watching is on.
                e.Cancel = true;
                Hide();
                if (!closeHintShown) { tray.ShowBalloonTip(6000, L.T("title"), L.T("closeToTray"), ToolTipIcon.Info); closeHintShown = true; }
            };
            FormClosed += (s, e) =>
            {
                comboTimer.Dispose(); autoTimer.Dispose(); watchTimer.Dispose();
                foreach (var w in watchers) w.Dispose();
                if (toast != null && !toast.IsDisposed) toast.Close();
                tray.Visible = false; tray.Dispose();
            };
            Load += (s, e) => Init();
        }

        // Started with --tray (with Windows): stay hidden next to the clock but keep working.
        protected override void SetVisibleCore(bool value)
        {
            if (startHidden)
            {
                startHidden = false;
                if (!IsHandleCreated) CreateHandle();
                Init();
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        void Init()
        {
            if (initialized) return;
            initialized = true;
            loading = false;
            Reload();
            StartWatcher();
            autoTimer.Start();
            BeginInvoke(new Action(CheckAuto));   // catch up a missed scheduled cleaning
        }

        static bool BackgroundActive()
        {
            return Settings.Watch || Settings.AutoMode != "off" || Startup.IsEnabled();
        }

        string TidyName { get { return Settings.TidyName; } }

        void ApplyCombos()
        {
            if (RestartRequested || IsDisposed || langBox.DroppedDown || themeBox.DroppedDown) return;
            var lang = langBox.SelectedIndex <= 0 ? "auto" : L.Codes[langBox.SelectedIndex - 1];
            var theme = themeBox.SelectedIndex == 1 ? "light" : themeBox.SelectedIndex == 2 ? "dark" : "auto";
            if (lang == Settings.Language && theme == Settings.ThemeMode) return;
            Settings.Language = lang;
            Settings.ThemeMode = theme;
            Settings.Save();
            Restart();
        }

        void Restart()
        {
            RestartRequested = true;   // Main() reopens the window with the new language / theme / settings
            Close();
        }

        // ── list ──
        void Reload()
        {
            pathLabel.Text = Paths.FriendlyName(Settings.Folder) + "  —  " + Settings.Folder;
            int gen = ++loadGen;
            List<Item> items;
            try { items = Cleaner.Scan(Settings.Folder, Settings.SkipNames(), Settings.KeepShortcuts, Settings.OlderThanDays); }
            catch (Exception ex)
            {
                items = new List<Item>();
                if (Visible) MessageBox.Show(this, ex.Message, L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            bulkChecking = true;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var it in items) list.Items.Add(MakeRow(it));
            list.EndUpdate();
            bulkChecking = false;
            UpdateBanner();
            UpdateStatus();

            // Folder sizes are worked out in the background so the window stays responsive.
            var dirs = items.Where(i => i.IsDir).Select(i => i.FullPath).ToList();
            if (dirs.Count == 0) return;
            Task.Run(() => dirs.ToDictionary(d => d, d => Cleaner.DirSize(d), StringComparer.OrdinalIgnoreCase))
                .ContinueWith(t =>
                {
                    try { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(() => ApplyDirSizes(gen, t.Result))); }
                    catch { }
                });
        }

        ListViewItem MakeRow(Item it)
        {
            var lvi = new ListViewItem(Path.GetFileName(it.FullPath) + (it.IsDir ? "  (" + L.T("folderItem") + ")" : ""));
            lvi.UseItemStyleForSubItems = false;
            lvi.SubItems.Add(Cleaner.DestFolder(it, Settings.DateFolders));
            lvi.SubItems.Add(it.Modified.ToString("g"));
            lvi.SubItems.Add(Cleaner.NiceSize(it.Size));
            lvi.Tag = it;
            lvi.Checked = true;
            StyleRow(lvi);
            return lvi;
        }

        void StyleRow(ListViewItem lvi)
        {
            var it = (Item)lvi.Tag;
            var color = Cleaner.IsOldInstaller(it) ? Theme.Warn : Theme.Fore;
            foreach (ListViewItem.ListViewSubItem si in lvi.SubItems) { si.ForeColor = color; si.BackColor = Theme.Field; }
            lvi.SubItems[3].Font = it.Size >= BigFile ? UI.Bold : list.Font;
        }

        void ApplyDirSizes(int gen, Dictionary<string, long> sizes)
        {
            if (gen != loadGen) return;
            foreach (ListViewItem lvi in list.Items)
            {
                var it = (Item)lvi.Tag;
                long s;
                if (!sizes.TryGetValue(it.FullPath, out s)) continue;
                it.Size = s;
                lvi.SubItems[3].Text = Cleaner.NiceSize(s);
                StyleRow(lvi);
            }
            if (sorter.Col == 3) list.Sort();
            UpdateStatus();
        }

        List<Item> CheckedItems()
        {
            return list.CheckedItems.Cast<ListViewItem>().Select(i => (Item)i.Tag).ToList();
        }

        void UpdateStatus()
        {
            if (list.Items.Count == 0) { status.Text = L.T("empty"); return; }
            var sel = CheckedItems();
            status.Text = L.F("status", list.Items.Count, sel.Count, Cleaner.NiceSize(sel.Sum(i => Math.Max(0, i.Size))));
        }

        void UpdateBanner()
        {
            var old = list.Items.Cast<ListViewItem>().Select(i => (Item)i.Tag).Where(Cleaner.IsOldInstaller).ToList();
            banner.Visible = old.Count > 0;
            if (old.Count == 0) return;
            banner.Text = L.F("oldInstallers", old.Count, Cleaner.NiceSize(old.Sum(i => i.Size)));
            banner.LinkArea = new LinkArea(0, banner.Text.Length);
        }

        void SetChecks(Func<Item, bool> pick)
        {
            bulkChecking = true;
            list.BeginUpdate();
            foreach (ListViewItem i in list.Items) i.Checked = pick((Item)i.Tag);
            list.EndUpdate();
            bulkChecking = false;
            UpdateStatus();
        }

        void CheckAll(bool on) { SetChecks(i => on); }
        void SelectOldInstallers() { SetChecks(Cleaner.IsOldInstaller); }

        // ── settings ──
        void ApplyName()
        {
            var name = nameBox.Text.Trim();
            if (name.Equals(Settings.TidyName)) { nameBox.Text = name; return; }
            if (!Settings.IsValidName(name))
            {
                MessageBox.Show(this, L.F("badName", name), L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                nameBox.Text = Settings.TidyName;
                return;
            }
            nameBox.Text = name;
            Settings.TidyName = name;
            Settings.Save();
            Reload();
        }

        void PickFolder()
        {
            using (var d = new FolderBrowserDialog { Description = L.T("pick"), SelectedPath = Settings.Folder })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                SwitchFolder(d.SelectedPath);
            }
        }

        // Each folder keeps its own main-folder name ("Uporządkowany pulpit", "Uporządkowane pobrane", …).
        void SwitchFolder(string path)
        {
            if (!Directory.Exists(path)) return;
            Settings.Folder = path;
            Settings.Save();
            nameBox.Text = Settings.TidyName;
            Reload();
        }

        // Dialogs pause desktop watching, so files put back by Undo don't pop up as "new".
        DialogResult ShowDialogPaused(Form f)
        {
            dialogOpen = true;
            try { return f.ShowDialog(this); }
            finally { dialogOpen = false; watchPausedUntil = DateTime.Now.AddSeconds(4); pending.Clear(); }
        }

        // ── actions ──
        void DoTidy()
        {
            var items = CheckedItems();
            if (items.Count == 0) { MessageBox.Show(this, L.T("nothingSel"), L.T("title")); return; }
            var errors = new List<string>();
            Cursor = Cursors.WaitCursor;
            var moves = Cleaner.Tidy(items, Settings.Folder, TidyName, Settings.DateFolders, errors);
            var historyFile = Cleaner.LastHistoryFile;
            Cursor = Cursors.Default;
            Reload();
            if (moves.Count == 0) { UI.ShowResult(this, L.F("done", 0, TidyName), errors); return; }
            var moved = new HashSet<string>(moves.Select(m => m.From), StringComparer.OrdinalIgnoreCase);
            using (var f = new ReportForm(items.Where(i => moved.Contains(i.FullPath)).ToList(), errors, historyFile))
                ShowDialogPaused(f);
            Reload();
        }

        void DoRecycle()
        {
            var items = CheckedItems();
            if (items.Count == 0) { MessageBox.Show(this, L.T("nothingSel"), L.T("title")); return; }
            var size = Cleaner.NiceSize(items.Sum(i => Math.Max(0, i.Size)));
            if (MessageBox.Show(this, L.F("confirmRecycle", items.Count, size), L.T("title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var errors = new List<string>();
            Cursor = Cursors.WaitCursor;
            int n = Cleaner.Recycle(items.Select(i => i.FullPath), errors);
            Cursor = Cursors.Default;
            Reload();
            UI.ShowResult(this, L.F("recycled", n), errors);
        }

        void OpenHistory()
        {
            using (var f = new HistoryForm()) ShowDialogPaused(f);
            Reload();
        }

        void OpenDuplicates()
        {
            var files = Cleaner.DuplicateCandidates(Settings.Folder, Settings.SkipNames());
            using (var f = new DuplicatesForm(files, Settings.Folder)) ShowDialogPaused(f);
            Reload();
        }

        void OpenCategories()
        {
            using (var f = new CategoriesForm())
            {
                if (ShowDialogPaused(f) != DialogResult.OK) return;
                Categories.Save();
                Reload();
            }
        }

        void OpenAuto()
        {
            using (var f = new AutoForm()) ShowDialogPaused(f);
            StartWatcher();   // the watched folders may have changed
        }

        void OpenRules()
        {
            using (var f = new RulesForm())
                if (ShowDialogPaused(f) == DialogResult.OK) Reload();
        }

        void OpenTool(Form f)
        {
            using (f) ShowDialogPaused(f);
            Reload();
        }

        void OpenStats()
        {
            using (var f = new StatsForm()) ShowDialogPaused(f);
        }

        void DoExport()
        {
            using (var d = new SaveFileDialog
            {
                Filter = L.T("settingsFile") + " (*.dcsettings)|*.dcsettings",
                FileName = "DesktopCleaner.dcsettings",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Settings.Export(d.FileName);
                    MessageBox.Show(this, L.F("exported", d.FileName), L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void DoImport()
        {
            using (var d = new OpenFileDialog { Filter = L.T("settingsFile") + " (*.dcsettings)|*.dcsettings|*.*|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!Settings.IsExportFile(d.FileName))
                {
                    MessageBox.Show(this, L.T("importBad"), L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (MessageBox.Show(this, L.T("importConfirm"), L.T("title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                try
                {
                    Settings.Import(d.FileName);
                    MessageBox.Show(this, L.T("imported"), L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Restart();   // rebuild the window with the imported options
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        void OpenTidied()
        {
            var p = Path.Combine(Settings.Folder, TidyName);
            Process.Start("explorer.exe", "\"" + (Directory.Exists(p) ? p : Settings.Folder) + "\"");
        }

        void OpenSelected()
        {
            if (list.SelectedItems.Count == 0) return;
            var it = (Item)list.SelectedItems[0].Tag;
            try { Process.Start(new ProcessStartInfo(it.FullPath) { UseShellExecute = true }); } catch { }
        }

        // ── tray ──
        public void ShowFromTray()
        {
            if (IsDisposed) return;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
            Reload();
        }

        // Tray "Tidy now" and the schedule clean every folder chosen in the automatic-cleaning window.
        void TidyNow(bool automatic)
        {
            int days = automatic ? Settings.AutoOlderThan : Settings.OlderThanDays;
            var lines = new List<string>();
            int failed = 0, total = 0;
            foreach (var folder in Settings.AutoFolders.Where(Directory.Exists).ToList())
            {
                var errors = new List<string>();
                List<Item> items;
                try { items = Cleaner.Scan(folder, Settings.SkipNamesFor(folder), Settings.KeepShortcuts, days); }
                catch (Exception ex) { lines.Add(Paths.FriendlyName(folder) + ": " + ex.Message); failed++; continue; }
                if (items.Count == 0) continue;
                var moves = Cleaner.Tidy(items, folder, Settings.TidyNameFor(folder), Settings.DateFolders, errors);
                total += moves.Count;
                failed += errors.Count;
                lines.Add(L.F("done", moves.Count, Settings.TidyNameFor(folder)));
            }
            if (total == 0 && failed == 0)
            {
                if (!automatic) tray.ShowBalloonTip(4000, L.T("title"), L.T("empty"), ToolTipIcon.Info);
                return;
            }
            var msg = (automatic ? L.T("autoTitle") + ": " : "") + string.Join("\n", lines);
            if (failed > 0) msg += "\n" + L.F("failed", failed);
            if (msg.Length > 250) msg = msg.Substring(0, 250) + "…";
            tray.ShowBalloonTip(6000, L.T("title"), msg, failed > 0 ? ToolTipIcon.Warning : ToolTipIcon.Info);
            if (Visible) Reload();
        }

        // ── automatic cleaning ──
        void CheckAuto()
        {
            if (dialogOpen || IsDisposed || !Auto.IsDue(DateTime.Now)) return;
            Settings.LastAutoRun = DateTime.Now;
            Settings.Save();
            TidyNow(true);
        }

        // ── watching the chosen folders ──
        void StartWatcher()
        {
            foreach (var w in watchers) w.Dispose();
            watchers.Clear();
            pending.Clear();
            if (!Settings.Watch) return;
            foreach (var folder in Settings.AutoFolders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var w = new FileSystemWatcher(folder)
                    {
                        IncludeSubdirectories = false,
                        NotifyFilter = NotifyFilters.FileName,
                        SynchronizingObject = this
                    };
                    w.Created += (s, e) => OnNewEntry(e.FullPath);
                    w.Renamed += (s, e) => { pending.Remove(e.OldFullPath); OnNewEntry(e.FullPath); };
                    w.EnableRaisingEvents = true;
                    watchers.Add(w);
                }
                catch { }
            }
        }

        void OnNewEntry(string path)
        {
            if (dialogOpen || DateTime.Now < watchPausedUntil) return;
            pending[path] = 0;
            watchTimer.Stop();
            watchTimer.Start();   // wait until things settle (downloads, copies, renames)
        }

        void ProcessPending()
        {
            watchTimer.Stop();
            var ready = new List<Item>();
            foreach (var p in pending.Keys.ToList())
            {
                var folder = Path.GetDirectoryName(p);
                var skip = new HashSet<string>(Settings.SkipNamesFor(folder), StringComparer.OrdinalIgnoreCase);
                var it = Cleaner.TryItem(p, skip, Settings.KeepShortcuts);
                if (it == null || it.IsDir || it.Size == 0 || Cleaner.IsTempFile(p)) { pending.Remove(p); continue; }
                if (!Cleaner.IsReady(p))
                {
                    if (++pending[p] > 40) pending.Remove(p);   // give up after ~2 minutes
                    continue;
                }
                pending.Remove(p);
                ready.Add(it);
            }
            if (pending.Count > 0) watchTimer.Start();
            if (ready.Count > 0) ShowToast(ready);
        }

        void ShowToast(List<Item> items)
        {
            if (toast == null || toast.IsDisposed || toast.Finished)
            {
                toast = new ToastForm();
                toast.MoveRequested += TidyFromToast;
                toast.Show();
            }
            toast.AddItems(items);
        }

        void TidyFromToast(List<Item> items)
        {
            var errors = new List<string>();
            foreach (var group in items.Where(i => File.Exists(i.FullPath)).GroupBy(i => Path.GetDirectoryName(i.FullPath), StringComparer.OrdinalIgnoreCase))
                Cleaner.Tidy(group.ToList(), group.Key, Settings.TidyNameFor(group.Key), Settings.DateFolders, errors);
            if (errors.Count > 0) tray.ShowBalloonTip(5000, L.T("title"), L.F("failed", errors.Count), ToolTipIcon.Warning);
            if (Visible) Reload();
        }
        // ── start-up ──
        static System.Threading.EventWaitHandle showSignal;

        [STAThread]
        static void Main(string[] args)
        {
            // Only one copy runs: opening the app again just shows the window that is already running.
            bool firstInstance;
            var mutex = new System.Threading.Mutex(true, @"Local\DesktopCleaner.Instance", out firstInstance);
            if (!firstInstance)
            {
                try { System.Threading.EventWaitHandle.OpenExisting(@"Local\DesktopCleaner.Show").Set(); } catch { }
                return;
            }
            showSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\DesktopCleaner.Show");
            new System.Threading.Thread(() =>
            {
                while (true)
                {
                    showSignal.WaitOne();
                    var f = Current;
                    try { if (f != null && !f.IsDisposed) f.BeginInvoke(new Action(f.ShowFromTray)); } catch { }
                }
            }) { IsBackground = true }.Start();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Safety net: an unexpected error shows a message and is logged instead of closing the app.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ReportError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ReportError(e.ExceptionObject as Exception);
            Settings.Load();
            Categories.Load();
            Rules.Load();
            Cleaner.MigrateLegacyLog();
            Startup.Refresh();
            bool hidden = args.Any(a => a == "--tray");
            do
            {
                RestartRequested = false;
                L.Set(Settings.Language);
                Theme.Init();
                Application.Run(new MainForm(hidden));
                hidden = false;
            } while (RestartRequested);
            GC.KeepAlive(mutex);
        }

        static void ReportError(Exception ex)
        {
            if (ex == null) return;
            var log = Path.Combine(Paths.AppDir, "error.log");
            try
            {
                Directory.CreateDirectory(Paths.AppDir);
                File.AppendAllText(log, DateTime.Now.ToString("s") + "  " + ex + Environment.NewLine + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
            try { MessageBox.Show(ex.Message + "\n\n" + log, L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
        }
    }

    // ───────────────────────────── "New on the desktop" popup ─────────────────────────────
    public class ToastForm : Form
    {
        readonly List<Item> items = new List<Item>();
        readonly Label head = new Label();
        readonly Label body = new Label();
        readonly FlowLayoutPanel buttons;
        readonly Timer life = new Timer { Interval = 20000 };
        public event Action<List<Item>> MoveRequested;
        public bool Finished;

        public ToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Font = UI.Normal;
            Size = new Size(430, 184);
            BackColor = Theme.Field;
            ForeColor = Theme.Fore;
            Padding = new Padding(16, 12, 12, 6);

            head.Dock = DockStyle.Top;
            head.Height = 28;
            head.Font = UI.Bold;
            body.Dock = DockStyle.Fill;
            body.AutoEllipsis = true;

            buttons = UI.Row(DockStyle.Bottom);
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Padding = new Padding(0, 4, 0, 0);
            buttons.Controls.Add(UI.Btn(L.T("toastKeep"), (s, e) => Close(), false));
            buttons.Controls.Add(UI.Btn(L.T("toastMove"), (s, e) => DoMove(), true));

            Controls.Add(body);
            Controls.Add(head);
            Controls.Add(buttons);

            life.Tick += (s, e) => { life.Stop(); Close(); };
            Paint += (s, e) => { using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
            FormClosed += (s, e) => life.Dispose();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 /* WS_EX_NOACTIVATE */ | 0x00000080 /* WS_EX_TOOLWINDOW */;
                return cp;
            }
        }

        public void AddItems(IEnumerable<Item> add)
        {
            foreach (var it in add)
                if (!items.Any(x => x.FullPath.Equals(it.FullPath, StringComparison.OrdinalIgnoreCase))) items.Add(it);
            Render();
            life.Stop();
            life.Start();
        }

        static string Short(string s) { return s.Length > 32 ? s.Substring(0, 29) + "…" : s; }

        void Render()
        {
            head.Text = L.T("toastTitle") + (items.Count > 1 ? "  (" + items.Count + ")" : "");
            var lines = items.Take(3).Select(i => Short(Path.GetFileName(i.FullPath)) + "  →  " + Cleaner.DestFolder(i, Settings.DateFolders)).ToList();
            if (items.Count > 3) lines.Add(L.F("toastMore", items.Count - 3));
            body.Text = string.Join("\n", lines);
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
        }

        void DoMove()
        {
            Finished = true;
            var h = MoveRequested;
            if (h != null) h(new List<Item>(items));
            body.Text = L.T("toastMoved");
            buttons.Visible = false;
            life.Stop();
            life.Interval = 2500;
            life.Start();
        }
    }
}
