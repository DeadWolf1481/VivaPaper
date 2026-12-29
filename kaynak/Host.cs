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
        }

        readonly DispatcherTimer timer, guard;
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
            guard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            guard.Tick += delegate { KeepAbove(); };
            Sync();
        }

        public void Apply(Config c) { cfg = c; Sync(); }
        public void SetPaused(bool p) { userPaused = p; Tick(); }
        public void SetLocked(bool l) { locked = l; Tick(); }
        public void DisplayChanged() { Sync(); }

        public void Stop()
        {
            timer.Stop();
            guard.Stop();
            foreach (Slot s in slots.Values) Unload(s);
            slots.Clear();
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
                    s.Item = item;
                    if (s.Player != null) s.Player.Update(item);
                }
                else
                {
                    s.Item = item;
                    s.Position = 0;
                    s.Worked = false;
                    s.Tries = 0;
                    if (fullscreenSince == null || s.Player != null) Load(s);
                }
            }
            Tick();
        }

        void Load(Slot s)
        {
            // Eski görüntü, yenisi hazır olana kadar ekranda kalır; arada siyah görünmez
            if (s.Old != null) s.Old.Dispose();
            s.Old = s.Player;
            s.Player = null;
            s.Error = null;
            s.Playing = false;
            try
            {
                if (s.Item.Tur != "tema" && !File.Exists(s.Item.TamYol)) throw new FileNotFoundException("Dosya bulunamadı. Taşınmış ya da silinmiş olabilir.");
                Player p = s.Item.Tur == "video" ? (Player)new VideoPlayer(s.Item, s.Monitor, s.Position) : new ScenePlayer(s.Item, s.Monitor, s.Position);
                p.Ready = delegate { s.Worked = true; s.Tries = 0; if (s.Old != null) { s.Old.Dispose(); s.Old = null; } };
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
            s.Playing = false;
        }

        void Tick()
        {
            List<MonitorInfo> mons = MonitorInfo.All();
            // Ekran uykudan geç dönerse haberi kaçabiliyor; listeyi burada da karşılaştır
            if (Signature(mons) != lastMonitors) { Sync(); return; }
            KeepAbove();
            Screen seen = Screen.Look(mons);
            bool battery = cfg.PildeDur && Native.OnBattery;
            bool game = cfg.OyundaDur && seen.Full.Count > 0;
            if (!game) fullscreenSince = null;
            else if (fullscreenSince == null) fullscreenSince = DateTime.UtcNow;
            // Kısa alt-tab'larda yalnızca durur; oyun gerçekten açıksa ekran kartı belleğini de geri verir
            bool longGame = game && DateTime.UtcNow - fullscreenSince.Value > TimeSpan.FromSeconds(4);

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
                if (longGame && seen.Full.Contains(kv.Key)) { if (s.Player != null) { Unload(s); freed = true; } }
                else if (s.Player == null || !s.Player.Alive)
                {
                    // Oyundan dönüldü, Windows Gezgini yeniden başladı ya da yeniden deneme zamanı geldi
                    if (s.Player != null) { Unload(s); s.RetryAt = DateTime.MinValue; }
                    if (DateTime.UtcNow >= s.RetryAt && Native.FindWindow("Progman", null) != IntPtr.Zero) Load(s);
                }

                if (s.Player != null && s.Playing != (stop == null))
                {
                    s.Playing = stop == null;
                    if (s.Playing) s.Player.Play(); else s.Player.Pause();
                }
                playing |= s.Playing;
                status[kv.Key] = s.Error ?? stop ?? (s.Player == null ? "Hazırlanıyor" : "Oynuyor");
            }
            if (freed) Native.GiveBackMemory();

            // Resim oynarken sık bak: Windows'un yeni resmi bir an bile göze çarpmasın. Dururken yarım saniyede bir yeter
            guard.IsEnabled = playing;

            string flat = Json.Write(status);
            if (flat == lastStatus) return;
            lastStatus = flat;
            Link.Publish(status);
        }
    }
}
