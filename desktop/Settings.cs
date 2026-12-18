using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;

class CokeSettings : Form
{
    readonly DataGridView table = new DataGridView();
    readonly Label help = new Label();
    readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> docs = new Dictionary<string, string>();
    readonly Game game;
    readonly string original;
    const string Key = "coke_config.ini";
    static readonly Regex Pair = new Regex(@"^(\s*([\w.-]+)\s*=\s*)([^#;\r\n]*?)(\s*(?:[#;].*)?)$");
    static readonly Regex State = new Regex(@"(?im)^[ \t]*\[state\][^\r\n]*");
    public static string Patch(string text, IDictionary<string, string> edits)
    {
        var m = State.Match(text);
        string main = m.Success ? text.Substring(0, m.Index) : text;
        string tail = text.Substring(main.Length);
        var left = new Dictionary<string, string>(edits, StringComparer.OrdinalIgnoreCase);
        var lines = Regex.Split(main, "(\r\n|\n)");
        for (int i = 0; i < lines.Length; i += 2)
        {
            var pair = Pair.Match(lines[i]);
            string value;
            if (pair.Success && edits.TryGetValue(pair.Groups[2].Value, out value))
            {
                lines[i] = pair.Groups[1].Value + value + pair.Groups[4].Value;
                left.Remove(pair.Groups[2].Value);
            }
        }

        main = String.Concat(lines);
        if (left.Count > 0)
            main = main.TrimEnd() + "\r\n[display]\r\n" + String.Join("\r\n", left.Select(x => x.Key + "=" + x.Value)) + "\r\n\r\n";
        return main + tail;
    }

    public CokeSettings(Game g)
    {
        game = g;
        Text = "Coke settings  |  " + Path.GetFileName(g.Exe);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(795, 550);
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("Segoe UI", 10);
        original = File.Exists(g.At(Key)) ? File.ReadAllText(g.At(Key)) : Encoding.UTF8.GetString(g.Data[Key]);
        table.Dock = DockStyle.Fill;
        table.AllowUserToAddRows = table.AllowUserToDeleteRows = false;
        table.RowHeadersVisible = false;
        table.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        table.Columns.Add("section", "Section");
        table.Columns.Add("key", "Setting");
        table.Columns.Add("value", "Value");
        table.Columns[0].ReadOnly = table.Columns[1].ReadOnly = true;
        table.Columns[1].FillWeight = 170;
        string section = "General";
        var comments = new List<string>();
        foreach (var line in Regex.Split(State.Split(original)[0], @"\r?\n"))
        {
            var str = line.Trim();
            if (str.StartsWith("["))
            {
                section = str.Trim('[', ']');
                comments.Clear();
                continue;
            }

            if (str.StartsWith("#") || str.StartsWith(";"))
            {
                comments.Add(str.Substring(1).Trim());
                continue;
            }

            var pair = Pair.Match(line);
            if (!pair.Success)
                continue;
            var key = pair.Groups[2].Value;
            values[key] = pair.Groups[3].Value;
            docs[key] = String.Join(" ", comments.Skip(Math.Max(0, comments.Count - 3)));
            comments.Clear();
            if (!Regex.IsMatch(key, "^(profile|build_profile|game_profile)$", RegexOptions.IgnoreCase))
                table.Rows.Add(section, key, values[key]);
        }

        // Older configs may predate the four optional window bounds.
        foreach (var key in new[] { "min_window_width", "min_window_height", "max_window_width", "max_window_height" })
        {
            if (values.ContainsKey(key)) continue;
            values[key] = "0";
            docs[key] = "Window size in pixels. Zero leaves this bound unset.";
            table.Rows.Add("display", key, values[key]);
        }
        help.Dock = DockStyle.Bottom;
        help.Height = 82;
        help.Padding = new Padding(8);
        help.AutoEllipsis = true;
        table.SelectionChanged += (s, e) =>
        {
            if (table.CurrentRow != null)
                help.Text = docs[(string)table.CurrentRow.Cells[1].Value];
        };
        var save = new Button
        {
            Text = "Save && back up",
            Dock = DockStyle.Bottom,
            Height = 38
        };
        save.Click += (s, e) => SaveConfig();
        Controls.AddRange(new Control[] { table, help, save });
    }

    void SaveConfig()
    {
        try
        {
            table.EndEdit();
            var edits = new Dictionary<string, string>();
            foreach (DataGridViewRow row in table.Rows)
            {
                string key = (string)row.Cells[1].Value, v = Convert.ToString(row.Cells[2].Value).Trim();
                if (v == values[key])
                    continue;
                if (String.IsNullOrEmpty(v) || v.IndexOfAny("\r\n#;".ToCharArray()) >= 0)
                    throw new IOException("Invalid value for " + key);
                edits[key] = v;
            }

            if (edits.Count == 0)
            {
                Close();
                return;
            }

            if (File.Exists(game.At(Key)) && File.ReadAllText(game.At(Key)) != original)
                throw new IOException("Settings changed on disk. Reopen this editor.");
            game.Apply(new Dictionary<string, byte[]> { { Key, Encoding.UTF8.GetBytes(Patch(original, edits)) } });
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception e)
        {
            MessageBox.Show(this, e.Message);
        }
    }
}
