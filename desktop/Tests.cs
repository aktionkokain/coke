using System;
using System.IO;
using System.Linq;
using System.IO.Compression;

class Tests
{
    static void Check(bool ok)
    {
        if (!ok)
            throw new Exception("Test failed");
    }

    public static void Run(Catalog data, string dist)
    {
        var local = new Catalog(k => File.ReadAllBytes(Path.Combine(dist, k)));
        Check(local.Mods.SequenceEqual(data.Mods));
        Check(!data.Mods.Any() && !data.Keys.Any(x => x.StartsWith("profiles/")));
        var library = Path.GetFullPath("../../Combat-Mission-Mods");
        if (Directory.Exists(library))
        {
            Package.Local = library;
            data = Window.Fetch(library);
        }

        string oldIni = "[display]\r\nwidth=0 # note\r\n[state]\r\nwidth=99";
        Check(CokeSettings.Patch(oldIni, new System.Collections.Generic.Dictionary<string, string> { { "width", "1700" } }) == oldIni.Replace("width=0", "width=1700"));
        Console.WriteLine("Core has no bundled mods or profiles. Config round trip passed.");
        using (var form = new Window())
        {
            form.CreateControl();
        }

        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cm-" + Guid.NewGuid().ToString("N").Substring(0, 16))).FullName;
        try
        {
            var m = new Package
            {
                entry = "CMBS Roguelike.exe"
            };
            string zip = Path.Combine(root, "fixture.zip"), home = Path.Combine(root, "companion");
            using (var z = new ZipArchive(File.Create(zip), ZipArchiveMode.Create))
            {
                z.CreateEntry("nested/" + m.entry);
                z.CreateEntry("nested/app/node/node.exe");
            }

            Package.Extract(zip, home, m.entry, "fixture");
            Check(File.Exists(Path.Combine(home, "app/node/node.exe")));
            using (var z = new ZipArchive(File.Create(zip), ZipArchiveMode.Create))
            {
                z.CreateEntry(m.entry);
                z.CreateEntry("../escape.txt");
            }

            bool rejected = false;
            try
            {
                Package.Extract(zip, home + "2", m.entry, "fixture");
            }
            catch (InvalidDataException)
            {
                rejected = true;
            }

            Check(rejected && !File.Exists(Path.Combine(root, "escape.txt")));
            Console.WriteLine("ZIP layout and traversal tests passed");
            var recovery = new Game(Path.Combine(root, "fixture.exe"), data);
            string config = recovery.At("coke_config.ini"), id = Guid.NewGuid().ToString("N");
            File.WriteAllText(config, "original");
            string oldHash = Package.Digest(config);
            File.Move(config, config + "." + id + ".bak");
            File.WriteAllText(config, "new");
            File.WriteAllText(recovery.At(".coke-transaction"), "coke_config.ini|" + id + "|" + oldHash + "|" + Package.Digest(config));
            recovery.Recover();
            Check(File.ReadAllText(config) == "original" && !File.Exists(recovery.At(".coke-transaction")));
            File.WriteAllText(recovery.Exe, "short");
            Check(!data.MatchGame(recovery.Exe).Any());
            Console.WriteLine("Interrupted install recovery and malformed executable passed");
            if (!data.Mods.Any())
            {
                Console.WriteLine("No sibling library. External integration skipped.");
                return;
            }

            var mods = Package.Load(data);
            var tempGame = new Game(Path.Combine(root, "CM Black Sea.exe"), data);
            foreach (string target in new[]
            {
                "Z",
                "Campaigns",
                "Scenarios"
            }

            )
            {
                var pack = mods.Where(x => x.Content && x.target == target).OrderBy(x => x.size).FirstOrDefault();
                if (pack == null || !File.Exists(Path.Combine(library, "assets", pack.entry)))
                    continue;
                pack.ToggleContent(tempGame);
                Check(pack.Present(tempGame));
                pack.ToggleContent(tempGame);
                Check(!pack.Present(tempGame));
                Console.WriteLine("Install and archive passed: " + target);
            }

            if (Environment.GetEnvironmentVariable("COKE_TEST_ALL_PACKS") == "1")
            {
                int count = 0;
                foreach (var pack in mods.Where(x => x.Content).OrderByDescending(x => x.id.StartsWith("bs-zz-2022-")))
                {
                    string sandbox = Directory.CreateDirectory(Path.Combine(root, "test")).FullName;
                    var isolated = new Game(Path.Combine(sandbox, "CM Black Sea.exe"), data);
                    Check(File.Exists(Path.Combine(library, "assets", pack.entry)));
                    pack.ToggleContent(isolated);
                    Check(pack.Present(isolated));
                    if (count == 0)
                    {
                        string hash = pack.sha256;
                        pack.sha256 = new string('0', 64);
                        bool failed = false;
                        try { pack.ToggleContent(isolated, true); }
                        catch (IOException) { failed = true; }
                        pack.sha256 = hash;
                        Check(failed && pack.Present(isolated));
                    }
                    pack.ToggleContent(isolated);
                    Check(!pack.Present(isolated));
                    Directory.Delete(sandbox, true);
                    if (++count % 20 == 0) Console.WriteLine("Checked " + count);
                }
                Console.WriteLine("All packs passed: " + count);
            }
            Console.WriteLine("Entries: " + mods.Count);
            var found = Game.Discover().ToArray();
            Console.WriteLine(String.Join("\n", found));
            foreach (var f in found)
                Console.WriteLine(String.Join(",", data.MatchGame(f)));
            var matched = found.Where(x => !Package.Classic(x) && data.MatchGame(x).Any()).ToArray();
            if (matched.Length > 0)
            {
                using (var wizard = new Wizard(data))
                {
                    wizard.Opacity = 0;
                    wizard.ShowInTaskbar = false;
                    wizard.Show();
                    wizard.TestChecklist(matched);
                    wizard.Close();
                }
                Console.WriteLine("Wizard selection and review passed: " + matched.Length);
            }
            var original = found.FirstOrDefault(x => x.EndsWith("CM Black Sea.exe"));
            if (original == null)
            {
                Console.WriteLine("Skipping real Black Sea test");
                return;
            }

            string exe = Path.Combine(root, Path.GetFileName(original));
            File.Copy(original, exe);
            File.WriteAllText(Path.Combine(root, "steam_api.dll"), "");
            var g = new Game(exe, data);
            var key = data.MatchGame(exe).Single();
            Console.WriteLine(key);
            File.WriteAllText(g.At("coke_config.ini"), "custom");
            g.Install(key, false);
            Check(g.Same(key) && !File.Exists(g.At("opengl32.dll")));
            g.Install(key, true);
            Check(g.Same("opengl32.dll") && File.ReadAllText(g.At("coke_config.ini")) == "custom");
            foreach (var mod in data.Mods)
            {
                Check(!g.On(mod));
                g.Mod(mod, true);
                Check(g.On(mod) && g.Same(mod));
                var native = mods.Single(x => x.kind == "native" && x.Key == mod);
                File.WriteAllBytes(g.At(native.VersionFile), native.VersionRecord(data[mod]));
                Check(native.TrackedVersion(g) == native.version);
                File.AppendAllText(g.At(mod), "different");
                Check(native.TrackedVersion(g) == "Local DLL");
                g.Mod(mod, false);
                Check(!g.On(mod));
            }

            File.WriteAllText(g.At("coke_config.ini"), "[state]\r\nlast_check=2");
            var other = g.Profiles().First(x => x != key);
            g.Install(other, false, true);
            Check(g.Same(other) && File.ReadAllText(g.At("coke_config.ini")).StartsWith("profile=" + other));
            var b = File.ReadAllBytes(exe);
            b[BitConverter.ToInt32(b, 60) + 8] ^= 1;
            File.WriteAllBytes(exe, b);
            Check(data.MatchGame(exe).Count == 0);
            Console.WriteLine("Passed");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
