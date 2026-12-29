using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace VivaPaper
{
    /// <summary>
    /// Hareketli arka plan sitesi. Sitenin programlara açık bir arayüzü yok; bu yüzden içeriği kopyalamayız:
    /// kişi siteyi kendi tarayıcısında açar, dosyayı oradan indirir, VivaPaper inen dosyayı fark eder.
    /// </summary>
    public static class Site
    {
        public const string Host = "motionbgs.com", Home = "https://motionbgs.com/";

        public class Shelf
        {
            public string Name, Tag;
            public Shelf(string n, string t) { Name = n; Tag = t; }
            public string Url { get { return Tag == "" ? Home : Home + "tag:" + Tag + "/"; } }
        }

        public class Group
        {
            public string Name;
            public Shelf[] Items;
            /// <summary>items: ad, etiket, ad, etiket...</summary>
            public Group(string n, params string[] items)
            {
                Name = n;
                Items = new Shelf[items.Length / 2];
                for (int i = 0; i < Items.Length; i++) Items[i] = new Shelf(items[i * 2], items[i * 2 + 1]);
            }
        }

        // Sitenin kendi popülerlik sıralaması yok; "Popüler" en bilinenlerden elle seçildi
        public static readonly Group[] Groups =
        {
            new Group("Popüler", "Öne çıkanlar", "", "GTA 6", "gta-6", "Valorant", "valorant", "Minecraft", "minecraft", "Spider-Man", "spiderman", "BMW", "bmw",
                "Solo Leveling", "solo-leveling", "Jujutsu Kaisen", "jujutsu-kaisen", "Cyberpunk", "cyberpunk", "League of Legends", "league-of-legends", "JDM", "jdm", "Uzay", "space",
                "One Piece", "one-piece", "Fortnite", "fortnite", "Samuray", "samurai", "Futbol", "football", "Batman", "batman", "Lofi", "lofi"),
            new Group("Oyunlar", "Bütün oyunlar", "games", "Valorant", "valorant", "League of Legends", "league-of-legends", "CS2", "csgo", "GTA", "gta", "GTA 6", "gta-6",
                "Minecraft", "minecraft", "Fortnite", "fortnite", "Roblox", "roblox", "PUBG", "pubg", "Genshin Impact", "genshin-impact", "Wuthering Waves", "wuthering-waves",
                "Honkai: Star Rail", "honkai-star-rail", "Zenless Zone Zero", "zenless-zone-zero", "Cyberpunk 2077", "cyberpunk-2077", "Elden Ring", "elden-ring", "Sekiro", "sekiro",
                "God of War", "god-of-war", "Ghost of Tsushima", "ghost-of-tsushima", "Assassin's Creed", "assassins-creed", "Call of Duty", "call-of-duty", "Overwatch", "overwatch",
                "Apex Legends", "apex-legends", "Dota 2", "dota-2", "Warcraft", "warcraft", "The Last of Us", "the-last-of-us", "Resident Evil", "resident-evil", "Zelda", "zelda",
                "Hollow Knight", "hollow-knight", "NieR: Automata", "nier-automata", "DOOM", "doom", "Pokémon", "pokemon"),
            new Group("Anime", "Bütün animeler", "anime", "Jujutsu Kaisen", "jujutsu-kaisen", "Demon Slayer", "demon-slayer", "Naruto", "naruto-art", "One Piece", "one-piece",
                "Dragon Ball", "dragon-ball", "Solo Leveling", "solo-leveling", "Attack on Titan", "attack-on-titan", "Chainsaw Man", "chainsaw-man", "Bleach", "bleach",
                "My Hero Academia", "my-hero-academia", "Blue Lock", "blue-lock", "Tokyo Ghoul", "tokyo-ghoul", "Death Note", "death-note", "Berserk", "berserk", "Frieren", "frieren",
                "Hatsune Miku", "hatsune-miku", "Anime manzaraları", "anime-nature"),
            new Group("Arabalar", "Bütün arabalar", "car", "JDM", "jdm", "BMW", "bmw", "Porsche", "porsche", "Nissan", "nissan", "Toyota", "toyota", "Lamborghini", "lamborghini",
                "Mercedes", "mercedes", "Audi", "audi", "Ferrari", "ferrari", "Formula 1", "formula-1", "Motosiklet", "bike"),
            new Group("Film ve kahramanlar", "Süper kahramanlar", "superhero", "Spider-Man", "spiderman", "Venom", "venom", "Batman", "batman", "Joker", "joker", "Marvel", "marvel",
                "Iron Man", "iron-man", "Deadpool", "deadpool", "Star Wars", "star-wars", "Arcane", "arcane", "Harry Potter", "harry-potter", "Korku", "horror"),
            new Group("Doğa ve uzay", "Uzay", "space", "Doğa", "nature", "Dağlar", "mountain", "Orman", "forest", "Deniz", "ocean", "Yağmur", "rain", "Kar", "snow", "Gece", "night", "Gün batımı", "sunset"),
            new Group("Tarz", "Cyberpunk", "cyberpunk", "Synthwave", "synthwave", "Pixel art", "pixel", "Lofi", "lofi", "Karanlık", "dark", "Samuray", "samurai", "Japonya", "japan",
                "Ejderha", "dragon", "Fantastik", "fantasy", "Kuru kafa", "skull", "Şehir", "city", "Teknoloji", "technology", "Futbol", "football", "Kedi", "cat"),
        };

        /// <summary>"phantom-blade-zero.3840x2160.mp4" -> "Phantom Blade Zero"</summary>
        public static string Pretty(string path)
        {
            string s = Regex.Replace(Path.GetFileNameWithoutExtension(path), @"(\d{3,4}x\d{3,4}|motionbgs(\.com)?|\(\d+\))", " ", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"[-_.\s]+", " ").Trim();
            return s == "" ? "Hareketli arka plan" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s);
        }
    }

    /// <summary>Kişi siteyi VivaPaper'dan açtıktan sonra yarım saat boyunca Windows'un İndirilenler klasörüne düşen arka planı bekler.</summary>
    public class Catcher : IDisposable
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern string SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr template);

        readonly Action<string> found;
        readonly HashSet<string> busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        FileSystemWatcher watcher;
        DateTime until;

        public Catcher(Action<string> found) { this.found = found; }

        public static string BrowserFolder { get { return SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero); } }

        public void Start(string folder)
        {
            until = DateTime.UtcNow.AddMinutes(30);
            if (watcher != null) return;
            watcher = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite };
            // Chrome ve Edge geçici adla indirip sonda adını değiştirir, Firefox dosyayı baştan boş açar
            watcher.Created += delegate(object s, FileSystemEventArgs e) { Look(e.FullPath); };
            watcher.Changed += delegate(object s, FileSystemEventArgs e) { Look(e.FullPath); };
            watcher.Renamed += delegate(object s, RenamedEventArgs e) { Look(e.FullPath); };
            watcher.EnableRaisingEvents = true;
        }

        async void Look(string path)
        {
            if (DateTime.UtcNow > until || Item.KindOf(path) == null) return;
            lock (busy) if (!busy.Add(path)) return;
            bool taken = false;
            try
            {
                string from = null;
                int still = 0;
                long last = -1;
                // Dosya büyümeyi bırakıp serbest kalana, tarayıcı da nereden indiğini yazana kadar bekle
                for (int i = 0; i < 3600 && still < 8; i++)
                {
                    await Task.Delay(400);
                    var f = new FileInfo(path);
                    if (!f.Exists) return;
                    bool ready = f.Length > 0 && f.Length == last && Free(path, FileShare.Read);
                    last = f.Length;
                    still = ready ? still + 1 : 0;
                    if (ready && (from = Origin(path)) != null) break;
                }
                if (still == 0) return;
                // Adres yazılmışsa siteden olmalı. Hiç yazılmamışsa (gizli pencere gibi) videoyu kabul et.
                taken = from != null ? from == Site.Host || from.EndsWith("." + Site.Host) : Item.KindOf(path) == "video";
                if (taken) found(path);
            }
            catch (IOException e) { Link.Log(e); }
            catch (UnauthorizedAccessException e) { Link.Log(e); }
            finally { if (!taken) lock (busy) busy.Remove(path); }
        }

        public static bool Free(string path, FileShare others)
        {
            try { using (new FileStream(path, FileMode.Open, FileAccess.Read, others)) return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>Tarayıcının dosyaya yazdığı "nereden indi" bilgisindeki site adı.</summary>
        public static string Origin(string path)
        {
            using (SafeFileHandle h = CreateFileW(path + ":Zone.Identifier", 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return null;
                using (var r = new StreamReader(new FileStream(h, FileAccess.Read)))
                {
                    string other = null;
                    foreach (Match m in Regex.Matches(r.ReadToEnd(), @"^(?:ReferrerUrl|HostUrl)=(\S+)", RegexOptions.Multiline))
                    {
                        Uri u;
                        if (!Uri.TryCreate(m.Groups[1].Value, UriKind.Absolute, out u) || u.Host == "") continue;
                        if (u.Host == Site.Host || u.Host.EndsWith("." + Site.Host)) return Site.Host;
                        other = u.Host;
                    }
                    return other;
                }
            }
        }

        public void Dispose() { if (watcher != null) watcher.Dispose(); }
    }
}
