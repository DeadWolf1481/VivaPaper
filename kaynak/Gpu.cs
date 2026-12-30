using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace VivaPaper
{
    /// <summary>
    /// Direct3D 11'e doğrudan bağlanan küçük katman. WPF ya da ek kitaplık yüklenmediği için bellek düşük kalır.
    /// COM yöntemleri sıra numarasıyla çağrılır; numaralar d3d11.h ve dxgi1_2.h'deki sıradır.
    /// </summary>
    static class Com
    {
        public delegate int Query(IntPtr self, ref Guid iid, out IntPtr o);
        public delegate int Rel(IntPtr self);
        public delegate int Out1(IntPtr self, out IntPtr o);
        public delegate int Make(IntPtr self, IntPtr a, IntPtr b, out IntPtr o);
        public delegate int MakeShader(IntPtr self, IntPtr code, IntPtr size, IntPtr link, out IntPtr o);
        public delegate int MakeState(IntPtr self, IntPtr desc, out IntPtr o);
        public delegate void SetShader(IntPtr self, IntPtr shader, IntPtr inst, uint n);
        public delegate void SetSlots(IntPtr self, uint start, uint n, ref IntPtr o);
        public delegate void SetTarget(IntPtr self, uint n, ref IntPtr rtv, IntPtr depth);
        public delegate void SetView(IntPtr self, uint n, ref Viewport v);
        public delegate void SetUint(IntPtr self, uint v);
        public delegate void Draw(IntPtr self, uint n, uint start);
        public delegate void Update(IntPtr self, IntPtr res, uint sub, IntPtr box, IntPtr data, uint row, uint depth);
        public delegate void Plain(IntPtr self);
        public delegate int Present(IntPtr self, uint sync, uint flags);
        public delegate int GetBuffer(IntPtr self, uint i, ref Guid iid, out IntPtr o);
        public delegate int GetParent(IntPtr self, ref Guid iid, out IntPtr o);
        public delegate int MakeChain(IntPtr self, IntPtr dev, IntPtr hwnd, ref ChainDesc d, IntPtr fs, IntPtr output, out IntPtr o);
        public delegate int SetInt(IntPtr self, int v);
        public delegate IntPtr GetPtr(IntPtr self);

        [StructLayout(LayoutKind.Sequential)] public struct Viewport { public float X, Y, W, H, Min, Max; }
        [StructLayout(LayoutKind.Sequential)]
        public struct ChainDesc { public int W, H, Format, Stereo, Samples, Quality, Usage, Buffers, Scaling, Effect, Alpha, Flags; }

        public static T Fn<T>(IntPtr o, int slot) where T : class
        {
            IntPtr table = Marshal.ReadIntPtr(o);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, slot * IntPtr.Size), typeof(T));
        }

        delegate int Item(IntPtr self, uint i, out IntPtr o);
        delegate int Describe(IntPtr self, IntPtr desc);
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string dev, uint i, byte[] d, uint flags);

        /// <summary>
        /// Ekranın takılı olduğu ekran kartı. İki kartlı dizüstülerde yanlış kartta çizilen her kare öteki karta kopyalanır:
        /// hem bellek hem pil boşa gider. DXGI bu dizüstülerde bütün ekranları güçlü karta bağlıymış gibi gösterdiği için
        /// aygıt kimliğine bakılır. Bulunamazsa sıfır döner, Windows seçer.
        /// </summary>
        public static IntPtr AdapterOf(string monitor)
        {
            int vendor = 0, model = 0;
            for (uint i = 0; vendor == 0; i++)
            {
                var d = new byte[840]; // DISPLAY_DEVICEW: boyut, ad[32], açıklama[128], durum, kimlik[128], anahtar[128]
                d[0] = 0x48; d[1] = 3;
                if (!EnumDisplayDevicesW(null, i, d, 0)) return IntPtr.Zero;
                if (Encoding.Unicode.GetString(d, 4, 64).Split('\0')[0] != monitor) continue;
                Match m = Regex.Match(Encoding.Unicode.GetString(d, 328, 256), "VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})", RegexOptions.IgnoreCase);
                if (!m.Success) return IntPtr.Zero;
                vendor = Convert.ToInt32(m.Groups[1].Value, 16);
                model = Convert.ToInt32(m.Groups[2].Value, 16);
            }

            var id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
            IntPtr factory, adapter, desc = Marshal.AllocHGlobal(320);
            try
            {
                if (CreateDXGIFactory1(ref id, out factory) < 0) return IntPtr.Zero;
                try
                {
                    for (uint a = 0; Fn<Item>(factory, 7)(factory, a, out adapter) >= 0; a++)
                    {
                        if (Fn<Describe>(adapter, 8)(adapter, desc) >= 0 && Marshal.ReadInt32(desc, 256) == vendor && Marshal.ReadInt32(desc, 260) == model) return adapter;
                        Free(ref adapter);
                    }
                    return IntPtr.Zero;
                }
                finally { Free(ref factory); }
            }
            finally { Marshal.FreeHGlobal(desc); }
        }

        public static void Check(int hr) { if (hr < 0) throw new COMException("Ekran kartı hatası 0x" + hr.ToString("X8"), hr); }
        public static void Free(ref IntPtr o) { if (o != IntPtr.Zero) { Marshal.Release(o); o = IntPtr.Zero; } }

        public static IntPtr As(IntPtr o, string iid)
        {
            var g = new Guid(iid);
            IntPtr r;
            Check(Marshal.QueryInterface(o, ref g, out r));
            return r;
        }
    }

    /// <summary>Tek dörtgen üzerine bir piksel gölgelendirici çizen motor. Temalar, fotoğraflar ve GIF'ler bununla çizilir.</summary>
    public class Renderer : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct Params
        {
            public float W, H, Time, Hue;
            public float MouseX, MouseY, TexW, TexH;
            public float Effect, Motion, Fit, Amount;
        }

        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr sw, uint flags, IntPtr levels, uint n, uint sdk, out IntPtr dev, IntPtr level, out IntPtr ctx);

        [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr h, int ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr CreateWaitableTimerExW(IntPtr sec, IntPtr name, uint flags, uint access);
        [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr f, IntPtr arg, bool resume);

        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly IntPtr timer = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 2, 0x1F0003); // yüksek çözünürlüklü

        const string Texture2DId = "6f15aaf2-d208-4e89-9ab4-489535d34f9c";
        public const int Occluded = 0x087A0001;

        public IntPtr Device, Context;
        IntPtr turn, chain, target, vs, ps, constants, sampler, texture, view;
        readonly IntPtr block = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Params)));
        Com.Update update;
        Com.Draw draw;
        Com.SetTarget setTarget;
        Com.Present present;
        public int Width, Height, TexW, TexH;

        public Renderer() : this(null, false) { }

        /// <summary>
        /// Bir ekrandaki videoların ortak ekran kartı bağlantısı. Video değişirken eskisiyle yenisi bir an birlikte yaşar; her biri
        /// kendi bağlantısını açsa bazı sürücüler onlarca MB'ı bir daha geri vermiyor.
        /// </summary>
        class Shared { public IntPtr Device, Context; public int Users; public string Monitor; }
        static readonly Dictionary<string, Shared> cards = new Dictionary<string, Shared>();
        Shared shared;
        delegate int Reason(IntPtr device);

        bool Join(string monitor)
        {
            lock (cards)
            {
                if (!cards.TryGetValue(monitor, out shared)) return false;
                if (Com.Fn<Reason>(shared.Device, 39)(shared.Device) < 0) { shared = null; return false; } // sürücü yenilenmiş, bağlantı ölü
                shared.Users++;
                Device = shared.Device;
                Context = shared.Context;
                return true;
            }
        }

        void Leave()
        {
            lock (cards)
            {
                Device = Context = IntPtr.Zero;
                if (--shared.Users > 0) return;
                Shared now;
                if (cards.TryGetValue(shared.Monitor, out now) && now == shared) cards.Remove(shared.Monitor);
                Com.Free(ref shared.Context);
                Com.Free(ref shared.Device);
            }
        }

        delegate void Plain(IntPtr o);

        /// <summary>Çözücü kapandı: sürücünün "belki yine lazım olur" diye elinde tuttuğu belleği geri aldır. Yoksa her değişimde birikiyor.</summary>
        public void Trim()
        {
            if (Context == IntPtr.Zero) return;
            Com.Fn<Plain>(Context, 110)(Context); // ClearState
            Com.Fn<Plain>(Context, 111)(Context); // Flush
            IntPtr d;
            var id = new Guid("6007896c-3244-4afd-bf18-a6d3beda5023"); // IDXGIDevice3
            if (Marshal.QueryInterface(Device, ref id, out d) != 0) return;
            Com.Fn<Plain>(d, 17)(d);
            Com.Free(ref d);
        }

        /// <summary>video: aygıtı Media Foundation da kullanacak; çok iş parçacıklı ve video çözebilen açılır.</summary>
        public Renderer(string monitor, bool video)
        {
            if (video && Join(monitor)) return;
            IntPtr card = Com.AdapterOf(monitor);
            // Tek iş parçacığı + sürücünün ek iş parçacıkları kapalı: daha az bellek
            int made = D3D11CreateDevice(card, card == IntPtr.Zero ? 1 : 0, IntPtr.Zero, video ? 0x800u | 0x8 | 0x20 : 0x1 | 0x8 | 0x20, IntPtr.Zero, 0, 7, out Device, IntPtr.Zero, out Context);
            Com.Free(ref card);
            Com.Check(made);
            Calls();

            IntPtr dxgi = Com.As(Device, "77db970f-6276-48ba-ba28-070143b4392c");
            Com.Fn<Com.SetInt>(dxgi, 10)(dxgi, -7);                  // GPU önceliği en düşük: oyun ve diğer programlar önde
            Com.Free(ref dxgi);
            if (video) // kareyi video işlemcisi çiziyor, gölgelendirici gerekmez
            {
                shared = new Shared { Device = Device, Context = Context, Users = 1, Monitor = monitor };
                lock (cards) cards[monitor] = shared;
                return;
            }

            constants = Create(3, new[] { Marshal.SizeOf(typeof(Params)), 0, 4, 0, 0, 0 }, IntPtr.Zero);
            sampler = Create(23, new[] { 0x15, 3, 3, 3, 0, 1, 1, 0, 0, 0, 0, 0, BitConverter.ToInt32(BitConverter.GetBytes(float.MaxValue), 0) });
        }

        IntPtr Create(int slot, int[] desc, IntPtr init)
        {
            GCHandle h = GCHandle.Alloc(desc, GCHandleType.Pinned);
            try
            {
                IntPtr o;
                Com.Check(Com.Fn<Com.Make>(Device, slot)(Device, h.AddrOfPinnedObject(), init, out o));
                return o;
            }
            finally { h.Free(); }
        }

        public void AttachWindow(IntPtr hwnd, int w, int h)
        {
            Width = w; Height = h;
            IntPtr dxgi = Com.As(Device, "77db970f-6276-48ba-ba28-070143b4392c"), adapter, factory;
            Com.Check(Com.Fn<Com.Out1>(dxgi, 7)(dxgi, out adapter));
            var id = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
            Com.Check(Com.Fn<Com.GetParent>(adapter, 6)(adapter, ref id, out factory));
            // Tampon pencereden küçükse Windows büyütür; büyük ekranda temaları daha az pikselle çizmek için
            var d = new Com.ChainDesc { W = w, H = h, Format = 87, Samples = 1, Usage = 0x20, Buffers = 2, Scaling = 0, Effect = 4, Alpha = 3, Flags = 0x40 };
            int hr = Com.Fn<Com.MakeChain>(factory, 15)(factory, Device, hwnd, ref d, IntPtr.Zero, IntPtr.Zero, out chain);
            Com.Free(ref factory); Com.Free(ref adapter); Com.Free(ref dxgi);
            Com.Check(hr);
            present = Com.Fn<Com.Present>(chain, 8);
            IntPtr chain2 = Com.As(chain, "a8be2ac4-199f-4946-b331-79599fb98de7");
            Com.Fn<Com.SetInt>(chain2, 31)(chain2, 1); // tek kare tampon
            turn = Com.Fn<Com.GetPtr>(chain2, 33)(chain2);
            Com.Free(ref chain2);
            IntPtr buf;
            var tex = new Guid(Texture2DId);
            Com.Check(Com.Fn<Com.GetBuffer>(chain, 9)(chain, 0, ref tex, out buf));
            UseTarget(buf);
            Buffer = buf;
        }

        delegate void SetBlend(IntPtr self, IntPtr state, IntPtr factor, uint mask);
        static readonly System.Diagnostics.Stopwatch rain = System.Diagnostics.Stopwatch.StartNew(); // ortak: video değişince yağmur sıçramasın
        IntPtr blend, multi;

        /// <summary>Kar, yağmur ya da koru yüzeydeki video karesinin üstüne çizer.</summary>
        public void Overlay(Item item)
        {
            if (blend == IntPtr.Zero) PrepareOverlay();
            var p = new Params { Time = (float)(rain.Elapsed.TotalSeconds % 7200), Effect = ScenePlayer.EffectNo(item), Amount = (float)ScenePlayer.Level(item) };
            Com.Fn<Plain>(multi, 3)(multi); // bağlantı ortak; başka bir video tam arada durumu silmesin
            try
            {
                Bind();
                Com.Fn<SetBlend>(Context, 35)(Context, blend, IntPtr.Zero, 0xFFFFFFFF);
                Draw(ref p);
            }
            finally { Com.Fn<Plain>(multi, 4)(multi); }
        }

        void PrepareOverlay()
        {
            Calls();
            if (constants == IntPtr.Zero) constants = Create(3, new[] { Marshal.SizeOf(typeof(Params)), 0, 4, 0, 0, 0 }, IntPtr.Zero);
            SetScene("efekt");
            if (multi == IntPtr.Zero) multi = Com.As(Device, "9B7E4E00-342C-4106-A19F-4F2704F689F0");
            // Renk: çizilen + alttaki × alfa. Yalnızca ilk hedef kullanılır, kalan yedisi boş
            var d = new int[2 + 8 * 8];
            new[] { 1, 2, 5, 1, 1, 2, 1, 7 }.CopyTo(d, 2);
            for (int i = 1; i < 8; i++) new[] { 0, 2, 1, 1, 2, 1, 1, 15 }.CopyTo(d, 2 + i * 8);
            blend = Create(20, d);
        }

        void Calls()
        {
            update = Com.Fn<Com.Update>(Context, 48);
            draw = Com.Fn<Com.Draw>(Context, 13);
            setTarget = Com.Fn<Com.SetTarget>(Context, 33);
        }

        IntPtr Create(int slot, int[] desc)
        {
            GCHandle h = GCHandle.Alloc(desc, GCHandleType.Pinned);
            try
            {
                IntPtr o;
                Com.Check(Com.Fn<Com.MakeState>(Device, slot)(Device, h.AddrOfPinnedObject(), out o));
                return o;
            }
            finally { h.Free(); }
        }

        /// <summary>Ekrana gidecek sıradaki yüzey.</summary>
        public IntPtr Buffer { get; private set; }

        /// <summary>Yüzeyi siyaha boyar; video ekranı doldurmuyorsa kenarları için.</summary>
        public void Clear()
        {
            Marshal.Copy(new[] { 0f, 0f, 0f, 1f }, 0, block, 4);
            Com.Fn<ClearCall>(Context, 50)(Context, target, block);
        }
        delegate void ClearCall(IntPtr self, IntPtr target, IntPtr color);

        /// <summary>Kareyi ilk ekran yenilemesinde gösterir; zamanını çağıran ayarlar.</summary>
        public int PresentNow() { return present(chain, 1, 0); }

        public void Sleep(double seconds)
        {
            long due = -(long)(seconds * 1e7);
            if (timer != IntPtr.Zero && SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) WaitForSingleObject(timer, 500);
            else System.Threading.Thread.Sleep(Math.Max(1, (int)(seconds * 1000)));
        }

        /// <summary>Sıradaki kareyi çizme zamanı gelene kadar uyur. Present içinde beklemek bazı sürücülerde işlemciyi boşuna döndürüyor.</summary>
        public void WaitTurn() { WaitForSingleObject(turn, 500); }

        public void UseTarget(IntPtr tex)
        {
            Com.Free(ref target);
            Com.Check(Com.Fn<Com.Make>(Device, 9)(Device, tex, IntPtr.Zero, out target));
        }

        /// <summary>BGRA piksellerden doku yapar. canUpdate: GIF gibi içeriği değişecekse.</summary>
        public void SetTexture(IntPtr pixels, int w, int h, int stride, bool canUpdate)
        {
            Com.Free(ref view); Com.Free(ref texture);
            TexW = w; TexH = h;
            IntPtr init = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteIntPtr(init, pixels);
                Marshal.WriteInt32(init, 8, stride);
                Marshal.WriteInt32(init, 12, 0);
                texture = Create(5, new[] { w, h, 1, 1, 87, 1, 0, canUpdate ? 0 : 1, 8, 0, 0 }, init);
            }
            finally { Marshal.FreeHGlobal(init); }
            Com.Check(Com.Fn<Com.Make>(Device, 7)(Device, texture, IntPtr.Zero, out view));
        }

        public void UpdateTexture(IntPtr pixels, int stride) { update(Context, texture, 0, IntPtr.Zero, pixels, (uint)stride, 0); }

        // Sahneler derleme sırasında hazırlanıp programa gömülüyor (Golge.cs)
        IntPtr Shader(string entry, int slot)
        {
            byte[] code;
            using (Stream s = typeof(Renderer).Assembly.GetManifestResourceStream("golge." + entry))
            {
                code = new byte[s.Length];
                s.Read(code, 0, code.Length);
            }
            IntPtr shader;
            GCHandle pin = GCHandle.Alloc(code, GCHandleType.Pinned);
            try { Com.Check(Com.Fn<Com.MakeShader>(Device, slot)(Device, pin.AddrOfPinnedObject(), (IntPtr)code.Length, IntPtr.Zero, out shader)); }
            finally { pin.Free(); }
            return shader;
        }

        public void SetScene(string entry)
        {
            if (vs == IntPtr.Zero) vs = Shader("vs", 12);
            Com.Free(ref ps);
            ps = Shader(entry, 15);
        }

        /// <summary>Değişmeyen her şeyi bir kez bağlar; sonra kare başına yalnızca sabitler ve çizim kalır.</summary>
        public void Bind()
        {
            Com.Fn<Com.SetUint>(Context, 24)(Context, 4);
            Com.Fn<Com.SetShader>(Context, 11)(Context, vs, IntPtr.Zero, 0);
            Com.Fn<Com.SetShader>(Context, 9)(Context, ps, IntPtr.Zero, 0);
            Com.Fn<Com.SetSlots>(Context, 16)(Context, 0, 1, ref constants);
            Com.Fn<Com.SetSlots>(Context, 10)(Context, 0, 1, ref sampler);
            if (view != IntPtr.Zero) Com.Fn<Com.SetSlots>(Context, 8)(Context, 0, 1, ref view);
            var v = new Com.Viewport { W = Width, H = Height, Max = 1 };
            Com.Fn<Com.SetView>(Context, 44)(Context, 1, ref v);
        }

        public void Draw(ref Params p)
        {
            p.W = Width; p.H = Height; p.TexW = TexW; p.TexH = TexH;
            Marshal.StructureToPtr(p, block, false);
            update(Context, constants, 0, IntPtr.Zero, block, 0, 0);
            setTarget(Context, 1, ref target, IntPtr.Zero); // çevirmeli zincirde her Present'ten sonra yeniden bağlanmalı
            draw(Context, 3, 0);
        }

        /// <summary>
        /// Kareyi her "interval" ekran yenilemesinde bir gösterir. Oyuncuların çoğu sürücüden dikey eşitlemeyi kapatır; o zaman
        /// Present hiç beklemez ve saniyede binden fazla kare çizilir. Bu yüzden kalan süre burada ayrıca uyunur.
        /// Windows en çok 4 yenileme bekletebildiği için 120 Hz'ten hızlı ekranlarda sürenin tamamı burada beklenir.
        /// </summary>
        public int Present(int interval, int refresh)
        {
            int hr = present(chain, interval > 4 ? 1 : (uint)interval, 0);
            double left = (double)interval / refresh - clock.Elapsed.TotalSeconds;
            if (left > (interval > 4 ? 0 : .4 * interval / refresh)) Sleep(left);
            clock.Restart();
            return hr;
        }

        public void Dispose()
        {
            if (Context != IntPtr.Zero)
            {
                Com.Fn<Com.Plain>(Context, 110)(Context);
                Com.Fn<Com.Plain>(Context, 111)(Context);
            }
            IntPtr buf = Buffer;
            Buffer = IntPtr.Zero;
            Com.Free(ref buf);
            Com.Free(ref target); Com.Free(ref view); Com.Free(ref texture); Com.Free(ref sampler); Com.Free(ref constants);
            Com.Free(ref blend); Com.Free(ref multi); Com.Free(ref vs); Com.Free(ref ps); Com.Free(ref chain);
            if (shared != null) Leave(); else { Com.Free(ref Context); Com.Free(ref Device); }
            if (turn != IntPtr.Zero) CloseHandle(turn);
            if (timer != IntPtr.Zero) CloseHandle(timer);
            Marshal.FreeHGlobal(block);
        }
    }

    /// <summary>Windows'un kendi resim çözücüsü (WIC). Resmi doğrudan gereken boyutta açar.</summary>
    static class Wic
    {
        delegate int FromFile(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string f, IntPtr vendor, uint access, int cache, out IntPtr o);
        delegate int GetFrame(IntPtr self, uint i, out IntPtr o);
        delegate int GetSize(IntPtr self, out int w, out int h);
        delegate int InitScale(IntPtr self, IntPtr src, int w, int h, int mode);
        delegate int InitConvert(IntPtr self, IntPtr src, ref Guid fmt, int dither, IntPtr pal, double alpha, int palType);
        delegate int CopyPixels(IntPtr self, IntPtr rect, uint stride, uint size, IntPtr buf);

        /// <summary>use(pikseller, en, boy, satır) çağrılır, sonra bellek hemen bırakılır.</summary>
        public static void Load(string path, int screenW, int screenH, Action<IntPtr, int, int, int> use)
        {
            object rcw = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a")));
            IntPtr unk = Marshal.GetIUnknownForObject(rcw), fac = IntPtr.Zero, dec = IntPtr.Zero, frame = IntPtr.Zero, scale = IntPtr.Zero, conv = IntPtr.Zero, buf = IntPtr.Zero;
            try
            {
                fac = Com.As(unk, "ec5ec8a9-c395-4314-9c77-54d7a935ff70");
                Com.Check(Com.Fn<FromFile>(fac, 3)(fac, path, IntPtr.Zero, 0x80000000, 1, out dec));
                Com.Check(Com.Fn<GetFrame>(dec, 13)(dec, 0, out frame));
                int w, h;
                Com.Check(Com.Fn<GetSize>(frame, 3)(frame, out w, out h));
                IntPtr src = frame;
                double need = Math.Max((double)screenW / w, (double)screenH / h) * 1.12; // hareket payı
                if (need < 1)
                {
                    w = Math.Max(1, (int)Math.Ceiling(w * need)); h = Math.Max(1, (int)Math.Ceiling(h * need));
                    Com.Check(Com.Fn<Com.Out1>(fac, 11)(fac, out scale));
                    Com.Check(Com.Fn<InitScale>(scale, 8)(scale, frame, w, h, 3));
                    src = scale;
                }
                if (w > 16384 || h > 16384) throw new InvalidDataException("Resim çok büyük.");
                Com.Check(Com.Fn<Com.Out1>(fac, 10)(fac, out conv));
                var bgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc90f");
                Com.Check(Com.Fn<InitConvert>(conv, 8)(conv, src, ref bgra, 0, IntPtr.Zero, 0, 0));
                int stride = w * 4;
                buf = Marshal.AllocHGlobal(new IntPtr((long)stride * h));
                Com.Check(Com.Fn<CopyPixels>(conv, 7)(conv, IntPtr.Zero, (uint)stride, (uint)(stride * h), buf));
                use(buf, w, h, stride);
            }
            finally
            {
                if (buf != IntPtr.Zero) Marshal.FreeHGlobal(buf);
                Com.Free(ref conv); Com.Free(ref scale); Com.Free(ref frame); Com.Free(ref dec); Com.Free(ref fac); Com.Free(ref unk);
                Marshal.FinalReleaseComObject(rcw);
            }
        }
    }
}
