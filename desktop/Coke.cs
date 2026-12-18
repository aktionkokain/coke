using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Net;
using Microsoft.Win32;
using System.Reflection;
using System.Diagnostics;
using System.Threading.Tasks;

class Catalog : Dictionary<string, byte[]>
{
    public static string[] Assets =
    {
        "opengl32.dll",
        "coke_config.ini",
        "PROFILES.zip",
        "coke-mods.zip"
    };
    public static byte[] Read(Stream s)
    {
        using (s)
        using (var m = new MemoryStream())
        {
            s.CopyTo(m);
            return m.ToArray();
        }
    }

    public static string Hash(byte[] b)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
    }

    public Catalog(Func<string, byte[]> fetch) : base(StringComparer.OrdinalIgnoreCase)
    {
        string sums = Encoding.UTF8.GetString(fetch("SHA256SUMS.txt")).TrimStart('\ufeff');
        if (Regex.IsMatch(sums, @"(?im)^[a-f0-9]{64}[ \t]+catalog\.json\r?$"))
        {
            var index = fetch("catalog.json");
            if (!Regex.IsMatch(sums, "(?im)^" + Hash(index) + @"[ \t]+catalog\.json\r?$"))
                throw new IOException("Catalog checksum failed");
            Add("coke/catalog.json", index);
        }

        long budget = 134217728;
        foreach (string name in Assets)
        {
            byte[] data = fetch(name);
            if (!Regex.IsMatch(sums, "(?im)^" + Hash(data) + @"[ \t]+\*?" + Regex.Escape(name) + @"\r?$"))
                throw new IOException("Checksum failed for " + name);
            if (!name.EndsWith(".zip"))
            {
                Add(name, data);
                continue;
            }

            using (var z = new ZipArchive(new MemoryStream(data)))
            {
                if (z.Entries.Count > 2000)
                    throw new IOException("Too many files");
                foreach (var e in z.Entries)
                {
                    string key = e.FullName.Replace('\\', '/');
                    string pattern = name == "PROFILES.zip" ? @"^CM [\w .-]+\.exe/[\w-]+\.ini$" : @"^[\w-]+\.(dll|ini|meta)$";
                    if (!Regex.IsMatch(key, pattern, RegexOptions.IgnoreCase))
                        continue;
                    if (e.Length > 67108864 || (budget -= e.Length) < 0)
                        throw new IOException("Oversized entry");
                    Add((name == "PROFILES.zip" ? "profiles/" : "coke/") + key, Read(e.Open()));
                }
            }
        }

        if (!Mods.Any() || !Keys.Any(k => k.StartsWith("profiles/")))
            throw new IOException("Empty catalog");
    }

    public IEnumerable<string> Mods
    {
        get
        {
            return Keys.Where(k => k.StartsWith("coke/") && k.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        }
    }

    public static string Field(string s, string k)
    {
        return Regex.Match(s, @"(?im)^\s*" + k + @"\s*=\s*([^;\r\n]+)").Groups[1].Value.Trim();
    }

    public bool PendingRuntimeCheck;
    public List<string> MatchGame(string exe)
    {
        PendingRuntimeCheck = false;
        var matches = new List<string>();
        var candidates = new List<string>();
        byte[] b = File.ReadAllBytes(exe);
        Func<int, int> word = i => BitConverter.ToInt32(b, i);
        int p = word(60);
        if (word(p) != 17744 || BitConverter.ToUInt16(b, p + 4) != 332)
            return matches;
        int section = p + 24 + BitConverter.ToUInt16(b, p + 20);
        for (int j = 0; j < BitConverter.ToUInt16(b, p + 6); j++, section += 40)
        {
            if (Encoding.ASCII.GetString(b, section, 5) != ".text")
                continue;
            int n = word(section + 8), raw = word(section + 16), offset = word(section + 20);
            if (n <= 0 || n > 67108864)
                break;
            uint h = 2166136261;
            for (int i = 0; i < n; i++)
                h = unchecked((h ^ (i < raw ? b[offset + i] : 0u)) * 16777619);
            string file = Path.GetFileName(exe);
            foreach (string k in Keys.Where(x => x.StartsWith("profiles/" + file + "/", StringComparison.OrdinalIgnoreCase)))
            {
                string ini = Encoding.UTF8.GetString(this[k]);
                Func<string, uint> number = f => Convert.ToUInt32(Field(ini, f), 16);
                if (file.Equals("CM Black Sea.exe", StringComparison.OrdinalIgnoreCase) && Field(ini, "build") == "steam-32" && number("pe_timestamp") == unchecked((uint)word(p + 8)) && File.Exists(Path.Combine(Path.GetDirectoryName(exe), "steam_api.dll")))
                    candidates.Add(k);
                if (String.Equals(Field(ini, "exe"), file, StringComparison.OrdinalIgnoreCase) && number("image_size") == unchecked((uint)word(p + 80)) && number("pe_timestamp") == unchecked((uint)word(p + 8)) && number("text_fnv1a") == h)
                    matches.Add(k);
            }

            break;
        }

        if (matches.Count == 0 && candidates.Count == 1)
        {
            PendingRuntimeCheck = true;
            return candidates;
        }

        return matches;
    }
}

class Game
{
    public string Exe, Root;
    public Catalog Data;
    public Game(string exe, Catalog data)
    {
        Exe = exe;
        Root = Path.GetDirectoryName(exe);
        Data = data;
    }

    public string At(string key)
    {
        return Path.Combine(Root, key.Replace('/', '\\'));
    }

    public static string Consent(string mod)
    {
        return "coke/user_consent_" + Path.GetFileNameWithoutExtension(mod) + ".txt";
    }

    public bool Same(string key)
    {
        return File.Exists(At(key)) && File.ReadAllBytes(At(key)).SequenceEqual(Data[key]);
    }

    public bool On(string mod)
    {
        return File.Exists(At(Consent(mod)));
    }

    public void Apply(Dictionary<string, byte[]> changes)
    {
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)).Length > 0)
            throw new IOException("Close the game first.");
        var undo = new Stack<Action>();
        try
        {
            foreach (var pair in changes)
            {
                string dest = At(pair.Key), dir = Path.GetDirectoryName(dest);
                for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
                {
                    if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Linked folder: " + d);
                    if (d.FullName == Root)
                        break;
                }

                Directory.CreateDirectory(dir);
                bool exists = File.Exists(dest);
                if (exists && (File.GetAttributes(dest) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked file");
                if (exists && pair.Value != null && File.ReadAllBytes(dest).SequenceEqual(pair.Value))
                    continue;
                string backup = dest + "." + Guid.NewGuid().ToString("N") + ".bak";
                if (exists)
                {
                    File.Move(dest, backup);
                    undo.Push(() => File.Move(backup, dest));
                }

                if (pair.Value != null)
                {
                    using (var f = new FileStream(dest, FileMode.CreateNew, FileAccess.Write))
                    {
                        undo.Push(() => File.Delete(dest));
                        f.Write(pair.Value, 0, pair.Value.Length);
                    }
                }
            }
        }
        catch
        {
            while (undo.Count > 0)
                undo.Pop()();
            throw;
        }
    }

    public List<string> Recommended = new List<string>();
    public bool Runtime;
    public IEnumerable<string> Profiles()
    {
        Recommended = Data.MatchGame(Exe);
        Runtime = Data.PendingRuntimeCheck;
        return Recommended.Concat(Data.Keys.Where(k => k.StartsWith("profiles/")).Except(Recommended).OrderBy(k => k));
    }

    public string Describe(string key)
    {
        if (key == null)
            return "Choose a profile.";
        string status = Catalog.Field(Encoding.UTF8.GetString(Data[key]), "status");
        return "Profile status: " + (status == "" ? "unknown" : status) + ".  " + (!Recommended.Contains(key) ? "Manual override. This profile may be incompatible. Coke can enter safe mode." : Runtime ? "Steam detected. The disk image differs. Coke checks the loaded build at startup." : "Build matches the executable on disk.");
    }

    public void Install(string profile, bool core, bool select = false)
    {
        if (!Data.MatchGame(Exe).Contains(profile) && !select)
            throw new IOException("No matching build.");
        var plan = new Dictionary<string, byte[]>();
        plan.Add(profile, Data[profile]);
        if (select)
        {
            string cfg = "coke_config.ini";
            var utf = new UTF8Encoding(false, true);
            string old = utf.GetString(File.Exists(At(cfg)) ? File.ReadAllBytes(At(cfg)) : Data[cfg]);
            string clean = Regex.Replace(old, @"(?im)^[ \t]*(profile|build_profile|game_profile)[ \t]*=.*$", "");
            plan[cfg] = utf.GetBytes(clean.TrimEnd() + "\r\nprofile=" + profile + "\r\n");
        }

        if (core)
        {
            if (!select && !File.Exists(At("coke_config.ini")))
                plan.Add("coke_config.ini", Data["coke_config.ini"]);
            plan.Add("opengl32.dll", Data["opengl32.dll"]);
        }

        Apply(plan);
    }

    public void Mod(string key, bool enable)
    {
        var plan = new Dictionary<string, byte[]>();
        Plan(plan, key, enable);
        Apply(plan);
    }

    public void Plan(Dictionary<string, byte[]> plan, string key, bool enable, string settings = null)
    {
        string ini = settings != null ? "coke/" + settings : Path.ChangeExtension(key, "ini").Replace('_', '-');
        if (enable)
        {
            if (Data.ContainsKey(ini) && !File.Exists(At(ini)))
                plan.Add(ini, Data[ini]);
            plan.Add(key, Data[key]);
            if (!On(key))
                plan.Add(Consent(key), new byte[0]);
        }
        else
            plan.Add(Consent(key), null);
    }

    public static IEnumerable<string> Discover()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
        {
            string r = drive.Name;
            foreach (string folder in new[]
            {
                "Games",
                "GOG Games",
                "Program Files (x86)\\Battlefront",
                "Program Files\\Battlefront",
                "Program Files (x86)\\GOG Galaxy\\Games",
                "SteamLibrary\\steamapps\\common",
                "Steam\\steamapps\\common",
                "Program Files (x86)\\Steam\\steamapps\\common"
            }

            )
                roots.Add(Path.Combine(r, folder));
        }

        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (steam != null)
        {
            roots.Add(Path.Combine(steam, "steamapps", "common"));
            string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    roots.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps", "common"));
        }

        var games = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            try
            {
                foreach (var dir in Directory.GetDirectories(root).Where(d => Path.GetFileName(d).StartsWith("CM", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(d).StartsWith("Combat Mission", StringComparison.OrdinalIgnoreCase)))
                    foreach (var f in Directory.GetFiles(dir, "CM *.exe"))
                        games.Add(Path.GetFullPath(f));
            }
            catch (UnauthorizedAccessException)
            {
            }
            catch (IOException)
            {
            }
        }

        return games;
    }
}
