using System.Diagnostics;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class Game
{
    string Journal { get { return At(".coke-transaction"); } }

    string ManagedPath(string key)
    {
        if (!Regex.IsMatch(key, @"\A(opengl32\.dll|coke_config\.ini|profiles/CM [\w .-]+\.exe/[\w-]+\.ini|coke/[\w-]+\.(dll|ini|version)|coke/user_consent_[\w-]+\.txt)\z", RegexOptions.IgnoreCase))
            throw new InvalidDataException("Unexpected Coke destination " + key);
        string dest = At(key);
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(dest)); dir != null; dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked directory " + dir);
        if (File.Exists(dest) && (File.GetAttributes(dest) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked file " + dest);
        return dest;
    }

    static void WriteNew(string path, byte[] bytes)
    {
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }

    void CheckClosed()
    {
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)).Length > 0)
            throw new IOException("Close the game first.");
    }

    public void OfferRecovery(IWin32Window owner)
    {
        if (File.Exists(Journal) && MessageBox.Show(owner, "A Coke installation was interrupted in " + Root +
            ". Restore the previous files?", "Recover installation", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            Recover();
    }

    public void Recover()
    {
        CheckClosed();
        using (var guard = new FileStream(Journal + ".lock", FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            Rollback();
    }

    void Rollback()
    {
        var errors = new List<Exception>();
        foreach (var line in File.ReadAllLines(Journal).Reverse())
        {
            try
            {
                var fields = line.Split('|');
                if (fields.Length != 4 || !Regex.IsMatch(fields[1], "^[a-f0-9]{32}$"))
                    throw new InvalidDataException("Damaged transaction record.");
                string dest = ManagedPath(fields[0]), prefix = dest + "." + fields[1];
                string backup = prefix + ".bak", staged = prefix + ".new";
                string current = File.Exists(dest) ? Package.Digest(dest) : "-";
                if (current != fields[2])
                {
                    if (current != "-" && current != fields[3])
                        throw new IOException("Modified file retained at " + dest);
                    if (fields[2] != "-" && (!File.Exists(backup) || Package.Digest(backup) != fields[2] ||
                        (File.GetAttributes(backup) & FileAttributes.ReparsePoint) != 0))
                        throw new IOException("Missing or modified backup " + backup);
                    if (current != "-") File.Move(dest, prefix + ".interrupted");
                    if (fields[2] != "-") File.Move(backup, dest);
                }
                if (File.Exists(staged) && Package.Digest(staged) == fields[3]) File.Delete(staged);
            }
            catch (Exception ex) { errors.Add(ex); }
        }
        if (errors.Count != 0) throw new AggregateException("Recovery incomplete. Retained " + Journal, errors);
        File.Delete(Journal);
    }

    public void Apply(Dictionary<string, byte[]> changes)
    {
        CheckClosed();
        using (var guard = new FileStream(Journal + ".lock", FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
        {
            if (File.Exists(Journal)) throw new IOException("Select this game again to recover the interrupted install.");
            var rows = new List<string>();
            var staged = new List<string>();
            string id = Guid.NewGuid().ToString("N");
            try
            {
                foreach (var pair in changes)
                {
                    string dest = ManagedPath(pair.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    string before = File.Exists(dest) ? Package.Digest(dest) : "-";
                    string after = pair.Value == null ? "-" : Catalog.Hash(pair.Value);
                    if (before == after) continue;
                    if (pair.Value != null)
                    {
                        string temp = dest + "." + id + ".new";
                        WriteNew(temp, pair.Value);
                        staged.Add(temp);
                    }
                    rows.Add(String.Join("|", pair.Key, id, before, after));
                }
                if (rows.Count == 0) return;
                string manifest = Journal + "." + id;
                WriteNew(manifest, Encoding.UTF8.GetBytes(String.Join(Environment.NewLine, rows)));
                File.Move(manifest, Journal);
                try
                {
                    foreach (string row in rows)
                    {
                        var fields = row.Split('|');
                        string dest = ManagedPath(fields[0]), prefix = dest + "." + id;
                        if (fields[2] != "-")
                        {
                            if (Package.Digest(dest) != fields[2]) throw new IOException("Changed during installation " + dest);
                            File.Move(dest, prefix + ".bak");
                        }
                        if (fields[3] != "-") File.Move(prefix + ".new", dest);
                    }
                    File.Delete(Journal);
                }
                catch { Rollback(); throw; }
            }
            finally
            {
                foreach (string path in staged)
                    if (File.Exists(path) && !File.Exists(Journal)) File.Delete(path);
            }
        }
    }
}
