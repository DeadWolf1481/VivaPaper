using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows.Threading;

[assembly: TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("VivaPaper")]
[assembly: AssemblyProduct("VivaPaper")]
[assembly: AssemblyVersion("0.6.0.0")]

namespace VivaPaper
{
    /// <summary>
    /// Aynı exe iki işlem olarak çalışır:
    /// "--gizli" arka planı oynatır, hafiftir, hep açıktır; pencere ise yalnızca bakarken açılır ve kapanınca belleğiyle birlikte gider.
    /// </summary>
    static class App
    {
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length == 7 && args[0] == "--hafiflet") { Environment.ExitCode = Light.Run(args); return; }
            bool worker = Array.IndexOf(args, "--gizli") >= 0, first;
            string name = worker ? Link.Worker : Link.Panel;
            bool same = Link.Running(name + Version);
            using (var mark = new Mutex(false, name + Version)) // hangi sürümün açık olduğu buradan anlaşılır
            using (var one = new Mutex(true, name, out first))
            {
                if (!first)
                {
                    if (worker) return;
                    AllowSetForegroundWindow(-1);
                    // Açık pencere başka sürümse kapansın, yerine bu gelsin; aynı sürümse öne çıkması yeter
                    Link.Signal(same ? Link.Show : Link.Gone);
                    // Öteki pencere tam o sırada kapanıyorsa tıklama boşa gitmesin, yerini al
                    try { if (!one.WaitOne(same ? 1500 : 6000)) return; }
                    catch (AbandonedMutexException) { }
                }
                if (worker) Work(); else Panel();
                GC.KeepAlive(one);
                GC.KeepAlive(mark);
            }
        }

        static string Version { get { return "." + Assembly.GetExecutingAssembly().GetName().Version; } }

        /// <summary>
        /// Program güncellenince eski arka plan işlemi açık kalabiliyor ve yeni ayarları anlamıyor. Pencere açılırken eskisi kapatılır.
        /// "Gone" olayı dinlenmeye başlamadan çağrılmalı, yoksa kapanan eski işlem bu pencereyi de kapatır.
        /// </summary>
        static void RetireOldWorker()
        {
            if (!Link.Running(Link.Worker) || Link.Running(Link.Worker + Version)) return;
            Link.Signal(Link.Quit);
            for (int i = 0; i < 100 && Link.Running(Link.Worker); i++) Thread.Sleep(50);
        }

        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

        static void EnsureWorker()
        {
            if (!Link.Running(Link.Worker)) Process.Start(new ProcessStartInfo(Exe, "--gizli") { UseShellExecute = false });
        }

        // ---------------- Arka plan işlemi (WPF yüklenmez) ----------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Work()
        {
            Dispatcher d = Dispatcher.CurrentDispatcher;
            d.UnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Link.Log(e.Exception); e.Handled = true; };
            Config cfg = Config.Load();
            if (cfg.Ekranlar.Count == 0) return; // Windows'la açıldı ama oynatacak bir şey yok; pencere gerekince yeniden başlatır
            using (var tray = new Tray())
            using (EventWaitHandle changed = Link.Event(Link.Changed), quit = Link.Event(Link.Quit))
            {
                var host = new Host(cfg);
                tray.Open = delegate { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false }); };
                tray.TogglePause = delegate { host.SetPaused(tray.Paused); };
                tray.Quit = delegate { d.BeginInvokeShutdown(DispatcherPriority.Normal); };
                tray.DisplayChanged = delegate { host.DisplayChanged(); };
                tray.Locked = delegate(bool l) { host.SetLocked(l); };
                ThreadPool.RegisterWaitForSingleObject(changed, delegate
                {
                    d.BeginInvoke(new Action(delegate
                    {
                        Config next = Config.Load();
                        if (next.TepsiSoylendi && !cfg.TepsiSoylendi) tray.Tell(Lang.T("Arka plan oynamaya devam ediyor"), Lang.T("Kapatmak için saatin yanındaki VivaPaper simgesine sağ tıkla."));
                        cfg = next;
                        host.Apply(next);
                    }));
                }, null, -1, false);
                ThreadPool.RegisterWaitForSingleObject(quit, delegate { d.BeginInvokeShutdown(DispatcherPriority.Normal); }, null, -1, true);
                Dispatcher.Run();
                host.Stop();
                if (Link.Running(Link.Panel)) Link.Signal(Link.Gone);
            }
        }

        // ---------------- Pencere işlemi ----------------

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Panel()
        {
            var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Link.Log(e.Exception); e.Handled = true; };
            Discover.CleanLeftovers();
            RetireOldWorker();
            Config cfg = Config.Load();
            if (cfg.Ekranlar.Count > 0) EnsureWorker();
            var ui = new Ui(cfg);
            ui.Saved = delegate { if (cfg.Ekranlar.Count > 0) EnsureWorker(); Link.Signal(Link.Changed); };
            System.Windows.Window win = ui.Window;
            bool closing = false;

            Action open = delegate
            {
                closing = false;
                win.Show();
                if (win.WindowState == System.Windows.WindowState.Minimized) win.WindowState = System.Windows.WindowState.Normal;
                win.Activate();
            };
            Action leave = delegate
            {
                ui.Flush();
                if (cfg.Ekranlar.Count == 0)
                {
                    Link.Signal(Link.Quit); // oynayacak bir şey yok, arka planda da kalma
                    Light.Sweep(cfg);
                }
                app.Shutdown();
            };
            win.Closing += delegate(object s, CancelEventArgs e)
            {
                e.Cancel = true;
                closing = true;
                win.Hide();
                if (cfg.Ekranlar.Count > 0) cfg.TepsiSoylendi = true;
                if (!ui.Downloading) win.Dispatcher.BeginInvoke(leave);
            };
            ui.DownloadsDone = delegate { if (closing) leave(); };

            using (EventWaitHandle show = Link.Event(Link.Show), gone = Link.Event(Link.Gone))
            {
                ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke(open); }, null, -1, false);
                ThreadPool.RegisterWaitForSingleObject(gone, delegate { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }, null, -1, true);
                open();
                app.Run();
            }
        }
    }
}
