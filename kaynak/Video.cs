using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace VivaPaper
{
    /// <summary>Bir ekrandaki duvar kağıdını oynatan şey. Hepsi duvar kağıdı iş parçacığında çalışır.</summary>
    public abstract class Player : IDisposable
    {
        protected DesktopWindow Window;
        public Item Item { get; protected set; }
        public Action Ready;
        public Action<string> Failed;
        public bool Alive { get { return Window != null && Window.Alive; } }
        public void KeepAbove() { if (Window != null) Window.KeepAbove(); }
        public abstract double Position { get; }
        public abstract void Play();
        public abstract void Pause();
        public abstract void Update(Item item);
        public abstract void Dispose();
    }

    // ---- Windows Media Foundation arayüzleri (kullanılmayan yöntemler yalnızca sırayı korumak için) ----

    [StructLayout(LayoutKind.Sequential)]
    public struct NormRect { public float Left, Top, Right, Bottom; }

    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFAttributes
    {
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10();
        void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18();
        void SetUINT32([In] ref Guid key, uint v);
        void SetUINT64([In] ref Guid key, ulong v);
        void a21(); void a22(); void a23(); void a24();
        void SetUnknown([In] ref Guid key, [MarshalAs(UnmanagedType.IUnknown)] object v);
    }

    [ComVisible(true), Guid("fee7c112-e776-42b5-9bbf-0048524e2bd5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngineNotify
    {
        [PreserveSig] int EventNotify(uint ev, IntPtr param1, uint param2);
    }

    [ComImport, Guid("4D645ACE-26AA-4688-9BE1-DF3516990B93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngineClassFactory
    {
        void CreateInstance(uint flags, IMFAttributes attr, [MarshalAs(UnmanagedType.IUnknown)] out object engine);
    }

    [ComImport, Guid("83015ead-b1e6-40d0-a98a-37145ffe1ad1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFMediaEngineEx
    {
        void GetError(out IntPtr e);
        void SetErrorCode(int e);
        void SetSourceElements(IntPtr e);
        void SetSource([MarshalAs(UnmanagedType.BStr)] string url);
        void GetCurrentSource([MarshalAs(UnmanagedType.BStr)] out string url);
        [PreserveSig] ushort GetNetworkState();
        [PreserveSig] int GetPreload();
        void SetPreload(int p);
        void GetBuffered(out IntPtr r);
        void Load();
        void CanPlayType([MarshalAs(UnmanagedType.BStr)] string t, out int a);
        [PreserveSig] ushort GetReadyState();
        [PreserveSig] int IsSeeking();
        [PreserveSig] double GetCurrentTime();
        void SetCurrentTime(double t);
        [PreserveSig] double GetStartTime();
        [PreserveSig] double GetDuration();
        [PreserveSig] int IsPaused();
        [PreserveSig] double GetDefaultPlaybackRate();
        void SetDefaultPlaybackRate(double r);
        [PreserveSig] double GetPlaybackRate();
        void SetPlaybackRate(double r);
        void GetPlayed(out IntPtr r);
        void GetSeekable(out IntPtr r);
        [PreserveSig] int IsEnded();
        [PreserveSig] int GetAutoPlay();
        void SetAutoPlay(int b);
        [PreserveSig] int GetLoop();
        void SetLoop(int b);
        void Play();
        void Pause();
        [PreserveSig] int GetMuted();
        void SetMuted(int b);
        [PreserveSig] double GetVolume();
        void SetVolume(double v);
        [PreserveSig] int HasVideo();
        [PreserveSig] int HasAudio();
        void GetNativeVideoSize(out uint cx, out uint cy);
        void GetVideoAspectRatio(out uint cx, out uint cy);
        void Shutdown();
        void TransferVideoFrame(IntPtr surf, IntPtr src, IntPtr dst, IntPtr border);
        [PreserveSig] int OnVideoStreamTick(out long pts);
        void SetSourceFromByteStream(IntPtr s, [MarshalAs(UnmanagedType.BStr)] string url);
        void GetStatistics(int id, IntPtr v);
        void UpdateVideoStream([In] ref NormRect src, [In] ref RECT dst, [In] ref uint border);
    }

    [ComImport, Guid("eb533d5d-2db6-40f8-97a9-494692014f07"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFDXGIDeviceManager
    {
        void a1(); void a2(); void a3(); void a4();
        void ResetDevice([MarshalAs(UnmanagedType.IUnknown)] object device, uint token);
    }

    [ComImport, Guid("9B7E4E00-342C-4106-A19F-4F2704F689F0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ID3D10Multithread
    {
        [PreserveSig] void Enter();
        [PreserveSig] void Leave();
        [PreserveSig] int SetMultithreadProtected(int on);
    }

    public class VideoPlayer : Player, IMFMediaEngineNotify
    {
        static Guid GpuKey = new Guid("065702da-1094-486d-8617-ee7cc4ee4648");
        static Guid CallbackKey = new Guid("c60381b8-83a4-41f8-a3d0-de05076849a9");
        static Guid HwndKey = new Guid("d988879b-67c9-4d92-baa7-6eadd446039d");
        static readonly Guid FactoryClass = new Guid("B44392DA-499B-446b-A4CB-005FEAD0E6D5");
        static bool started;

        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateAttributes(out IMFAttributes a, uint n);

        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFCreateDXGIDeviceManager(out uint token, out IMFDXGIDeviceManager m);
        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr sw, uint flags, IntPtr levels, uint n, uint sdk,
            [MarshalAs(UnmanagedType.IUnknown)] out object device, IntPtr level, IntPtr context);

        readonly Dispatcher disp = Dispatcher.CurrentDispatcher;
        IMFMediaEngineEx engine;
        IMFDXGIDeviceManager gpu;
        object device;
        double startAt;
        bool playing, silent, shown;

        readonly string file; // asıl dosya ya da hafif kopyası

        public VideoPlayer(Item item, string file, MonitorInfo on, double startAt)
        {
            Item = item;
            this.file = file;
            this.startAt = startAt;
            if (!started) { MFStartup(0x00020070, 0); started = true; }
            Window = new DesktopWindow(on.Bounds);
            Open();
        }

        void Open()
        {
            // Ses kapalıysa ses çıkışı hiç açılmasın: hem daha hafif, hem bilgisayarın uyumasına engel olmaz.
            silent = Item.Ses <= 0;
            IMFAttributes attr;
            MFCreateAttributes(out attr, 3);
            if (OpenGpu()) attr.SetUnknown(ref GpuKey, gpu);
            attr.SetUnknown(ref CallbackKey, this);
            attr.SetUINT64(ref HwndKey, (ulong)Window.Handle.ToInt64());
            var factory = (IMFMediaEngineClassFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(FactoryClass));
            object o;
            factory.CreateInstance(silent ? 4u : 0u, attr, out o);
            engine = (IMFMediaEngineEx)o;
            engine.SetLoop(1);
            engine.SetAutoPlay(0);
            if (!silent) engine.SetVolume(Item.Ses);
            engine.SetDefaultPlaybackRate(Item.Hiz);
            engine.SetSource(file);
            Marshal.ReleaseComObject(factory);
            Marshal.ReleaseComObject(attr);
        }

        // Videoyu işlemci yerine ekran kartının video çözücüsü açsın. Olmazsa Media Foundation işlemciyle oynatır.
        bool OpenGpu()
        {
            // Kartı Windows seçsin: iki kartlı bilgisayarda videoyu güçlü kart belirgin daha az işlemci ve RAM ile çözüyor
            if (D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20 | 0x800, IntPtr.Zero, 0, 7, out device, IntPtr.Zero, IntPtr.Zero) < 0) return false;
            ((ID3D10Multithread)device).SetMultithreadProtected(1);
            uint token;
            MFCreateDXGIDeviceManager(out token, out gpu);
            gpu.ResetDevice(device, token);
            return true;
        }

        void Close()
        {
            if (engine != null)
            {
                IMFMediaEngineEx e = engine;
                engine = null;
                try { e.Shutdown(); } catch (COMException) { }
                Marshal.FinalReleaseComObject(e);
            }
            if (gpu != null) { Marshal.FinalReleaseComObject(gpu); gpu = null; }
            if (device != null) { Marshal.FinalReleaseComObject(device); device = null; }
        }

        // Media Foundation'ın kendi iş parçacığından gelir
        public int EventNotify(uint ev, IntPtr param1, uint param2)
        {
            if (ev == 5 || ev == 10 || ev == 11 || ev == 14 || ev == 1000 || ev == 1009)
            {
                long code = param1.ToInt64();
                disp.BeginInvoke(new Action(delegate { OnEvent(ev, code, param2); }));
            }
            return 0;
        }

        void OnEvent(uint ev, long code, uint hr)
        {
            if (engine == null) return;
            if (ev == 5)
            {
                string why = code == 4 || code == 3
                    ? "Windows bu video biçimini oynatamıyor. MP4 (H.264) sürümünü dene."
                    : "Video açılamadı.";
                Link.Log(new System.Runtime.InteropServices.COMException("Video hatası " + code + ", 0x" + hr.ToString("X8"), (int)hr));
                if (Failed != null) Failed(why);
                return;
            }
            if (ev == 10)
            {
                if (startAt > 0 && startAt < engine.GetDuration()) engine.SetCurrentTime(startAt);
                startAt = 0;
                engine.SetPlaybackRate(Item.Hiz);
                Fit();
            }
            if (ev == 1000) Fit();
            if ((ev == 11 || ev == 14 || ev == 1009) && !shown)
            {
                shown = true;
                Fit();
                Window.Show();
                if (playing) engine.Play();
                if (Ready != null) Ready();
            }
        }

        void Fit()
        {
            uint w, h;
            try { engine.GetNativeVideoSize(out w, out h); } catch (COMException) { return; }
            if (w == 0 || h == 0) return;
            int W = Window.Bounds.Width, H = Window.Bounds.Height;
            var src = new NormRect { Right = 1, Bottom = 1 };
            var dst = new RECT { Right = W, Bottom = H };
            double k = ((double)W / H) / ((double)w / h);
            if (Item.Yerlesim == "doldur")
            {
                if (k > 1) { float cut = (float)((1 - 1 / k) / 2); src.Top = cut; src.Bottom = 1 - cut; }
                else { float cut = (float)((1 - k) / 2); src.Left = cut; src.Right = 1 - cut; }
            }
            else if (Item.Yerlesim == "sigdir")
            {
                if (k > 1) { int vw = (int)Math.Round(W / k); dst.Left = (W - vw) / 2; dst.Right = dst.Left + vw; }
                else { int vh = (int)Math.Round(H * k); dst.Top = (H - vh) / 2; dst.Bottom = dst.Top + vh; }
            }
            uint black = 0xFF000000;
            try { engine.UpdateVideoStream(ref src, ref dst, ref black); } catch (COMException) { }
        }

        public override double Position { get { return engine == null ? 0 : engine.GetCurrentTime(); } }

        public override void Play()
        {
            playing = true;
            if (engine != null && shown) engine.Play();
        }

        public override void Pause()
        {
            playing = false;
            if (engine != null && shown) engine.Pause();
        }

        public override void Update(Item item)
        {
            bool nowSilent = item.Ses <= 0;
            Item = item;
            if (engine == null) return;
            if (nowSilent != silent)
            {
                startAt = Position;
                shown = false;
                Close();
                Open();
                return;
            }
            if (!silent) engine.SetVolume(item.Ses);
            engine.SetDefaultPlaybackRate(item.Hiz);
            engine.SetPlaybackRate(item.Hiz);
            Fit();
        }

        public override void Dispose()
        {
            Close();
            if (Window != null) Window.Dispose();
        }
    }
}
