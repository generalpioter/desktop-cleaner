// Desktop Cleaner — dialogs: history, duplicates, categories, automatic cleaning, report, monthly statistics.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DesktopCleaner
{
    // ───────────────────────────── History window ─────────────────────────────
    public class HistoryForm : Form
    {
        readonly ListView lv = new ListView();

        public HistoryForm()
        {
            UI.SetupDialog(this, L.T("histTitle"), new Size(820, 460));
            var info = new Label { Text = L.T("histInfo"), Dock = DockStyle.Top, Height = 40, Padding = new Padding(12, 12, 12, 0) };

            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.MultiSelect = false;
            lv.HideSelection = false;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.Columns.Add(L.T("histWhen"), 170);
            lv.Columns.Add(L.T("histCount"), 100, HorizontalAlignment.Right);
            lv.Columns.Add(L.T("histWhere"), 480);
            lv.DoubleClick += (s, e) => DoUndo();
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(lv);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var close = UI.Btn(L.T("close"), (s, e) => Close(), false);
            bottom.Controls.Add(close);
            bottom.Controls.Add(UI.Btn(L.T("histUndo"), (s, e) => DoUndo(), true));
            CancelButton = close;

            Controls.Add(wrap);
            Controls.Add(info);
            Controls.Add(bottom);
            Fill();
        }

        void Fill()
        {
            lv.Items.Clear();
            foreach (var h in Cleaner.History())
            {
                var lvi = new ListViewItem(h.When.ToString("g"));
                lvi.SubItems.Add(h.Count.ToString());
                lvi.SubItems.Add(h.Root);
                lvi.Tag = h;
                lv.Items.Add(lvi);
            }
            if (lv.Items.Count > 0) lv.Items[0].Selected = true;
            else lv.Items.Add(new ListViewItem(L.T("histEmpty")) { ForeColor = Theme.Muted });
        }

        void DoUndo()
        {
            if (lv.SelectedItems.Count == 0) return;
            var h = lv.SelectedItems[0].Tag as HistoryEntry;
            if (h == null) return;
            var errors = new List<string>();
            Cursor = Cursors.WaitCursor;
            int n = Cleaner.Undo(h, errors);
            Cursor = Cursors.Default;
            UI.ShowResult(this, L.F("undone", n), errors);
            Fill();
        }
    }

    // ───────────────────────────── Duplicates window ─────────────────────────────
    public class DuplicatesForm : Form
    {
        readonly ListView lv = new ListView();
        readonly Label summary = new Label();
        readonly List<string> files;
        readonly string baseFolder;
        Button recycleBtn;
        int groupCount;

        public DuplicatesForm(List<string> files, string baseFolder)
        {
            this.files = files;
            this.baseFolder = baseFolder;
            UI.SetupDialog(this, L.T("dupTitle"), new Size(980, 600));

            var info = new Label { Text = L.T("dupInfo"), Dock = DockStyle.Top, Height = 46, Padding = new Padding(12, 12, 12, 0) };
            summary.Dock = DockStyle.Top;
            summary.Height = 28;
            summary.Padding = new Padding(12, 4, 12, 0);
            summary.Font = UI.Bold;

            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.CheckBoxes = true;
            lv.FullRowSelect = true;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.Columns.Add(L.T("colName"), 300);
            lv.Columns.Add(L.T("colFolder"), 360);
            lv.Columns.Add(L.T("colMod"), 150);
            lv.Columns.Add(L.T("colSize"), 100, HorizontalAlignment.Right);
            lv.ItemChecked += (s, e) => UpdateSummary();
            lv.DoubleClick += (s, e) =>
            {
                if (lv.SelectedItems.Count == 0) return;
                var fi = lv.SelectedItems[0].Tag as FileInfo;
                if (fi != null) try { Process.Start("explorer.exe", "/select,\"" + fi.FullName + "\""); } catch { }
            };
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(lv);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var close = UI.Btn(L.T("close"), (s, e) => Close(), false);
            bottom.Controls.Add(close);
            recycleBtn = UI.Btn(L.T("recycle"), (s, e) => DoRecycle(), true);
            recycleBtn.Enabled = false;
            bottom.Controls.Add(recycleBtn);
            CancelButton = close;

            Controls.Add(wrap);
            Controls.Add(summary);
            Controls.Add(info);
            Controls.Add(bottom);
            Shown += async (s, e) => await Search();
        }

        string LocationOf(FileInfo fi)
        {
            var dir = fi.DirectoryName;
            var name = Path.GetFileName(baseFolder.TrimEnd('\\'));
            if (dir.StartsWith(baseFolder, StringComparison.OrdinalIgnoreCase)) return name + dir.Substring(baseFolder.Length);
            return dir;
        }

        async Task Search()
        {
            summary.Text = L.F("dupSearching", 0);
            Cursor = Cursors.WaitCursor;
            var progress = new Progress<int>(n => { if (!IsDisposed) summary.Text = L.F("dupSearching", n); });
            var groups = await Task.Run(() => Cleaner.FindDuplicates(files, progress));
            if (IsDisposed) return;
            Cursor = Cursors.Default;
            groupCount = groups.Count;
            lv.BeginUpdate();
            for (int g = 0; g < groups.Count; g++)
            {
                var grp = new ListViewGroup(L.F("dupGroup", g + 1, Cleaner.NiceSize(groups[g][0].Length)));
                lv.Groups.Add(grp);
                for (int i = 0; i < groups[g].Count; i++)
                {
                    var fi = groups[g][i];
                    var lvi = new ListViewItem(fi.Name, grp);
                    lvi.SubItems.Add(LocationOf(fi));
                    lvi.SubItems.Add(fi.LastWriteTime.ToString("g"));
                    lvi.SubItems.Add(Cleaner.NiceSize(fi.Length));
                    lvi.Tag = fi;
                    lvi.Checked = i > 0;   // keep the oldest copy
                    lv.Items.Add(lvi);
                }
            }
            lv.EndUpdate();
            UpdateSummary();
        }

        void UpdateSummary()
        {
            if (groupCount == 0) { summary.Text = L.T("dupNone"); recycleBtn.Enabled = false; return; }
            var size = lv.CheckedItems.Cast<ListViewItem>().Sum(i => ((FileInfo)i.Tag).Length);
            summary.Text = L.F("dupFound", groupCount, Cleaner.NiceSize(size));
            recycleBtn.Enabled = lv.CheckedItems.Count > 0;
        }

        void DoRecycle()
        {
            var items = lv.CheckedItems.Cast<ListViewItem>().ToList();
            if (items.Count == 0) return;
            var size = Cleaner.NiceSize(items.Sum(i => ((FileInfo)i.Tag).Length));
            if (MessageBox.Show(this, L.F("confirmRecycle", items.Count, size), L.T("title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var errors = new List<string>();
            int n = Cleaner.Recycle(items.Select(i => ((FileInfo)i.Tag).FullName), errors);
            foreach (var i in items) if (!File.Exists(((FileInfo)i.Tag).FullName)) lv.Items.Remove(i);
            UpdateSummary();
            UI.ShowResult(this, L.F("recycled", n), errors);
        }
    }

    // ───────────────────────────── Categories window ─────────────────────────────
    public class CategoriesForm : Form
    {
        readonly DataGridView grid = new DataGridView();

        public CategoriesForm()
        {
            UI.SetupDialog(this, L.T("catTitle"), new Size(860, 560));
            var hint = new Label
            {
                Text = L.F("catHint", L.T("Folders"), L.T("Other")),
                Dock = DockStyle.Top, Height = 84, Padding = new Padding(12, 12, 12, 0)
            };

            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = true;
            grid.AllowUserToDeleteRows = true;
            grid.AllowUserToResizeRows = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.RowHeadersWidth = 32;
            grid.Columns.Add("name", L.T("catName"));
            grid.Columns.Add("exts", L.T("catExts"));
            grid.Columns[0].FillWeight = 28;
            grid.Columns[1].FillWeight = 72;
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(grid);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var cancel = UI.Btn(L.T("cancel"), (s, e) => { DialogResult = DialogResult.Cancel; Close(); }, false);
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(UI.Btn(L.T("ok"), (s, e) => Accept(), true));
            var reset = UI.Btn(L.T("catReset"), (s, e) => Fill(Categories.Defaults()), false);
            reset.Margin = new Padding(0, 0, 40, 6);
            bottom.Controls.Add(reset);
            CancelButton = cancel;

            Controls.Add(wrap);
            Controls.Add(hint);
            Controls.Add(bottom);
            Fill(Categories.List);
        }

        void Fill(List<Category> cats)
        {
            grid.Rows.Clear();
            foreach (var c in cats)
            {
                int i = grid.Rows.Add(c.Name, string.Join(" ", c.Exts));
                grid.Rows[i].Tag = c;
            }
        }

        void Accept()
        {
            grid.EndEdit();
            var result = new List<Category>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                var name = Convert.ToString(r.Cells[0].Value).Trim();
                var exts = Categories.ParseExts(Convert.ToString(r.Cells[1].Value));
                if (name.Length == 0 && exts.Count == 0) continue;
                if (!Settings.IsValidName(name))
                {
                    MessageBox.Show(this, L.F("badName", name), L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    grid.CurrentCell = r.Cells[0];
                    return;
                }
                var orig = r.Tag as Category;
                var c = new Category { Exts = exts, Key = orig != null ? orig.Key : null };
                if (c.Key == null || name != L.T(c.Key)) c.CustomName = name;
                result.Add(c);
            }
            Categories.List = result;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // ───────────────────────────── Automatic cleaning window ─────────────────────────────
    public class AutoForm : Form
    {
        static readonly int[] DayOrder = { 1, 2, 3, 4, 5, 6, 0 };   // Monday … Sunday
        readonly CheckBox startup = new CheckBox();
        readonly List<CheckBox> folderBoxes = new List<CheckBox>();
        readonly RadioButton off = new RadioButton(), daily = new RadioButton(), weekly = new RadioButton();
        readonly ComboBox day = new ComboBox();
        readonly DateTimePicker time = new DateTimePicker();
        readonly NumericUpDown days = new NumericUpDown();
        readonly Label next = new Label();
        readonly CultureInfo culture;

        public AutoForm()
        {
            UI.SetupDialog(this, L.T("autoTitle"), new Size(680, 660));
            try { culture = new CultureInfo(L.Codes[L.Lang]); } catch { culture = CultureInfo.CurrentCulture; }

            var body = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(18, 16, 18, 8), AutoScroll = true };

            startup.Text = L.T("autoStartup");
            startup.AutoSize = true;
            startup.Checked = Startup.IsEnabled();
            startup.Margin = new Padding(0, 0, 0, 16);
            body.Controls.Add(startup);

            body.Controls.Add(new Label { Text = L.T("autoFolders"), AutoSize = true, Margin = new Padding(0, 0, 0, 4) });
            var candidates = new List<string> { Paths.Desktop, Paths.Downloads, Paths.Documents };
            foreach (var p in Settings.AutoFolders.Concat(new[] { Settings.Folder }))
                if (!candidates.Any(x => Paths.Same(x, p)) && Directory.Exists(p)) candidates.Add(p);
            foreach (var p in candidates)
            {
                var cb = new CheckBox
                {
                    Text = Paths.FriendlyName(p) + "   (" + UI.ShortPath(p, 60) + ")", Tag = p, AutoSize = true,
                    Checked = Settings.AutoFolders.Any(x => Paths.Same(x, p)), Margin = new Padding(16, 2, 0, 2)
                };
                folderBoxes.Add(cb);
                body.Controls.Add(cb);
            }
            folderBoxes[folderBoxes.Count - 1].Margin = new Padding(16, 2, 0, 16);

            // The radio buttons sit in different rows, so they are kept exclusive by hand.
            foreach (var r in new[] { off, daily, weekly })
            {
                var rb = r;
                rb.AutoSize = true;
                rb.AutoCheck = false;
                rb.Margin = new Padding(0, 4, 8, 4);
                rb.Click += (s, e) => SetMode(rb);
            }
            off.Text = L.T("autoOff");
            daily.Text = L.T("autoDaily");
            weekly.Text = L.T("autoWeekly");
            body.Controls.Add(off);
            body.Controls.Add(daily);

            var weekRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            day.DropDownStyle = ComboBoxStyle.DropDownList;
            day.Width = 170;
            day.Margin = new Padding(0, 2, 0, 0);
            foreach (var d in DayOrder) day.Items.Add(culture.DateTimeFormat.DayNames[d]);
            day.SelectedIndex = Math.Max(0, Array.IndexOf(DayOrder, Settings.AutoDay));
            day.SelectedIndexChanged += (s, e) => { SetMode(weekly); };
            weekRow.Controls.Add(weekly);
            weekRow.Controls.Add(day);
            body.Controls.Add(weekRow);

            var timeRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 12, 0, 0) };
            timeRow.Controls.Add(UI.Lbl(L.T("autoAt")));
            time.Format = DateTimePickerFormat.Custom;
            time.CustomFormat = "HH:mm";
            time.ShowUpDown = true;
            time.Width = 90;
            time.Value = DateTime.Today + Settings.AutoTime;
            time.Margin = new Padding(0, 4, 0, 0);
            time.ValueChanged += (s, e) => UpdateNext();
            timeRow.Controls.Add(time);
            body.Controls.Add(timeRow);

            var daysRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
            daysRow.Controls.Add(UI.Lbl(L.T("autoDays")));
            days.Minimum = 0;
            days.Maximum = 3650;
            days.Width = 70;
            days.Value = Settings.AutoOlderThan;
            days.Margin = new Padding(0, 4, 0, 0);
            daysRow.Controls.Add(days);
            body.Controls.Add(daysRow);

            var note = new Label { Text = L.T("autoNote"), AutoSize = true, MaximumSize = new Size(620, 0), Margin = new Padding(0, 16, 0, 10) };
            body.Controls.Add(note);
            next.AutoSize = true;
            next.Font = UI.Bold;
            body.Controls.Add(next);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var cancel = UI.Btn(L.T("cancel"), (s, e) => Close(), false);
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(UI.Btn(L.T("ok"), (s, e) => Accept(), true));
            CancelButton = cancel;

            Controls.Add(body);
            Controls.Add(bottom);
            Load += (s, e) => note.ForeColor = Theme.Muted;

            SetMode(Settings.AutoMode == "daily" ? daily : Settings.AutoMode == "weekly" ? weekly : off);
        }

        string Mode { get { return daily.Checked ? "daily" : weekly.Checked ? "weekly" : "off"; } }
        int Day { get { return DayOrder[Math.Max(0, day.SelectedIndex)]; } }
        TimeSpan Time { get { return new TimeSpan(time.Value.Hour, time.Value.Minute, 0); } }

        void SetMode(RadioButton chosen)
        {
            foreach (var r in new[] { off, daily, weekly }) r.Checked = r == chosen;
            UpdateNext();
        }

        void UpdateNext()
        {
            var n = Auto.Next(DateTime.Now, Mode, Day, Time);
            next.Text = n.HasValue ? L.F("autoNext", n.Value.ToString("dddd, d MMMM, HH:mm", culture)) : "";
        }

        void Accept()
        {
            bool changed = Mode != Settings.AutoMode || Day != Settings.AutoDay || Time != Settings.AutoTime;
            Settings.AutoMode = Mode;
            Settings.AutoDay = Day;
            Settings.AutoTime = Time;
            Settings.AutoOlderThan = (int)days.Value;
            var chosen = folderBoxes.Where(b => b.Checked).Select(b => (string)b.Tag).ToList();
            Settings.AutoFolders.Clear();
            Settings.AutoFolders.AddRange(chosen.Count > 0 ? chosen : new List<string> { Paths.Desktop });
            if (changed) Settings.LastAutoRun = DateTime.Now;   // count from now, don't fire a past slot at once
            Settings.Save();
            try { if (startup.Checked != Startup.IsEnabled()) Startup.Set(startup.Checked); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // ───────────────────────────── Report after a tidy-up ─────────────────────────────
    public class ReportForm : Form
    {
        readonly string historyFile;

        public ReportForm(List<Item> moved, List<string> errors, string historyFile)
        {
            this.historyFile = historyFile;
            UI.SetupDialog(this, L.T("reportTitle"), new Size(700, 520));

            var head = new Label
            {
                Text = L.F("reportMoved", moved.Count, Cleaner.NiceSize(moved.Sum(i => Math.Max(0, i.Size))), Settings.TidyName),
                Dock = DockStyle.Top, Height = 40, Padding = new Padding(12, 14, 12, 0), Font = UI.Bold
            };

            var lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.FixedSingle };
            lv.Columns.Add(L.T("colCat"), 320);
            lv.Columns.Add(L.T("histCount"), 110, HorizontalAlignment.Right);
            lv.Columns.Add(L.T("colSize"), 140, HorizontalAlignment.Right);
            foreach (var g in moved.GroupBy(i => i.Category).OrderByDescending(g => g.Count()))
            {
                var lvi = new ListViewItem(g.Key);
                lvi.SubItems.Add(g.Count().ToString());
                lvi.SubItems.Add(Cleaner.NiceSize(g.Sum(i => Math.Max(0, i.Size))));
                lv.Items.Add(lvi);
            }
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(lv);

            var foot = new Label { Dock = DockStyle.Bottom, AutoSize = false, Padding = new Padding(12, 6, 12, 0) };
            var text = UI.MonthLine();
            if (errors.Count > 0) text = L.F("failed", errors.Count) + "\n" + string.Join("\n", errors.Take(4)) + "\n\n" + text;
            foot.Text = text;
            foot.Height = errors.Count > 0 ? 40 + 20 * Math.Min(4, errors.Count) + 24 : 34;

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var close = UI.Btn(L.T("close"), (s, e) => Close(), true);
            bottom.Controls.Add(close);
            bottom.Controls.Add(UI.Btn(L.T("undoThis"), (s, e) => UndoThis(), false));
            bottom.Controls.Add(UI.Btn(L.T("open"), (s, e) =>
            {
                var p = Path.Combine(Settings.Folder, Settings.TidyName);
                if (Directory.Exists(p)) Process.Start("explorer.exe", "\"" + p + "\"");
            }, false));
            CancelButton = close;
            AcceptButton = close;

            Controls.Add(wrap);
            Controls.Add(head);
            Controls.Add(foot);
            Controls.Add(bottom);
            Load += (s, e) => foot.ForeColor = errors.Count > 0 ? Theme.Warn : Theme.Muted;
        }

        void UndoThis()
        {
            var h = Cleaner.History().FirstOrDefault(x => string.Equals(x.File, historyFile, StringComparison.OrdinalIgnoreCase));
            if (h == null) { MessageBox.Show(this, L.T("histEmpty"), L.T("title")); return; }
            var errors = new List<string>();
            int n = Cleaner.Undo(h, errors);
            UI.ShowResult(this, L.F("undone", n), errors);
            Close();
        }
    }

    // ───────────────────────────── Monthly statistics ─────────────────────────────
    public class StatsForm : Form
    {
        public StatsForm()
        {
            UI.SetupDialog(this, L.T("reportMenu").TrimEnd('…'), new Size(760, 460));
            var head = new Label { Text = UI.MonthLine(), Dock = DockStyle.Top, Height = 40, Padding = new Padding(12, 14, 12, 0), Font = UI.Bold };

            var lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, BorderStyle = BorderStyle.FixedSingle };
            lv.Columns.Add(L.T("colMonth"), 170);
            lv.Columns.Add(L.T("colTidied"), 130, HorizontalAlignment.Right);
            lv.Columns.Add(L.T("colSize"), 110, HorizontalAlignment.Right);
            lv.Columns.Add(L.T("colRecycled"), 140, HorizontalAlignment.Right);
            lv.Columns.Add(L.T("colSize"), 110, HorizontalAlignment.Right);
            CultureInfo culture;
            try { culture = new CultureInfo(L.Codes[L.Lang]); } catch { culture = CultureInfo.CurrentCulture; }
            foreach (var m in Stats.All().Take(24))
            {
                DateTime d;
                var label = DateTime.TryParseExact(m.Month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)
                    ? culture.TextInfo.ToTitleCase(d.ToString("MMMM yyyy", culture)) : m.Month;
                var lvi = new ListViewItem(label);
                lvi.SubItems.Add(m.TidiedCount.ToString());
                lvi.SubItems.Add(Cleaner.NiceSize(m.TidiedBytes));
                lvi.SubItems.Add(m.RecycledCount.ToString());
                lvi.SubItems.Add(Cleaner.NiceSize(m.RecycledBytes));
                lv.Items.Add(lvi);
            }
            if (lv.Items.Count == 0) lv.Items.Add(new ListViewItem(L.T("statsEmpty")));
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(lv);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var close = UI.Btn(L.T("close"), (s, e) => Close(), true);
            bottom.Controls.Add(close);
            CancelButton = close;

            Controls.Add(wrap);
            Controls.Add(head);
            Controls.Add(bottom);
        }
    }

    // ───────────────────────────── Rules by name ─────────────────────────────
    public class RulesForm : Form
    {
        readonly DataGridView grid = new DataGridView();

        public RulesForm()
        {
            UI.SetupDialog(this, L.T("rulesTitle"), new Size(860, 520));
            var hint = new Label { Text = L.T("rulesHint"), Dock = DockStyle.Top, Height = 84, Padding = new Padding(12, 12, 12, 0) };

            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = true;
            grid.AllowUserToDeleteRows = true;
            grid.AllowUserToResizeRows = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.RowHeadersWidth = 32;
            grid.Columns.Add("words", L.T("ruleWords"));
            grid.Columns.Add("target", L.T("ruleTarget"));
            grid.Columns[0].FillWeight = 60;
            grid.Columns[1].FillWeight = 40;
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(grid);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var cancel = UI.Btn(L.T("cancel"), (s, e) => { DialogResult = DialogResult.Cancel; Close(); }, false);
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(UI.Btn(L.T("ok"), (s, e) => Accept(), true));
            var reset = UI.Btn(L.T("catReset"), (s, e) => Fill(Rules.Defaults()), false);
            reset.Margin = new Padding(0, 0, 40, 6);
            bottom.Controls.Add(reset);
            CancelButton = cancel;

            Controls.Add(wrap);
            Controls.Add(hint);
            Controls.Add(bottom);
            Fill(Rules.List);
        }

        void Fill(List<Rule> rules)
        {
            grid.Rows.Clear();
            foreach (var r in rules) grid.Rows.Add(string.Join("; ", r.Words), r.Target);
        }

        void Accept()
        {
            grid.EndEdit();
            var result = new List<Rule>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                var words = Rules.ParseWords(Convert.ToString(r.Cells[0].Value));
                var rawTarget = Convert.ToString(r.Cells[1].Value);
                if (words.Count == 0 && string.IsNullOrWhiteSpace(rawTarget)) continue;   // empty row
                var target = Rules.CleanTarget(rawTarget);
                if (target == null || words.Count == 0)
                {
                    MessageBox.Show(this, L.F("ruleBadTarget", (rawTarget ?? "").Trim()), L.T("title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    grid.CurrentCell = r.Cells[target == null ? 1 : 0];
                    return;
                }
                result.Add(new Rule { Words = words, Target = target });
            }
            Rules.List = result;
            Rules.Save();
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // ───────────────────────────── Shared: "Look in" folder picker + list ─────────────────────────────
    public abstract class FolderToolForm : Form
    {
        protected readonly ListView lv = new ListView();
        protected readonly Label summary = new Label();
        protected Button recycleBtn;
        readonly ComboBox where = new ComboBox();
        readonly List<string> places = new List<string>();
        protected string Root;
        bool searching;

        protected FolderToolForm(string title, string start, bool includeProfile)
        {
            UI.SetupDialog(this, title, new Size(1000, 620));

            var top = UI.Row(DockStyle.Top);
            top.Padding = new Padding(12, 12, 12, 2);
            top.Controls.Add(UI.Lbl(L.T("lookIn")));
            where.DropDownStyle = ComboBoxStyle.DropDownList;
            where.Width = 420;
            where.Margin = new Padding(0, 5, 10, 0);
            var list = new List<string> { Paths.Desktop, Paths.Downloads, Paths.Documents };
            if (includeProfile) list.Add(Paths.Profile);
            if (!list.Any(p => Paths.Same(p, start)) && Directory.Exists(start)) list.Insert(0, start);
            foreach (var p in list) { places.Add(p); where.Items.Add(Paths.FriendlyName(p) + "   (" + UI.ShortPath(p, 48) + ")"); }
            where.Items.Add(L.T("folderOther"));
            int si = places.FindIndex(p => Paths.Same(p, start));
            where.SelectedIndex = si < 0 ? 0 : si;
            where.SelectedIndexChanged += async (s, e) =>
            {
                if (where.SelectedIndex == places.Count)
                {
                    using (var d = new FolderBrowserDialog { Description = L.T("pick"), SelectedPath = Root })
                    {
                        if (d.ShowDialog(this) == DialogResult.OK && Directory.Exists(d.SelectedPath))
                        {
                            places.Add(d.SelectedPath);
                            where.Items.Insert(places.Count - 1, Paths.FriendlyName(d.SelectedPath) + "   (" + UI.ShortPath(d.SelectedPath, 48) + ")");
                            where.SelectedIndex = places.Count - 1;   // fires this handler again, which searches
                        }
                        else where.SelectedIndex = Math.Max(0, places.FindIndex(p => Paths.Same(p, Root)));
                    }
                    return;
                }
                await Run();
            };
            top.Controls.Add(where);

            summary.Dock = DockStyle.Top;
            summary.Height = 30;
            summary.Padding = new Padding(12, 6, 12, 0);
            summary.Font = UI.Bold;

            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.CheckBoxes = true;
            lv.FullRowSelect = true;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.ItemChecked += (s, e) => { if (!searching) UpdateSummary(); };
            lv.DoubleClick += (s, e) =>
            {
                if (lv.SelectedItems.Count == 0) return;
                try { Process.Start("explorer.exe", "/select,\"" + PathOf(lv.SelectedItems[0]) + "\""); } catch { }
            };
            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 4, 12, 4) };
            wrap.Controls.Add(lv);

            var bottom = UI.Row(DockStyle.Bottom);
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(12, 8, 4, 6);
            var close = UI.Btn(L.T("close"), (s, e) => Close(), false);
            bottom.Controls.Add(close);
            recycleBtn = UI.Btn(L.T("recycle"), (s, e) => DoRecycle(), true);
            recycleBtn.Enabled = false;
            bottom.Controls.Add(recycleBtn);
            CancelButton = close;

            Controls.Add(wrap);
            Controls.Add(summary);
            Controls.Add(top);
            Controls.Add(bottom);
            Shown += async (s, e) => await Run();
        }

        protected abstract string PathOf(ListViewItem i);
        protected abstract long SizeOf(ListViewItem i);
        protected abstract Task Search(string root);
        protected abstract void UpdateSummary();

        // Shows a path relative to the folder being searched.
        protected string Relative(string path)
        {
            var name = Paths.FriendlyName(Root);
            if (path.StartsWith(Root, StringComparison.OrdinalIgnoreCase)) return name + path.Substring(Root.TrimEnd('\\').Length);
            return path;
        }

        public async Task Run()
        {
            if (searching) return;
            int i = where.SelectedIndex;
            if (i < 0 || i >= places.Count) return;
            Root = places[i];
            searching = true;
            where.Enabled = false;
            recycleBtn.Enabled = false;
            Cursor = Cursors.WaitCursor;
            lv.Items.Clear();
            try { await Search(Root); }
            finally
            {
                searching = false;
                if (!IsDisposed) { where.Enabled = true; Cursor = Cursors.Default; UpdateSummary(); }
            }
        }

        void DoRecycle()
        {
            var items = lv.CheckedItems.Cast<ListViewItem>().ToList();
            if (items.Count == 0) return;
            var size = Cleaner.NiceSize(items.Sum(i => SizeOf(i)));
            if (MessageBox.Show(this, L.F("confirmRecycle", items.Count, size), L.T("title"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var errors = new List<string>();
            Cursor = Cursors.WaitCursor;
            int n = Cleaner.Recycle(items.Select(PathOf), errors);
            Cursor = Cursors.Default;
            foreach (var i in items) { var p = PathOf(i); if (!File.Exists(p) && !Directory.Exists(p)) lv.Items.Remove(i); }
            UpdateSummary();
            UI.ShowResult(this, L.F("recycled", n), errors);
        }
    }

    // ───────────────────────────── Largest files ─────────────────────────────
    public class BigFilesForm : FolderToolForm
    {
        List<FileInfo> found = new List<FileInfo>();

        public BigFilesForm(string start) : base(L.T("bigTitle"), start, true)
        {
            lv.Columns.Add(L.T("colName"), 300);
            lv.Columns.Add(L.T("colFolder"), 390);
            lv.Columns.Add(L.T("colMod"), 140);
            lv.Columns.Add(L.T("colSize"), 100, HorizontalAlignment.Right);
        }

        protected override string PathOf(ListViewItem i) { return ((FileInfo)i.Tag).FullName; }
        protected override long SizeOf(ListViewItem i) { return ((FileInfo)i.Tag).Length; }

        protected override async Task Search(string root)
        {
            summary.Text = L.F("dupSearching", 0);
            var progress = new Progress<int>(n => { if (!IsDisposed) summary.Text = L.F("dupSearching", n); });
            found = await Task.Run(() => Cleaner.LargestFiles(root, 100, progress));
            if (IsDisposed) return;
            lv.BeginUpdate();
            foreach (var fi in found)
            {
                var lvi = new ListViewItem(fi.Name);
                lvi.SubItems.Add(Relative(fi.DirectoryName));
                lvi.SubItems.Add(fi.LastWriteTime.ToString("g"));
                lvi.SubItems.Add(Cleaner.NiceSize(fi.Length));
                lvi.Tag = fi;
                lv.Items.Add(lvi);   // nothing is ticked: big is not the same as unwanted
            }
            lv.EndUpdate();
        }

        protected override void UpdateSummary()
        {
            if (lv.Items.Count == 0) { summary.Text = L.T("bigNone"); recycleBtn.Enabled = false; return; }
            summary.Text = L.F("bigFound", lv.Items.Count, Cleaner.NiceSize(lv.Items.Cast<ListViewItem>().Sum(i => SizeOf(i))));
            recycleBtn.Enabled = lv.CheckedItems.Count > 0;
        }
    }

    // ───────────────────────────── Empty folders ─────────────────────────────
    public class EmptyFoldersForm : FolderToolForm
    {
        public EmptyFoldersForm(string start) : base(L.T("emptyTitle"), start, false)
        {
            lv.Columns.Add(L.T("colName"), 320);
            lv.Columns.Add(L.T("colFolder"), 460);
            lv.Columns.Add(L.T("colMod"), 150);
        }

        protected override string PathOf(ListViewItem i) { return (string)i.Tag; }
        protected override long SizeOf(ListViewItem i) { return 0; }

        protected override async Task Search(string root)
        {
            summary.Text = L.F("dupSearching", 0);
            var progress = new Progress<int>(n => { if (!IsDisposed) summary.Text = L.F("dupSearching", n); });
            var dirs = await Task.Run(() => Cleaner.EmptyFolders(root, progress));
            if (IsDisposed) return;
            lv.BeginUpdate();
            foreach (var d in dirs.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var lvi = new ListViewItem(Path.GetFileName(d));
                lvi.SubItems.Add(Relative(Path.GetDirectoryName(d)));
                try { lvi.SubItems.Add(Directory.GetLastWriteTime(d).ToString("g")); } catch { lvi.SubItems.Add(""); }
                lvi.Tag = d;
                lvi.Checked = true;
                lv.Items.Add(lvi);
            }
            lv.EndUpdate();
        }

        protected override void UpdateSummary()
        {
            if (lv.Items.Count == 0) { summary.Text = L.T("emptyNone"); recycleBtn.Enabled = false; return; }
            summary.Text = L.F("emptyFound", lv.Items.Count);
            recycleBtn.Enabled = lv.CheckedItems.Count > 0;
        }
    }
}