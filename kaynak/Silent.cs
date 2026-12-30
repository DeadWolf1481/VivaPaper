using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace VivaPaper
{
    /// <summary>
    /// Sessiz videoyu oynatır; arka planların neredeyse hepsi böyle. Sıradaki kareyi ekran kartına çözdürür, zamanı gelince
    /// ekranın bağlı olduğu kartta çizer. Windows'un hazır oynatıcısı aynı işi daha çok bellek ve işlemciyle yapıyor.
    /// </summary>
    public class SilentPlayer : Player
    {
        static Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), Aperture = new Guid("d7388766-18fe-48c6-a177-ee894867c8c4");
        static Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        static Guid Matrix = new Guid("3e23d450-2c75-4d25-a00e-b91670d12327"), Range = new Guid("c21b8ee5-b956-4071-8daf-325edf5cab11");
        static Guid Transfer = new Guid("5fb0fce9-be5c-4935-a811-ec838f8eed93"), Rotation = new Guid("c380465d-2271-428c-9b83-ecea3b4a85c1");
        static Guid GpuKey = new Guid("ec822da2-e1e9-4b29-a0d8-563c719f5269"), LowLatency = new Guid("9c27891a-ed7a-40e1-88e8-b22727a024ee");
        const uint Video = 0xFFFFFFFC, All = 0xFFFFFFFE;

        delegate int GetTime(IntPtr sample, out long t);
        delegate int GetBuffer(IntPtr sample, uint i, out IntPtr buffer);
        delegate int GetResource(IntPtr buffer, ref Guid iid, out IntPtr texture);
        delegate int GetIndex(IntPtr buffer, out uint i);
        delegate int MakeEnum(IntPtr dev, int[] desc, out IntPtr e);
        delegate int MakeProcessor(IntPtr dev, IntPtr e, uint rate, out IntPtr p);
        delegate int MakeView(IntPtr dev, IntPtr texture, IntPtr e, int[] desc, out IntPtr view);
        delegate void SetSpace(IntPtr ctx, IntPtr p, ref uint space);
        delegate void SetStreamSpace(IntPtr ctx, IntPtr p, uint stream, ref uint space);
        delegate void SetRect(IntPtr ctx, IntPtr p, uint stream, int on, ref RECT r);
        delegate void SetFlag(IntPtr ctx, IntPtr p, uint stream, int on);
        delegate int Blit(IntPtr ctx, IntPtr p, IntPtr output, uint frame, uint streams, IntPtr stream);

        /// <summary>Bu yolla oynatılamıyor (HDR, dönük, ekran kartının çözemediği biçim); Windows'un oynatıcısı denenmeli.</summary>
        public class NotForUs : Exception { public NotForUs(string why) : base(why) { } }
        class OutOfOrder : Exception { }

        public Action GiveUp;

        readonly Dispatcher disp = Dispatcher.CurrentDispatcher;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly ManualResetEvent empty = new ManualResetEvent(false); // çözücü bırakıldı
        readonly Thread thread;
        readonly string file, monitor;
        readonly IntPtr hwnd;
        readonly int width, height;
        volatile Item item;
        volatile bool quit, frozen, playing, worked, redraw = true;
        long position;

        public SilentPlayer(Item item, string file, MonitorInfo on, double startAt)
        {
            Item = this.item = item;
            this.file = file;
            monitor = on.Device;
            width = on.Bounds.Width;
            height = on.Bounds.Height;
            position = (long)(startAt * 1e7);
            Light.Start();
            Window = new DesktopWindow(on.Bounds);
            hwnd = Window.Handle;
            thread = new Thread(Run, 512 * 1024) { IsBackground = true, Name = "Video" };
            thread.Start();
        }

        public override double Position { get { return Interlocked.Read(ref position) / 1e7; } }
        public override void Play() { playing = true; wake.Set(); }
        public override void Pause() { playing = false; }
        public override void Update(Item i) { Item = item = i; redraw = true; wake.Set(); }

        public override void Freeze()
        {
            frozen = true;
            wake.Set();
            empty.WaitOne(1000);
        }

        public override void Dispose()
        {
            quit = true;
            wake.Set();
            if (thread.Join(3000)) { wake.Dispose(); empty.Dispose(); }
            if (Window != null) Window.Dispose();
        }

        void Run()
        {
            try
            {
                // Çözücü elinde az kare tutsun: 20-30 MB kazandırıyor. Kareleri sırasız veren bir video çıkarsa olağan hâle dönülür
                try { using (var s = new Session(this, true)) s.Loop(); }
                catch (OutOfOrder) { using (var s = new Session(this, false)) s.Loop(); }
            }
            catch (Exception e)
            {
                empty.Set();
                if (quit || frozen) return;
                bool other = !worked && (e is NotForUs || e is COMException); // önce oynayıp sonra durduysa sorun videoda değil, sürücüdedir
                if (!(e is NotForUs)) Link.Log(e);
                disp.BeginInvoke(new Action(delegate
                {
                    if (quit) return;
                    if (other && GiveUp != null) GiveUp();
                    else if (Failed != null) Failed("Video açılamadı.");
                }));
            }
        }

        /// <summary>Çizim iş parçacığının tuttuğu her şey; iş parçacığı bitince hep birlikte bırakılır.</summary>
        class Session : IDisposable
        {
            readonly bool lean;
            readonly SilentPlayer me;
            readonly Renderer screen;
            IMFDXGIDeviceManager gpu;
            IMFSourceReader reader;
            IntPtr device, context, kinds, processor, output, stream, zero, sample;
            readonly Dictionary<long, IntPtr> inputs = new Dictionary<long, IntPtr>(); // çözücünün yüzeyleri döner durur, görünümleri saklanır
            Blit blit;
            RECT area;           // görüntünün dokudaki yeri; kodlama 16'nın katına yuvarlandığı için kenarda fazlalık olabilir
            int textureW, textureH;
            long time;           // eldeki karenin videodaki yeri
            Item fitted;

            public Session(SilentPlayer p, bool lean)
            {
                me = p;
                this.lean = lean;
                try
                {
                    screen = new Renderer(p.monitor, true);
                    screen.AttachWindow(p.hwnd, p.width, p.height);
                    Open();
                }
                catch { Dispose(); throw; }
            }

            void Open()
            {
                uint token;
                Light.MFCreateDXGIDeviceManager(out token, out gpu);
                object d = Marshal.GetObjectForIUnknown(screen.Device);
                ((ID3D10Multithread)d).SetMultithreadProtected(1);
                gpu.ResetDevice(d, token);
                Marshal.ReleaseComObject(d);

                IMFAttributes a;
                Light.MFCreateAttributes(out a, 2);
                a.SetUnknown(ref GpuKey, gpu);
                if (lean) a.SetUINT32(ref LowLatency, 1);
                Light.MFCreateSourceReaderFromURL(me.file, a, out reader);
                Marshal.ReleaseComObject(a);
                reader.SetStreamSelection(All, 0);
                reader.SetStreamSelection(Video, 1);

                IMFMediaType t;
                uint v;
                Marshal.ThrowExceptionForHR(reader.GetNativeMediaType(Video, 0, out t));
                if (t.GetUINT32(ref Transfer, out v) == 0 && v >= 15) throw new NotForUs("HDR");
                if (t.GetUINT32(ref Rotation, out v) == 0 && v != 0) throw new NotForUs("dönük");
                Marshal.ReleaseComObject(t);
                Light.MFCreateMediaType(out t);
                Guid video = new Guid("73646976-0000-0010-8000-00aa00389b71"), nv12 = new Guid("3231564e-0000-0010-8000-00aa00389b71");
                t.SetGUID(ref Major, ref video);
                t.SetGUID(ref Subtype, ref nv12);
                reader.SetCurrentMediaType(Video, IntPtr.Zero, t);
                Marshal.ReleaseComObject(t);
                zero = Marshal.AllocCoTaskMem(24);
                Learn();
                long at = Interlocked.Read(ref me.position);
                if (at > 0) Seek(at);
            }

            void Learn()
            {
                IMFMediaType t;
                reader.GetCurrentMediaType(Video, out t);
                ulong size;
                uint matrix, range, n;
                if (t.GetUINT64(ref FrameSize, out size) != 0) throw new NotForUs("boyutu yok");
                textureW = (int)(size >> 32);
                textureH = (int)(uint)size;
                area = new RECT { Right = textureW, Bottom = textureH };
                IntPtr blob = Marshal.AllocCoTaskMem(16);
                if (t.GetBlob(ref Aperture, blob, 16, out n) == 0 && n == 16)
                {
                    area.Left = Marshal.ReadInt16(blob, 2);
                    area.Top = Marshal.ReadInt16(blob, 6);
                    area.Right = area.Left + Marshal.ReadInt32(blob, 8);
                    area.Bottom = area.Top + Marshal.ReadInt32(blob, 12);
                }
                Marshal.FreeCoTaskMem(blob);
                if (t.GetUINT32(ref Matrix, out matrix) != 0 || matrix == 0) matrix = area.Height >= 720 ? 1u : 2;
                if (t.GetUINT32(ref Range, out range) != 0) range = 0;
                Marshal.ReleaseComObject(t);
                if (area.Width <= 0 || area.Height <= 0) throw new NotForUs("boyutu yok");
                Prepare(matrix == 1, range == 1);
            }

            void Prepare(bool bt709, bool full)
            {
                FreeProcessor();
                device = Com.As(screen.Device, "10EC4D5B-975A-4689-B9E4-D0AAC30FE333");
                context = Com.As(screen.Context, "61F21C45-3C0E-4a74-9CEA-67100D9AD5E4");
                Com.Check(Com.Fn<MakeEnum>(device, 10)(device, new[] { 0, 30, 1, textureW, textureH, 30, 1, me.width, me.height, 0 }, out kinds));
                Com.Check(Com.Fn<MakeProcessor>(device, 4)(device, kinds, 0, out processor));
                Com.Check(Com.Fn<MakeView>(device, 9)(device, screen.Buffer, kinds, new[] { 1, 0, 0, 0 }, out output));
                uint from = (bt709 ? 4u : 0) | (full ? 32u : 16), to = 0;
                Com.Fn<SetStreamSpace>(context, 28)(context, processor, 0, ref from);
                Com.Fn<SetSpace>(context, 15)(context, processor, ref to);
                Com.Fn<SetFlag>(context, 37)(context, processor, 0, 0); // sürücünün kendi "iyileştirmeleri" kapalı: renk aynı kalsın, kart yorulmasın
                blit = Com.Fn<Blit>(context, 53);
                stream = Marshal.AllocHGlobal(72);
                for (int i = 0; i < 72; i += 8) Marshal.WriteInt64(stream, i, 0);
                Marshal.WriteInt32(stream, 1);
                fitted = null;
            }

            /// <summary>Videonun ekrana nasıl oturacağı: doldur, sığdır ya da ger.</summary>
            void Fit(Item now)
            {
                RECT src = area, dst = new RECT { Right = me.width, Bottom = me.height };
                double k = ((double)me.width / me.height) / ((double)area.Width / area.Height);
                if (now.Yerlesim == "doldur")
                {
                    if (k > 1) { int cut = (int)Math.Round(area.Height * (1 - 1 / k) / 2); src.Top += cut; src.Bottom -= cut; }
                    else { int cut = (int)Math.Round(area.Width * (1 - k) / 2); src.Left += cut; src.Right -= cut; }
                }
                else if (now.Yerlesim == "sigdir")
                {
                    if (k > 1) { int w = (int)Math.Round(me.width / k); dst.Left = (me.width - w) / 2; dst.Right = dst.Left + w; }
                    else { int h = (int)Math.Round(me.height * k); dst.Top = (me.height - h) / 2; dst.Bottom = dst.Top + h; }
                }
                Com.Fn<SetRect>(context, 30)(context, processor, 0, 1, ref src);
                Com.Fn<SetRect>(context, 31)(context, processor, 0, 1, ref dst); // dışında kalan yer siyah
                fitted = now;
            }

            void Seek(long to)
            {
                Guid none = Guid.Empty;
                for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(zero, i, 0);
                Marshal.WriteInt16(zero, 20); // VT_I8
                Marshal.WriteInt64(zero, 8, to);
                reader.SetCurrentPosition(ref none, zero);
            }

            /// <summary>Sıradaki kareyi çözer. Video bittiyse false.</summary>
            bool Next()
            {
                for (int empty = 0; empty < 500; empty++)
                {
                    uint which, flags;
                    IntPtr got;
                    reader.ReadSample(Video, 0, out which, out flags, out time, out got);
                    if ((flags & 1) != 0) { Drop(ref got); throw new COMException("Video okunamadı", unchecked((int)0x80004005)); }
                    if ((flags & 0x20) != 0) Learn();
                    if (got != IntPtr.Zero)
                    {
                        Drop(ref sample);
                        sample = got;
                        return true;
                    }
                    if ((flags & 2) != 0) return false;
                }
                throw new COMException("Video okunamadı", unchecked((int)0x80004005));
            }

            static void Drop(ref IntPtr o) { Com.Free(ref o); }

            void Show()
            {
                if (fitted != me.item) Fit(me.item);
                IntPtr buffer = IntPtr.Zero, dxgi = IntPtr.Zero, texture = IntPtr.Zero;
                try
                {
                    Com.Check(Com.Fn<GetBuffer>(sample, 40)(sample, 0, out buffer));
                    var id = new Guid("e7174cfa-1c9e-48b1-8866-626226bfc258");
                    if (Marshal.QueryInterface(buffer, ref id, out dxgi) != 0) throw new NotForUs("işlemcide çözülüyor");
                    uint slice;
                    id = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
                    Com.Check(Com.Fn<GetResource>(dxgi, 3)(dxgi, ref id, out texture));
                    Com.Check(Com.Fn<GetIndex>(dxgi, 4)(dxgi, out slice));
                    long key = texture.ToInt64() * 64 + slice; // görünüm dokuyu canlı tutar, adres yeniden kullanılmaz
                    IntPtr view;
                    if (!inputs.TryGetValue(key, out view))
                    {
                        if (inputs.Count > 40) // çözücü yüzeylerini yenilemiş, eskiler bellekte kalmasın
                        {
                            foreach (IntPtr v in inputs.Values) { IntPtr o = v; Com.Free(ref o); }
                            inputs.Clear();
                        }
                        Com.Check(Com.Fn<MakeView>(device, 8)(device, texture, kinds, new[] { 0, 1, 0, (int)slice }, out view));
                        inputs[key] = view;
                    }
                    Marshal.WriteIntPtr(stream, 32, view);
                    screen.WaitTurn();
                    Com.Check(blit(context, processor, output, 0, 1, stream));
                    if (ScenePlayer.EffectNo(fitted) != 0) screen.Overlay(fitted);
                    int hr = screen.PresentNow();
                    if (hr != Renderer.Occluded) Com.Check(hr);
                }
                finally { Com.Free(ref texture); Com.Free(ref dxgi); Com.Free(ref buffer); }
                Interlocked.Exchange(ref me.position, time);
            }

            public void Loop()
            {
                var clock = Stopwatch.StartNew();
                double due = 0, step = 1.0 / 30;
                bool shown = false;
                if (!Next()) { Seek(0); if (!Next()) throw new NotForUs("kare yok"); }
                Show();
                me.worked = true;
                while (!me.quit)
                {
                    if (!shown)
                    {
                        shown = true;
                        me.disp.BeginInvoke(new Action(delegate
                        {
                            if (me.quit) return;
                            me.Window.Show();
                            if (me.Ready != null) me.Ready();
                            if (me.quit) return;
                            me.redraw = true;
                            me.wake.Set();
                        }));
                        me.redraw = false;
                    }
                    if (me.frozen)
                    {
                        FreeDecoder();
                        me.empty.Set();
                        while (!me.quit) me.wake.WaitOne(); // zincir açık kaldıkça son kare ekranda durur
                        return;
                    }
                    if (me.redraw) { me.redraw = false; Show(); }
                    if (!me.playing) { me.wake.WaitOne(); due = 0; continue; }

                    // Yavaş oynayan videoda yağmur takılmasın: kareler arasında aynı kare, ilerlemiş yağmurla yeniden çizilir
                    double span = step / me.item.Hiz;
                    int parts = ScenePlayer.EffectNo(me.item) == 0 || due == 0 ? 1 : (int)Math.Ceiling(span * 30 - .3); // 24 kare yeterince akıcı, altı bölünür
                    for (int i = 1; i < parts && !me.quit && !me.frozen && me.playing; i++)
                    {
                        Wait(clock, due + span * i / parts);
                        if (!me.quit && !me.frozen) Show();
                    }
                    if (me.quit || me.frozen) continue;

                    long before = time;
                    bool more = Next();
                    if (!more) { Seek(0); if (!Next()) throw new COMException("Video okunamadı", unchecked((int)0x80004005)); }
                    if (more && time < before && lean) throw new OutOfOrder();
                    double gap = (time - before) / 1e7;
                    if (more && gap > .001 && gap < 1) step = gap;
                    double now = clock.Elapsed.TotalSeconds;
                    due = due == 0 || now - due > .25 ? now + step : due + step / me.item.Hiz; // geride kaldıysa yetişmeye çalışma
                    Wait(clock, due);
                    if (!me.quit && !me.frozen) Show();
                }
            }

            void Wait(Stopwatch clock, double until)
            {
                while (!me.quit && !me.frozen && until - clock.Elapsed.TotalSeconds > .0005) screen.Sleep(Math.Min(.25, until - clock.Elapsed.TotalSeconds));
            }

            void FreeProcessor()
            {
                foreach (IntPtr v in inputs.Values) { IntPtr o = v; Com.Free(ref o); }
                inputs.Clear();
                Com.Free(ref output); Com.Free(ref processor); Com.Free(ref kinds); Com.Free(ref context); Com.Free(ref device);
                if (stream != IntPtr.Zero) { Marshal.FreeHGlobal(stream); stream = IntPtr.Zero; }
            }

            void FreeDecoder()
            {
                Drop(ref sample);
                FreeProcessor();
                if (reader != null) { Marshal.FinalReleaseComObject(reader); reader = null; }
                if (gpu != null) { Marshal.FinalReleaseComObject(gpu); gpu = null; }
                if (screen != null) screen.Trim();
            }

            public void Dispose()
            {
                FreeDecoder();
                if (zero != IntPtr.Zero) { Marshal.FreeCoTaskMem(zero); zero = IntPtr.Zero; }
                if (screen != null) screen.Dispose();
            }
        }
    }
}
