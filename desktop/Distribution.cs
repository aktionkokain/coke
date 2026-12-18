using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Windows.Forms;

partial class Package
{
    public string engine { get; set; }
    public string sha256 { get; set; }
    public string target { get; set; }
    public string group { get; set; }
    public string asset { get; set; }
    public long size { get; set; }

    public bool Content
    {
        get
        {
            return kind == "content";
        }
    }

    public bool Manual
    {
        get
        {
            return kind == "download";
        }
    }

    public const string Repo = "aktionkokain/Combat-Mission-Mods";
    public const string Feed = "https://github.com/" + Repo + "/releases/latest/download/";
    public static string Local;
    public static readonly string[] Titles =
    {
        "CM Black Sea.exe",
        "CM Shock Force 2.exe",
        "CM Cold War.exe",
        "CM Normandy.exe",
        "CM Final Blitzkrieg.exe",
        "CM Fortress Italy.exe",
        "CM Red Thunder.exe",
        "CM Afghanistan.exe",
        "CMBO.exe",
        "CMBB.exe",
        "CMAK.exe"
    };
    public static readonly string[] Names =
    {
        "Black Sea",
        "Shock Force 2",
        "Cold War",
        "Battle for Normandy",
        "Final Blitzkrieg",
        "Fortress Italy",
        "Red Thunder",
        "Afghanistan",
        "Beyond Overlord",
        "Barbarossa to Berlin",
        "Afrika Korps"
    };
    public static bool Classic(string exe)
    {
        return Titles.Skip(8).Contains(Path.GetFileName(exe), StringComparer.OrdinalIgnoreCase);
    }

    public bool ForTitle(string exe)
    {
        return games.Length == 0 ? !Classic(exe) : games.Contains(Path.GetFileName(exe), StringComparer.OrdinalIgnoreCase);
    }

    public static string Folder(Game g)
    {
        return g == null ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : g.Root;
    }

    public static string Digest(string f)
    {
        using (var s = File.OpenRead(f))
        using (var h = SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
    }

    public static List<Package> Library(byte[] bytes)
    {
        var items = new JavaScriptSerializer().Deserialize<List<Package>>(Encoding.UTF8.GetString(bytes).TrimStart('\ufeff'));
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in items)
        {
            if (m != null && m.kind == "native" && m.schema == 1 && m.games != null && Regex.IsMatch(m.id ?? "", "^[a-z0-9_-]+$") && m.entry == m.id + ".dll" && (m.settings == null || Regex.IsMatch(m.settings, @"^[a-zA-Z0-9_-]+\.ini$")) && ids.Add(m.id))
                continue;
            if (m != null && m.id == "combat-mission-aio" && m.Manual && m.games != null && ids.Add(m.id))
                continue;
            if (m == null || m.schema != 1 || m.games == null || !Regex.IsMatch(m.id ?? "", "^[a-z0-9_-]{1,80}$") || !ids.Add(m.id) || !Regex.IsMatch(m.asset ?? m.entry ?? "", "^[a-zA-Z0-9_.-]+[.]zip$") || !Regex.IsMatch(m.sha256 ?? "", "^[a-f0-9]{64}$"))
                throw new InvalidDataException("Invalid distribution descriptor.");
            if (m.Content)
            {
                if (!new[]
                {
                    "Z",
                    "Campaigns",
                    "Scenarios"
                }.Contains(m.target) || m.games.Length != 1 || m.games[0] != "CM Black Sea.exe")
                    throw new InvalidDataException("Invalid destination.");
            }
            else if (!m.Manual && !(m.App && m.id == "cmbs-roguelike" && m.entry == "CMBS Roguelike.exe"))
                throw new InvalidDataException("Unsupported package.");
        }

        return items;
    }

    public static void Merge(List<Package> items, IEnumerable<Package> updates)
    {
        foreach (var m in updates)
        {
            if (items.Any(x => x.id == m.id && x.kind != m.kind))
                throw new InvalidDataException("Package type changed.");
            items.RemoveAll(x => x.id == m.id);
            items.Add(m);
        }
    }

    public string Payload()
    {
        string file = asset ?? entry;
        string local = Local == null ? null : Path.Combine(Local, "assets", file);
        bool remote = !File.Exists(local);
        string path = remote ? Path.GetTempFileName() : local;
        try
        {
            if (remote)
                using (var client = ClientForGithub())
                    client.DownloadFile(Feed + file, path);
            if (Digest(path) != sha256)
                throw new IOException("Checksum mismatch for " + name);
            return path;
        }
        catch
        {
            if (remote)
                File.Delete(path);
            throw;
        }
    }

    public void ReleaseFile(string file)
    {
        if (!String.Equals(Path.GetFileName(file), asset ?? entry, StringComparison.OrdinalIgnoreCase))
            File.Delete(file);
    }

    public string Receipt(Game g)
    {
        return g.At(".coke-packages/" + id + ".txt");
    }

    public string Destination(Game g, string filename)
    {
        if (target == "Z")
            return g.At("Data/Z/" + (group == "season" ? "zzz-" : "z-") + id);
        string suffix = target == "Campaigns" ? ".cam" : ".btt";
        if (!Valid(filename) || !filename.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected campaign/scenario path.");
        return g.At("Game Files/" + target + "/" + filename);
    }

    static bool Valid(string s)
    {
        return !String.IsNullOrEmpty(s) && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !s.EndsWith(".") && !s.EndsWith(" ") && !Regex.IsMatch(s, @"(?i)^(con|nul|prn|aux|com\d|lpt\d)(\.|$)");
    }

    public bool Present(Game g)
    {
        if (g == null || !Fits(g) || !File.Exists(Receipt(g)))
            return false;
        string f = File.ReadLines(Receipt(g)).FirstOrDefault();
        return target == "Z" ? Directory.Exists(Destination(g, f)) : File.Exists(Destination(g, f));
    }

    static void CheckPath(string path)
    {
        for (var d = new DirectoryInfo(path); d != null; d = d.Parent)
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked directory: " + d);
    }

    public void ToggleContent(Game g, bool upgrade = false)
    {
        if (!Fits(g) || !Content)
            throw new IOException("Choose the matching game.");
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(g.Exe)).Length > 0)
            throw new IOException("Close the game first.");
        string record = Receipt(g), store = Path.GetDirectoryName(record);
        CheckPath(store);
        Directory.CreateDirectory(store);
        string scratch = Path.Combine(store, Guid.NewGuid().ToString("N"));
        bool folder = target == "Z";
        Action<string, string> move = (a, b) =>
        {
            if (folder)
                Directory.Move(a, b);
            else
                File.Move(a, b);
        };
        if (Present(g))
        {
            string[] old = File.ReadAllLines(record);
            string dest = Destination(g, old[0]);
            CheckPath(dest);
            if (!folder && (old.Length < 3 || Digest(dest) != old[2]))
                throw new IOException("File modified. Keep the existing file and check " + dest);
            move(dest, scratch);
            try
            {
                File.Move(record, scratch + ".receipt");
            }
            catch
            {
                move(scratch, dest);
                throw;
            }

            if (upgrade)
            {
                try { ToggleContent(g); }
                catch
                {
                    move(scratch, dest);
                    File.Move(scratch + ".receipt", record);
                    throw;
                }
            }
            return;
        }

        if (File.Exists(record))
            throw new IOException("Stale receipt: " + record);
        string zip = Payload();
        try
        {
            using (var fs = File.OpenRead(zip))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var entries = archive.Entries.Where(x => !x.FullName.EndsWith("/") && !String.Equals(Path.GetFileName(x.FullName), "Thumbs.db", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (entries.Length == 0 || entries.Length > 25000 || (!folder && entries.Length != 1))
                    throw new InvalidDataException("Unexpected archive layout.");
                string file = entries[0].FullName;
                string dest = Destination(g, file);
                CheckPath(dest);
                if (File.Exists(dest) || Directory.Exists(dest))
                    throw new IOException("Existing content left untouched: " + dest);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                long left = 4294967296L;
                foreach (var e in entries)
                {
                    string rel = e.FullName.Replace('/', '\\');
                    if (!rel.Split('\\').All(Valid) || (left -= e.Length) < 0 || !Regex.IsMatch(rel, @"(?i)\.(bmp|wav|mdr|brz|jpg|txt|rtf|frag|vert|cam|btt)$"))
                        throw new InvalidDataException("Invalid content file: " + rel);
                    string to = folder ? Path.Combine(scratch, rel) : scratch;
                    // Use the Windows extended path form for deeply nested asset packs.
                    if (to.Length >= 240 && Regex.IsMatch(to, @"^[A-Za-z]:\\"))
                        to = @"\\?\" + Path.GetFullPath(to);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var input = e.Open())
                    using (var output = new FileStream(to, FileMode.CreateNew))
                    {
                        var buf = new byte[81920];
                        int n;
                        while ((n = input.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (output.Length + n > e.Length)
                                throw new InvalidDataException();
                            output.Write(buf, 0, n);
                        }

                        if (output.Length != e.Length)
                            throw new InvalidDataException();
                    }
                }

                File.WriteAllLines(scratch + ".pending", new[] { folder ? id : file, version, folder ? sha256 : Digest(scratch), dest });
                move(scratch, dest);
                try
                {
                    File.Move(scratch + ".pending", record);
                }
                catch
                {
                    move(dest, scratch);
                    throw;
                }
            }
        }
        finally
        {
            ReleaseFile(zip);
        }
    }
}

partial class Package
{
    public string VersionFile { get { return "coke/" + id + ".version"; } }

    public byte[] VersionRecord(byte[] dll)
    {
        using (var hash = SHA256.Create())
            return Encoding.UTF8.GetBytes(version + "\n" + BitConverter.ToString(hash.ComputeHash(dll)).Replace("-", "").ToLowerInvariant());
    }

    public string TrackedVersion(Game game)
    {
        string path = game.At(VersionFile);
        if (!File.Exists(path)) return "Local DLL";
        var lines = File.ReadAllLines(path);
        return lines.Length == 2 && lines[1] == Digest(game.At(Key)) ? lines[0] : "Local DLL";
    }
}
