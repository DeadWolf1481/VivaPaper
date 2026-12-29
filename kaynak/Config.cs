using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace VivaPaper
{
    /// <summary>Küçük JSON okuyucu/yazıcı. .NET'in hazır olanları onlarca MB'lık web kitaplıklarını belleğe yüklüyor.</summary>
    public static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            object o = Value(s, ref i);
            Skip(s, ref i);
            if (i != s.Length) throw Bad(i);
            return o;
        }

        static FormatException Bad(int i) { return new FormatException("Bozuk JSON, konum " + i); }
        static void Skip(string s, ref int i) { while (i < s.Length && (s[i] <= ' ' || s[i] == '\uFEFF')) i++; }

        static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw Bad(i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++;
                Skip(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Skip(s, ref i);
                    string k = Str(s, ref i);
                    Skip(s, ref i);
                    if (i >= s.Length || s[i++] != ':') throw Bad(i);
                    d[k] = Value(s, ref i);
                    Skip(s, ref i);
                    if (i >= s.Length) throw Bad(i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i++] == '}') return d;
                    throw Bad(i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++;
                Skip(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Skip(s, ref i);
                    if (i >= s.Length) throw Bad(i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i++] == ']') return l;
                    throw Bad(i);
                }
            }
            if (c == '"') return Str(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int from = i;
            while (i < s.Length && "+-.eE0123456789".IndexOf(s[i]) >= 0) i++;
            double n;
            if (from == i || !double.TryParse(s.Substring(from, i - from), NumberStyles.Float, CultureInfo.InvariantCulture, out n)) throw Bad(i);
            return n;
        }

        static string Str(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') throw Bad(i);
            var b = new StringBuilder();
            for (i++; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"') { i++; return b.ToString(); }
                if (c != '\\') { b.Append(c); continue; }
                if (++i >= s.Length) break;
                switch (s[i])
                {
                    case 'n': b.Append('\n'); break;
                    case 't': b.Append('\t'); break;
                    case 'r': b.Append('\r'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u':
                        ushort u;
                        if (i + 4 >= s.Length || !ushort.TryParse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u)) throw Bad(i);
                        b.Append((char)u);
                        i += 4;
                        break;
                    default: b.Append(s[i]); break;
                }
            }
            throw Bad(i);
        }

        public static string Write(object o)
        {
            var b = new StringBuilder();
            Write(o, b);
            return b.ToString();
        }

        static void Write(object o, StringBuilder b)
        {
            var d = o as IDictionary;
            var l = o as IList;
            if (o == null) b.Append("null");
            else if (o is bool) b.Append((bool)o ? "true" : "false");
            else if (o is double || o is int) b.Append(Convert.ToDouble(o).ToString("R", CultureInfo.InvariantCulture));
            else if (d != null)
            {
                bool first = true;
                b.Append('{');
                foreach (DictionaryEntry e in d) { if (!first) b.Append(','); first = false; Write(e.Key.ToString(), b); b.Append(':'); Write(e.Value, b); }
                b.Append('}');
            }
            else if (l != null)
            {
                b.Append('[');
                for (int i = 0; i < l.Count; i++) { if (i > 0) b.Append(','); Write(l[i], b); }
                b.Append(']');
            }
            else
            {
                b.Append('"');
                foreach (char c in o.ToString())
                {
                    if (c == '"' || c == '\\') b.Append('\\').Append(c);
                    else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
                    else b.Append(c);
                }
                b.Append('"');
            }
        }

        public static object Get(object o, params string[] path)
        {
            foreach (string k in path)
            {
                var d = o as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(k, out o)) return null;
            }
            return o;
        }
        public static string Text(object o, string k, string or) { return Get(o, k) as string ?? or; }
        public static double Num(object o, string k, double or) { object v = Get(o, k); return v is double ? (double)v : or; }
        public static bool Flag(object o, string k, bool or) { object v = Get(o, k); return v is bool ? (bool)v : or; }
    }

    public class Theme
    {
        public string Id, Name;
        public double Scale; // kaç kat çözünürlükte çizilsin; yumuşak sahnelerde fark görünmez, ekran kartı rahatlar

        public static readonly Theme[] All =
        {
            new Theme { Id = "neon", Name = "Neon Ufuk", Scale = 1 },
            new Theme { Id = "delik", Name = "Kara Delik", Scale = .8 },
            new Theme { Id = "torii", Name = "Torii'de Gün Batımı", Scale = 1 },
            new Theme { Id = "siber", Name = "Siber Şehir", Scale = 1 },
            new Theme { Id = "kutup", Name = "Kuzey Işıkları", Scale = .8 },
            new Theme { Id = "orman", Name = "Ateşböcekleri", Scale = .66 },
            new Theme { Id = "uzay", Name = "Halkalı Gezegen", Scale = .9 },
            new Theme { Id = "cam", Name = "Yağmurlu Cam", Scale = 1 },
            new Theme { Id = "ipek", Name = "Akışkan Renkler", Scale = .66 },
        };

        public static Theme Find(string id) { return Array.Find(All, delegate(Theme t) { return t.Id == id; }); }
    }

    public class Item
    {
        public string Id, Yol, Ad, Tur;         // Tur: video, foto, gif, tema (temada Yol = tema adı)
        public string Yerlesim = "doldur";      // doldur, sigdir, ger
        public double Ses = 0, Hiz = 1, Renk = 0; // Renk: derece, yalnızca temalarda
        public string Hareket = "zoom";         // yok, zoom, fare
        public string Efekt = "yok";            // yok, kar, yagmur, kor
        public double Yogunluk = .5;            // efektin ve yağmurlu temaların yoğunluğu, 0-1
        public string Kaynak = "", Yazar = "", Lisans = ""; // Keşfet'ten indirilenlerde

        public string TamYol { get { return Tur == "tema" ? "" : Path.GetFullPath(Path.Combine(Config.Folder, Yol)); } }

        public static string KindOf(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".mp4": case ".m4v": case ".mov": case ".mkv": case ".webm": case ".wmv": case ".avi": return "video";
                case ".jpg": case ".jpeg": case ".jfif": case ".png": case ".bmp": case ".webp": return "foto";
                case ".gif": return "gif";
            }
            return null;
        }
    }

    public class Config
    {
        public List<Item> Kitaplik = new List<Item>();
        public Dictionary<string, string> Ekranlar = new Dictionary<string, string>(); // ekran adı -> kitaplık kimliği
        public bool OyundaDur = true, KapaliykenDur = true, PildeDur = false, TepsiSoylendi = false, SurumHaberi = true;
        public int Kare = 30;
        public string Dil = ""; // boş: seçilmedi, İngilizce

        // Ayarlar ve indirilenler kullanıcı klasöründe durur ki indirilen exe nereye konursa konsun etrafına dosya saçılmasın.
        // Exe'nin yanında ayarlar.json varsa (taşınabilir kullanım) her şey orada kalır.
        static readonly string beside = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string Folder = File.Exists(Path.Combine(beside, "ayarlar.json")) ? beside
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VivaPaper") + Path.DirectorySeparatorChar;
        public static bool Portable { get { return Folder == beside; } }
        public static string Downloads { get { return Path.Combine(Folder, "Indirilenler"); } }
        public static string FilePath { get { return Path.Combine(Folder, "ayarlar.json"); } }

        public Item Find(string id) { return Kitaplik.Find(delegate(Item i) { return i.Id == id; }); }

        public Item Add(string path)
        {
            string kind = Item.KindOf(path);
            if (kind == null) return null;
            // Programın kendi klasöründeki dosyalar göreli yazılır; klasör taşınınca bozulmaz
            string stored = path.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) ? path.Substring(Folder.Length) : path;
            Item old = Kitaplik.Find(delegate(Item i) { return string.Equals(i.Yol, stored, StringComparison.OrdinalIgnoreCase); });
            if (old != null) return old;
            var item = new Item { Id = Guid.NewGuid().ToString("N"), Yol = stored, Ad = Path.GetFileNameWithoutExtension(path), Tur = kind };
            Kitaplik.Add(item);
            return item;
        }

        public Item AddTheme(Theme t)
        {
            Item old = Find("tema-" + t.Id);
            if (old != null) return old;
            var item = new Item { Id = "tema-" + t.Id, Yol = t.Id, Ad = t.Name, Tur = "tema", Hareket = "fare" };
            Kitaplik.Add(item);
            return item;
        }

        static Config FromJson(string text)
        {
            object o = Json.Parse(text);
            var c = new Config
            {
                OyundaDur = Json.Flag(o, "OyundaDur", true), KapaliykenDur = Json.Flag(o, "KapaliykenDur", true),
                PildeDur = Json.Flag(o, "PildeDur", false), TepsiSoylendi = Json.Flag(o, "TepsiSoylendi", false), SurumHaberi = Json.Flag(o, "SurumHaberi", true),
                Kare = Json.Num(o, "Kare", 30) > 45 ? 60 : 30, Dil = Json.Text(o, "Dil", "")
            };
            var d = new Item();
            foreach (object i in Json.Get(o, "Kitaplik") as List<object> ?? new List<object>())
            {
                var item = new Item
                {
                    Id = Json.Text(i, "Id", null), Yol = Json.Text(i, "Yol", null), Ad = Json.Text(i, "Ad", ""), Tur = Json.Text(i, "Tur", null),
                    Yerlesim = Json.Text(i, "Yerlesim", d.Yerlesim), Ses = Json.Num(i, "Ses", 0), Hiz = Json.Num(i, "Hiz", 1), Renk = Json.Num(i, "Renk", 0),
                    Hareket = Json.Text(i, "Hareket", d.Hareket), Efekt = Json.Text(i, "Efekt", d.Efekt), Yogunluk = Math.Max(0, Math.Min(1, Json.Num(i, "EfektYogunlugu", d.Yogunluk))),
                    Kaynak = Json.Text(i, "Kaynak", ""), Yazar = Json.Text(i, "Yazar", ""), Lisans = Json.Text(i, "Lisans", "")
                };
                if (item.Id != null && item.Yol != null && item.Tur != null && (item.Tur != "tema" || Theme.Find(item.Yol) != null)) c.Kitaplik.Add(item);
            }
            var screens = Json.Get(o, "Ekranlar") as Dictionary<string, object>;
            if (screens != null) foreach (KeyValuePair<string, object> kv in screens) if (kv.Value is string) c.Ekranlar[kv.Key] = (string)kv.Value;
            return c;
        }

        string ToJson()
        {
            var items = new List<object>();
            foreach (Item i in Kitaplik)
                items.Add(new Dictionary<string, object>
                {
                    { "Id", i.Id }, { "Yol", i.Yol }, { "Ad", i.Ad }, { "Tur", i.Tur }, { "Yerlesim", i.Yerlesim }, { "Ses", i.Ses }, { "Hiz", i.Hiz }, { "Renk", i.Renk },
                    { "Hareket", i.Hareket }, { "Efekt", i.Efekt }, { "EfektYogunlugu", i.Yogunluk }, { "Kaynak", i.Kaynak }, { "Yazar", i.Yazar }, { "Lisans", i.Lisans }
                });
            return Json.Write(new Dictionary<string, object>
            {
                { "Kitaplik", items }, { "Ekranlar", Ekranlar }, { "OyundaDur", OyundaDur }, { "KapaliykenDur", KapaliykenDur },
                { "PildeDur", PildeDur }, { "TepsiSoylendi", TepsiSoylendi }, { "SurumHaberi", SurumHaberi }, { "Kare", Kare }, { "Dil", Dil }
            });
        }

        public static Config Load()
        {
            Config c = Read();
            Lang.Set(c.Dil);
            return c;
        }

        static bool existed;

        static Config Read()
        {
            for (int i = 0; ; i++)
            {
                try
                {
                    if (File.Exists(FilePath)) { Config c = FromJson(File.ReadAllText(FilePath)); existed = true; return c; }
                    // Öbür işlem dosyayı değiştirirken ad bir an boşta kalabilir; boş ayar okunsa arka plan giderdi
                    if (!existed && !File.Exists(FilePath + ".yeni") || i == 10) return new Config();
                    Thread.Sleep(50);
                }
                catch (IOException) { if (i == 10) throw; Thread.Sleep(50); } // öbür işlem tam o anda yazıyor olabilir
                catch (FormatException)
                {
                    // Bozuk ayar dosyası silinmez, kenara alınır
                    try { File.Copy(FilePath, FilePath + ".bozuk", true); } catch (IOException) { }
                    return new Config();
                }
            }
        }

        public void Save()
        {
            string tmp = FilePath + ".yeni", text = ToJson();
            for (int i = 0; ; i++)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    File.WriteAllText(tmp, text);
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                    else File.Move(tmp, FilePath);
                    return;
                }
                catch (IOException) { if (i == 10) throw; Thread.Sleep(50); }
            }
        }
    }

    /// <summary>Arka plan işlemi ile pencere işlemi arasındaki haberleşme.</summary>
    public static class Link
    {
        public const string Worker = @"Local\VivaPaper.Tek", Panel = @"Local\VivaPaper.Pencere";
        public const string Changed = @"Local\VivaPaper.Ayar", Show = @"Local\VivaPaper.Goster", Quit = @"Local\VivaPaper.Cik", Gone = @"Local\VivaPaper.Bitti";
        const string Board = @"Local\VivaPaper.Durum";
        const int Size = 16384;

        static System.IO.MemoryMappedFiles.MemoryMappedFile map;

        public static EventWaitHandle Event(string name) { return new EventWaitHandle(false, EventResetMode.AutoReset, name); }

        public static void Signal(string name) { using (EventWaitHandle e = Event(name)) e.Set(); }

        public static bool Running(string mutex)
        {
            Mutex m;
            if (!Mutex.TryOpenExisting(mutex, out m)) return false;
            m.Dispose();
            return true;
        }

        public static void Publish(Dictionary<string, string> status)
        {
            byte[] b = Encoding.UTF8.GetBytes(Json.Write(status));
            if (b.Length > Size - 4) return;
            if (map == null) map = System.IO.MemoryMappedFiles.MemoryMappedFile.CreateOrOpen(Board, Size);
            using (var v = map.CreateViewAccessor()) { v.Write(0, 0); v.WriteArray(4, b, 0, b.Length); v.Write(0, b.Length); }
        }

        public static Dictionary<string, string> Read()
        {
            var r = new Dictionary<string, string>();
            try
            {
                using (var m = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(Board))
                using (var v = m.CreateViewAccessor())
                {
                    int n = v.ReadInt32(0);
                    if (n <= 0 || n > Size - 4) return r;
                    var b = new byte[n];
                    v.ReadArray(4, b, 0, n);
                    var d = Json.Parse(Encoding.UTF8.GetString(b)) as Dictionary<string, object>;
                    if (d != null) foreach (KeyValuePair<string, object> kv in d) r[kv.Key] = kv.Value as string;
                }
            }
            catch (FileNotFoundException) { }
            catch (FormatException) { } // yazılırken okundu; bir sonraki bakışta düzelir
            return r;
        }

        public static void Log(Exception e)
        {
            string path = Path.Combine(Config.Folder, "hata.log");
            try
            {
                var f = new FileInfo(path);
                if (f.Exists && f.Length > 512 * 1024) f.Delete(); // sonsuza dek büyümesin
                File.AppendAllText(path, DateTime.Now + " " + e + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
