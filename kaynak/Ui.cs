using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace VivaPaper
{
    /// <summary>Program penceresi: kitaplık, keşfet ve ayarlar.</summary>
    public class Ui
    {
        class Tile
        {
            public Button Root;
            public Border Picture, Fill;
            public Button Remove;
            public TextBlock Sub;
            public Item Item;
            public WebItem Web;
            public Theme Theme;
            public byte[] Jpeg; // Keşfet'in küçük resmi, sıkıştırılmış hâliyle
            public bool Opening;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public readonly Window Window;
        readonly Config cfg;
        readonly List<Tile> tiles = new List<Tile>();
        readonly DispatcherTimer saveTimer, noteTimer;
        readonly Dictionary<string, BitmapSource> covers = new Dictionary<string, BitmapSource>();
        readonly Dictionary<string, WebItem> downloading = new Dictionary<string, WebItem>(); // tarayıcıdan gelen dosyalarda değer boş
        readonly Dictionary<object, string> texts = new Dictionary<object, string>(); // pencere öğesi -> Türkçe yazısı
        Action onYes, onEmpty;
        Site.Group siteGroup = Site.Groups[0];
        public bool Downloading { get { return downloading.Count > 0; } }
        Dictionary<string, string> status = new Dictionary<string, string>();
        List<MonitorInfo> monitors;
        string monitor, kind = "foto", label, query, sort;
        readonly Catcher catcher;
        int next = -1;
        List<Workshop.Found> workshop = new List<Workshop.Found>();
        int workshopOthers;
        Version newer; // GitHub'daki daha yeni sürüm

        /// <summary>Ayarlar diske yazıldı; arka plan işlemine haber verilecek an.</summary>
        public Action Saved = delegate { };
        /// <summary>Son indirme de bitti.</summary>
        public Action DownloadsDone = delegate { };
        CancellationTokenSource searchStop = new CancellationTokenSource();

        E Get<E>(string name) where E : class { return (E)Window.FindName(name); }
        static string T(string turkish) { return Lang.T(turkish); }
        static string F(string turkish, params object[] values) { return Lang.F(turkish, values); }
        /// <summary>Programın verdiği adlar dile göre değişir, kişinin kendi dosyalarının adı olduğu gibi kalır.</summary>
        static string NameOf(Item i) { return i.Tur == "tema" || i.Kaynak != "" ? T(i.Ad) : i.Ad; }
        Brush Res(string k) { return (Brush)Window.FindResource(k); }

        public Ui(Config c)
        {
            cfg = c;
            // Pencere, uygulama döngüsü başlamadan kuruluyor; await'ler yine de bu iş parçacığına dönsün
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            using (Stream s = typeof(Ui).Assembly.GetManifestResourceStream("ui.xaml")) Window = (Window)XamlReader.Load(s);
            CollectTexts(Window);
            Window.SourceInitialized += delegate
            {
                int dark = 1;
                Native.DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle, 20, ref dark, 4);
            };

            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            saveTimer.Tick += delegate { saveTimer.Stop(); Save(); };
            noteTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
            noteTimer.Tick += delegate { noteTimer.Stop(); Get<Border>("Note").Visibility = Visibility.Collapsed; };

            Get<RadioButton>("TabLibrary").Checked += delegate { ShowLibrary(); };
            Get<RadioButton>("TabDiscover").Checked += delegate { ShowDiscover(); };
            Get<RadioButton>("TabDownloads").Checked += delegate { ShowDownloads(); };
            Get<Button>("OpenFolder").Click += delegate { Directory.CreateDirectory(Config.Downloads); Process.Start(Config.Downloads); };
            Get<Button>("AskNo").Click += delegate { Answer(false); };
            Get<Button>("AskYes").Click += delegate { Answer(true); };
            Get<Border>("Ask").MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == s) Answer(false); };
            Window.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key != Key.Escape || Get<Border>("Ask").Visibility != Visibility.Visible) return;
                e.Handled = true;
                Answer(false);
            };
            Get<Button>("AddFile").Click += delegate { PickFiles(); };
            Get<Button>("More").Click += delegate { LoadMore(); };
            Get<RadioButton>("KindTheme").Checked += delegate { SetKind("tema"); };
            Get<RadioButton>("KindSite").Checked += delegate { SetKind("site"); };
            Get<RadioButton>("KindPhoto").Checked += delegate { SetKind("foto"); };
            var q = Get<TextBox>("Query");
            q.TextChanged += delegate { Get<TextBlock>("QueryHint").Visibility = q.Text == "" ? Visibility.Visible : Visibility.Collapsed; };
            q.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key != Key.Enter || q.Text.Trim() == "") return;
                if (kind == "site") { OpenSite(Site.Home + "search?q=" + Uri.EscapeDataString(q.Text.Trim())); return; }
                foreach (string row in new[] { "Groups", "Chips" }) foreach (RadioButton r in Get<WrapPanel>(row).Children) r.IsChecked = false;
                StartSearch(q.Text.Trim(), q.Text.Trim(), "relevance");
            };
            Get<StackPanel>("Empty").Visibility = Visibility.Collapsed;
            Get<Button>("EmptyButton").Click += delegate { onEmpty(); };
            Get<Button>("WorkshopAdd").Click += delegate { AddWorkshop(); };
            Get<Button>("UpdateGet").Click += delegate { GetUpdate(); };
            Get<Button>("UpdateLater").Click += delegate { newer = null; ShowUpdate(); };

            catcher = new Catcher(delegate(string path) { Window.Dispatcher.BeginInvoke(new Action(delegate { Caught(path); })); });

            var drop = Get<Border>("DropHint");
            Window.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) drop.Visibility = Visibility.Visible; };
            drop.DragLeave += delegate { drop.Visibility = Visibility.Collapsed; };
            Window.DragOver += delegate(object s, DragEventArgs e)
            {
                e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Window.Drop += delegate(object s, DragEventArgs e)
            {
                drop.Visibility = Visibility.Collapsed;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null) AddFiles(files);
            };
            Get<ScrollViewer>("Scroll").SizeChanged += delegate { Arrange(); };
            Get<ScrollViewer>("Scroll").ScrollChanged += delegate { ShowNear(); };

            Bind("OptGame", cfg.OyundaDur, delegate(bool v) { cfg.OyundaDur = v; });
            Bind("OptCovered", cfg.KapaliykenDur, delegate(bool v) { cfg.KapaliykenDur = v; });
            Bind("OptBattery", cfg.PildeDur, delegate(bool v) { cfg.PildeDur = v; });
            if (StartsWithWindows) StartsWithWindows = true; // exe başka klasöre taşındıysa kayıttaki yol da yenilensin
            Bind("OptStartup", StartsWithWindows, delegate(bool v) { StartsWithWindows = v; });

            Bind("OptUpdate", cfg.SurumHaberi, delegate(bool v) { cfg.SurumHaberi = v; newer = null; ShowUpdate(); if (v) CheckUpdate(); });

            Choice(Get<StackPanel>("LangBox"), "Language / Dil", Lang.Now, delegate(string v)
            {
                cfg.Dil = v;
                Lang.Set(v);
                Get<Border>("Note").Visibility = Visibility.Collapsed; // eski dildeki bildirim kalmasın
                Window.Dispatcher.BeginInvoke(new Action(delegate { Translate(); RefreshTab(); DrawMap(); }));
            }, Lang.All);
            Translate();

            var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            poll.Tick += delegate { status = Link.Read(); ShowStatus(); };
            Window.IsVisibleChanged += delegate { poll.IsEnabled = Window.IsVisible; };
            SystemEvents.DisplaySettingsChanged += delegate { Window.Dispatcher.BeginInvoke(new Action(LoadMonitors)); };

            LoadMonitors();
            Get<RadioButton>(cfg.Kitaplik.Count > 0 ? "TabLibrary" : "TabDiscover").IsChecked = true;
            FindWorkshop();
            if (cfg.SurumHaberi) Window.Dispatcher.BeginInvoke(new Action(CheckUpdate), DispatcherPriority.ApplicationIdle); // açılışı yavaşlatmasın
        }

        // ---------------- Yeni sürüm haberi ----------------

        async void CheckUpdate()
        {
            Version found = await Update.Newer();
            if (!cfg.SurumHaberi) return; // bakarken kapatıldı
            newer = found;
            ShowUpdate();
        }

        void ShowUpdate()
        {
            Get<Border>("UpdateBar").Visibility = newer != null ? Visibility.Visible : Visibility.Collapsed;
            if (newer != null) Get<TextBlock>("UpdateText").Text = F("VivaPaper {0} çıktı. Sende {1} var.", newer.ToString(3), Update.Current.ToString(3));
        }

        void GetUpdate()
        {
            newer = null;
            ShowUpdate();
            Process.Start(Update.Page);
            Note(T(Config.Portable
                ? "Sayfa tarayıcıda açıldı. VivaPaper.exe'yi indir. Sonra saatin yanındaki simgeden Çıkış'ı seç, dosyayı eskisinin yerine koy ve aç."
                : "Sayfa tarayıcıda açıldı. VivaPaper.exe'yi indirip aç, eskisi kendiliğinden kapanır."));
            noteTimer.Stop(); // adımlar okunana kadar dursun
        }

        // ---------------- Dil ----------------

        void CollectTexts(DependencyObject at)
        {
            var text = at as TextBlock;
            var control = at as ContentControl;
            if (text != null && text.Text != "") texts[text] = text.Text;
            else if (control != null && !(control is Window) && control.Content is string) texts[control] = (string)control.Content;
            foreach (object child in LogicalTreeHelper.GetChildren(at)) if (child is DependencyObject) CollectTexts((DependencyObject)child);
        }

        void Translate()
        {
            foreach (KeyValuePair<object, string> kv in texts)
                if (kv.Key is TextBlock) ((TextBlock)kv.Key).Text = T(kv.Value); else ((ContentControl)kv.Key).Content = T(kv.Value);
            Get<TextBlock>("SiteHint").Text = T("Kategoriye tıkla, MotionBGs tarayıcında açılsın. Beğendiğini orada indir, VivaPaper inen videoyu kendiliğinden arka plan yapar. Bu pencere açık kalsın.")
                + "\n" + T("\"HD Wallpaper\" sürümü çoğu ekrana yeter ve daha az RAM harcar. İnen dosya .mp4 olmalı, .exe inerse açma.");
            AutomationProperties.SetName(Get<TextBox>("Query"), T("Arka plan ara"));
            Get<TextBlock>("VersionText").Text = F("Sürüm {0}", Update.Current.ToString(3));
            ShowUpdate();
            foreach (string row in new[] { "Groups", "Chips" }) foreach (RadioButton r in Get<WrapPanel>(row).Children) r.Content = T((string)r.Tag);
            var fps = Get<StackPanel>("FpsBox");
            fps.Children.Clear();
            Choice(fps, "Akıcılık", cfg.Kare.ToString(), delegate(string v) { cfg.Kare = int.Parse(v); }, "30", "30 kare, hafif", "60", "60 kare");
        }

        /// <summary>Açık olan sekmeyi yeniden kurar.</summary>
        void RefreshTab()
        {
            if (Get<RadioButton>("TabLibrary").IsChecked == true) ShowLibrary();
            else if (Get<RadioButton>("TabDownloads").IsChecked == true) ShowDownloads();
            else ShowDiscover();
        }

        // ---------------- Evet / Hayır sorusu ----------------

        void Ask(string title, string text, Brush picture, Action yes)
        {
            onYes = yes;
            Get<TextBlock>("AskTitle").Text = title;
            Get<TextBlock>("AskText").Text = text;
            Get<Border>("AskPicture").Background = picture;
            Get<Border>("Ask").Visibility = Visibility.Visible;
            Get<Button>("AskYes").Focus();
        }

        void Answer(bool yes)
        {
            Action go = onYes;
            onYes = null;
            Get<Border>("Ask").Visibility = Visibility.Collapsed;
            Get<Border>("AskPicture").Background = null;
            if (yes && go != null) go();
        }

        void Bind(string name, bool value, Action<bool> set)
        {
            var c = Get<CheckBox>(name);
            c.IsChecked = value;
            c.Click += delegate { set(c.IsChecked == true); Changed(); };
        }

        static bool StartsWithWindows
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("VivaPaper") != null; }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("VivaPaper", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --gizli");
                    else k.DeleteValue("VivaPaper", false);
                }
            }
        }

        void Changed() { saveTimer.Stop(); saveTimer.Start(); }

        void Save()
        {
            saveTimer.Stop();
            try { cfg.Save(); Saved(); }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                Note(T("Ayarlar kaydedilemedi. Diskte yer olduğundan emin ol."));
            }
        }

        public void Flush() { Save(); }

        void Note(string text)
        {
            Get<TextBlock>("NoteText").Text = text;
            Get<Border>("Note").Visibility = Visibility.Visible;
            noteTimer.Stop();
            noteTimer.Start();
        }

        // ---------------- Ekranlar ----------------

        void LoadMonitors()
        {
            monitors = MonitorInfo.All();
            if (!monitors.Exists(delegate(MonitorInfo m) { return m.Device == monitor; })) monitor = monitors.Count > 0 ? monitors[0].Device : null;
            DrawMap();
        }

        Item Current
        {
            get { string id; return monitor != null && cfg.Ekranlar.TryGetValue(monitor, out id) ? cfg.Find(id) : null; }
        }

        void DrawMap()
        {
            var map = Get<Canvas>("Map");
            map.Children.Clear();
            if (monitors.Count == 0) return;
            int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
            foreach (MonitorInfo m in monitors)
            {
                l = Math.Min(l, m.Bounds.Left); t = Math.Min(t, m.Bounds.Top);
                r = Math.Max(r, m.Bounds.Right); b = Math.Max(b, m.Bounds.Bottom);
            }
            double k = Math.Min(260.0 / (r - l), 140.0 / (b - t));
            map.Height = (b - t) * k;
            for (int i = 0; i < monitors.Count; i++)
            {
                MonitorInfo m = monitors[i];
                string id;
                Item item = cfg.Ekranlar.TryGetValue(m.Device, out id) ? cfg.Find(id) : null;
                bool on = m.Device == monitor;
                var face = new Border
                {
                    CornerRadius = new CornerRadius(6),
                    Background = Res("Raised"),
                    BorderThickness = new Thickness(2),
                    BorderBrush = on ? Res("Accent") : Res("Hover"),
                    Width = m.Bounds.Width * k - 6,
                    Height = m.Bounds.Height * k - 6,
                    Child = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2, 8, 2),
                        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(6),
                        Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 13 }
                    }
                };
                if (item != null) Cover(item, delegate(BitmapSource s) { face.Background = new ImageBrush(s) { Stretch = Stretch.UniformToFill }; });
                var button = new Button { Style = (Style)Window.FindResource("Bare"), Content = face };
                AutomationProperties.SetName(button, F("Ekran {0}", i + 1));
                button.Click += delegate { monitor = m.Device; DrawMap(); MarkTiles(); };
                Canvas.SetLeft(button, (m.Bounds.Left - l) * k + 3);
                Canvas.SetTop(button, (m.Bounds.Top - t) * k + 3);
                map.Children.Add(button);
                if (on) Get<TextBlock>("MonitorName").Text = F("Ekran {0}, {1}×{2}", i + 1, m.Bounds.Width, m.Bounds.Height);
            }
            ShowStatus();
            BuildOptions();
        }

        void ShowStatus()
        {
            string s;
            if (Current == null) s = "Hareketli arka plan yok";
            else if (!status.TryGetValue(monitor, out s)) s = "Hazırlanıyor";
            int n = s.IndexOf(" %");
            Get<TextBlock>("Status").Text = n < 0 ? T(s) : F("Video ekranından büyük, hafif kopyası hazırlanıyor: %{0}", s.Substring(n + 2));
        }

        // ---------------- Seçili arka planın ayarları ----------------

        void BuildOptions()
        {
            var box = Get<StackPanel>("Options");
            box.Children.Clear();
            Item item = Current;
            if (item == null)
            {
                box.Children.Add(new TextBlock { Text = T("Soldan bir arka plan seç, bu ekranda hemen oynamaya başlasın."), TextWrapping = TextWrapping.Wrap, Foreground = Res("Muted") });
                return;
            }
            box.Children.Add(new TextBlock { Text = NameOf(item), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxHeight = 40, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = NameOf(item) });
            Uri page;
            if (Uri.TryCreate(item.Kaynak, UriKind.Absolute, out page) && page.Scheme == "https" && (page.Host == "wallhaven.cc" || page.Host == Site.Host || page.Host == "commons.wikimedia.org"))
            {
                var link = new Hyperlink(new Run(string.IsNullOrEmpty(item.Lisans) ? F("Kaynak: {0}", page.Host) : item.Lisans)) { Foreground = Res("Accent") };
                link.Click += delegate { Process.Start(page.AbsoluteUri); };
                var by = new TextBlock { Foreground = Res("Muted"), FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
                if (!string.IsNullOrEmpty(item.Yazar)) by.Inlines.Add(item.Yazar + ", ");
                by.Inlines.Add(link);
                box.Children.Add(by);
            }
            box.Children.Add(new Border { Height = 18 });

            if (item.Tur != "tema") Choice(box, "Yerleşim", item.Yerlesim, delegate(string v) { item.Yerlesim = v; }, "doldur", "Doldur", "sigdir", "Sığdır", "ger", "Ger");
            if (item.Tur == "video")
            {
                Range(box, "Ses", 0, 1, item.Ses, delegate(double v) { return v <= .01 ? T("Kapalı") : F("%{0}", Math.Round(v * 100)); }, delegate(double v) { item.Ses = v <= .01 ? 0 : v; });
                Speed(box, item);
                Effects(box, item);
            }
            else if (item.Tur == "gif") { Speed(box, item); Effects(box, item); }
            else if (item.Tur == "tema")
            {
                Range(box, "Renk tonu", 0, 359, item.Renk, delegate(double v) { return v < 1 ? T("Asıl renkler") : Math.Round(v) + "°"; }, delegate(double v) { item.Renk = v < 1 ? 0 : Math.Round(v); });
                Speed(box, item);
                if (item.Yol == "siber" || item.Yol == "cam") Density(box, "Yağmur yoğunluğu", item);
                Choice(box, "Fareyle derinlik", item.Hareket, delegate(string v) { item.Hareket = v; }, "fare", "Açık", "yok", "Kapalı");
            }
            else if (item.Tur == "foto")
            {
                Choice(box, "Hareket", item.Hareket, delegate(string v) { item.Hareket = v; }, "yok", "Yok", "zoom", "Süzül", "fare", "Fareyi izle");
                Effects(box, item);
            }
            var off = new Button { Content = T("Bu ekrandan kaldır"), HorizontalAlignment = HorizontalAlignment.Stretch };
            off.Click += delegate { cfg.Ekranlar.Remove(monitor); Save(); DrawMap(); MarkTiles(); };
            box.Children.Add(off);
        }

        void Speed(Panel box, Item item)
        {
            Range(box, "Hız", .25, 2, item.Hiz, delegate(double v) { return v.ToString("0.##") + "×"; }, delegate(double v) { item.Hiz = Math.Round(v * 20) / 20; });
        }

        void Effects(Panel box, Item item)
        {
            var amount = new StackPanel { Visibility = item.Efekt == "yok" ? Visibility.Collapsed : Visibility.Visible };
            Choice(box, "Efekt", item.Efekt, delegate(string v) { item.Efekt = v; amount.Visibility = v == "yok" ? Visibility.Collapsed : Visibility.Visible; }, "yok", "Yok", "kar", "Kar", "yagmur", "Yağmur", "kor", "Kor");
            Density(amount, "Yoğunluk", item);
            box.Children.Add(amount);
        }

        void Density(Panel box, string label, Item item)
        {
            Range(box, label, .01, 1, item.Yogunluk, delegate(double v) { return F("%{0}", Math.Round(v * 100)); }, delegate(double v) { item.Yogunluk = Math.Round(v, 2); });
        }

        void Choice(Panel box, string label, string value, Action<string> set, params string[] options)
        {
            box.Children.Add(new TextBlock { Text = T(label), Style = (Style)Window.FindResource("Label") });
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            for (int i = 0; i < options.Length; i += 2)
            {
                string v = options[i];
                var r = new RadioButton { Style = (Style)Window.FindResource("Chip"), Content = T(options[i + 1]), GroupName = label, IsChecked = v == value, Margin = new Thickness(0, 0, 6, 6) };
                r.Checked += delegate { set(v); Changed(); };
                row.Children.Add(r);
            }
            box.Children.Add(row);
        }

        void Range(Panel box, string label, double min, double max, double value, Func<double, string> show, Action<double> set)
        {
            label = T(label);
            var text = new TextBlock { Style = (Style)Window.FindResource("Label"), Text = label + ": " + show(value) };
            var s = new Slider { Minimum = min, Maximum = max, Value = value, SmallChange = (max - min) / 40, LargeChange = (max - min) / 10, Margin = new Thickness(0, 0, 0, 14) };
            AutomationProperties.SetName(s, label);
            s.ValueChanged += delegate { set(s.Value); text.Text = label + ": " + show(s.Value); Changed(); };
            box.Children.Add(text);
            box.Children.Add(s);
        }

        // ---------------- Kutular ----------------

        Tile AddTile(string title, string sub, Action click)
        {
            title = title ?? "";
            var t = new Tile();
            t.Fill = new Border { Height = 4, Background = Res("Accent"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Width = 0 };
            t.Remove = new Button { Content = T("Kaldır"), FontSize = 13, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed };
            var inner = new Grid();
            inner.Children.Add(t.Fill);
            inner.Children.Add(t.Remove);
            t.Picture = new Border { CornerRadius = new CornerRadius(8), Background = Res("Raised"), BorderThickness = new Thickness(3), BorderBrush = Brushes.Transparent, Child = inner };
            t.Sub = new TextBlock { Text = sub, Foreground = Res("Muted"), FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            var stack = new StackPanel();
            stack.Children.Add(t.Picture);
            stack.Children.Add(new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 8, 2, 0) });
            t.Sub.Margin = new Thickness(2, 1, 2, 0);
            stack.Children.Add(t.Sub);
            t.Root = new Button { Style = (Style)Window.FindResource("Bare"), Content = stack, Margin = new Thickness(0, 0, 16, 20), VerticalAlignment = VerticalAlignment.Top, ToolTip = title };
            AutomationProperties.SetName(t.Root, title);
            t.Root.Click += delegate { click(); };
            tiles.Add(t);
            Get<UniformGrid>("Tiles").Children.Add(t.Root);
            return t;
        }

        void ClearTiles()
        {
            tiles.Clear();
            Get<UniformGrid>("Tiles").Children.Clear();
            Get<StackPanel>("Empty").Visibility = Visibility.Collapsed;
            Get<Button>("More").Visibility = Visibility.Collapsed;
        }

        void Arrange()
        {
            double w = Get<ScrollViewer>("Scroll").ActualWidth - 24;
            if (w <= 0) return;
            int n = Math.Max(2, (int)(w / 236));
            Get<UniformGrid>("Tiles").Columns = n;
            foreach (Tile t in tiles) t.Picture.Height = (w / n - 16) * 9 / 16;
        }

        /// <summary>Kaydırdıkça açık resimler bellekte birikmesin: yalnızca görünen kutularla birer ekran üst ve altındakiler açık tutulur.</summary>
        void ShowNear()
        {
            var view = Get<ScrollViewer>("Scroll");
            var grid = Get<UniformGrid>("Tiles");
            if (tiles.Count == 0 || grid.Columns == 0 || grid.ActualHeight <= 0 || view.ViewportHeight <= 0) return;
            double row = grid.ActualHeight / ((tiles.Count + grid.Columns - 1) / grid.Columns), top = -grid.TranslatePoint(new Point(), view).Y;
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile t = tiles[i];
                if (t.Jpeg == null) continue;
                double y = i / grid.Columns * row;
                bool near = y + row > top - view.ViewportHeight && y < top + 2 * view.ViewportHeight, open = t.Picture.Background is ImageBrush;
                if (near && !open && !t.Opening) OpenPicture(t);
                else if (!near && open) { t.Picture.Background = Res("Raised"); closed++; }
            }
            // Bırakılan resimlerin belleği ancak çöp toplanınca geri döner; kaydırmayı durdurmadan arada bir toplat
            if (closed < 60) return;
            closed = 0;
            GC.Collect(2, GCCollectionMode.Forced, false);
        }

        int closed;

        async void OpenPicture(Tile t)
        {
            t.Opening = true;
            try
            {
                BitmapSource b = await Task.Run(delegate { return Discover.ToImage(t.Jpeg); });
                t.Picture.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
            }
            catch (Exception) { t.Jpeg = null; /* bozuk resim; kutu boş renkle kalır */ }
            finally { t.Opening = false; }
        }

        void MarkTiles()
        {
            Item now = Current;
            HashSet<string> onDisk = null;
            foreach (Tile t in tiles)
            {
                Item i = t.Item ?? (t.Theme != null ? cfg.Find("tema-" + t.Theme.Id) : Owned(t.Web));
                t.Picture.BorderBrush = i != null && now != null && i.Id == now.Id ? Res("Accent") : Brushes.Transparent;
                if (t.Web == null || downloading.ContainsKey(t.Web.Page)) continue;
                onDisk = onDisk ?? DownloadedIds();
                t.Sub.Text = i != null || onDisk.Contains(t.Web.Id) ? T("İndirildi") : Describe(t.Web);
            }
        }

        void Empty(string title, string text, string button, Action click)
        {
            onEmpty = click;
            Get<StackPanel>("Empty").Visibility = Visibility.Visible;
            Get<TextBlock>("EmptyTitle").Text = T(title);
            Get<TextBlock>("EmptyText").Text = T(text);
            Get<Button>("EmptyButton").Content = T(button);
            Get<Button>("EmptyButton").Visibility = button == null ? Visibility.Collapsed : Visibility.Visible;
        }

        void Use(Item item)
        {
            if (monitor == null) return;
            cfg.Ekranlar[monitor] = item.Id;
            Save();
            DrawMap();
            MarkTiles();
        }

        // ---------------- Kitaplık ----------------

        void ShowLibrary()
        {
            searchStop.Cancel();
            Get<StackPanel>("DiscoverBar").Visibility = Visibility.Collapsed;
            Get<DockPanel>("DownloadBar").Visibility = Visibility.Collapsed;
            ClearTiles();
            ShowWorkshop();
            Tile add = AddTile(T("Dosya ekle"), T("Kopyalanmaz, yerinde kalır"), PickFiles);
            add.Root.ToolTip = null;
            ((Grid)add.Picture.Child).Children.Add((UIElement)XamlReader.Parse(AddFace.Replace("Tıkla ya da sürükle", T("Tıkla ya da sürükle"))));
            for (int i = cfg.Kitaplik.Count - 1; i >= 0; i--)
            {
                Item item = cfg.Kitaplik[i];
                Tile t = AddTile(NameOf(item), KindName(item.Tur), delegate { Use(item); });
                t.Item = item;
                Removable(t, item.Tur == "tema" ? "Kitaplıktan kaldırır" : "Kitaplıktan kaldırır, dosyan silinmez", delegate { Remove(item); });
                Cover(item, delegate(BitmapSource b) { t.Picture.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; });
            }
            Arrange();
            MarkTiles();
        }

        static string KindName(string kind) { return T(kind == "tema" ? "Tema" : kind == "video" ? "Video" : kind == "gif" ? "GIF" : "Fotoğraf"); }

        void Removable(Tile t, string tip, Action click)
        {
            t.Root.MouseEnter += delegate { t.Remove.Visibility = Visibility.Visible; };
            t.Root.MouseLeave += delegate { t.Remove.Visibility = Visibility.Collapsed; };
            t.Root.GotKeyboardFocus += delegate { t.Remove.Visibility = Visibility.Visible; };
            t.Remove.ToolTip = T(tip);
            t.Remove.Click += delegate(object s, RoutedEventArgs e) { e.Handled = true; click(); };
        }

        const string AddFace = @"<Grid xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
            <Rectangle Stroke='#5B606B' StrokeThickness='2' StrokeDashArray='4 3' RadiusX='6' RadiusY='6' Margin='6'/>
            <StackPanel VerticalAlignment='Center' HorizontalAlignment='Center'>
                <Path Data='M 11,0 V 22 M 0,11 H 22' Stroke='#E8B04A' StrokeThickness='3' Width='22' Height='22' HorizontalAlignment='Center'/>
                <TextBlock Text='Tıkla ya da sürükle' Foreground='#A3A6AE' FontSize='13' Margin='0,8,0,0'/>
            </StackPanel></Grid>";

        // Wallpaper Engine kuruluysa oradaki video arka planlar tek tıkla eklenebilsin
        async void FindWorkshop()
        {
            try { workshop = await Task.Run(delegate { return Workshop.Scan(out workshopOthers); }); }
            catch (Exception e) { Link.Log(e); return; }
            ShowWorkshop();
        }

        void ShowWorkshop()
        {
            int n = workshop.FindAll(delegate(Workshop.Found f) { return !cfg.Kitaplik.Exists(delegate(Item i) { return i.Tur == "video" && string.Equals(i.TamYol, f.Path, StringComparison.OrdinalIgnoreCase); }); }).Count;
            Get<Border>("WorkshopBar").Visibility = n > 0 && Get<RadioButton>("TabLibrary").IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            Get<TextBlock>("WorkshopText").Text = F("Bu bilgisayardaki Wallpaper Engine'de eklenebilecek {0} video arka plan var.", n);
        }

        void AddWorkshop()
        {
            int before = cfg.Kitaplik.Count;
            foreach (Workshop.Found f in workshop)
            {
                int had = cfg.Kitaplik.Count;
                Item i = cfg.Add(f.Path);
                if (cfg.Kitaplik.Count > had) i.Ad = f.Title;
            }
            Save();
            ShowLibrary();
            Note(F("{0} video eklendi.", cfg.Kitaplik.Count - before) + (workshopOthers > 0 ? " " + F("Sahne ve web türündeki {0} arka plan eklenemedi, onlar yalnızca Wallpaper Engine'in içinde çalışır.", workshopOthers) : ""));
        }

        void Drop(Item item)
        {
            cfg.Kitaplik.Remove(item);
            foreach (string k in new List<string>(cfg.Ekranlar.Keys)) if (cfg.Ekranlar[k] == item.Id) cfg.Ekranlar.Remove(k);
            Save();
        }

        void Remove(Item item)
        {
            Drop(item);
            ShowLibrary();
            DrawMap();
            Note(F(item.Tur == "tema" ? "\"{0}\" kitaplıktan kaldırıldı. Keşfet'ten yeniden seçebilirsin." : "\"{0}\" kitaplıktan kaldırıldı. Dosya yerinde duruyor.", NameOf(item)));
        }

        // ---------------- İndirilenler ----------------

        void ShowDownloads()
        {
            searchStop.Cancel();
            Get<StackPanel>("DiscoverBar").Visibility = Visibility.Collapsed;
            Get<Border>("WorkshopBar").Visibility = Visibility.Collapsed;
            ClearTiles();
            foreach (WebItem w in downloading.Values)
            {
                if (w == null) continue;
                Tile t = AddTile(T(w.Title), T("İndiriliyor"), delegate { });
                t.Web = w;
                Thumb(t, CancellationToken.None);
            }
            var files = new List<FileInfo>();
            if (Directory.Exists(Config.Downloads))
                foreach (FileInfo f in new DirectoryInfo(Config.Downloads).GetFiles()) if (Item.KindOf(f.Name) != null) files.Add(f);
            files.Sort(delegate(FileInfo a, FileInfo b) { return b.CreationTimeUtc.CompareTo(a.CreationTimeUtc); });
            long total = 0;
            foreach (FileInfo each in files)
            {
                FileInfo f = each;
                total += f.Length;
                // Kitaplıktan kaldırılmış olsa da dosya burada görünür, tıklanınca kitaplığa döner
                Item item = InLibrary(f.FullName) ?? new Item { Id = f.Name, Yol = f.FullName, Ad = Path.GetFileNameWithoutExtension(f.Name), Tur = Item.KindOf(f.Name) };
                Tile t = null;
                t = AddTile(NameOf(item), KindName(item.Tur) + ", " + Math.Max(1, f.Length / 1048576) + " MB", delegate { t.Item = cfg.Add(f.FullName); Use(t.Item); });
                t.Item = item;
                t.Remove.Content = T("Sil");
                Removable(t, "Dosyayı Geri Dönüşüm Kutusu'na atar", delegate
                {
                    Ask(T("Bu dosya silinsin mi?"), F("\"{0}\" Geri Dönüşüm Kutusu'na gider, kitaplıktan da kalkar.", NameOf(item)), t.Picture.Background, delegate { Delete(f.FullName, NameOf(item)); });
                });
                Cover(item, delegate(BitmapSource b) { t.Picture.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; });
            }
            Get<DockPanel>("DownloadBar").Visibility = files.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Get<TextBlock>("DownloadText").Text = F("{0} dosya, {1} MB", files.Count, Math.Max(1, total / 1048576));
            if (tiles.Count == 0) Empty("Henüz bir şey indirmedin", "Keşfet'ten indirdiklerin burada durur.", "Keşfet'i aç", delegate { Get<RadioButton>("TabDiscover").IsChecked = true; });
            Arrange();
            MarkTiles();
        }

        Item InLibrary(string path)
        {
            return cfg.Kitaplik.Find(delegate(Item i) { return string.Equals(i.TamYol, path, StringComparison.OrdinalIgnoreCase); });
        }

        async void Delete(string path, string name)
        {
            Item item = InLibrary(path);
            if (item != null) { Drop(item); DrawMap(); }
            bool gone = await Task.Run(delegate
            {
                // Oynuyorsa arka plan işlemi dosyayı bırakana kadar bekle
                for (int i = 0; i < 25 && !Catcher.Free(path, FileShare.None); i++) Thread.Sleep(200);
                try
                {
                    if (!Catcher.Free(path, FileShare.None)) return false;
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    string cover = item == null ? "" : Path.Combine(Config.Downloads, "kapak", item.Id + ".jpg");
                    if (File.Exists(cover)) File.Delete(cover);
                }
                catch (IOException e) { Link.Log(e); }
                catch (UnauthorizedAccessException e) { Link.Log(e); }
                catch (OperationCanceledException) { }
                return !File.Exists(path);
            });
            Note(F(gone ? "\"{0}\" Geri Dönüşüm Kutusu'na atıldı." : "\"{0}\" silinemedi. Başka bir program kullanıyor olabilir.", name));
            RefreshTab();
        }

        void PickFiles()
        {
            var d = new OpenFileDialog
            {
                Title = T("Fotoğraf ya da video seç"), Multiselect = true,
                Filter = T("Fotoğraf ve video") + "|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.wmv;*.avi;*.gif;*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.webp"
            };
            if (d.ShowDialog(Window) == true) AddFiles(d.FileNames);
        }

        void AddFiles(string[] files)
        {
            Item first = null;
            int bad = 0;
            foreach (string f in files)
            {
                Item i = File.Exists(f) ? cfg.Add(f) : null;
                if (i == null) bad++; else if (first == null) first = i;
            }
            if (first != null)
            {
                Get<RadioButton>("TabLibrary").IsChecked = true;
                ShowLibrary();
                Use(first);
            }
            if (bad > 0) Note(F("{0} dosya eklenmedi. Fotoğraf (JPG, PNG, WebP, GIF) ve video (MP4, WebM, MKV, MOV, AVI, WMV) ekleyebilirsin.", bad));
        }

        // ---------------- Keşfet ----------------

        void ShowDiscover()
        {
            Get<StackPanel>("DiscoverBar").Visibility = Visibility.Visible;
            Get<DockPanel>("DownloadBar").Visibility = Visibility.Collapsed;
            Get<Border>("WorkshopBar").Visibility = Visibility.Collapsed;
            var on = Get<RadioButton>(kind == "tema" ? "KindTheme" : kind == "site" ? "KindSite" : "KindPhoto");
            if (on.IsChecked != true) on.IsChecked = true;
            else if (kind == "tema") ShowThemes();
            else if (kind == "site") ShowSite(siteGroup);
            else StartSearch(label, query, sort);
        }

        RadioButton AddChip(WrapPanel row, string name, Action click)
        {
            var r = new RadioButton { Style = (Style)Window.FindResource("Chip"), Content = T(name), Tag = name, GroupName = row.Name };
            r.Checked += delegate { Get<TextBox>("Query").Text = ""; click(); };
            row.Children.Add(r);
            return r;
        }

        void SetKind(string k)
        {
            kind = k;
            Get<TextBox>("Query").Text = "";
            var groups = Get<WrapPanel>("Groups");
            groups.Children.Clear();
            Get<WrapPanel>("Chips").Children.Clear();
            Get<Grid>("SearchBox").Visibility = k == "tema" ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("SiteHint").Visibility = k == "site" ? Visibility.Visible : Visibility.Collapsed;
            if (k == "tema") { ShowThemes(); return; }
            if (k == "site") foreach (Site.Group each in Site.Groups) { Site.Group g = each; AddChip(groups, g.Name, delegate { ShowSite(g); }); }
            else foreach (Discover.Group each in Discover.Groups) { Discover.Group g = each; AddChip(groups, g.Name, delegate { ShowGroup(g); }); }
            ((RadioButton)groups.Children[0]).IsChecked = true;
        }

        void ShowGroup(Discover.Group g)
        {
            var chips = Get<WrapPanel>("Chips");
            chips.Children.Clear();
            RadioButton first = null;
            foreach (Category each in g.Items)
            {
                Category c = each;
                RadioButton r = AddChip(chips, c.Name, delegate { StartSearch(c.Name == "En iyiler" ? g.Name : c.Name, c.Query, c.Sort); });
                first = first ?? r;
            }
            if (g.Items.Length == 1) chips.Children.Clear();
            first.IsChecked = true;
        }

        void ShowThemes()
        {
            searchStop.Cancel();
            ClearTiles();
            foreach (Theme each in Theme.All)
            {
                Theme theme = each;
                Tile t = AddTile(T(theme.Name), T("Canlı çizilir, indirme yok"), delegate { Use(cfg.AddTheme(theme)); });
                t.Theme = theme;
                t.Picture.Background = new ImageBrush(ThemeCover(theme.Id)) { Stretch = Stretch.UniformToFill };
            }
            Arrange();
            MarkTiles();
        }

        static Color Hue(double h, double light)
        {
            Func<double, byte> part = delegate(double n)
            {
                double k = (n + h / 30) % 12, a = .6 * Math.Min(light, 1 - light);
                return (byte)(255 * (light - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))));
            };
            return Color.FromRgb(part(0), part(8), part(4));
        }

        void ShowSite(Site.Group g)
        {
            siteGroup = g;
            searchStop.Cancel();
            ClearTiles();
            Get<ScrollViewer>("Scroll").ScrollToTop();
            foreach (Site.Shelf each in g.Items)
            {
                Site.Shelf shelf = each;
                double hue = tiles.Count * 53 % 360;
                Tile t = AddTile(T(shelf.Name), T("MotionBGs'te aç"), delegate { OpenSite(shelf.Url); });
                t.Picture.Background = new LinearGradientBrush(Hue(hue, .2), Hue((hue + 40) % 360, .52), 35);
                ((Grid)t.Picture.Child).Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 0,0 L 26,15 L 0,30 Z"), Fill = new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                });
            }
            Arrange();
        }

        void OpenSite(string url)
        {
            try { catcher.Start(Catcher.BrowserFolder); }
            catch (Exception e) { Link.Log(e); Note(T("Windows'un İndirilenler klasörü izlenemiyor. İnen videoyu bu pencereye sürükle.")); Process.Start(url); return; }
            Process.Start(url);
            Note(T("Tarayıcıda açıldı. Videoyu indir, inince kendiliğinden arka plan olacak."));
        }

        // Tarayıcıdan inen video: İndirilenler temizlenince arka plan gitmesin diye kopyası alınır
        async void Caught(string path)
        {
            string target = monitor, name = Site.Pretty(path);
            if (downloading.ContainsKey(path)) return;
            downloading[path] = null;
            try
            {
                string copy = await Task.Run(delegate
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant(), same = Path.Combine(Config.Downloads, name + ext);
                    if (File.Exists(same) && new FileInfo(same).Length == new FileInfo(path).Length) return same;
                    string free = Discover.FreePath(name, ext);
                    File.Copy(path, free + ".indiriliyor");
                    File.Move(free + ".indiriliyor", free);
                    return free;
                });
                Item item = cfg.Add(copy);
                item.Ad = name;
                item.Kaynak = Site.Home;
                if (target != null) cfg.Ekranlar[target] = item.Id;
                Save();
                DrawMap();
                Note(F("\"{0}\" arka plan oldu. Kopyası burada, tarayıcının indirdiği dosyayı silebilirsin.", T(name)));
            }
            catch (Exception e)
            {
                Link.Log(e);
                Note(F("\"{0}\" alınamadı. Dosyayı bu pencereye sürükleyerek ekleyebilirsin.", T(name)));
            }
            finally
            {
                downloading.Remove(path);
                if (Get<RadioButton>("TabDiscover").IsChecked != true) RefreshTab();
                if (downloading.Count == 0) DownloadsDone();
            }
        }

        static BitmapSource ThemeCover(string id)
        {
            using (Stream s = typeof(Ui).Assembly.GetManifestResourceStream("kapak." + id + ".jpg"))
            using (var m = new MemoryStream()) { s.CopyTo(m); return Discover.ToImage(m.ToArray()); }
        }

        void StartSearch(string name, string q, string order)
        {
            label = name;
            query = q;
            sort = order;
            next = 1;
            searchStop.Cancel();
            searchStop = new CancellationTokenSource();
            ClearTiles();
            Get<ScrollViewer>("Scroll").ScrollToTop();
            Empty("Aranıyor", "", null, null);
            LoadMore();
        }

        async void LoadMore()
        {
            CancellationToken stop = searchStop.Token;
            var more = Get<Button>("More");
            more.IsEnabled = false;
            try
            {
                int before = tiles.Count;
                for (int round = 0; round < 2 && next >= 0 && tiles.Count - before < 9; round++)
                {
                    WebPage p = await Discover.Search(label, query, sort, next, delegate(int s)
                    {
                        if (tiles.Count == 0 && !stop.IsCancellationRequested) Empty("Kaynak şu an yoğun", F("{0} saniye sonra kendiliğinden devam edecek.", s), null, null);
                    }, stop);
                    if (stop.IsCancellationRequested) return;
                    next = p.Next;
                    foreach (WebItem w in p.Items) if (!tiles.Exists(delegate(Tile t) { return t.Web.Page == w.Page; })) AddWeb(w, stop);
                    if (tiles.Count > 0) Get<StackPanel>("Empty").Visibility = Visibility.Collapsed;
                    Arrange();
                    MarkTiles();
                }
                if (tiles.Count == 0) Empty("Sonuç çıkmadı", "Başka bir kelime dene. İngilizce aramalar daha çok sonuç verir.", null, null);
                more.Visibility = next >= 0 && tiles.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception e)
            {
                if (stop.IsCancellationRequested) return;
                if (!(e is HttpRequestException) && !(e is OperationCanceledException)) Link.Log(e);
                if (tiles.Count == 0) Empty("Arka planlar yüklenemedi", "İnternet bağlantını kontrol et ya da biraz sonra yeniden dene.", "Yeniden dene", delegate { StartSearch(label, query, sort); });
                else Note(T("Devamı yüklenemedi. Biraz sonra yeniden dene."));
            }
            finally { more.IsEnabled = true; }
        }

        static string Describe(WebItem w)
        {
            string s = w.Width + "×" + w.Height;
            if (w.Bytes > 0) s += ", " + Math.Max(1, w.Bytes / 1048576) + " MB";
            return s;
        }

        Item Owned(WebItem w)
        {
            return w == null ? null : cfg.Kitaplik.Find(delegate(Item i) { return i.Kaynak == w.Page && File.Exists(i.TamYol); });
        }

        /// <summary>Kitaplıktan kaldırılmış ama diskte duran indirme; yeniden inmesine gerek yok.</summary>
        static string OnDisk(WebItem w)
        {
            if (w.Id == "" || !Directory.Exists(Config.Downloads)) return null;
            foreach (string f in Directory.GetFiles(Config.Downloads, "* " + w.Id + ".*")) if (Item.KindOf(f) != null) return f;
            return null;
        }

        /// <summary>İndirilen dosyaların adı "başlık kimlik.uzantı" biçimindedir; klasöre her kutu için ayrı ayrı bakılmasın.</summary>
        static HashSet<string> DownloadedIds()
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(Config.Downloads)) return ids;
            foreach (string f in Directory.GetFiles(Config.Downloads))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (Item.KindOf(f) != null && name.Contains(" ")) ids.Add(name.Substring(name.LastIndexOf(' ') + 1));
            }
            return ids;
        }

        void AddWeb(WebItem w, CancellationToken stop)
        {
            Tile t = null;
            t = AddTile(T(w.Title), Describe(w), delegate { Pick(w, t); });
            t.Web = w;
            t.Root.ToolTip = T("Tıkla, indirmeden önce sorulur");
            Thumb(t, stop);
        }

        async void Thumb(Tile t, CancellationToken stop)
        {
            try
            {
                byte[] b = await Discover.ThumbBytes(t.Web, stop);
                if (b == null || stop.IsCancellationRequested) return;
                t.Jpeg = b;
                ShowNear();
            }
            catch (Exception) { /* küçük resim gelmezse kutu boş renkle kalır, indirme yine çalışır */ }
        }

        /// <summary>Keşfet'te bir görsele tıklandı: inmişse hemen kullan, inmemişse önce sor.</summary>
        void Pick(WebItem w, Tile t)
        {
            Item have = Owned(w);
            string file = have == null ? OnDisk(w) : null;
            if (file != null)
            {
                have = cfg.Add(file);
                have.Ad = w.Title;
                have.Kaynak = w.Page;
            }
            if (have != null) { Use(have); return; }
            if (downloading.ContainsKey(w.Page)) return;
            Ask(T("Bu arka plan indirilsin mi?"), F("{0}. İnince arka planın olur.", Describe(w)), t.Picture.Background, delegate { Fetch(w); });
        }

        // Sekme değişince kutular yeniden kurulur; ilerleme o an ekranda olan kutuya yazılır
        void Progress(WebItem w, string text, double part)
        {
            foreach (Tile t in tiles)
            {
                if (t.Web == null || t.Web.Page != w.Page) continue;
                t.Sub.Text = text;
                t.Fill.Width = part * Math.Max(0, t.Picture.ActualWidth - 6);
            }
        }

        async void Fetch(WebItem w)
        {
            if (downloading.ContainsKey(w.Page)) return;
            downloading[w.Page] = w;
            string target = monitor; // indirme sürerken başka ekran seçilirse karışmasın
            Progress(w, T("İndiriliyor"), 0);
            try
            {
                string path = await Discover.Download(w, delegate(double p) { Progress(w, F("İndiriliyor, %{0}", (int)(p * 100)), p); }, CancellationToken.None);
                Item item = cfg.Add(path);
                item.Ad = w.Title;
                item.Kaynak = w.Page;
                byte[] cover = await Discover.ThumbBytes(w, CancellationToken.None);
                if (cover != null)
                {
                    string dir = Path.Combine(Config.Downloads, "kapak");
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(Path.Combine(dir, item.Id + ".jpg"), cover);
                }
                if (target != null) cfg.Ekranlar[target] = item.Id;
                Save();
                DrawMap();
            }
            catch (Exception e)
            {
                if (!(e is HttpRequestException) && !(e is OperationCanceledException)) Link.Log(e);
                Note(F("\"{0}\" indirilemedi. İnternet bağlantını kontrol edip yeniden dene.", T(w.Title)));
            }
            finally
            {
                downloading.Remove(w.Page);
                Progress(w, "", 0);
                if (Get<RadioButton>("TabDiscover").IsChecked == true) MarkTiles(); else RefreshTab();
                if (downloading.Count == 0) DownloadsDone();
            }
        }

        // ---------------- Küçük resimler ----------------

        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, [In] ref Guid iid, out IShellItemImageFactory item);

        async void Cover(Item item, Action<BitmapSource> done)
        {
            BitmapSource b;
            if (item.Tur == "tema") { done(ThemeCover(item.Yol)); return; }
            if (!covers.TryGetValue(item.Id, out b))
            {
                string saved = Path.Combine(Config.Downloads, "kapak", item.Id + ".jpg"), full = item.TamYol;
                b = await Task.Run(delegate
                {
                    try { return File.Exists(saved) ? Discover.ToImage(File.ReadAllBytes(saved)) : ShellThumb(full); }
                    catch (Exception) { return null; }
                });
                if (b == null) return;
                covers[item.Id] = b;
            }
            done(b);
        }

        static BitmapSource ShellThumb(string path)
        {
            Guid iid = typeof(IShellItemImageFactory).GUID;
            IShellItemImageFactory f;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f) != 0) return null;
            IntPtr h;
            int hr = f.GetImage(new SIZE { W = 480, H = 480 }, 1, out h);
            Marshal.ReleaseComObject(f);
            if (hr != 0) return null;
            try
            {
                BitmapSource b = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                b.Freeze();
                return b;
            }
            finally { Native.DeleteObject(h); }
        }
    }
}
