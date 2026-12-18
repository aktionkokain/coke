using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Package
{
    public int schema { get; set; }
    public string id { get; set; }
    public string name { get; set; }
    public string description { get; set; }
    public string category { get; set; }
    public string author { get; set; }
    public string kind { get; set; }
    public string version { get; set; }
    public string repository { get; set; }
    public string entry { get; set; }
    public string settings { get; set; }
    public string thumbnail { get; set; }
    public string[] games { get; set; }

    public bool App
    {
        get
        {
            return kind == "companion";
        }
    }

    public string Key
    {
        get
        {
            return "coke/" + entry;
        }
    }

    public string Home
    {
        get
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Coke", "Apps", id);
        }
    }

    public string Launcher
    {
        get
        {
            return Path.Combine(Home, entry);
        }
    }

    public bool Fits(Game g)
    {
        return g != null && (games.Length == 0 || games.Contains(Path.GetFileName(g.Exe), StringComparer.OrdinalIgnoreCase));
    }

    public bool Installed(Game g)
    {
        return App ? File.Exists(Launcher) : g != null && File.Exists(g.At(Key));
    }

    public bool Active(Game g)
    {
        return Installed(g) && (App || g.On(Key));
    }

    public static List<Package> Load(Catalog c)
    {
        byte[] bytes;
        if (!c.TryGetValue("coke/catalog.json", out bytes))
            bytes = Catalog.Read(Assembly.GetExecutingAssembly().GetManifestResourceStream("fallback.json"));
        var result = new JavaScriptSerializer().Deserialize<List<Package>>(Encoding.UTF8.GetString(bytes).TrimStart('\ufeff'));
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in result)
        {
            if (m == null || m.schema != 1 || !Regex.IsMatch(m.id, @"^[a-z0-9_-]+$") || !ids.Add(m.id) || m.games == null || !Regex.IsMatch(m.repository, @"^[\w-]+/[\w-][\w.-]*$") || !(m.App ? Regex.IsMatch(m.entry, @"^[\w -]+\.exe$") : m.kind == "native" && m.entry == m.id + ".dll") || (m.settings != null && !Regex.IsMatch(m.settings, @"^[\w-]+\.ini$")))
                throw new InvalidDataException("Invalid package " + m.id);
        }

        foreach (string key in c.Mods)
        {
            string id = Path.GetFileNameWithoutExtension(key);
            if (ids.Add(id))
                result.Add(new Package { id = id, name = id, kind = "native", entry = id + ".dll", games = new string[0], version = "unknown", repository = "aktionkokain/coke" });
        }

        return result;
    }

    class Client : WebClient
    {
        protected override WebRequest GetWebRequest(Uri url)
        {
            var r = base.GetWebRequest(url);
            r.Timeout = 90000;
            return r;
        }
    }

    public static WebClient ClientForGithub()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var c = new Client();
        c.Headers["User-Agent"] = "Combat-Mission-Coke-Manager/1.0";
        return c;
    }

    public class Asset
    {
        public string name { get; set; }
        public string digest { get; set; }
        public string browser_download_url { get; set; }
        public long size { get; set; }
    }

    public class Release
    {
        public string tag_name { get; set; }
        public Asset[] assets { get; set; }
    }

    public Release Latest()
    {
        using (var c = ClientForGithub())
        {
            var json = Encoding.UTF8.GetString(c.DownloadData("https://api.github.com/repos/" + repository + "/releases/latest"));
            return new JavaScriptSerializer().Deserialize<Release>(json);
        }
    }

    public string Download(bool preview = false)
    {
        var r = Latest();
        var zip = r.assets.Where(a => a.name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (zip.Length != 1)
            throw new IOException("Expected one ZIP in " + repository + ". Use Import ZIP to select the Windows release.");
        var file = zip[0];
        if (!file.browser_download_url.StartsWith("https://github.com/" + repository + "/releases/download/", StringComparison.OrdinalIgnoreCase) || file.size > 2147483648L)
            throw new IOException("Unexpected asset.");
        string tmp = Path.GetTempFileName();
        try
        {
            using (var client = ClientForGithub())
                client.DownloadFile(file.browser_download_url, tmp);
            if (new FileInfo(tmp).Length != file.size)
                throw new InvalidDataException("Download incomplete.");
            if (!String.IsNullOrEmpty(file.digest))
            {
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var stream = File.OpenRead(tmp))
                    if ("sha256:" + BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != file.digest)
                        throw new InvalidDataException("Release checksum mismatch.");
            }

            if (preview)
            {
                using (var fs = File.OpenRead(tmp))
                using (var z = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    if (z.Entries.Count(e => Path.GetFileName(e.FullName).Equals(entry, StringComparison.OrdinalIgnoreCase)) != 1)
                        throw new IOException("Missing or duplicate launcher.");
                    return name + " " + r.tag_name + "   |   " + z.Entries.Count + " ZIP entries   |   " + (String.IsNullOrEmpty(file.digest) ? "No upstream digest" : "SHA-256 verified") + "   |   Launcher found";
                }
            }

            Extract(tmp, Home, entry, r.tag_name);
            return r.tag_name;
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    public static void Extract(string archive, string home, string entry, string version)
    {
        string stage = home + ".stage-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            using (var fs = File.OpenRead(archive))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var roots = z.Entries.Where(e => Path.GetFileName(e.FullName).Equals(entry, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (roots.Length != 1 || z.Entries.Count > 60000)
                    throw new InvalidDataException("Expected one " + entry);
                string prefix = roots[0].FullName.Substring(0, roots[0].FullName.Length - entry.Length);
                long remaining = 4294967296L;
                foreach (var e in z.Entries)
                {
                    if (!e.FullName.StartsWith(prefix, StringComparison.Ordinal) || e.FullName.EndsWith("/"))
                        continue;
                    string path = e.FullName.Substring(prefix.Length).Replace('/', '\\');
                    if (path.Split('\\').Any(p => String.IsNullOrEmpty(p) || p.EndsWith(".") || p.EndsWith(" ") || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Regex.IsMatch(p, @"(?i)^(con|prn|aux|nul|com\d|lpt\d)(\.|$)")))
                        throw new InvalidDataException("Unsafe ZIP path: " + path);
                    string target = Path.GetFullPath(Path.Combine(stage, path));
                    if (!target.StartsWith(stage + "\\", StringComparison.OrdinalIgnoreCase) || (remaining -= e.Length) < 0)
                        throw new InvalidDataException("Invalid ZIP.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (var input = e.Open())
                    using (var output = new FileStream(target, FileMode.CreateNew))
                    {
                        byte[] buffer = new byte[81920];
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (output.Length + n > e.Length)
                                throw new InvalidDataException();
                            output.Write(buffer, 0, n);
                        }

                        if (output.Length != e.Length)
                            throw new InvalidDataException();
                    }
                }
            }

            if (!File.Exists(Path.Combine(stage, entry)))
                throw new InvalidDataException();
            File.WriteAllText(Path.Combine(stage, ".coke-version"), version);
            if (Directory.Exists(home))
                throw new IOException("Already installed. Archive the existing app first.");
            Directory.Move(stage, home);
        }
        finally
        {
            if (Directory.Exists(stage))
                Directory.Delete(stage, true);
        }
    }
}
