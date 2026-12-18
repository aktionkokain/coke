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
    readonly ComboBox games = new ComboBox(), profiles = new ComboBox();
    readonly Label status = new Label();
    readonly CheckBox launch = new CheckBox();
    int step;
    Game game;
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
        games.DropDownStyle = profiles.DropDownStyle = ComboBoxStyle.DropDownList;
        games.SelectedIndexChanged += (s, e) => Detect();
        profiles.SelectedIndexChanged += (s, e) =>
        {
            next.Enabled = profiles.SelectedIndex >= 0;
            if (game != null)
                status.Text = game.Describe(profiles.SelectedItem as string);
        };
        if (initial != null)
        {
            games.Items.Add(initial);
            games.SelectedIndex = 0;
        }

        ShowPage(0);
    }

    void Detect()
    {
        var previous = game != null && game.Exe == games.SelectedItem as string ? profiles.SelectedItem as string : null;
        profiles.Items.Clear();
        game = null;
        next.Enabled = false;
        if (games.SelectedItem == null)
        {
            status.Text = "Browse to the game executable.";
            return;
        }

        try
        {
            game = new Game((string)games.SelectedItem, catalog);
            game.OfferRecovery(this);
            foreach (string k in game.Profiles())
                profiles.Items.Add(k);
            if (previous != null && profiles.Items.Contains(previous))
                profiles.SelectedItem = previous;
            else if (game.Recommended.Count > 0)
                profiles.SelectedIndex = 0;
            else
                status.Text = "No automatic match. Choose a profile manually to continue.";
        }
        catch (Exception ex)
        {
            status.Text = ex.Message;
            next.Enabled = false;
        }
    }

    async void Advance()
    {
        try
        {
            if (step == 0 && !catalog.Mods.Any())
            {
                next.Enabled = false;
                next.Text = "Loading...";
                try
                {
                    var online = await System.Threading.Tasks.Task.Run(() => Window.Fetch(null));
                    foreach (var kv in online)
                        catalog[kv.Key] = kv.Value;
                }
                finally
                {
                    next.Enabled = true;
                    next.Text = "&Next >";
                }
            }

            if (step == 3)
            {
                if (launch.Checked)
                    OpenGame = game.Exe;
                Close();
                return;
            }

            if (step == 2)
            {
                next.Enabled = back.Enabled = cancel.Enabled = false;
                UseWaitCursor = true;
                Update();
                try
                {
                    game.Install((string)profiles.SelectedItem, true, true);
                }
                finally
                {
                    UseWaitCursor = false;
                    next.Enabled = back.Enabled = cancel.Enabled = true;
                }
            }

            ShowPage(step + 1);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            Line(194, 100, 323, 132, n == 0 ? "This wizard will install Coke for Combat Mission.\n\nSetup will find your games and check which profiles are available for each build.\n\nClose the game before you continue." : "Coke and the selected profile are installed.\n\nStart the game normally and check coke.log to confirm the profile loaded before enabling mods.");
            if (n == 3)
                Add(page, launch, 194, 239, 320, 26, "Open Coke Mod Manager").Checked = true;
            Line(194, 305, 330, 24, n == 0 ? "To continue, click Next." : "Click Finish to close Setup.");
        }
        else
        {
            Line(21, 15, 495, 32, n == 1 ? "Select a game and profile" : "Ready to install Coke").Font = new Font("Segoe UI", 13, FontStyle.Bold);
            Line(0, 61, 540, 2, "").BorderStyle = BorderStyle.Fixed3D;
            if (n == 1)
            {
                Line(23, 83, 480, 22, "Combat Mission executable");
                Add(page, games, 24, 107, 395, 26, games.Text);
                games.DropDownWidth = 600;
                Add(page, new Button(), 426, 105, 90, 28, "Browse...").Click += (s, e) =>
                {
                    using (var f = new OpenFileDialog
                    {
                        Title = "Locate a Combat Mission game",
                        InitialDirectory = Package.Folder(game),
                        Filter = "Combat Mission game|CM *.exe"
                    }

                    )
                    {
                        if (f.ShowDialog(this) != DialogResult.OK)
                            return;
                        if (!games.Items.Contains(f.FileName))
                            games.Items.Add(f.FileName);
                        games.SelectedItem = f.FileName;
                    }
                };
                Line(23, 163, 490, 22, "Build profile");
                Add(page, profiles, 24, 188, 492, 26, profiles.Text);
                Add(page, status, 23, 233, 490, 88, "");
                if (games.Items.Count == 0)
                {
                    status.Text = "Scanning for Combat Mission games...";
                    page.Refresh();
                    foreach (string path in Game.Discover().Where(x => !Package.Classic(x)).OrderByDescending(x => x.EndsWith("CM Black Sea.exe")))
                        games.Items.Add(path);
                    if (games.Items.Count > 0)
                        games.SelectedIndex = 0;
                }

                Detect();
            }
            else
            {
                Line(23, 78, 496, 110, "Destination folder\n" + game.Root + "\n\nProfile\n" + profiles.SelectedItem);
                Line(23, 187, 492, 91, (File.Exists(game.At("opengl32.dll")) ? "Setup will replace and back up the existing opengl32.dll. " : "Setup will add opengl32.dll. ") + "Setup will use the selected profile. Enabled mods load at startup. " + game.Describe((string)profiles.SelectedItem));
                Line(23, 302, 490, 26, "Click Install to begin, or Back to review your selection.");
            }
        }

        next.Select();
    }
}
