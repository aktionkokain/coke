using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

class Wizard : Form
{
    readonly Catalog catalog;
    readonly Panel page = new Panel();
    readonly Button back = new Button(), next = new Button(), cancel = new Button();
    readonly ComboBox profiles = new ComboBox();
    readonly ListView games = new ListView();
    readonly Label location = new Label();
    readonly string initial;
    readonly List<Target> targets = new List<Target>();
    bool busy, selecting;
    internal class Target
    {
        public Game Game;
        public List<string> Options;
        public string Profile;
        public bool Done;
        public ListViewItem Row;
        public string Name { get { return System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(Game.Exe), "^CM ", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase); } }
        public string Build { get { return Profile == null ? "Choose..." : Path.GetFileNameWithoutExtension(Profile); } }
        public string ProxyStatus
        {
            get
            {
                if (!File.Exists(Game.At("opengl32.dll"))) return "Missing";
                if (Game.Same("opengl32.dll")) return "Installed";
                return File.Exists(Game.At("coke_config.ini")) ? "Installed*" : "Other DLL";
            }
        }
        public string ProfileStatus
        {
            get
            {
                if (Profile == null) return "Choose...";
                if (!Game.Recommended.Contains(Profile)) return "Override";
                if (!File.Exists(Game.At(Profile))) return "Missing";
                return Game.Same(Profile) ? "Installed" : "Different";
            }
        }
        public Target(string exe, Catalog data)
        {
            Game = new Game(exe, data);
            Options = Game.Profiles().ToList();
            string cfg = Game.At("coke_config.ini");
            string configured = File.Exists(cfg) ? Catalog.Field(File.ReadAllText(cfg), "profile").Replace('\\','/') : "";
            Profile = Game.Recommended.Contains(configured) ? configured : Game.Recommended.FirstOrDefault();
            Row = new ListViewItem(new[] { Name, Build, ProxyStatus, ProfileStatus }) { Tag = this, ToolTipText = exe };
        }
    }
    readonly Label status = new Label();
    readonly CheckBox launch = new CheckBox();
    int step;

    public string OpenGame;
    T Add<T>(Control parent, T c, int x, int y, int w, int h, string t)
        where T : Control
    {
        c.SetBounds(x, y, w, h);
        c.Text = t;
        parent.Controls.Add(c);
        return c;
    }

    Label Line(int x, int y, int w, int h, string text)
    {
        return Add(page, new Label(), x, y, w, h, text);
    }

    public Wizard(Catalog bundle, string initial = null)
    {
        catalog = bundle;
        Text = "Coke Setup Wizard";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Segoe UI", 9);
        ClientSize = new Size(540, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Add(this, page, 0, 0, 540, 338, "");
        Add(this, new Label(), 0, 338, 540, 2, "").BorderStyle = BorderStyle.Fixed3D;
        Add(this, back, 260, 352, 84, 26, "< &Back");
        Add(this, next, 345, 352, 84, 26, "&Next >");
        Add(this, cancel, 443, 352, 84, 26, "Cancel");
        AcceptButton = next;
        CancelButton = cancel;
        back.Click += (s, e) => ShowPage(step - 1);
        cancel.Click += (s, e) => Close();
        next.Click += (s, e) => Advance();
        this.initial = initial;
        games.View = View.Details;
        games.CheckBoxes = games.FullRowSelect = games.ShowItemToolTips = true;
        games.MultiSelect = games.HideSelection = false;
        games.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        games.Columns.Add("Game", 158);
        games.Columns.Add("Build", 117);
        games.Columns.Add("Coke", 98);
        games.Columns.Add("Profile", 98);
        games.SelectedIndexChanged += (s,e) => { if (!selecting) SelectTarget(); };
        games.ItemChecked += (s,e) => { if (!busy && !selecting && games.IsHandleCreated) UpdateSelection(); };
        profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        profiles.SelectedIndexChanged += (s,e) =>
        {
            if (selecting || Selected == null || profiles.SelectedItem == null) return;
            var t = Selected;
            t.Profile = (string)profiles.SelectedItem;
            t.Row.SubItems[1].Text = t.Build;
            t.Row.SubItems[3].Text = t.ProfileStatus;
            UpdateSelection();
        };
        FormClosing += (s,e) => e.Cancel = busy;
        ShowPage(0);
    }

    Target Selected { get { return games.SelectedItems.Count == 0 ? null : (Target)games.SelectedItems[0].Tag; } }
    List<Target> Chosen { get { return targets.Where(t => !t.Done && t.Row.Index >= 0 && t.Row.Checked).ToList(); } }

    void UpdateSelection()
    {
        if (step != 1 || busy || selecting) return;
        var chosen = Chosen;
        next.Enabled = !busy && chosen.Count > 0 && chosen.All(t => t.Profile != null);
        status.Text = chosen.Count + " selected   |   " + (chosen.Any(t => t.Profile == null)
            ? "Choose a profile for each checked game."
            : Selected == null ? "Select a row to see its profile." : Selected.Game.Describe(Selected.Profile));
    }

    void SelectTarget()
    {
        selecting = true;
        profiles.Items.Clear();
        var t = Selected;
        location.Text = t == null ? "No game selected." : t.Game.Root;
        profiles.Enabled = t != null && !t.Done;
        if (t != null)
        {
            profiles.Items.AddRange(t.Options.ToArray());
            profiles.SelectedItem = t.Profile;
        }
        selecting = false;
        UpdateSelection();
    }

    void FocusTarget(Target t)
    {
        if (t == null) return;
        t.Row.Selected = t.Row.Focused = true;
        t.Row.EnsureVisible();
        SelectTarget();
    }

    internal void TestChecklist(string[] files)
    {
        busy = true;
        foreach (var path in files)
        {
            var t = new Target(path, catalog);
            targets.Add(t);
            games.Items.Add(t.Row);
        }
        ShowPage(1);
        busy = false;
        if (targets.Count > 1 && targets[0].Options.Count > 1)
        {
            var a = targets[0];
            string original = a.Profile, other = targets[1].Profile;
            FocusTarget(a);
            profiles.SelectedItem = a.Options.First(x => x != original);
            FocusTarget(targets[1]);
            if (a.Profile == original || targets[1].Profile != other) throw new Exception("Profile overrides crossed rows");
            FocusTarget(a);
            profiles.SelectedItem = original;
        }
        foreach (var t in targets) t.Row.Checked = true;
        UpdateSelection();
        if (Chosen.Count != targets.Count || !next.Enabled) throw new Exception("Batch selection failed");
        ShowPage(2);
        ShowPage(1);
        if (Chosen.Count != targets.Count) throw new Exception("Lost selection on Back");
    }

    void Browse(object sender, EventArgs e)
    {
        using (var f = new OpenFileDialog { Title = "Add a Combat Mission game", InitialDirectory = Package.Folder(Selected == null ? null : Selected.Game), Filter = "Combat Mission game|CM *.exe" })
        {
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var t = targets.FirstOrDefault(x => String.Equals(x.Game.Exe, f.FileName, StringComparison.OrdinalIgnoreCase));
                if (t == null)
                {
                    t = new Target(f.FileName, catalog);
                    targets.Add(t);
                    games.Items.Add(t.Row);
                }
                t.Row.Checked = true;
                FocusTarget(t);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }
    }

    async void Advance()
    {
        if (busy) return;
        if (step == 3)
        {
            if (launch.Checked) OpenGame = targets.First(x => x.Done).Game.Exe;
            Close();
            return;
        }
        busy = true;
        next.Enabled = back.Enabled = cancel.Enabled = false;
        UseWaitCursor = true;
        try
        {
            if (step == 0 && targets.Count == 0)
            {
                next.Text = "Scanning...";
                if (!catalog.Mods.Any())
                {
                    var online = await System.Threading.Tasks.Task.Run(() => Window.Fetch(null));
                    foreach (var kv in online) catalog[kv.Key] = kv.Value;
                }
                var found = await System.Threading.Tasks.Task.Run(() => Game.Discover().Concat(new[] {initial})
                    .Where(x => !String.IsNullOrEmpty(x) && File.Exists(x) && !Package.Classic(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => Path.GetFileName(x))
                    .Select(x => new Target(x, catalog)).ToList());
                foreach (var t in found)
                {
                    t.Game.OfferRecovery(this);
                    targets.Add(t);
                    games.Items.Add(t.Row);
                    t.Row.Checked = String.Equals(initial, t.Game.Exe, StringComparison.OrdinalIgnoreCase);
                }
            }
            else if (step == 2)
            {
                var batch = Chosen;
                if (batch.Count == 0) throw new IOException("Check at least one game.");
                foreach (var t in batch)
                {
                    if (!File.Exists(t.Game.Exe)) throw new IOException("Game moved: " + t.Game.Exe);
                    if (System.Diagnostics.Process.GetProcessesByName(Path.GetFileNameWithoutExtension(t.Game.Exe)).Length > 0)
                        throw new IOException("Close " + t.Name + " before installing.");
                }
                foreach (var t in batch)
                {
                    next.Text = "Installing...";
                    await System.Threading.Tasks.Task.Run(() => t.Game.Install(t.Profile, true, true));
                    t.Done = true;
                    t.Row.Checked = false;
                    t.Row.SubItems[2].Text = t.ProxyStatus;
                    t.Row.SubItems[3].Text = t.ProfileStatus;
                }
            }
            ShowPage(step + 1);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message + (targets.Any(t => t.Done) ? "\nCompleted: " + String.Join(", ", targets.Where(t => t.Done).Select(t => t.Name)) : ""), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            ShowPage(step == 2 ? 1 : step);
        }
        finally
        {
            busy = false;
            UseWaitCursor = false;
            next.Text = step == 3 ? "&Finish" : step == 2 ? "&Install" : "&Next >";
            back.Enabled = step == 1 || step == 2;
            cancel.Enabled = step != 3;
            next.Enabled = true;
            UpdateSelection();
        }
    }

    static readonly Image art = Image.FromStream(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Coke.png"));
    static void Artwork(object sender, PaintEventArgs e)
    {
        e.Graphics.Clear(Color.Black);
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(art, -24, 0, 226, 338);
    }

    void ShowPage(int n)
    {
        step = n;
        page.Controls.Clear();
        page.BackColor = Color.White;
        next.Text = n == 3 ? "&Finish" : n == 2 ? "&Install" : "&Next >";
        next.Enabled = true;
        back.Enabled = n > 0 && n < 3;
        cancel.Enabled = n != 3;
        if (n == 0 || n == 3)
        {
            Add(page, new Panel(), 0, 0, 178, 338, "").Paint += Artwork;
            Line(193, 18, 337, 72, n == 0 ? "Welcome to the Coke\nSetup Wizard" : "Coke installation complete").Font = new Font("Segoe UI", 15, FontStyle.Bold);
            Line(194, 100, 323, 132, n == 0 ? "This wizard will install Coke for Combat Mission.\n\nSetup will find your games and check which profiles are available for each build.\n\nClose the game before you continue." : "Coke and the selected profiles are installed for " + targets.Count(t => t.Done) + " game(s).\n\nStart the game normally and check coke.log to confirm the profile loaded before enabling mods.");
            if (n == 3)
                Add(page, launch, 194, 239, 320, 26, "Open Coke Mod Manager").Checked = true;
            Line(194, 305, 330, 24, n == 0 ? "To continue, click Next." : "Click Finish to close Setup.");
        }
        else
        {
            Line(21, 15, 495, 32, n == 1 ? "Choose games to install Coke" : "Ready to install Coke").Font = new Font("Segoe UI", 13, FontStyle.Bold);
            Line(0, 61, 540, 2, "").BorderStyle = BorderStyle.Fixed3D;
            if (n == 1)
            {
                Line(18, 71, 390, 24, "Check each game to install Coke and its selected profile.");
                Add(page, new Button(), 429, 66, 92, 26, "Browse...").Click += Browse;
                selecting = true;
                Add(page, games, 18, 98, 503, 119, "");
                selecting = false;
                location.AutoEllipsis = true;
                Add(page, location, 18, 222, 503, 20, "");
                Line(18, 251, 95, 24, "Build profile");
                Add(page, profiles, 114, 247, 407, 26, profiles.Text);
                Add(page, status, 18, 279, 503, 34, "");
                if (targets.Any(t => t.ProxyStatus == "Installed*"))
                    Line(18, 314, 506, 22, "* A different Coke DLL is present. Setup will back it up before replacing it.");
                FocusTarget(Selected ?? targets.FirstOrDefault(t => t.Row.Checked) ?? targets.FirstOrDefault());
                UpdateSelection();
            }
            else
            {
                Line(19, 74, 500, 24, "Coke and a profile will be installed for " + Chosen.Count + " selected game(s).");
                var review = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White };
                Add(page, review, 19, 104, 502, 185, String.Join("\r\n\r\n", Chosen.Select(t =>
                    t.Name + "   /   " + t.Profile + "\r\n" + t.Game.Root + "\r\n" +
                    (File.Exists(t.Game.At("opengl32.dll")) ? "Back up and replace opengl32.dll." : "Add opengl32.dll.") +
                    (t.Game.Recommended.Contains(t.Profile) ? "" : " Manual override. This profile may not work."))));
                Line(19, 302, 500, 26, "Click Install to apply these changes. Other games stay unchanged.");
            }
        }
        next.Select();
    }
}
