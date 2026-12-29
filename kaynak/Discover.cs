using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace VivaPaper
{
    public class WebItem
    {
        public string Id, Title, Thumb, File, Page;
        public int Width, Height;
        public long Bytes;
        public WebItem Named(string title) { var w = (WebItem)MemberwiseClone(); w.Title = title; return w; }
    }

    public class WebPage
    {
        public List<WebItem> Items = new List<WebItem>();
        public int Next = -1; // -1: devamı yok
        public WebPage Named(string title) { return new WebPage { Items = Items.ConvertAll(delegate(WebItem w) { return w.Named(title); }), Next = Next }; }
    }

    public class Category
    {
        public string Name, Query, Sort;
        public Category(string n, string q, string s = "favorites") { Name = n; Query = q; Sort = s; }
    }

    /// <summary>
    /// Oyun ve anime görselleri: Wallhaven'ın herkese açık resmi arayüzü (wallhaven.cc/help/api), üyelik ya da anahtar istemez.
    /// Yalnızca "herkese uygun" işaretli görseller istenir.
    /// </summary>
    public static class Discover
    {
        public class Group
        {
            public string Name;
            public Category[] Items;
            public Group(string n, params Category[] c) { Name = n; Items = c; }
        }

        const string Year = "toplist&topRange=1y";

        public static readonly Group[] Groups =
        {
            new Group("Popüler", new Category("Popüler", "", Mixed)),
            new Group("Oyunlar",
                new Category("En iyiler", "video games", Year),
                new Category("Valorant", "valorant"), new Category("League of Legends", "league of legends"), new Category("CS2", "counter-strike"),
                new Category("GTA", "grand theft auto"), new Category("Minecraft", "minecraft"), new Category("Fortnite", "fortnite"),
                new Category("Genshin Impact", "genshin impact"), new Category("Wuthering Waves", "wuthering waves"), new Category("Honkai: Star Rail", "honkai star rail"),
                new Category("Cyberpunk 2077", "cyberpunk 2077"), new Category("Elden Ring", "elden ring"), new Category("Dark Souls", "dark souls"),
                new Category("The Witcher", "the witcher"), new Category("Red Dead Redemption", "red dead redemption"), new Category("God of War", "god of war"),
                new Category("Ghost of Tsushima", "ghost of tsushima"), new Category("Black Myth: Wukong", "black myth wukong"), new Category("Assassin's Creed", "assassin's creed"),
                new Category("Call of Duty", "call of duty"), new Category("Overwatch", "overwatch"), new Category("Apex Legends", "apex legends"),
                new Category("Rainbow Six", "rainbow six siege"), new Category("Dota 2", "dota 2"), new Category("The Last of Us", "the last of us"),
                new Category("Resident Evil", "resident evil"), new Category("Zelda", "zelda"), new Category("Hollow Knight", "hollow knight"),
                new Category("Halo", "halo"), new Category("DOOM", "doom"), new Category("Pokémon", "pokemon")),
            new Group("Anime",
                new Category("En iyiler", "", Year + "&categories=010"),
                new Category("Jujutsu Kaisen", "jujutsu kaisen"), new Category("Demon Slayer", "kimetsu no yaiba"), new Category("Naruto", "naruto"),
                new Category("One Piece", "one piece"), new Category("Dragon Ball", "dragon ball"), new Category("Solo Leveling", "solo leveling"),
                new Category("Attack on Titan", "attack on titan"), new Category("Chainsaw Man", "chainsaw man"), new Category("Bleach", "bleach"),
                new Category("My Hero Academia", "boku no hero academia"), new Category("One Punch Man", "one punch man"), new Category("Tokyo Ghoul", "tokyo ghoul"),
                new Category("Hunter x Hunter", "hunter x hunter"), new Category("Death Note", "death note"), new Category("Berserk", "berserk"),
                new Category("Evangelion", "evangelion"), new Category("Frieren", "frieren"), new Category("Cowboy Bebop", "cowboy bebop"),
                new Category("Studio Ghibli", "studio ghibli"), new Category("Hatsune Miku", "hatsune miku")),
            new Group("Arabalar",
                new Category("Spor arabalar", "sports car"), new Category("JDM", "jdm"), new Category("BMW", "bmw"), new Category("Porsche", "porsche"),
                new Category("Lamborghini", "lamborghini"), new Category("Ferrari", "ferrari"), new Category("Nissan Skyline", "nissan skyline"),
                new Category("Toyota Supra", "toyota supra"), new Category("Ford Mustang", "ford mustang"), new Category("Formula 1", "formula 1"),
                new Category("Motosiklet", "motorcycle")),
            new Group("Film ve kahramanlar",
                new Category("Spider-Man", "spider-man"), new Category("Batman", "batman"), new Category("Marvel", "marvel comics"), new Category("Iron Man", "iron man"),
                new Category("Joker", "joker"), new Category("Star Wars", "star wars"), new Category("Arcane", "arcane"), new Category("Dune", "dune"),
                new Category("Yüzüklerin Efendisi", "lord of the rings"), new Category("Harry Potter", "harry potter")),
            new Group("Doğa ve uzay",
                new Category("Uzay", "space art"), new Category("Galaksi", "galaxy"), new Category("Dağlar", "mountains"), new Category("Orman", "forest"),
                new Category("Deniz", "sea"), new Category("Gün batımı", "sunset"), new Category("Yağmur", "rain"), new Category("Şehir", "cityscape")),
            new Group("Tarz",
                new Category("Cyberpunk", "cyberpunk"), new Category("Gece şehri", "night city"), new Category("Synthwave", "synthwave"), new Category("Pixel art", "pixel art"),
                new Category("Karanlık", "dark background"), new Category("Sade", "minimalism"), new Category("Soyut", "abstract"), new Category("Samuray", "samurai"),
                new Category("Ejderha", "dragon"), new Category("Lofi", "lofi")),
        };

        /// <summary>Popüler sayfasına serpiştirilen, herkesin bildiği animeler.</summary>
        static readonly Category[] KnownAnime =
        {
            new Category("Jujutsu Kaisen", "jujutsu kaisen"), new Category("Solo Leveling", "solo leveling"), new Category("One Piece", "one piece"),
            new Category("Demon Slayer", "kimetsu no yaiba"), new Category("Naruto", "naruto"), new Category("Attack on Titan", "attack on titan"),
            new Category("Dragon Ball", "dragon ball"), new Category("Chainsaw Man", "chainsaw man"),
        };

        public const string Mixed = "karisik";

        /// <summary>
        /// Popüler: son bir yılın oyun görselleri ile son üç ayın genel gözdeleri sırayla gelir, yaklaşık her yedinci kutu bilinen bir animedendir.
        /// </summary>
        static async Task<WebPage> Popular(int page, Action<int> waiting, CancellationToken stop)
        {
            const int Series = 4, Each = 2;
            int turn = (page - 1) * Series, round = turn / KnownAnime.Length;
            Task<WebPage> games = Search("Popüler", "video games", Year, page, waiting, stop);
            Task<WebPage> top = Search("Popüler", "", "toplist&topRange=3M&categories=100", page, waiting, stop);
            var anime = new List<Task<WebPage>>();
            for (int i = 0; i < Series; i++)
            {
                Category c = KnownAnime[(turn + i) % KnownAnime.Length];
                anime.Add(Search(c.Name, c.Query, c.Sort, 1, waiting, stop));
            }
            await Task.WhenAll(games, top, Task.WhenAll(anime));

            var known = new List<WebItem>();
            for (int k = round * Each; k < (round + 1) * Each; k++)
                foreach (Task<WebPage> t in anime) if (k < t.Result.Items.Count) known.Add(t.Result.Items[k]);

            var page1 = new WebPage();
            var used = new HashSet<string>();
            List<WebItem> a = games.Result.Items, b = top.Result.Items;
            for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
            {
                if (i < a.Count && used.Add(a[i].Id)) page1.Items.Add(a[i]);
                if (i < b.Count && used.Add(b[i].Id)) page1.Items.Add(b[i]);
                if (i % 3 == 2 && i / 3 < known.Count && used.Add(known[i / 3].Id)) page1.Items.Add(known[i / 3]);
            }
            if (games.Result.Next >= 0 || top.Result.Next >= 0) page1.Next = page + 1;
            return page1;
        }

        // Kitle genç: "herkese uygun" işaretli olsa da bu etiketliler gelmesin
        const string Exclude = " -ecchi -cleavage -bikini -swimwear -lingerie -underwear -ass -nude";
        const long MaxBytes = 80L * 1024 * 1024;
        public static readonly HttpClient Http = MakeClient();
        static readonly SemaphoreSlim thumbGate = new SemaphoreSlim(6);
        static readonly Dictionary<string, WebPage> seen = new Dictionary<string, WebPage>();

        static HttpClient MakeClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 8; // .NET'in olağan sınırı 2, küçük resimler sırada bekliyordu
            var c = new HttpClient();
            c.Timeout = Timeout.InfiniteTimeSpan; // süre sınırı her istekte ayrı veriliyor
            c.DefaultRequestHeaders.UserAgent.ParseAdd("VivaPaper/0.5");
            return c;
        }

        /// <summary>waiting: kaynak "çok sık soruyorsun" derse kaç saniye bekleneceği bildirilir, sonra arama kendiliğinden sürer.</summary>
        public static async Task<WebPage> Search(string title, string query, string sort, int page, Action<int> waiting, CancellationToken stop)
        {
            if (sort == Mixed) return await Popular(page, waiting, stop);
            string url = "https://wallhaven.cc/api/v1/search?purity=100&atleast=1920x1080&ratios=16x9&sorting=" + sort
                + (sort.Contains("categories=") ? "" : "&categories=110") + "&page=" + page + "&q=" + Uri.EscapeDataString((query + Exclude).Trim());
            WebPage known;
            if (seen.TryGetValue(url, out known)) return known.Named(title);

            for (int attempt = 1; ; attempt++)
            {
                int pause = attempt;
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(20000);
                    using (HttpResponseMessage r = await Http.GetAsync(url, limit.Token))
                    {
                        if (r.IsSuccessStatusCode) return seen[url] = Parse(Json.Parse(await r.Content.ReadAsStringAsync()), title, page);
                        if ((int)r.StatusCode == 429)
                        {
                            RetryConditionHeaderValue after = r.Headers.RetryAfter;
                            pause = after != null && after.Delta != null ? (int)after.Delta.Value.TotalSeconds + 1 : 15;
                        }
                        else if ((int)r.StatusCode < 500) throw new HttpRequestException("Beklenmeyen yanıt: " + (int)r.StatusCode);
                    }
                }
                if (attempt == 5 || pause > 60) throw new HttpRequestException("Kaynak şu an yoğun.");
                if (pause > 4) waiting(pause);
                await Task.Delay(pause * 1000, stop);
            }
        }

        static WebPage Parse(object root, string title, int now)
        {
            var page = new WebPage();
            foreach (object o in Json.Get(root, "data") as IEnumerable ?? new object[0])
            {
                var w = new WebItem
                {
                    Title = title,
                    Id = Json.Text(o, "id", ""),
                    Page = Json.Text(o, "url", ""),
                    File = Json.Text(o, "path", ""),
                    Thumb = Json.Get(o, "thumbs", "large") as string ?? "",
                    Width = (int)Json.Num(o, "dimension_x", 0),
                    Height = (int)Json.Num(o, "dimension_y", 0),
                    Bytes = (long)Json.Num(o, "file_size", 0)
                };
                if (Json.Text(o, "purity", "") == "sfw" && w.Bytes < MaxBytes && Trusted(w.File, "w.wallhaven.cc") && Trusted(w.Thumb, "th.wallhaven.cc")) page.Items.Add(w);
            }
            object meta = Json.Get(root, "meta");
            if (now < Json.Num(meta, "last_page", 1)) page.Next = now + 1;
            return page;
        }

        static bool Trusted(string url, string host)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == host;
        }

        public static async Task<byte[]> ThumbBytes(WebItem w, CancellationToken stop)
        {
            await thumbGate.WaitAsync(stop);
            try
            {
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(20000);
                    using (HttpResponseMessage r = await Http.GetAsync(w.Thumb, limit.Token))
                        return r.IsSuccessStatusCode ? await r.Content.ReadAsByteArrayAsync() : null;
                }
            }
            finally { thumbGate.Release(); }
        }

        public static BitmapSource ToImage(byte[] data)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.StreamSource = new MemoryStream(data);
            b.EndInit();
            b.Freeze();
            return b;
        }

        /// <summary>Program indirme sırasında kapatıldıysa yarım kalan dosyaları siler.</summary>
        public static void CleanLeftovers()
        {
            if (!Directory.Exists(Config.Downloads)) return;
            foreach (string f in Directory.GetFiles(Config.Downloads, "*.indiriliyor"))
                try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>"Indirilenler" klasöründe bu ad için boş bir yol.</summary>
        public static string FreePath(string name, string ext)
        {
            Directory.CreateDirectory(Config.Downloads);
            name = Regex.Replace(name, "[" + Regex.Escape(new string(Path.GetInvalidFileNameChars())) + "]", " ").Trim(' ', '.');
            if (name.Length > 80) name = name.Substring(0, 80).Trim(' ', '.');
            if (name == "") name = "arka plan";
            string target = Path.Combine(Config.Downloads, name + ext);
            for (int n = 2; File.Exists(target); n++) target = Path.Combine(Config.Downloads, name + " (" + n + ")" + ext);
            return target;
        }

        /// <summary>Dosyayı "Indirilenler" klasörüne kaydeder, tam yolunu döner. Yarım kalan indirme iz bırakmaz.</summary>
        public static async Task<string> Download(WebItem w, Action<double> progress, CancellationToken stop)
        {
            string ext = Path.GetExtension(new Uri(w.File).AbsolutePath).ToLowerInvariant();
            if (!Trusted(w.File, "w.wallhaven.cc") || Item.KindOf("x" + ext) != "foto") throw new InvalidDataException("Beklenmeyen dosya türü.");
            string target = FreePath(Lang.T(w.Title) + " " + w.Id, ext), tmp = target + ".indiriliyor";
            try
            {
                using (HttpResponseMessage r = await Http.GetAsync(w.File, HttpCompletionOption.ResponseHeadersRead, stop))
                {
                    r.EnsureSuccessStatusCode();
                    string type = r.Content.Headers.ContentType == null ? "" : r.Content.Headers.ContentType.MediaType;
                    if (!type.StartsWith("image/")) throw new InvalidDataException("Beklenmeyen dosya türü.");
                    long total = r.Content.Headers.ContentLength ?? 0, got = 0;
                    using (Stream s = await r.Content.ReadAsStreamAsync())
                    using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        var buf = new byte[81920];
                        while (true)
                        {
                            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                            {
                                limit.CancelAfter(30000); // bağlantı koparsa sonsuza dek beklemesin
                                int n = await s.ReadAsync(buf, 0, buf.Length, limit.Token);
                                if (n == 0) break;
                                await f.WriteAsync(buf, 0, n, limit.Token);
                                got += n;
                            }
                            if (got > MaxBytes) throw new InvalidDataException("Dosya çok büyük.");
                            if (total > 0) progress((double)got / total);
                        }
                    }
                    if (total > 0 && got != total) throw new IOException("İndirme yarıda kaldı.");
                }
                File.Move(tmp, target);
                return target;
            }
            catch
            {
                try { File.Delete(tmp); } catch (IOException) { }
                throw;
            }
        }
    }
}
