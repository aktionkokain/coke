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
        Console.WriteLine(String.Join(", ", data.Mods));
        using (var form = new Window())
        {
            form.CreateControl();
        }

        string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
        try
        {
            var m = Package.Load(data).Single(x => x.id == "cmbs-roguelike");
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
            var found = Game.Discover().ToArray();
            Console.WriteLine(String.Join("\n", found));
            foreach (var f in found)
                Console.WriteLine(String.Join(",", data.MatchGame(f)));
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
                g.Mod(mod, false);
                Check(!g.On(mod));
            }

            var other = g.Profiles().First(x => x != key);
            g.Install(other, false, true);
            Check(g.Same(other) && File.ReadAllText(g.At("coke_config.ini")).Contains("profile=" + other));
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
