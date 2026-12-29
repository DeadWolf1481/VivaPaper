using System;
using System.Runtime.InteropServices;

namespace VivaPaper
{
    /// <summary>Saatin yanındaki simge. Windows'un kendi arayüzüyle; Windows Forms yüklenmesin diye.</summary>
    class Tray : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int size; public IntPtr wnd; public uint id, flags, message; public IntPtr icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string tip;
            public uint state, stateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string info;
            public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string title;
            public uint infoFlags; public Guid guid; public IntPtr balloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(uint cmd, ref NOTIFYICONDATA d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImageW(IntPtr inst, IntPtr name, uint type, int w, int h, uint flags);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
        [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenuW(IntPtr m, uint flags, IntPtr id, string text);
        [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m);
        [DllImport("user32.dll")] static extern int TrackPopupMenu(IntPtr m, uint flags, int x, int y, int r, IntPtr wnd, IntPtr rect);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr h, uint flags);
        [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr h);

        const uint Message = 0x8001;
        readonly Native.WndProc proc;
        readonly uint taskbar;
        readonly IntPtr wnd;
        NOTIFYICONDATA data;

        public Action Open, TogglePause, Quit, DisplayChanged;
        public Action<bool> Locked;
        public bool Paused;

        public Tray()
        {
            proc = OnMessage;
            IntPtr inst = Native.GetModuleHandle(null);
            var c = new Native.WNDCLASS { proc = proc, instance = inst, name = "VivaPaperTepsi" };
            Native.RegisterClassW(ref c);
            // Görünmeyen ama üst düzey bir pencere: ekran değişikliği duyuruları yalnızca bunlara gelir
            wnd = Native.CreateWindowExW((uint)Native.WS_EX_TOOLWINDOW, "VivaPaperTepsi", "VivaPaper", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
            taskbar = RegisterWindowMessageW("TaskbarCreated");
            WTSRegisterSessionNotification(wnd, 0);
            data = new NOTIFYICONDATA { size = Marshal.SizeOf(typeof(NOTIFYICONDATA)), wnd = wnd, id = 1, flags = 7, message = Message, tip = "VivaPaper", info = "", title = "" };
            data.icon = LoadImageW(inst, new IntPtr(32512), 1, GetSystemMetrics(49), GetSystemMetrics(50), 0);
            Shell_NotifyIconW(0, ref data);
        }

        public void Tell(string title, string text)
        {
            data.flags = 7 | 0x10;
            data.title = title;
            data.info = text;
            Shell_NotifyIconW(1, ref data);
            data.flags = 7;
        }

        IntPtr OnMessage(IntPtr h, uint m, IntPtr w, IntPtr l)
        {
            if (m == Message)
            {
                int e = (int)(l.ToInt64() & 0xFFFF);
                if (e == 0x202) Open();             // sol tık
                else if (e == 0x205) Menu();        // sağ tık
                return IntPtr.Zero;
            }
            if (m == taskbar && taskbar != 0) Shell_NotifyIconW(0, ref data); // Gezgin yeniden başladı, simgeyi geri koy
            else if (m == 0x7E) DisplayChanged();
            else if (m == 0x2B1 && (w.ToInt32() == 7 || w.ToInt32() == 8)) Locked(w.ToInt32() == 7);
            return Native.DefWindowProcW(h, m, w, l);
        }

        void Menu()
        {
            IntPtr menu = CreatePopupMenu();
            AppendMenuW(menu, 0, new IntPtr(1), Lang.T("Aç"));
            AppendMenuW(menu, 0, new IntPtr(2), Lang.T(Paused ? "Devam et" : "Duraklat"));
            AppendMenuW(menu, 0x800, IntPtr.Zero, null);
            AppendMenuW(menu, 0, new IntPtr(3), Lang.T("Çıkış"));
            POINT p;
            Native.GetCursorPos(out p);
            SetForegroundWindow(wnd); // yoksa menü dışarı tıklayınca kapanmaz
            int id = TrackPopupMenu(menu, 0x102, p.X, p.Y, 0, wnd, IntPtr.Zero);
            DestroyMenu(menu);
            if (id == 1) Open();
            else if (id == 2) { Paused = !Paused; TogglePause(); }
            else if (id == 3) Quit();
        }

        public void Dispose()
        {
            Shell_NotifyIconW(2, ref data);
            WTSUnRegisterSessionNotification(wnd);
            Native.DestroyWindow(wnd);
        }
    }
}
