using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace VivaPaper
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
        public bool Same(RECT o) { return Left == o.Left && Top == o.Top && Right == o.Right && Bottom == o.Bottom; }
        public bool Contains(int x, int y) { return x >= Left && x < Right && y >= Top && y < Bottom; }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X, Y; }

    public static class Native
    {
        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        public const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPCHILDREN = 0x02000000, WS_CLIPSIBLINGS = 0x04000000;
        public const long WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000,
                          WS_EX_NOREDIRECTIONBITMAP = 0x200000, WS_EX_NOACTIVATE = 0x08000000;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;

        public delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        public delegate bool EnumProc(IntPtr h, IntPtr l);
        public delegate bool MonitorProc(IntPtr mon, IntPtr dc, ref RECT r, IntPtr l);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASS
        {
            public uint style; public WndProc proc; public int clsExtra, wndExtra;
            public IntPtr instance, icon, cursor, background;
            public string menu, name;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int size; public RECT monitor, work; public uint flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string device;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassW(ref WNDCLASS c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateWindowExW(uint ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] public static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
        [DllImport("user32.dll")] public static extern int MapWindowPoints(IntPtr from, IntPtr to, ref POINT p, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc e, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] public static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr res);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc p, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(IntPtr mon, ref MONITORINFOEX mi);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint which);
        [DllImport("gdi32.dll")] public static extern IntPtr GetStockObject(int i);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);

        public static long Style(IntPtr h, int which) { return GetWindowLongPtr(h, which).ToInt64(); }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string dev, int mode, byte[] dm);
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(byte[] s);

        public static int RefreshOf(string device)
        {
            var dm = new byte[220]; // DEVMODEW; boyut 68. baytta, yenileme hizi 184. baytta
            dm[68] = 220;
            int hz = EnumDisplaySettingsW(device, -1, dm) ? BitConverter.ToInt32(dm, 184) : 0;
            return hz > 1 ? hz : 60;
        }

        [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr process);

        /// <summary>Oyun başladı: boşta kalan belleği hemen Windows'a geri ver.</summary>
        public static void GiveBackMemory()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            EmptyWorkingSet(new IntPtr(-1));
        }

        public static bool OnBattery { get { var s = new byte[12]; return GetSystemPowerStatus(s) && s[0] == 0; } }

        public static string ClassOf(IntPtr h)
        {
            var s = new StringBuilder(256);
            GetClassName(h, s, 256);
            return s.ToString();
        }
    }

    public class MonitorInfo
    {
        public string Device;
        public RECT Bounds, Work;
        public bool Primary;
        public int Refresh;

        public static List<MonitorInfo> All()
        {
            var list = new List<MonitorInfo>();
            Native.MonitorProc cb = delegate(IntPtr mon, IntPtr dc, ref RECT r, IntPtr l)
            {
                var mi = new Native.MONITORINFOEX();
                mi.size = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
                if (Native.GetMonitorInfoW(mon, ref mi))
                    list.Add(new MonitorInfo { Device = mi.device, Bounds = mi.monitor, Work = mi.work, Primary = (mi.flags & 1) != 0, Refresh = Native.RefreshOf(mi.device) });
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            list.Sort(delegate(MonitorInfo a, MonitorInfo b)
            {
                if (a.Primary != b.Primary) return a.Primary ? -1 : 1;
                return a.Bounds.Left.CompareTo(b.Bounds.Left);
            });
            return list;
        }
    }

    /// <summary>
    /// Windows masaüstüne yeni bir katman koyduğu anda haber verir. Slayt gösterisi resim değiştirirken yeni resmi bizimkinin
    /// önünde yavaşça belirtir; hemen öne geçilirse hiç görünmeden arkada kalır.
    /// </summary>
    public class DesktopWatch : IDisposable
    {
        delegate void Proc(IntPtr hook, uint what, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, Proc p, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);

        readonly Proc proc;
        readonly Action changed;
        IntPtr hook, progman;

        public DesktopWatch(Action changed) { this.changed = changed; proc = On; }

        /// <summary>Windows Gezgini yeniden başladıysa yenisine bağlanır.</summary>
        public void Attach()
        {
            IntPtr now = Native.FindWindow("Progman", null);
            if (now == progman) return;
            Dispose();
            progman = now;
            if (now == IntPtr.Zero) return;
            uint process, thread = GetWindowThreadProcessId(now, out process);
            hook = SetWinEventHook(0x8000, 0x8004, IntPtr.Zero, proc, process, thread, 0); // oluştu, yok oldu, göründü, gizlendi, sırası değişti
        }

        void On(IntPtr h0, uint what, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || h == IntPtr.Zero || what == 0x8001 || what == 0x8003) return; // simgeler vb. ilgilendirmiyor
            string c = Native.ClassOf(h);
            if (c == "WorkerW" || c == "Progman") changed();
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) UnhookWinEvent(hook);
            hook = progman = IntPtr.Zero;
        }
    }

    /// <summary>Masaüstü simgelerinin arkasında, bir ekranı tam kaplayan yerel pencere.</summary>
    public class DesktopWindow : IDisposable
    {
        const string ClassName = "VivaPaperYuzey";
        static readonly Native.WndProc proc = Native.DefWindowProcW;
        static bool registered;
        readonly IntPtr parent;
        readonly bool raised;

        public IntPtr Handle { get; private set; }
        public RECT Bounds { get; private set; }
        public bool Alive { get { return Native.IsWindow(Handle); } }

        public DesktopWindow(RECT monitor)
        {
            if (!registered)
            {
                var c = new Native.WNDCLASS();
                c.proc = proc;
                c.instance = Native.GetModuleHandle(null);
                c.background = Native.GetStockObject(4); // siyah
                c.name = ClassName;
                Native.RegisterClassW(ref c);
                registered = true;
            }

            IntPtr after;
            FindLayer(out parent, out after, out raised);

            Bounds = monitor;
            var p = new POINT { X = monitor.Left, Y = monitor.Top };
            Native.MapWindowPoints(IntPtr.Zero, parent, ref p, 1);

            // Yeni masaüstünde (24H2+) üst pencerenin çizim yüzeyi yok; görünmek için alt pencerenin kendisi katmanlı olmalı.
            long ex = Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | (raised ? Native.WS_EX_LAYERED : 0);
            Handle = Native.CreateWindowExW((uint)ex, ClassName, "", Native.WS_CHILD | Native.WS_CLIPCHILDREN | Native.WS_CLIPSIBLINGS,
                p.X, p.Y, monitor.Width, monitor.Height, parent, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
            if (Handle == IntPtr.Zero)
                throw new InvalidOperationException("Masaüstü penceresi açılamadı (" + Marshal.GetLastWin32Error() + ")");
            if (raised) Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);
            Native.SetWindowPos(Handle, after, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        static void FindLayer(out IntPtr parent, out IntPtr after, out bool raised)
        {
            IntPtr progman = Native.FindWindow("Progman", null);
            if (progman == IntPtr.Zero) throw new InvalidOperationException("Masaüstü bulunamadı");
            IntPtr res;
            Native.SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out res);

            raised = (Native.Style(progman, Native.GWL_EXSTYLE) & Native.WS_EX_NOREDIRECTIONBITMAP) != 0;
            IntPtr view = Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (raised && view != IntPtr.Zero)
            {
                parent = progman;
                after = view; // simgelerin hemen altına
                return;
            }

            // Eski düzen: simgeleri taşıyan WorkerW'nin arkasındaki WorkerW
            IntPtr worker = IntPtr.Zero;
            Native.EnumProc cb = delegate(IntPtr h, IntPtr l)
            {
                if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                    worker = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null);
                return true;
            };
            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            raised = false;
            parent = worker != IntPtr.Zero ? worker : progman;
            after = IntPtr.Zero;
        }

        public void Show() { Native.ShowWindow(Handle, 8); }

        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr h);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint op);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc, int x, int y);

        /// <summary>O an görünen karenin resmini taşıyan, aynı yerde duran yeni bir pencere açar. Resim alınamazsa null.</summary>
        public DesktopWindow Snapshot()
        {
            IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bmp = CreateCompatibleBitmap(screen, Bounds.Width, Bounds.Height), was = SelectObject(dc, bmp);
            try
            {
                if (!PrintWindow(Handle, dc, 2)) return null; // 2: ekran kartıyla çizilen içerik de gelsin
                bool any = false;
                for (int i = 0; i < 400 && !any; i++) any = GetPixel(dc, (i % 20 * 2 + 1) * Bounds.Width / 40, (i / 20 * 2 + 1) * Bounds.Height / 40) != 0;
                if (!any) return null; // simsiyah geldiyse kare alınamamış demektir
                var w = new DesktopWindow(Bounds);
                w.Show();
                UpdateWindow(w.Handle); // siyah zemin şimdi boyansın, resmin üstüne sonradan gelmesin
                IntPtr to = GetDC(w.Handle);
                BitBlt(to, 0, 0, Bounds.Width, Bounds.Height, dc, 0, 0, 0x00CC0020); // Windows bunu saklar, yeniden çizmek gerekmez
                ReleaseDC(w.Handle, to);
                return w;
            }
            catch (InvalidOperationException) { return null; } // masaüstü o an yok
            finally { SelectObject(dc, was); Native.DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen); }
        }

        /// <summary>
        /// Windows kendi resmini değiştirince (slayt gösterisi, Spotlight, tema) resim katmanını bizim üstümüze koyar ve
        /// hareketli arka plan arkada kalır. Üstümüze yabancı bir pencere geçtiyse yeniden simgelerin hemen altına çık.
        /// </summary>
        public void KeepAbove()
        {
            if (!raised) return; // eski düzende resmin çizildiği pencerenin içindeyiz, üstümüze geçemez
            for (IntPtr h = Native.GetWindow(Handle, 3); h != IntPtr.Zero; h = Native.GetWindow(h, 3))
            {
                string cls = Native.ClassOf(h);
                if (cls == ClassName || cls == "SHELLDLL_DefView") continue;
                IntPtr view = Native.FindWindowEx(parent, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (view != IntPtr.Zero) Native.SetWindowPos(Handle, view, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
                return;
            }
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero && Native.IsWindow(Handle)) Native.DestroyWindow(Handle);
            Handle = IntPtr.Zero;
        }
    }
}
