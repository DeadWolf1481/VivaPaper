using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace VivaPaper
{
    // ---- Media Foundation okuma/yazma arayüzleri (kullanılmayanlar yalnızca sırayı korumak için) ----

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaType
    {
        void a1(); void a2(); void a3(); void a4();
        [PreserveSig] int GetUINT32([In] ref Guid key, out uint v);
        [PreserveSig] int GetUINT64([In] ref Guid key, out ulong v);
        void a7();
        [PreserveSig] int GetGUID([In] ref Guid key, out Guid v);
        void a9(); void a10(); void a11(); void a12();
        [PreserveSig] int GetBlob([In] ref Guid key, IntPtr buffer, uint size, out uint got);
        void a14(); void a15(); void a16(); void a17(); void a18();
        void SetUINT32([In] ref Guid key, uint v);
        void SetUINT64([In] ref Guid key, ulong v);
        void a21();
        void SetGUID([In] ref Guid key, [In] ref Guid v);
    }

    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSourceReader
    {
        void a1();
        void SetStreamSelection(uint stream, int on);
        [PreserveSig] int GetNativeMediaType(uint stream, uint index, out IMFMediaType t);
        void GetCurrentMediaType(uint stream, out IMFMediaType t);
        void SetCurrentMediaType(uint stream, IntPtr reserved, IMFMediaType t);
        void SetCurrentPosition([In] ref Guid format, IntPtr variant);
        void ReadSample(uint stream, uint control, out uint actual, out uint flags, out long time, out IntPtr sample);
        void a8(); void a9();
        [PreserveSig] int GetPresentationAttribute(uint stream, [In] ref Guid key, IntPtr variant);
    }

    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSinkWriter
    {
        void AddStream(IMFMediaType t, out uint stream);
        void SetInputMediaType(uint stream, IMFMediaType t, IMFAttributes encoder);
        void BeginWriting();
        void WriteSample(uint stream, IntPtr sample);
        void a5(); void a6(); void a7(); void a8();
        void Finish();
    }

    [ComImport, Guid("10EC4D5B-975A-4689-B9E4-D0AAC30FE333"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ID3D11VideoDevice
    {
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11();
        [PreserveSig] int GetVideoDecoderConfigCount([In] ref DecoderDesc d, out uint n);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DecoderDesc { public Guid Profile; public uint Width, Height; public int Format; }

    /// <summary>
    /// Ekrandan çok büyük videolar boşuna yorar; H.264'te 4096 pikselden genişini ekran kartları hiç çözemez, iş işlemciye kalır.
    /// Böyle videoların ekran boyutunda bir kopyası bir kez hazırlanır ve o oynar. Asıl dosyaya dokunulmaz.
    /// Kopyayı ayrı ve düşük öncelikli bir işlem yapar ("--hafiflet"); bitince belleğiyle birlikte gider.
    /// </summary>
    public static class Light
    {
        public class Plan
        {
            public string Source, Copy;  // Copy: kopyanın duracağı yer
            public int Width, Height;
            public int Every = 1;        // kaç karede bir alınsın: 60 karelik video "30 kare, hafif" ayarında 2
            public bool Must;            // ekran kartı aslını çözemiyor, kopya bitmeden oynatma
        }

        class Info { public int Width, Height; public uint Codec, Transfer, Rotation; public double Fps, Seconds, Bitrate; public bool Aac, Sound; }

        const uint AnyStream = 0xFFFFFFFE, Video = 0xFFFFFFFC, Audio = 0xFFFFFFFD, Source = 0xFFFFFFFF, All = 0xFFFFFFFE;
        const uint H264 = 0x34363248;

        static Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
        static Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
        static Guid PixelRatio = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), Bitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
        static Guid Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036");
        static Guid TransferKey = new Guid("5fb0fce9-be5c-4935-a811-ec838f8eed93"), RotationKey = new Guid("c380465d-2271-428c-9b83-ecea3b4a85c1");
        static Guid DurationKey = new Guid("6c990d33-bb8e-477a-8598-0d5d96fcd88a");
        static Guid GpuKey = new Guid("ec822da2-e1e9-4b29-a0d8-563c719f5269"), HardwareKey = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");
        static Guid ScaleKey = new Guid("0f81da2c-b537-4672-a8b2-a681b17307a3");

        [DllImport("mfplat.dll", PreserveSig = false)] static extern void MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll", PreserveSig = false)] internal static extern void MFCreateAttributes(out IMFAttributes a, uint n);
        [DllImport("mfplat.dll", PreserveSig = false)] internal static extern void MFCreateMediaType(out IMFMediaType t);
        [DllImport("mfplat.dll", PreserveSig = false)] internal static extern void MFCreateDXGIDeviceManager(out uint token, out IMFDXGIDeviceManager m);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, PreserveSig = false)] internal static extern void MFCreateSourceReaderFromURL(string url, IMFAttributes a, out IMFSourceReader r);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void MFCreateSinkWriterFromURL(string url, IntPtr stream, IMFAttributes a, out IMFSinkWriter w);
        [DllImport("d3d11.dll")]
        static extern int D3D11CreateDevice(IntPtr adapter, int driver, IntPtr sw, uint flags, IntPtr levels, uint n, uint sdk,
            [MarshalAs(UnmanagedType.IUnknown)] out object device, IntPtr level, IntPtr context);

        static string Folder { get { return Path.Combine(Config.Folder, "Hafif"); } }

        // ---------------- Karar ----------------

        static readonly Dictionary<string, Plan> known = new Dictionary<string, Plan>();

        /// <summary>Bu video için hafif kopya gerekiyorsa planı, gerekmiyorsa null.</summary>
        public static Plan For(Item item, List<MonitorInfo> monitors, string screen, int fps)
        {
            string path = item.TamYol;
            var file = new FileInfo(path);
            string screens = "";
            foreach (MonitorInfo m in monitors) screens += m.Bounds.Width + "x" + m.Bounds.Height + " ";
            string key = path + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks + "|" + screens + (item.Ses > 0) + fps + screen;
            Plan p;
            if (known.TryGetValue(key, out p)) return p;
            try { p = Decide(path, file, monitors, item.Ses > 0, screen, fps); }
            catch (Exception e) { if (!(e is COMException || e is IOException || e is UnauthorizedAccessException)) Link.Log(e); p = null; }
            return known[key] = p;
        }

        static Plan Decide(string path, FileInfo file, List<MonitorInfo> monitors, bool wantsSound, string screen, int fps)
        {
            Info v = Look(path);
            if (v.Width < 2 || v.Height < 2 || v.Rotation != 0 || v.Transfer >= 15) return null; // dönük ve HDR videolar olduğu gibi oynar
            if (wantsSound && v.Sound && !v.Aac) return null; // sesi kopyaya taşınamıyor
            double k = 0;
            foreach (MonitorInfo m in monitors) k = Math.Max(k, Math.Max((double)m.Bounds.Width / v.Width, (double)m.Bounds.Height / v.Height));
            k = Math.Min(1, k);
            bool must = !GpuCan(v, screen);
            // İşlemcinin de ekran kartının da işi kare sayısıyla birlikte artar
            int every = fps < 60 && v.Fps > 45 ? Math.Max(1, (int)Math.Round(v.Fps / 30)) : 1;
            // Kart çözebiliyorsa kopya ancak ekran en az iki kat küçükse ya da kare azalacaksa, bir de video kısaysa değer
            if (!must && (k * k > .5 && every == 1 || v.Seconds > 180)) return null;
            int w = Even(v.Width * k), h = Even(v.Height * k);
            if (w > 4096 || h > 4096) { double f = 4096.0 / Math.Max(w, h); w = Even(w * f); h = Even(h * f); }
            string name = Hash(path.ToLowerInvariant()) + "-" + Hash(file.Length + "|" + file.LastWriteTimeUtc.Ticks) + "-" + w + "x" + h + (every > 1 ? "-" + every : "") + ".mp4";
            return new Plan { Source = path, Copy = Path.Combine(Folder, name), Width = w, Height = h, Every = every, Must = must };
        }

        static int Even(double x) { return Math.Max(2, (int)Math.Round(x / 2) * 2); }

        static string Hash(string s)
        {
            using (SHA256 h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s)), 0, 6).Replace("-", "").ToLowerInvariant();
        }

        static Info Look(string path)
        {
            Start();
            IMFSourceReader r;
            MFCreateSourceReaderFromURL(path, null, out r);
            try { return Look(r); }
            finally { Marshal.FinalReleaseComObject(r); }
        }

        static Info Look(IMFSourceReader r)
        {
            var v = new Info();
            IMFMediaType t;
            Marshal.ThrowExceptionForHR(r.GetNativeMediaType(Video, 0, out t));
            ulong size, rate;
            uint bits;
            Guid sub;
            if (t.GetUINT64(ref FrameSize, out size) == 0) { v.Width = (int)(size >> 32); v.Height = (int)(uint)size; }
            if (t.GetUINT64(ref FrameRate, out rate) == 0 && (uint)rate != 0) v.Fps = (double)(rate >> 32) / (uint)rate;
            if (t.GetUINT32(ref Bitrate, out bits) == 0) v.Bitrate = bits;
            if (t.GetGUID(ref Subtype, out sub) == 0) v.Codec = BitConverter.ToUInt32(sub.ToByteArray(), 0);
            t.GetUINT32(ref TransferKey, out v.Transfer);
            t.GetUINT32(ref RotationKey, out v.Rotation);
            Marshal.FinalReleaseComObject(t);
            if (r.GetNativeMediaType(Audio, 0, out t) == 0)
            {
                v.Sound = true;
                v.Aac = t.GetGUID(ref Subtype, out sub) == 0 && BitConverter.ToUInt32(sub.ToByteArray(), 0) == 0x1610;
                Marshal.FinalReleaseComObject(t);
            }
            IntPtr var = Marshal.AllocCoTaskMem(24);
            try
            {
                for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(var, i, 0);
                if (r.GetPresentationAttribute(Source, ref DurationKey, var) == 0) v.Seconds = Marshal.ReadInt64(var, 8) / 1e7;
            }
            finally { Marshal.FreeCoTaskMem(var); }
            return v;
        }

        /// <summary>Ekranın bağlı olduğu kart bu videoyu çözebiliyor mu?</summary>
        static bool GpuCan(Info v, string screen)
        {
            if (v.Codec == H264 && v.Width <= 4096 && v.Height <= 2304) return true; // bunu her kart çözer, boşuna aygıt açma
            string profile;
            switch (v.Codec)
            {
                case H264: profile = "1b81be68-a0c7-11d3-b984-00c04f2e73c5"; break;
                case 0x43564548: case 0x31435648: profile = "5b11d51b-2f4c-4452-bcc3-09f2a1160cc0"; break; // HEVC, HVC1
                case 0x30395056: profile = "463707f8-a1d0-4585-876d-83aa6d60b89e"; break; // VP90
                case 0x31305641: profile = "b8be4ccb-cf53-46ba-8d59-d6b8a6da5d2a"; break; // AV01
                default: return true; // eski biçimler küçüktür, işlemciyi yormaz
            }
            object device;
            IntPtr card = Com.AdapterOf(screen);
            int made = D3D11CreateDevice(card, card == IntPtr.Zero ? 1 : 0, IntPtr.Zero, 0x800, IntPtr.Zero, 0, 7, out device, IntPtr.Zero, IntPtr.Zero);
            Com.Free(ref card);
            if (made < 0) return true;
            try
            {
                var d = device as ID3D11VideoDevice;
                if (d == null) return true;
                var desc = new DecoderDesc { Profile = new Guid(profile), Width = (uint)v.Width, Height = (uint)v.Height, Format = 103 };
                uint n;
                return d.GetVideoDecoderConfigCount(ref desc, out n) == 0 && n > 0;
            }
            finally { Marshal.FinalReleaseComObject(device); }
        }

        static bool started;
        internal static void Start() { if (!started) { MFStartup(0x00020070, 0); started = true; } }

        // ---------------- Kopyayı yaptıran taraf (arka plan işlemi) ----------------

        static Process job;
        static string jobCopy;
        static volatile int percent;

        public static bool Has(Plan p) { return File.Exists(p.Copy); }
        /// <summary>Bir kez denenip olmadıysa her açılışta yeniden denenmez.</summary>
        public static bool Failed(Plan p) { return failed.Contains(p.Copy) || File.Exists(p.Copy + ".olmadi"); }
        static readonly HashSet<string> failed = new HashSet<string>();
        public static int Percent(Plan p) { return job != null && jobCopy == p.Copy ? percent : 0; }

        /// <summary>İş yoksa başlatır; başka bir kopya yapılıyorsa sırası gelince yeniden çağrılır.</summary>
        public static void Make(Plan p)
        {
            if (job != null) return;
            Directory.CreateDirectory(Folder);
            percent = 0;
            jobCopy = p.Copy;
            var start = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,
                "--hafiflet " + Process.GetCurrentProcess().Id + " " + p.Width + " " + p.Height + " " + p.Every + " \"" + p.Copy + "\" \"" + p.Source + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            job = Process.Start(start);
            job.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { int n; if (e.Data != null && int.TryParse(e.Data, out n)) percent = n; };
            job.BeginOutputReadLine();
        }

        /// <summary>Kopya bittiyse ya da olmadıysa true döner; ekranlar yeniden yüklenir.</summary>
        public static bool Finished()
        {
            if (job == null || !job.HasExited) return false;
            if (!File.Exists(jobCopy))
            {
                failed.Add(jobCopy);
                try { File.WriteAllText(jobCopy + ".olmadi", ""); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            job.Dispose();
            job = null;
            return true;
        }

        /// <summary>Oyun açılınca ya da program kapanınca yarım bırakılır; sonra baştan yapılır.</summary>
        public static void Stop()
        {
            if (job == null) return;
            try { job.Kill(); job.WaitForExit(2000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            job.Dispose();
            job = null;
        }

        /// <summary>Kitaplıktan kaldırılan videoların kopyaları ve yarım kalanlar silinir.</summary>
        public static void Sweep(Config cfg)
        {
            if (!Directory.Exists(Folder)) return;
            var keep = new HashSet<string>();
            foreach (Item i in cfg.Kitaplik) if (i.Tur == "video") keep.Add(Hash(i.TamYol.ToLowerInvariant()));
            foreach (string f in Directory.GetFiles(Folder))
            {
                string name = Path.GetFileName(f);
                bool half = name.EndsWith(".yarim.mp4") && (job == null || !f.StartsWith(jobCopy)) && File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddMinutes(-2);
                bool retry = name.EndsWith(".olmadi") && File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-7); // sürücü güncellenmiş olabilir
                if (!half && !retry && name.IndexOf('-') == 12 && keep.Contains(name.Substring(0, 12))) continue;
                try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        // ---------------- Kopyayı yapan taraf (ayrı işlem) ----------------

        /// <summary>--hafiflet üst-işlem genişlik yükseklik kaç-karede-bir kopya asıl</summary>
        public static int Run(string[] a)
        {
            string copy = a[5], half = copy + ".yarim.mp4";
            try
            {
                using (Process me = Process.GetCurrentProcess())
                {
                    // Bilgisayar başka işle uğraşıyorsa hep o öne geçsin, çekirdeklerin yarısı da hep boş kalsın
                    me.PriorityClass = ProcessPriorityClass.Idle;
                    int cores = Math.Max(1, Environment.ProcessorCount / 2);
                    if (cores < 63) me.ProcessorAffinity = (IntPtr)((1L << cores) - 1);
                }
                Process parent = Process.GetProcessById(int.Parse(a[1]));
                new Thread(delegate() { parent.WaitForExit(); Environment.Exit(3); }) { IsBackground = true }.Start();
                Start();
                int w = int.Parse(a[2]), h = int.Parse(a[3]), every = int.Parse(a[4]);
                try { Convert(a[6], half, w, h, every, true); }
                catch (COMException e)
                {
                    Link.Log(e); // ekran kartı yapamadı, işlemciyle dene
                    Convert(a[6], half, w, h, every, false);
                }
                if (File.Exists(copy)) File.Delete(copy);
                File.Move(half, copy);
                return 0;
            }
            catch (Exception e)
            {
                Link.Log(e);
                try { File.Delete(half); } catch (IOException) { }
                return 1;
            }
        }

        delegate int SetTime(IntPtr sample, long t);

        static void Convert(string from, string to, int w, int h, int every, bool useGpu)
        {
            IMFAttributes open, save;
            MFCreateAttributes(out open, 3);
            MFCreateAttributes(out save, 2);
            open.SetUINT32(ref ScaleKey, 1);
            object device = null;
            if (useGpu)
            {
                IMFDXGIDeviceManager gpu;
                uint token;
                Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20 | 0x800, IntPtr.Zero, 0, 7, out device, IntPtr.Zero, IntPtr.Zero));
                ((ID3D10Multithread)device).SetMultithreadProtected(1);
                MFCreateDXGIDeviceManager(out token, out gpu);
                gpu.ResetDevice(device, token);
                foreach (IMFAttributes x in new[] { open, save }) { x.SetUnknown(ref GpuKey, gpu); x.SetUINT32(ref HardwareKey, 1); }
            }
            IMFSourceReader reader;
            IMFSinkWriter writer;
            MFCreateSourceReaderFromURL(from, open, out reader);
            Info v = Look(reader);
            double fps = (v.Fps > 0 ? v.Fps : 30) / every;
            // Küçülen görüntü aslından çok yer istemez; H.264'ten verimli biçimlerde bu sınır uygulanmaz
            double bits = Math.Max(3e6, Math.Min(4e7, w * (double)h * fps * .16));
            if (v.Codec == H264 && v.Bitrate > 1e6) bits = Math.Min(bits, v.Bitrate);

            Guid video = new Guid("73646976-0000-0010-8000-00aa00389b71"), nv12 = new Guid("3231564e-0000-0010-8000-00aa00389b71"), h264 = new Guid("34363248-0000-0010-8000-00aa00389b71");
            ulong size = (ulong)w << 32 | (uint)h, rate = (ulong)Math.Round(fps * 1000) << 32 | 1000;
            IMFMediaType t;
            MFCreateMediaType(out t);
            t.SetGUID(ref Major, ref video);
            t.SetGUID(ref Subtype, ref nv12);
            t.SetUINT64(ref FrameSize, size);
            reader.SetStreamSelection(All, 0);
            reader.SetStreamSelection(Video, 1);
            reader.SetCurrentMediaType(Video, IntPtr.Zero, t);

            MFCreateSinkWriterFromURL(to, IntPtr.Zero, save, out writer);
            MFCreateMediaType(out t);
            t.SetGUID(ref Major, ref video);
            t.SetGUID(ref Subtype, ref h264);
            t.SetUINT64(ref FrameSize, size);
            t.SetUINT64(ref FrameRate, rate);
            t.SetUINT64(ref PixelRatio, 1ul << 32 | 1);
            t.SetUINT32(ref Interlace, 2);
            t.SetUINT32(ref Bitrate, (uint)bits);
            t.SetUINT32(ref Profile, 100);
            uint pictures, sound = uint.MaxValue;
            writer.AddStream(t, out pictures);
            reader.GetCurrentMediaType(Video, out t);
            writer.SetInputMediaType(pictures, t, null);
            if (v.Aac) // ses yeniden sıkıştırılmadan aynen geçer
            {
                reader.SetStreamSelection(Audio, 1);
                reader.GetNativeMediaType(Audio, 0, out t);
                writer.AddStream(t, out sound);
                writer.SetInputMediaType(sound, t, null);
            }
            writer.BeginWriting();
            int left = v.Aac ? 2 : 1, told = -1, picture = 0;
            while (left > 0)
            {
                uint stream, flags;
                long time;
                IntPtr sample;
                reader.ReadSample(AnyStream, 0, out stream, out flags, out time, out sample);
                if ((flags & 1) != 0) throw new COMException("Video okunamadı", unchecked((int)0x80004005));
                if (sample != IntPtr.Zero)
                {
                    bool isVideo = !v.Aac || IsVideo(reader, stream);
                    try
                    {
                        if (!isVideo) writer.WriteSample(sound, sample);
                        else if (picture++ % every == 0)
                        {
                            if (every > 1) Com.Fn<SetTime>(sample, 38)(sample, (long)(1e7 / fps)); // IMFSample.SetSampleDuration: atlanan karenin yerini doldurur
                            writer.WriteSample(pictures, sample);
                        }
                    }
                    finally { Marshal.Release(sample); }
                    int now = v.Seconds > 0 ? (int)Math.Min(99, time / 1e5 / v.Seconds) : 0;
                    if (isVideo && now != told) { told = now; Console.WriteLine(now.ToString(CultureInfo.InvariantCulture)); }
                }
                if ((flags & 2) != 0) left--;
            }
            writer.Finish();
            Marshal.FinalReleaseComObject(writer);
            Marshal.FinalReleaseComObject(reader);
        }

        static readonly Dictionary<uint, bool> streams = new Dictionary<uint, bool>();
        static bool IsVideo(IMFSourceReader r, uint stream)
        {
            bool yes;
            if (streams.TryGetValue(stream, out yes)) return yes;
            IMFMediaType t;
            Guid major;
            r.GetCurrentMediaType(stream, out t);
            t.GetGUID(ref Major, out major);
            Marshal.FinalReleaseComObject(t);
            return streams[stream] = BitConverter.ToUInt32(major.ToByteArray(), 0) == 0x73646976;
        }
    }
}
