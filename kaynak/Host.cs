using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Threading;

namespace VivaPaper
{
    /// <summary>Duvar kağıtlarını yönetir: hangi ekranda ne var, ne zaman durmalı. Arka plan işleminin ana iş parçacığında çalışır.</summary>
    public class Host
    {
        class Slot
        {
            public MonitorInfo Monitor;
            public Item Item;
            public Player Player, Old;
            public double Position;
            public string Error;
            public bool Playing, Worked; // Worked: bu arka plan en az bir kez göründü, yani dosya sağlam
            public int Tries;
            public DateTime RetryAt;
            public bool Engine;      // kendi oynatıcımız bu videoyu açamadı, Windows'unki oynatsın
            public Light.Plan Light; // hazırlanmayı bekleyen hafif kopya
            public Player Shown { get { return Player ?? (Old is StillPlayer ? null : Old); } } // kopya hazırlanırken eski arka plan ekranda kalır
        }

        readonly DispatcherTimer timer, guard;
        readonly DesktopWatch watch;
        static readonly TimeSpan Calm = TimeSpan.FromMilliseconds(100), Alert = TimeSpan.FromMilliseconds(15);
        DateTime guardUntil;
        bool anyPlaying;
        readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>();
        Config cfg;
        bool userPaused, locked;
        DateTime? fullscreenSince;
        string lastStatus = "", lastMonitors = "";

        public Host(Config c)
        {
            cfg = c;
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += delegate { Tick(); };
            timer.Start();
            guard = new DispatcherTimer(DispatcherPriority.Send) { Interval = Calm };
            guard.Tick += delegate
            {
                KeepAbove();
                if (DateTime.UtcNow < guardUntil) return;
                if (!anyPlaying) guard.Stop(); else if (guard.Interval != Calm) guard.Interval = Calm;
            };
            // Windows masaüstüne resim koyduğunda hemen öne geç; yerleşmesi bir an sürdüğü için kısa süre çok sık bak
            watch = new DesktopWatch(delegate
            {
                KeepAbove();
                guardUntil = DateTime.UtcNow.AddSeconds(2);
                if (guard.Interval != Alert) guard.Interval = Alert;
                guard.Start();
            });
            watch.Attach();
            Light.Sweep(cfg);
            Sync();
        }

        public void Apply(Config c)
        {
            bool removed = c.Kitaplik.Count < cfg.Kitaplik.Count, smooth = c.Kare != cfg.Kare;
            cfg = c;
            Sync();
            if (smooth) foreach (Slot s in slots.Values) if (s.Player != null && s.Item.Tur == "video") Load(s); // 30 karede hafif kopya, 60 karede aslı
            if (removed) Light.Sweep(cfg);
        }
        public void SetPaused(bool p) { userPaused = p; Tick(); }
        public void SetLocked(bool l) { locked = l; Tick(); }
        public void DisplayChanged() { Sync(); }

        public void Stop()
        {
            timer.Stop();
            guard.Stop();
            watch.Dispose();
            Light.Stop();
            foreach (Slot s in slots.Values) Unload(s);
            slots.Clear();
        }

        /// <summary>Eskisi yenisinin arkasında bir an daha durur; yenisi gerçekten ekrana gelmeden kalkmasın.</summary>
        static void Retire(Player old)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            t.Tick += delegate { t.Stop(); old.Dispose(); };
            t.Start();
        }


        void KeepAbove()
        {
            foreach (Slot s in slots.Values)
            {
                if (s.Old != null) s.Old.KeepAbove();
                if (s.Player != null) s.Player.KeepAbove();
            }
        }

        static string Signature(List<MonitorInfo> mons)
        {
            string s = "";
            foreach (MonitorInfo m in mons) s += m.Device + " " + m.Bounds.Left + "," + m.Bounds.Top + " " + m.Bounds.Width + "x" + m.Bounds.Height + " " + m.Refresh + "|";
            return s;
        }

        void Sync()
        {
            ScenePlayer.Fps = cfg.Kare;
            List<MonitorInfo> mons = MonitorInfo.All();
            lastMonitors = Signature(mons);
            foreach (string key in new List<string>(slots.Keys))
            {
                Slot s = slots[key];
                MonitorInfo m = mons.Find(delegate(MonitorInfo x) { return x.Device == key; });
                string id;
                bool assigned = cfg.Ekranlar.TryGetValue(key, out id) && cfg.Find(id) != null;
                if (m == null || !assigned || !m.Bounds.Same(s.Monitor.Bounds) || m.Refresh != s.Monitor.Refresh) { Unload(s); slots.Remove(key); }
                else s.Monitor = m;
            }
            foreach (MonitorInfo m in mons)
            {
                string id;
                if (!cfg.Ekranlar.TryGetValue(m.Device, out id)) continue;
                Item item = cfg.Find(id);
                if (item == null) continue;
                Slot s;
                if (!slots.TryGetValue(m.Device, out s)) slots[m.Device] = s = new Slot { Monitor = m };
                if (s.Item != null && s.Item.Id == item.Id)
                {
                    bool sound = s.Item.Ses > 0 != item.Ses > 0; // kopyanın sesi olmayabilir, dosya yeniden seçilsin
                    s.Item = item;
                    if (s.Player != null) { if (sound && item.Tur == "video") Load(s); else s.Player.Update(item); }
                }
                else
                {
                    s.Item = item;
                    s.Position = 0;
                    s.Worked = s.Engine = false;
                    s.Tries = 0;
                    if (fullscreenSince == null || s.Shown != null) Load(s);
                }
            }
            Tick();
        }

        void Load(Slot s)
        {
            // Eski görüntü, yenisi hazır olana kadar ekranda kalır; arada siyah görünmez
            if (s.Player != null)
            {
                s.Position = s.Player.Item.Id == s.Item.Id ? s.Player.Position : 0;
                if (s.Old != null && !s.Player.Seen) s.Player.Dispose(); // daha görünmeden değişti; ekranda bir önceki kalsın
                else
                {
                    if (s.Old != null) s.Old.Dispose();
                    s.Old = s.Player;
                }
            }
            s.Player = null;
            s.Light = null;
            s.Error = null;
            s.Playing = false;
            try
            {
                if (s.Item.Tur != "tema" && !File.Exists(s.Item.TamYol)) throw new FileNotFoundException("Dosya bulunamadı. Taşınmış ya da silinmiş olabilir.");
                string file = s.Item.TamYol;
                if (s.Item.Tur == "video")
                {
                    Light.Plan plan = Light.For(s.Item, MonitorInfo.All(), s.Monitor.Device, cfg.Kare);
                    if (plan != null && Light.Has(plan)) file = plan.Copy;
                    else if (plan != null && !Light.Failed(plan))
                    {
                        s.Light = plan;
                        if (plan.Must) return; // aslı işlemciyi boğar; kopya bitince yüklenir
                    }
                }
                if (s.Old != null) s.Old.Freeze();
                Player p;
                if (s.Item.Tur != "video") p = new ScenePlayer(s.Item, s.Monitor, s.Position);
                else if (s.Item.Ses > 0 || s.Engine) p = new VideoPlayer(s.Item, file, s.Monitor, s.Position);
                else
                {
                    var quiet = new SilentPlayer(s.Item, file, s.Monitor, s.Position);
                    quiet.GiveUp = delegate { if (s.Player != quiet) return; quiet.Dispose(); s.Player = null; s.Engine = true; Load(s); Tick(); };
                    p = quiet;
                }
                p.Ready = delegate { p.Seen = true; if (s.Player != p) return; s.Worked = true; s.Tries = 0; if (s.Old != null) { Retire(s.Old); s.Old = null; } };
                p.Failed = delegate(string why)
                {
                    if (s.Player != p) return;
                    Fail(s, why, false);
                    Tick();
                };
                s.Player = p;
            }
            catch (FileNotFoundException e) { Fail(s, e.Message, true); }
            catch (Exception e) { if (s.Tries == 0) Link.Log(e); Fail(s, "Bu dosya açılamadı.", e is InvalidOperationException); }
        }

        /// <summary>
        /// Daha önce göründüyse dosya sağlamdır, ekran kartı sürücüsü güncelleniyor olabilir. Dosya yoksa takılı olmayan bir diskte,
        /// masaüstü yoksa Windows yeni açılıyor olabilir. Bunlarda vazgeçilmez, giderek seyrelerek (en çok dakikada bir) yeniden denenir.
        /// </summary>
        void Fail(Slot s, string why, bool passing)
        {
            Unload(s);
            bool again = passing || s.Worked;
            s.RetryAt = again ? DateTime.UtcNow.AddSeconds(Math.Min(60, 3 << Math.Min(s.Tries, 5))) : DateTime.MaxValue;
            s.Error = s.Worked && !passing && s.Tries < 3 ? null : why;
            s.Tries++;
        }

        void Unload(Slot s)
        {
            if (s.Player != null) { s.Position = s.Player.Position; s.Player.Dispose(); }
            if (s.Old != null) s.Old.Dispose();
            s.Player = s.Old = null;
            s.Light = null;
            s.Playing = false;
        }

        void Tick()
        {
            List<MonitorInfo> mons = MonitorInfo.All();
            // Ekran uykudan geç dönerse haberi kaçabiliyor; listeyi burada da karşılaştır
            if (Signature(mons) != lastMonitors) { Sync(); return; }
            watch.Attach();
            KeepAbove();
            Screen seen = Screen.Look(mons);
            bool battery = cfg.PildeDur && Native.OnBattery;
            bool game = cfg.OyundaDur && seen.Full.Count > 0;
            if (!game) fullscreenSince = null;
            else if (fullscreenSince == null) fullscreenSince = DateTime.UtcNow;
            // Kısa alt-tab'larda yalnızca durur; oyun gerçekten açıksa ekran kartı belleğini de geri verir
            bool longGame = game && DateTime.UtcNow - fullscreenSince.Value > TimeSpan.FromSeconds(4);

            // Oyun sırasında ya da pilde kopya yapılmaz; bitince kaldığı yerden değil baştan başlar
            if (game || battery) Light.Stop();
            else if (Light.Finished()) foreach (Slot s in slots.Values) if (s.Light != null && (Light.Has(s.Light) || Light.Failed(s.Light))) Load(s);

            var status = new Dictionary<string, string>();
            bool playing = false, freed = false;
            foreach (KeyValuePair<string, Slot> kv in slots)
            {
                Slot s = kv.Value;
                string stop = userPaused ? "Duraklatıldı"
                    : locked ? "Ekran kilitli, duruyor"
                    : game ? "Oyun ya da tam ekran açık, duruyor"
                    : battery ? "Pilde, duruyor"
                    : cfg.KapaliykenDur && seen.Covered.Contains(kv.Key) ? "Masaüstü görünmüyor, duruyor"
                    : null;

                // Oyunun olmadığı ekranda son kare durur; kapatılsa oraya Windows'un kendi resmi gelirdi
                if (longGame && seen.Full.Contains(kv.Key))
                {
                    if (s.Shown != null)
                    {
                        Player still = s.Shown.Still();
                        Unload(s);
                        s.Old = still;
                        freed = true;
                    }
                }
                else if (s.Shown != null ? !s.Shown.Alive : s.Light == null)
                {
                    // Oyundan dönüldü, Windows Gezgini yeniden başladı ya da yeniden deneme zamanı geldi
                    if (s.Shown != null) { Unload(s); s.RetryAt = DateTime.MinValue; }
                    if (DateTime.UtcNow >= s.RetryAt && Native.FindWindow("Progman", null) != IntPtr.Zero) Load(s);
                }

                if (s.Light != null && !game && !battery) Light.Make(s.Light);
                bool waiting = s.Player == null && s.Light != null;
                if (s.Shown != null && s.Playing != (stop == null))
                {
                    s.Playing = stop == null;
                    if (s.Playing) s.Shown.Play(); else s.Shown.Pause();
                }
                playing |= s.Playing;
                status[kv.Key] = s.Error ?? (waiting && !game && !battery ? "Hafif kopya hazırlanıyor %" + Light.Percent(s.Light) : stop) ?? (s.Player == null ? "Hazırlanıyor" : "Oynuyor");
            }
            if (freed) Native.GiveBackMemory();

            // Haber kaçarsa diye resim oynarken ayrıca saniyede on kez bakılır; dururken yarım saniyede bir yeter
            anyPlaying = playing;
            if (playing && !guard.IsEnabled) guard.Start();

            string flat = Json.Write(status);
            if (flat == lastStatus) return;
            lastStatus = flat;
            Link.Publish(status);
        }
    }
}
