using System;
using System.Collections.Generic;
using System.Text;

namespace VivaPaper
{
    /// <summary>Açık pencerelere bakıp tam ekran uygulama var mı, hangi ekranın masaüstü tamamen örtülü, onu bulur.</summary>
    public class Screen
    {
        public HashSet<string> Full = new HashSet<string>(), Covered = new HashSet<string>();

        public static Screen Look(List<MonitorInfo> mons)
        {
            var result = new Screen();
            var rects = new List<RECT>();
            Native.EnumProc cb = delegate(IntPtr h, IntPtr l)
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
                long ex = Native.Style(h, Native.GWL_EXSTYLE);
                // Tıklanamayan saydam katmanlar (FPS göstergesi, kayıt programı vb.) masaüstünü örtmüş sayılmaz
                if ((ex & (Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE)) != 0) return true;
                if ((ex & Native.WS_EX_LAYERED) != 0)
                {
                    uint key, flags; byte alpha;
                    if (!Native.GetLayeredWindowAttributes(h, out key, out alpha, out flags) || (flags & 1) != 0 || alpha < 255) return true;
                }
                int cloaked;
                if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                string cls = Native.ClassOf(h);
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
                RECT r;
                if (Native.DwmGetWindowAttribute(h, 9, out r, 16) != 0) Native.GetWindowRect(h, out r);
                if (r.Width < 50 || r.Height < 50) return true;
                rects.Add(r);

                foreach (MonitorInfo m in mons)
                {
                    bool full = r.Left <= m.Bounds.Left && r.Top <= m.Bounds.Top && r.Right >= m.Bounds.Right && r.Bottom >= m.Bounds.Bottom;
                    // Görev çubuğu olmayan ekranda büyütülmüş normal pencere de tüm ekranı kaplar; o oyun değildir
                    if (full && !(Native.IsZoomed(h) && m.Work.Same(m.Bounds))) result.Full.Add(m.Device);
                }
                return true;
            };
            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);

            foreach (MonitorInfo m in mons)
            {
                bool all = true;
                for (int i = 0; i < 12 && all; i++)
                    for (int j = 0; j < 8 && all; j++)
                    {
                        int x = m.Work.Left + (int)((i + .5) * m.Work.Width / 12), y = m.Work.Top + (int)((j + .5) * m.Work.Height / 8);
                        all = rects.Exists(delegate(RECT r) { return r.Contains(x, y); });
                    }
                if (all) result.Covered.Add(m.Device);
            }
            return result;
        }
    }
}
