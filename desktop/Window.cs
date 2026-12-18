using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Net;

class Window : Form
{
    Catalog data = Bundle();
    Game game;
    List<Package> mods;
    HashSet<Package> forceOff = new HashSet<Package>();
    HashSet<Package> pending = new HashSet<Package>();
    ComboBox games = new ComboBox(), profiles = new ComboBox(), filter = new ComboBox();
    TextBox search = new TextBox(), info = new TextBox(), files = new TextBox();
    ListView list = new ListView();
    Label state = new Label();
    StatusStrip bar = new StatusStrip();
    ToolStripStatusLabel status = new ToolStripStatusLabel(), source = new ToolStripStatusLabel("Bundled catalog");
    ToolStripProgressBar progress = new ToolStripProgressBar();
    ToolStripButton review, launch, import, verify;
    bool drawing, working;
    Package Current
    {
        get
        {
            return list.SelectedItems.Count == 0 ? null : (Package)list.SelectedItems[0].Tag;
        }
    }

    static Catalog Bundle()
    {
        return new Catalog(k => Catalog.Read(Assembly.GetExecutingAssembly().GetManifestResourceStream(k)));
    }

    bool Ask(string text)
    {
        return MessageBox.Show(this, text, "Review changes", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    void Error(Exception e)
    {
        status.Text = "Failed: " + e.Message;
        MessageBox.Show(this, e.Message + "\n" + (e.InnerException == null ? "" : e.GetBaseException().Message), "Coke Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void Guard(Action a)
    {
        try
        {
            a();
        }
        catch (Exception e)
        {
            Error(e);
        }
    }

    async Task Work(string label, Func<Task<string>> action)
    {
        if (working)
            return;
        working = true;
        Enabled = false;
        UseWaitCursor = true;
        progress.Visible = true;
        status.Text = label;
        bar.Refresh();
        try
        {
            status.Text = await action();
        }
        catch (Exception ex)
        {
            Error(ex);
        }
        finally
        {
            Enabled = true;
            working = false;
            UseWaitCursor = false;
            progress.Visible = false;
        }
    }

    void ChangeGame()
    {
        game = null;
        forceOff.Clear();
        pending.Clear();
        profiles.Items.Clear();
        state.Text = "Select a game";
        if (games.SelectedItem != null)
        {
            game = new Game((string)games.SelectedItem, data);
            foreach (string k in game.Profiles())
                profiles.Items.Add(k);
            string cfg = game.At("coke_config.ini");
            string configured = File.Exists(cfg) ? Catalog.Field(File.ReadAllText(cfg), "profile").Replace('\\', '/') : "";
            if (profiles.Items.Contains(configured))
                profiles.SelectedItem = configured;
            else if (game.Recommended.Count > 0)
                profiles.SelectedIndex = 0;
            else
                state.Text = "Choose a profile manually. Companion apps run independently of Coke.";
        }

        Render();
    }

    async void Scan(string initial)
    {
        string old = initial ?? games.SelectedItem as string;
        await Work("Scanning Steam libraries and game folders...", async () =>
        {
            var found = await Task.Run(() => Game.Discover().OrderByDescending(x => x.EndsWith("CM Black Sea.exe")).ToList());
            if (old != null && File.Exists(old) && !found.Contains(old))
                found.Add(old);
            games.Items.Clear();
            games.Items.AddRange(found.ToArray());
            if (found.Count > 0)
                games.SelectedIndex = Math.Max(0, found.IndexOf(old));
            else
                ChangeGame();
            return "Scan complete at " + DateTime.Now.ToLongTimeString() + "   |   " + found.Count + " games   |   " + mods.Count + " catalog entries";
        });
    }

    async void RefreshRepo(string dir)
    {
        await Work(dir == null ? "Refreshing GitHub release and checking SHA-256..." : "Reading local release...", async () =>
        {
            Catalog next = await Task.Run(() =>
            {
                if (dir != null)
                    return new Catalog(k => File.ReadAllBytes(Path.Combine(dir, k)));
                using (var c = Package.ClientForGithub())
                    return new Catalog(k => c.DownloadData("https://github.com/aktionkokain/coke/releases/latest/download/" + k));
            });
            var checkedMods = Package.Load(next);
            data = next;
            mods = checkedMods;
            source.Text = dir == null ? "GitHub / aktionkokain/coke" : Path.GetFileName(dir);
            ChangeGame();
            return "Refresh complete   |   " + mods.Count + " entries   |   " + DateTime.Now.ToLongTimeString();
        });
    }

    string Version(Package m)
    {
        if (!m.Installed(game))
            return "-";
        if (!m.App)
            return data.ContainsKey(m.Key) && game.Same(m.Key) ? m.version : "Other build";
        var path = Path.Combine(m.Home, ".coke-version");
        return File.Exists(path) ? File.ReadAllText(path) : "Installed";
    }

    string ActionFor(Package m)
    {
        if (m.App)
            return m.Installed(game) ? "Archive" : "Install";
        if (!m.Active(game))
            return "Enable";
        return data.ContainsKey(m.Key) && !game.Same(m.Key) && !forceOff.Contains(m) ? "Replace" : "Disable";
    }

    void Render()
    {
        drawing = true;
        var selected = Current;
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var m in mods.OrderBy(m => m.name))
        {
            if ((m.name + " " + m.description + " " + m.category + " " + m.author).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            bool available = m.App || data.ContainsKey(m.Key);
            if (filter.SelectedIndex == 1 && !m.Fits(game) || filter.SelectedIndex == 2 && !m.Installed(game) || filter.SelectedIndex == 3 && !pending.Contains(m) || filter.SelectedIndex == 4 && !m.App)
                continue;
            string label = !m.Fits(game) ? "Other game" : !available ? "Source only" : m.Active(game) ? (m.App ? "Installed" : "Enabled") : m.Installed(game) ? "Disabled" : "Available";
            var row = new ListViewItem(new[] { pending.Contains(m) ? ActionFor(m) : "", m.name, label, Version(m), available ? m.version : "-", m.category, m.author, m.description });
            row.Tag = m;
            row.Checked = pending.Contains(m);
            list.Items.Add(row);
            if (!available || !m.Fits(game))
                row.ForeColor = SystemColors.GrayText;
            if (m == selected)
                row.Selected = true;
        }

        if (Current == null && list.Items.Count > 0)
            list.Items[0].Selected = true;
        list.EndUpdate();
        drawing = false;
        Details();
    }

    void Details()
    {
        review.Text = "Review changes (" + pending.Count + ")";
        review.Enabled = pending.Count > 0;
        var m = Current;
        launch.Enabled = m != null && m.App && m.Installed(game) && m.Fits(game);
        verify.Enabled = m != null && m.App;
        import.Enabled = m != null && m.App && m.Fits(game) && !m.Installed(game);
        info.Text = files.Text = "";
        if (m == null)
            return;
        info.Text = m.name + "\r\n\r\n" + m.description + "\r\n\r\nType   " + (m.App ? "Standalone app" : "Coke DLL") + "\r\nCategory   " + m.category + "\r\nAuthor   " + m.author + "\r\nGame   " + (m.games.Length == 0 ? "No title restriction declared" : String.Join(", ", m.games)) + "\r\n\r\nhttps://github.com/" + m.repository + "\r\n\r\n" + (m.App ? "Installed per Windows user. No Coke proxy required. Archive retains the entire folder." : data.ContainsKey(m.Key) ? "Check the row to queue a change. Native code runs inside the game on restart." : "Source only. No DLL was shipped in this release.");
        files.Text = m.App ? m.Launcher : game == null ? "" : game.At(m.Key) + "\r\n\r\n" + game.At(Game.Consent(m.Key)) + (m.settings == null ? "" : "\r\n\r\n" + game.At("coke/" + m.settings)) + (data.ContainsKey(m.Key) ? "\r\n\r\nRelease SHA-256\r\n" + Catalog.Hash(data[m.Key]) : "");
    }

    async void Commit()
    {
        if (game == null || pending.Count == 0)
            return;
        var todo = pending.ToArray();
        if (!Ask(game.Root + "\n\n" + String.Join("\n", todo.Select(m => ActionFor(m) + "   " + m.name + "   " + (m.App ? m.repository : Catalog.Hash(data[m.Key]).Substring(0, 12)))) + "\n\nNative DLLs run inside the game. Apps download from the listed publisher to LocalAppData. Backups are retained. Apply?"))
            return;
        await Work("Applying changes. Downloading selected apps may take several minutes...", async () =>
        {
            try
            {
                foreach (var m in todo.Where(x => x.App))
                {
                    if (m.Installed(game))
                        Directory.Move(m.Home, m.Home + ".backup-" + Guid.NewGuid().ToString("N"));
                    else
                        await Task.Run(() => m.Download());
                    pending.Remove(m);
                }

                var changes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in todo.Where(x => !x.App))
                    game.Plan(changes, m.Key, ActionFor(m) != "Disable", m.settings);
                if (changes.Count > 0)
                    await Task.Run(() => game.Apply(changes));
                forceOff.Clear();
                pending.Clear();
                return "Applied " + todo.Length + " changes. Restart the game for native mods.";
            }
            finally
            {
                Render();
            }
        });
    }

    async void Import()
    {
        var m = Current;
        using (var d = new OpenFileDialog
        {
            Filter = "Publisher release ZIP|*.zip"
        }

        )
        {
            if (d.ShowDialog() != DialogResult.OK || !Ask("Install this local archive in " + m.Home + "?\n" + d.FileName))
                return;
            await Work("Checking and extracting ZIP...", async () =>
            {
                await Task.Run(() => Package.Extract(d.FileName, m.Home, m.entry, "Local ZIP"));
                pending.Remove(m);
                Render();
                return m.name + " installed.";
            });
        }
    }

    ToolStripButton Cmd(ToolStrip strip, string text, Action a)
    {
        var b = new ToolStripButton(text);
        strip.Items.Add(b);
        b.Click += (s, e) => Guard(a);
        return b;
    }

    void Row(FlowLayoutPanel row, string title, Control c, int width)
    {
        row.Controls.Add(new Label { Text = title, AutoSize = true, Margin = new Padding(8, 7, 3, 0) });
        c.Width = width;
        row.Controls.Add(c);
        if (c is ComboBox)
            ((ComboBox)c).DropDownStyle = ComboBoxStyle.DropDownList;
    }

    public Window(string initial = null)
    {
        Text = "Coke Mod Manager  |  Combat Mission";
        Font = new Font("Segoe UI", 9);
        ClientSize = new Size(1190, 640);
        MinimumSize = new Size(1080, 490);
        StartPosition = FormStartPosition.CenterScreen;
        mods = Package.Load(data);
        var tools = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            Padding = new Padding(5, 5, 0, 5)
        };
        Cmd(tools, "Scan games", () => Scan(null));
        Cmd(tools, "Browse...", () =>
        {
            using (var f = new OpenFileDialog
            {
                Filter = "Combat Mission|CM *.exe"
            }

            )
                if (f.ShowDialog() == DialogResult.OK)
                    Scan(f.FileName);
        });
        Cmd(tools, "Coke Setup", () =>
        {
            using (var w = new Wizard(data, game == null ? null : game.Exe))
            {
                w.ShowDialog(this);
                Scan(w.OpenGame);
            }
        });
        Cmd(tools, "Set profile", () =>
        {
            string k = profiles.SelectedItem as string;
            if (k == null)
                throw new IOException("Choose a profile first.");
            if (Ask(game.Describe(k) + "\n\nInstall " + k + " and set profile= in coke_config.ini?"))
            {
                game.Install(k, false, true);
                status.Text = "Profile selected. Restart to verify.";
                ChangeGame();
            }
        });
        tools.Items.Add(new ToolStripSeparator());
        Cmd(tools, "Refresh GitHub", () => RefreshRepo(null));
        Cmd(tools, "Local dist...", () =>
        {
            using (var d = new FolderBrowserDialog())
                if (d.ShowDialog() == DialogResult.OK)
                    RefreshRepo(d.SelectedPath);
        });
        verify = Cmd(tools, "Check ZIP", async () =>
        {
            var m = Current;
            await Work("Checking publisher ZIP without installing...", () => Task.Run(() => m.Download(true)));
        });
        import = Cmd(tools, "Import ZIP", Import);
        launch = Cmd(tools, "Launch app", () => Process.Start(new ProcessStartInfo(Current.Launcher) { WorkingDirectory = Current.Home }));
        Cmd(tools, "Launch game", () =>
        {
            if (game != null)
                Process.Start(new ProcessStartInfo(game.Exe) { WorkingDirectory = game.Root });
        });
        tools.Items.Add(new ToolStripSeparator());
        review = Cmd(tools, "Review changes", Commit);
        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 33
        };
        Row(top, "Game", games, 530);
        Row(top, "Profile", profiles, 365);
        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 34
        };
        Row(filters, "Find", search, 200);
        Row(filters, "Show", filter, 125);
        filter.Items.AddRange(new[] { "All mods", "This game", "Installed", "Queued", "Companions" });
        filter.SelectedIndex = 0;
        state.Margin = new Padding(10, 6, 0, 0);
        state.Size = new Size(600, 27);
        filters.Controls.Add(state);
        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Width = 1190,
            SplitterDistance = 875,
            FixedPanel = FixedPanel.Panel2
        };
        split.Panel1.Controls.Add(list);
        list.Dock = DockStyle.Fill;
        list.View = View.Details;
        list.FullRowSelect = true;
        list.GridLines = true;
        list.HideSelection = false;
        list.MultiSelect = false;
        list.CheckBoxes = true;
        int i = 0;
        foreach (var h in new[]
        {
            "Queue",
            "Name",
            "Status",
            "Installed",
            "Catalog",
            "Category",
            "Author",
            "Description"
        }

        )
            list.Columns.Add(h, new[] { 90, 155, 100, 95, 80, 92, 95, 380 }[i++]);
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill
        };
        split.Panel2.Controls.Add(tabs);
        foreach (var t in new[]
        {
            info,
            files
        }

        )
        {
            var p = new TabPage(t == info ? "Metadata" : "Contents");
            tabs.TabPages.Add(p);
            t.Multiline = true;
            t.ReadOnly = true;
            t.Dock = DockStyle.Fill;
            t.BackColor = Color.White;
            t.ScrollBars = ScrollBars.Vertical;
            t.BorderStyle = BorderStyle.None;
            p.Padding = new Padding(12);
            p.BackColor = Color.White;
            p.Controls.Add(t);
        }

        progress.Style = ProgressBarStyle.Marquee;
        progress.Visible = false;
        status.Spring = true;
        status.TextAlign = ContentAlignment.MiddleLeft;
        bar.Items.AddRange(new ToolStripItem[] { progress, status, source });
        Controls.AddRange(new Control[] { split, filters, top, tools, bar });
        games.SelectedIndexChanged += (s, e) => Guard(ChangeGame);
        profiles.SelectedIndexChanged += (s, e) =>
        {
            if (game != null)
                state.Text = game.Describe(profiles.SelectedItem as string);
        };
        search.TextChanged += (s, e) => Render();
        filter.SelectedIndexChanged += (s, e) => Render();
        list.SelectedIndexChanged += (s, e) =>
        {
            if (!drawing)
                Details();
        };
        var menu = new ContextMenuStrip();
        menu.Items.Add("Queue disable (keep installed DLL)", null, (s, e) =>
        {
            var m = Current;
            if (m == null || m.App || !m.Active(game) || !data.ContainsKey(m.Key))
                return;
            forceOff.Add(m);
            pending.Add(m);
            Render();
        });
        list.ContextMenuStrip = menu;
        list.ItemCheck += (s, e) =>
        {
            if (drawing)
                return;
            var m = (Package)list.Items[e.Index].Tag;
            if (!m.Fits(game) || (!m.App && !data.ContainsKey(m.Key)))
            {
                e.NewValue = e.CurrentValue;
                status.Text = "Unavailable for this game or release.";
                return;
            }

            if (e.NewValue == CheckState.Checked)
                pending.Add(m);
            else
            {
                pending.Remove(m);
                forceOff.Remove(m);
            }

            list.Items[e.Index].Text = pending.Contains(m) ? ActionFor(m) : "";
            Details();
        };
        FormClosing += (s, e) => e.Cancel = working;
        Shown += (s, e) => Scan(initial);
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            if (args.Length > 0 && args[0] == "--test")
            {
                Tests.Run(Bundle(), args[1]);
                return 0;
            }

            if (Path.GetFileName(Application.ExecutablePath).Equals("CokeManager.exe", StringComparison.OrdinalIgnoreCase))
                Application.Run(new Window());
            else
                using (var w = new Wizard(Bundle()))
                {
                    Application.Run(w);
                    if (w.OpenGame != null)
                        Application.Run(new Window(w.OpenGame));
                }

            return 0;
        }
        catch (Exception e)
        {
            if (args.Length > 0)
                Console.Error.WriteLine(e);
            else
                MessageBox.Show(e.ToString());
            return 1;
        }
    }
}
