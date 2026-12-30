using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Threading;

namespace VivaPaper
{
    /// <summary>Temaları, fotoğrafları ve GIF'leri kendi iş parçacığında ekran kartıyla çizer.</summary>
    public class ScenePlayer : Player
    {
        readonly Dispatcher disp = Dispatcher.CurrentDispatcher;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Thread thread;
        readonly RECT area;
        readonly int refresh;
        readonly string device;
        readonly IntPtr hwnd;
        volatile bool quit, playing, redraw = true;
        volatile Item item;
        double time;

        public static int Fps = 30;

        public ScenePlayer(Item item, MonitorInfo monitor, double startAt)
        {
            Item = this.item = item;
            time = startAt;
            area = monitor.Bounds;
            refresh = monitor.Refresh;
            device = monitor.Device;
            Window = new DesktopWindow(area);
            hwnd = Window.Handle;
            thread = new Thread(Run, 256 * 1024) { IsBackground = true, Name = "Cizim" };
            thread.Start();
        }

        public override double Position { get { return time; } }
        public override void Play() { playing = true; wake.Set(); }
        public override void Pause() { playing = false; }
        public override void Update(Item i) { Item = item = i; redraw = true; wake.Set(); }

        static bool Animated(Item i) { return i.Tur != "foto" || i.Hareket != "yok" || i.Efekt != "yok"; }

        /// <summary>
        /// Yoğunluk ayarını (0-1) tane sayısına çevirir. %50 olağan hâldir: fotoğrafta seyrek, yağmurlu temada temanın kendi yağmuru.
        /// Altı birkaç taneye kadar iner. Göz oranı gördüğü için adımlar eşit sayıda değil, eşit katta artar.
        /// </summary>
        public static double Level(Item i)
        {
            const double Least = .015;
            bool theme = i.Tur == "tema";
            double x = i.Yogunluk, normal = theme ? 1 : .1;
            if (x <= .5) return .5 * Least * Math.Pow(normal / Least, x * 2);
            return theme ? x : .5 * normal * Math.Pow(1 / normal, x * 2 - 1);
        }

        /// <summary>Efektin gölgelendiricideki numarası; 0 yok.</summary>
        public static int EffectNo(Item i) { return i.Efekt == "kar" ? 1 : i.Efekt == "yagmur" ? 2 : i.Efekt == "kor" ? 3 : 0; }

        void Run()
        {
            try { Loop(); }
            catch (Exception e)
            {
                if (quit) return;
                Link.Log(e);
                disp.BeginInvoke(new Action(delegate { if (!quit && Failed != null) Failed(Item.Tur == "tema" ? "Tema bu ekran kartında çizilemedi." : "Bu dosya açılamadı."); }));
            }
        }

        void Loop()
        {
            using (var r = new Renderer(device, false))
            {
                GifFrames gif = null;
                try
                {
                    Item now = item;
                    double k = 1;
                    if (now.Tur == "tema") k = Math.Min(Theme.Find(now.Yol).Scale, 1200.0 / area.Height); // 4K ekranda da bu kadar piksel yeter
                    else if (now.Tur == "gif") gif = new GifFrames(now.TamYol, r);
                    else Wic.Load(now.TamYol, area.Width, area.Height, delegate(IntPtr p, int w, int h, int stride) { r.SetTexture(p, w, h, stride, false); });

                    r.AttachWindow(hwnd, Math.Max(1, (int)(area.Width * k)), Math.Max(1, (int)(area.Height * k)));
                    r.SetScene(now.Tur == "tema" ? now.Yol : "foto");
                    r.Bind();

                    var clock = Stopwatch.StartNew();
                    double last = 0, mx = 0, my = 0;
                    bool shown = false;
                    while (!quit)
                    {
                        now = item;
                        if (!redraw && !(playing && Animated(now)))
                        {
                            wake.WaitOne();
                            last = clock.Elapsed.TotalSeconds;
                            continue;
                        }
                        double t = clock.Elapsed.TotalSeconds, dt = Math.Min(t - last, .1);
                        last = t;
                        if (playing) time += dt * (now.Tur == "tema" ? now.Hiz : 1);

                        if (gif != null && playing && !gif.Advance(dt * now.Hiz) && !redraw && EffectNo(now) == 0)
                        {
                            Thread.Sleep(10); // yeni kare yoksa çizecek bir şey de yok
                            continue;
                        }
                        double moved = 0;
                        bool follow = now.Hareket == "fare";
                        if (follow || mx != 0 || my != 0)
                        {
                            POINT p;
                            Native.GetCursorPos(out p);
                            double tx = !follow ? 0 : Math.Max(-1, Math.Min(1, (p.X - area.Left) * 2.0 / area.Width - 1)), ty = !follow ? 0 : Math.Max(-1, Math.Min(1, (p.Y - area.Top) * 2.0 / area.Height - 1));
                            double ease = 1 - Math.Exp(-dt * 3.5);
                            moved = Math.Abs(tx - mx) + Math.Abs(ty - my);
                            mx += (tx - mx) * ease;
                            my += (ty - my) * ease;
                        }
                        if (now.Tur == "foto" && now.Hareket == "fare" && now.Efekt == "yok" && moved < .002 && !redraw)
                        {
                            Thread.Sleep(30); // fare durdu
                            continue;
                        }

                        var a = new Renderer.Params
                        {
                            Time = (float)(time % 7200), Hue = (float)(now.Renk * Math.PI / 180), MouseX = (float)mx, MouseY = (float)my,
                            Effect = EffectNo(now), Amount = (float)Level(now),
                            Motion = gif != null ? 0 : now.Hareket == "fare" ? 2 : now.Hareket == "zoom" ? 1 : 0,
                            Fit = now.Yerlesim == "sigdir" ? 1 : now.Yerlesim == "ger" ? 2 : 0
                        };
                        redraw = false;
                        r.WaitTurn();
                        r.Draw(ref a);
                        int hr = r.Present(Math.Max(1, (int)Math.Round((double)refresh / Fps)), refresh);
                        if (hr == Renderer.Occluded) Thread.Sleep(100);
                        else Com.Check(hr);

                        if (!shown)
                        {
                            shown = true;
                            disp.BeginInvoke(new Action(delegate
                            {
                                if (quit) return;
                                Window.Show();
                                if (Ready != null) Ready();
                                if (quit) return;
                                redraw = true;
                                wake.Set();
                            }));
                        }
                    }
                }
                finally { if (gif != null) gif.Dispose(); }
            }
        }

        public override void Dispose()
        {
            quit = true;
            wake.Set();
            if (thread.Join(3000)) wake.Dispose();
            if (Window != null) Window.Dispose();
        }
    }

    public class GifFrames : IDisposable
    {
        readonly Bitmap bmp;
        readonly Renderer to;
        readonly double[] delays;
        int frame;
        double wait;

        public GifFrames(string path, Renderer r)
        {
            to = r;
            bmp = new Bitmap(path);
            int n = bmp.GetFrameCount(FrameDimension.Time);
            delays = new double[n];
            byte[] raw = null;
            foreach (int id in bmp.PropertyIdList) if (id == 0x5100) raw = bmp.GetPropertyItem(0x5100).Value;
            for (int i = 0; i < n; i++)
            {
                int cs = raw != null && raw.Length >= i * 4 + 4 ? BitConverter.ToInt32(raw, i * 4) : 10;
                delays[i] = cs < 2 ? .1 : cs / 100.0;
            }
            Upload(true);
        }

        /// <summary>Yeni bir kareye geçildiyse true.</summary>
        public bool Advance(double dt)
        {
            if (delays.Length < 2) return false;
            wait += dt;
            if (wait < delays[frame]) return false;
            while (wait >= delays[frame]) { wait -= delays[frame]; frame = (frame + 1) % delays.Length; }
            Upload(false);
            return true;
        }

        void Upload(bool first)
        {
            bmp.SelectActiveFrame(FrameDimension.Time, frame);
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try { if (first) to.SetTexture(d.Scan0, bmp.Width, bmp.Height, d.Stride, true); else to.UpdateTexture(d.Scan0, d.Stride); }
            finally { bmp.UnlockBits(d); }
        }

        public void Dispose() { bmp.Dispose(); }
    }
}
