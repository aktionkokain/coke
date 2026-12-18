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
    ComboBox scope = new ComboBox(), category = new ComboBox();
    HashSet<Package> replace = new HashSet<Package>();
    ToolStripButton download, update;
    static string LocalRepo()
    {
        var here = AppDomain.CurrentDomain.BaseDirectory;
        return new[]
        {
            Path.Combine(here, "Combat-Mission-Mods"),
            Path.GetFullPath(Path.Combine(here, "..", "..", "Combat-Mission-Mods"))
        }.FirstOrDefault(d => File.Exists(Path.Combine(d, "core", "SHA256SUMS.txt")));
    }

    public static Catalog Fetch(string dir, bool web = false)
    {
        var core = Bundle();
        if (!web && dir == null)
            dir = LocalRepo();
        Catalog add;
        if (dir != null)
            add = new Catalog(k => File.ReadAllBytes(Path.Combine(dir, "core", k)), false);
        else
            using (var client = Package.ClientForGithub())
                add = new Catalog(k => client.DownloadData(Package.Feed + k), false);
        foreach (var kv in add)
            core.Add(kv.Key, kv.Value);
        Package.Load(core);
        return core;
    }

    void StartGame(bool safe)
    {
        if (game == null)
            return;
        var start = new ProcessStartInfo(game.Exe)
        {
            WorkingDirectory = game.Root,
            UseShellExecute = false
        };
        if (safe)
            start.EnvironmentVariables["COKE_SAFE_START"] = "1";
        Process.Start(start);
        status.Text = safe ? "Safe start requested for this launch only." : "Started " + Path.GetFileName(game.Exe);
    }

    async void SaveDownload()
    {
        var m = Current;
        if (m == null || !m.Manual)
            return;
        if (m.id == "combat-mission-aio" && String.IsNullOrEmpty(m.sha256))
        {
            Process.Start("https://github.com/Yuimi062/Combat-Mission-AIO/archive/abebe3d0b67b1a40b07e25843c22a6690da5f40f.zip");
            return;
        }

        using (var dialog = new SaveFileDialog
        {
            FileName = m.asset,
            Filter = "ZIP archive|*.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        }

        )
        {
            if (dialog.ShowDialog() != DialogResult.OK)
                return;
            string dest = dialog.FileName;
            await Work("Downloading and verifying " + m.name + "...", () => Task.Run(() =>
            {
                var f = m.Payload();
                try
                {
                    File.Copy(f, dest, false);
                }
                finally
                {
                    m.ReleaseFile(f);
                }

                return "Saved " + dest;
            }));
        }
    }

    bool Different(Package m)
    {
        return !m.App && !m.Content && !m.Manual && m.Installed(game) && data.ContainsKey(m.Key) && !game.Same(m.Key);
    }

    bool NewVersion(Package m)
    {
        if (!m.Installed(game))
            return false;
        Version before, after;
        return System.Version.TryParse(Version(m).TrimStart('v'), out before) && System.Version.TryParse(m.version.TrimStart('v'), out after) && after > before;
    }

    void QueueReplace()
    {
        var m = Current;
        if (m == null || (!Different(m) && !NewVersion(m)))
            return;
        if (!replace.Add(m))
        {
            replace.Remove(m);
            pending.Remove(m);
        }
        else
            pending.Add(m);
        Render();
    }

    Game game;
    List<Package> mods;
    HashSet<Package> forceOff = new HashSet<Package>();
    HashSet<Package> pending = new HashSet<Package>();
    ComboBox games = new ComboBox(), profiles = new ComboBox(), filter = new ComboBox();
    TextBox search = new TextBox(), info = new TextBox(), files = new TextBox();
    ListView list = new ListView();
    Label state = new Label();
    StatusStrip bar = new StatusStrip();
    ToolStripStatusLabel status = new ToolStripStatusLabel(), source = new ToolStripStatusLabel("Waiting for catalog");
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
        replace.Clear();
        pending.Clear();
        profiles.Items.Clear();
        state.Text = "Select a game";
        if (games.SelectedItem != null)
        {
            game = new Game((string)games.SelectedItem, data);
            game.OfferRecovery(this);
            if (!Package.Classic(game.Exe))
                foreach (string k in game.Profiles())
                    profiles.Items.Add(k);
            string cfg = game.At("coke_config.ini");
            string configured = File.Exists(cfg) ? Catalog.Field(File.ReadAllText(cfg), "profile").Replace('\\', '/') : "";
            if (profiles.Items.Contains(configured))
                profiles.SelectedItem = configured;
            else if (game.Recommended.Count > 0)
                profiles.SelectedIndex = 0;
            else
                state.Text = "No recommended Coke profile.";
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
            return "Scan complete at " + DateTime.Now.ToLongTimeString() + "   |   " + found.Count + " games   |   " + mods.Count + " catalog entries   |   " + mods.Count(m => m.Installed(game)) + " installed";
        });
    }

    async void RefreshRepo(string dir)
    {
        if (pending.Count != 0 && !Ask("Refreshing the catalog clears your queued changes. Continue?"))
            return;
        await Work(dir == null ? "Refreshing GitHub release and checking SHA-256..." : "Reading local release...", async () =>
        {
            Catalog next = await Task.Run(() => Fetch(dir, dir == null));
            var checkedMods = Package.Load(next);
            data = next;
            mods = checkedMods;
            Package.Local = dir ?? LocalRepo();
            source.Text = dir == null ? "Combat-Mission-Mods • GitHub" : "Local library";
            ChangeGame();
            return "Refresh complete  •  " + mods.Count + " entries  •  " + mods.Count(NewVersion) + " updates  •  " + mods.Count(Different) + " different DLLs  •  " + DateTime.Now.ToLongTimeString();
        });
    }

    string Version(Package m)
    {
        if (!m.Installed(game))
            return "-";
        if (m.Content)
            return File.ReadLines(m.Receipt(game)).Skip(1).FirstOrDefault() ?? "Local";
        if (!m.App)
            return data.ContainsKey(m.Key) && game.Same(m.Key) ? m.version : m.TrackedVersion(game);
        var path = Path.Combine(m.Home, ".coke-version");
        return File.Exists(path) ? File.ReadAllText(path) : "Installed";
    }

    string ActionFor(Package m)
    {
        if (replace.Contains(m))
            return NewVersion(m) ? "Update" : "Replace";
        if (m.App || m.Content)
            return m.Installed(game) ? "Archive" : "Install";
        if (!m.Installed(game))
            return "Install";
        return m.Active(game) ? "Disable" : Different(m) ? "Replace and enable" : "Enable";
    }

    void Render()
    {
        drawing = true;
        var selected = Current;
        list.BeginUpdate();
        list.Items.Clear();
        foreach (var m in mods.OrderByDescending(m => m.Active(game)).ThenByDescending(m => m.Installed(game)).ThenBy(m => m.name))
        {
            if ((m.name + " " + m.description + " " + m.category + " " + m.author).IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (scope.SelectedIndex == 1 && m.engine != "CMx1" || scope.SelectedIndex == 2 && m.engine == "CMx1" || scope.SelectedIndex >= 3 && !m.ForTitle(Package.Titles[scope.SelectedIndex - 3]))
                continue;
            if (category.SelectedIndex > 0 && m.category != category.Text)
                continue;
            bool available = m.Content || m.Manual || m.App || data.ContainsKey(m.Key);
            if (filter.SelectedIndex == 1 && !m.Fits(game) || filter.SelectedIndex == 2 && !m.Installed(game) || filter.SelectedIndex == 3 && !pending.Contains(m) || filter.SelectedIndex == 4 && !m.App || filter.SelectedIndex == 5 && !NewVersion(m) && !Different(m))
                continue;
            string label = m.Manual ? "Download ZIP" : !m.Fits(game) ? "Other game" : !available ? "Unavailable" : NewVersion(m) ? "Update available" : Different(m) ? "DLL differs" : m.Active(game) ? (m.App || m.Content ? "Installed" : "Enabled") : m.Installed(game) ? "Disabled" : "Available";
            var row = new ListViewItem(new[] { pending.Contains(m) ? ActionFor(m) : "", m.name, label, Version(m), available ? m.version : "-", m.category, m.author, m.description });
            row.Tag = m;
            row.Checked = replace.Contains(m) || m.Active(game) != pending.Contains(m);
            list.Items.Add(row);
            if (!available || (!m.Fits(game) && !m.Manual))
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
        download.Enabled = m != null && m.Manual;
        update.Enabled = m != null && m.Fits(game) && (Different(m) || NewVersion(m));
        update.Text = m != null && replace.Contains(m) ? "Undo update" : m != null && Different(m) ? "Replace DLL" : "Update";
        launch.Enabled = m != null && m.App && m.Installed(game) && m.Fits(game);
        verify.Enabled = m != null && m.App;
        import.Enabled = m != null && m.App && m.Fits(game) && !m.Installed(game);
        info.Text = files.Text = "";
        if (m == null)
            return;
        string title = m.games.Length == 0 ? "All CMx2 games" : String.Join(", ", m.games);
        info.Text = m.name + "\r\n\r\n" + m.description + "\r\n\r\n" + (m.engine ?? "CMx2") + "  •  " + m.category + "\r\n" + title + "\r\n\r\n" + m.author + "\r\n" + m.repository + "\r\n\r\n" + (m.Manual ? "Click Download ZIP. Setup is manual." : m.Content ? "Check to install. Uncheck to archive. Existing unrelated files are preserved." : m.App ? "Standalone app. No Coke installation required." : Different(m) ? "Installed DLL differs from this release. Replace DLL queues a backed-up replacement." : "Checked means enabled. Uncheck to disable at next launch.");
        files.Text = m.Content ? m.target + " / " + m.entry + "\r\n" + (m.size / 1048576.0).ToString("0.0") + " MB" : m.Manual ? m.entry : m.App ? m.Launcher : game == null ? "" : game.At(m.Key) + "\r\n\r\n" + game.At(Game.Consent(m.Key));
        files.Text += "\r\n\r\nSHA-256\r\n" + m.sha256;
    }

    async void Commit()
    {
        if (game == null || pending.Count == 0)
            return;
        var todo = pending.ToArray();
        foreach (var group in mods.Where(x => !String.IsNullOrEmpty(x.group)).GroupBy(x => x.group))
        {
            if (group.Count(x => replace.Contains(x) || x.Active(game) != pending.Contains(x)) > 1)
            {
                MessageBox.Show(this, "Choose only one " + group.Key + " variant.");
                return;
            }
        }

        string summary = game.Root + "\n\n" + String.Join("\n", todo.Take(17).Select(m => ActionFor(m) + "   " + m.name)) + (todo.Length > 17 ? "\nPlus " + (todo.Length - 17) + " more" : "");
        if (!Ask(summary + "\n\nApply these changes?" + (todo.Any(m => m.kind == "native") ? " Native DLLs run inside the game." : "")))
            return;
        await Work("Applying changes. Downloading selected apps may take several minutes...", async () =>
        {
            try
            {
                foreach (var m in todo.Where(x => x.Content).OrderByDescending(x => x.Present(game)))
                {
                    status.Text = ActionFor(m) + "  •  " + m.name;
                    bar.Refresh();
                    await Task.Run(() =>
                    {
                        bool upgrade = replace.Contains(m);
                        m.ToggleContent(game, upgrade);
                    });
                    pending.Remove(m);
                    replace.Remove(m);
                }

                foreach (var m in todo.Where(x => x.App))
                {
                    string backup = m.Home + ".backup-" + Guid.NewGuid().ToString("N");
                    bool exists = m.Installed(game);
                    if (exists)
                        Directory.Move(m.Home, backup);
                    try
                    {
                        if (!exists || replace.Contains(m))
                            await Task.Run(() => m.Download());
                    }
                    catch
                    {
                        if (exists && !Directory.Exists(m.Home))
                            Directory.Move(backup, m.Home);
                        throw;
                    }

                    replace.Remove(m);
                    pending.Remove(m);
                }

                var changes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var m in todo.Where(x => x.kind == "native"))
                {
                    bool enable = ActionFor(m) != "Disable";
                    game.Plan(changes, m.Key, enable, m.settings);
                    if (enable)
                        changes[m.VersionFile] = m.VersionRecord(data[m.Key]);
                }
                if (changes.Count > 0)
                    await Task.Run(() => game.Apply(changes));
                forceOff.Clear();
                replace.Clear();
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
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Package.Local = LocalRepo();
        if (Package.Local != null)
        {
            data = Fetch(Package.Local);
            source.Text = "Local • Combat-Mission-Mods";
        }

        mods = Package.Load(data);
        var tools = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            Padding = new Padding(5, 5, 0, 5)
        };
        Cmd(tools, "Scan games", () => Scan(null));
        Cmd(tools, "Find game...", () =>
        {
            using (var f = new OpenFileDialog
            {
                InitialDirectory = Package.Folder(game),
                Title = "Find a Combat Mission game executable",
                Filter = "Combat Mission games|CM *.exe;CMBO.exe;CMBB.exe;CMAK.exe"
            }

            )
                if (f.ShowDialog() == DialogResult.OK)
                    Scan(f.FileName);
        });
        Cmd(tools, "Coke Setup", () =>
        {
            if (game != null && Package.Classic(game.Exe))
                throw new IOException("Coke is for CMx2 games.");
            using (var w = new Wizard(data, game == null ? null : game.Exe))
            {
                w.ShowDialog(this);
                Scan(w.OpenGame);
            }
        });
        Cmd(tools, "Use profile", () =>
        {
            string k = profiles.SelectedItem as string;
            if (k == null)
                throw new IOException("Choose a profile first.");
            if (Ask("Use " + Path.GetFileNameWithoutExtension(k) + " for " + Path.GetFileNameWithoutExtension(game.Exe) + " on the next launch?" + (game.Recommended.Contains(k) ? "" : "\n\nThis profile may be incompatible.")))
            {
                game.Install(k, false, true);
                status.Text = "Profile selected. Restart to verify.";
                ChangeGame();
            }
        });
        tools.Items.Add(new ToolStripSeparator());
        Cmd(tools, "Coke settings", () =>
        {
            if (game == null || Package.Classic(game.Exe))
                throw new IOException("Select a CMx2 game.");
            using (var editor = new CokeSettings(game))
                if (editor.ShowDialog(this) == DialogResult.OK)
                    status.Text = "Settings saved. Restart the game to apply.";
        });
        Cmd(tools, "Refresh GitHub", () => RefreshRepo(null));
        var advanced = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            Dock = DockStyle.Top
        };
        Cmd(advanced, "Open local library...", () =>
        {
            using (var d = new FolderBrowserDialog())
                if (d.ShowDialog() == DialogResult.OK)
                    RefreshRepo(d.SelectedPath);
        });
        verify = Cmd(advanced, "Verify app download", async () =>
        {
            var m = Current;
            await Work("Checking publisher ZIP without installing...", () => Task.Run(() => m.Download(true)));
        });
        import = Cmd(advanced, "Install app from ZIP...", Import);
        launch = Cmd(tools, "Launch app", () => Process.Start(new ProcessStartInfo(Current.Launcher) { WorkingDirectory = Current.Home }));
        Cmd(tools, "Launch game", () => StartGame(false));
        Cmd(advanced, "Safe start once", () => StartGame(true));
        download = Cmd(advanced, "Download ZIP", SaveDownload);
        update = Cmd(tools, "Update", QueueReplace);
        tools.Items.Add(new ToolStripSeparator());
        review = Cmd(tools, "Review changes", Commit);
        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 33
        };
        Row(top, "Install to", games, 447);
        Row(top, "Profile", profiles, 270);
        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 34
        };
        Row(filters, "Find", search, 155);
        Row(filters, "Engine / game", scope, 217);
        scope.Items.AddRange(new[] { "All games", "CMx1", "CMx2" });
        scope.Items.AddRange(Package.Names);
        scope.SelectedIndex = 0;
        Row(filters, "Category", category, 145);
        category.Items.AddRange(new[] { "All categories", "Overhaul", "Quality of life", "Campaign", "Graphics", "Other" });
        category.SelectedIndex = 0;
        category.SelectedIndexChanged += (s, e) => Render();
        scope.SelectedIndexChanged += (s, e) => Render();
        Row(filters, "Show", filter, 125);
        filter.Items.AddRange(new[] { "All mods", "This game", "Installed", "Queued", "Companions", "Updates / changed" });
        filter.SelectedIndex = 0;
        state.Margin = new Padding(10, 6, 0, 0);
        state.Size = new Size(250, 27);
        top.Controls.Add(state);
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
            "Active",
            "Name",
            "Status",
            "Installed",
            "Catalog",
            "Category",
            "Author",
            "Description"
        }

        )
            list.Columns.Add(h, new[] { 86, 220, 121, 84, 76, 96, 140, 320 }[i++]);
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
        Controls.AddRange(new Control[] { split, filters, top, advanced, tools, bar });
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
        list.ItemCheck += (s, e) =>
        {
            if (drawing)
                return;
            var m = (Package)list.Items[e.Index].Tag;
            if (m.Manual || !m.Fits(game) || (!m.Content && !m.App && !data.ContainsKey(m.Key)))
            {
                e.NewValue = e.CurrentValue;
                status.Text = m.Manual ? "Use Download ZIP for this entry." : "Select the matching game under Install to.";
                return;
            }

            replace.Remove(m);
            if ((e.NewValue == CheckState.Checked) != m.Active(game))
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
        Shown += (s, e) =>
        {
            Scan(initial);
        };
        if (mods.Count == 0)
            Shown += async (s, e) =>
            {
                while (working && !IsDisposed)
                    await Task.Delay(100);
                if (!IsDisposed)
                    RefreshRepo(null);
            };
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var context = Type.GetType("System.AppContext");
            if (context != null)
                foreach (string key in new[] { "Switch.System.IO.UseLegacyPathHandling", "Switch.System.IO.BlockLongPaths" })
                    context.GetMethod("SetSwitch").Invoke(null, new object[] { key, false });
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
