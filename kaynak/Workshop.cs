using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace VivaPaper
{
    /// <summary>
    /// Bu bilgisayarda Wallpaper Engine varsa, abone olunan arka planlardan video türündekileri bulur.
    /// Dosyalar yerinde kalır, kopyalanmaz. "scene" ve "web" türleri Wallpaper Engine'in kendi motorunu gerektirir.
    /// </summary>
    public static class Workshop
    {
        public class Found { public string Title, Path; }

        const string App = "431960";

        public static List<Found> Scan(out int others)
        {
            string steam = null;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) if (k != null) steam = k.GetValue("SteamPath") as string;
            others = 0;
            return string.IsNullOrEmpty(steam) ? new List<Found>() : Scan(steam, out others);
        }

        public static List<Found> Scan(string steam, out int others)
        {
            var list = new List<Found>();
            others = 0;
            var libs = new List<string> { steam };
            string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string lib in libs)
                foreach (string root in new[] { Path.Combine(lib, "steamapps", "workshop", "content", App), Path.Combine(lib, "steamapps", "common", "wallpaper_engine", "projects", "myprojects") })
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        string info = Path.Combine(dir, "project.json");
                        if (!File.Exists(info) || !seen.Add(Path.GetFullPath(dir))) continue;
                        try
                        {
                            object o = Json.Parse(File.ReadAllText(info));
                            string file = Json.Text(o, "file", "");
                            string full = Path.GetFullPath(Path.Combine(dir, file));
                            bool inside = full.StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
                            if (string.Equals(Json.Text(o, "type", ""), "video", StringComparison.OrdinalIgnoreCase) && inside && Item.KindOf(full) == "video" && File.Exists(full))
                                list.Add(new Found { Title = Json.Text(o, "title", Path.GetFileName(dir)), Path = full });
                            else others++;
                        }
                        catch (FormatException) { others++; }
                        catch (ArgumentException) { others++; } // dosya adında geçersiz karakter
                        catch (IOException) { others++; }
                    }
                }
            return list;
        }
    }
}
