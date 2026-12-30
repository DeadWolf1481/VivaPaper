using System.Collections.Generic;

namespace VivaPaper
{
    /// <summary>
    /// Yazılar kodda Türkçe durur, başka dilde karşılığı buradan bulunur.
    /// Yeni dil eklemek için: bir sözlük daha yaz, All ve Tables'a ekle.
    /// </summary>
    public static class Lang
    {
        public static readonly string[] All = { "en", "English", "tr", "Türkçe" };

        static readonly Dictionary<string, string> en = new Dictionary<string, string>
        {
            // Sekmeler ve üst bölüm
            { "Kitaplığım", "Library" }, { "Keşfet", "Discover" }, { "İndirilenler", "Downloads" }, { "Dosya ekle", "Add file" },
            { "Resimler", "Images" }, { "Hareketli videolar", "Live videos" }, { "Temalar", "Themes" },
            { "Arka plan ara", "Search wallpapers" }, { "Ara: gojo, bmw, dark, dragon", "Search: gojo, bmw, dark, dragon" },
            { "Kategoriye tıkla, MotionBGs tarayıcında açılsın. Beğendiğini orada indir, VivaPaper inen videoyu kendiliğinden arka plan yapar. Bu pencere açık kalsın.",
              "Click a category to open MotionBGs in your browser. Download one you like there and VivaPaper sets it as your wallpaper by itself. Keep this window open." },
            { "\"HD Wallpaper\" sürümü çoğu ekrana yeter ve daha az RAM harcar. İnen dosya .mp4 olmalı, .exe inerse açma.",
              "The \"HD Wallpaper\" version is enough for most screens and uses less RAM. The file should be an .mp4. If you get an .exe, don't open it." },
            { "Daha fazla göster", "Show more" }, { "Kitaplığa ekle", "Add to library" }, { "Klasörü aç", "Open folder" },
            { "Bırak, arka plan olsun", "Drop it to set it as wallpaper" }, { "Fotoğraf, GIF ya da video", "Photo, GIF or video" },

            // Sağdaki ayarlar
            { "Oyun açılınca dur", "Pause while gaming" }, { "Masaüstü görünmüyorsa dur", "Pause when desktop is hidden" },
            { "Pildeyken dur", "Pause on battery" }, { "Windows açılınca başlat", "Start with Windows" },
            { "Akıcılık", "Smoothness" }, { "30 kare, hafif", "30 fps, light" }, { "60 kare", "60 fps" },
            { "Ekran {0}", "Screen {0}" }, { "Ekran {0}, {1}×{2}", "Screen {0}, {1}×{2}" },
            { "Soldan bir arka plan seç, bu ekranda hemen oynamaya başlasın.", "Pick a wallpaper on the left and it starts playing on this screen." },
            { "Kaynak: {0}", "Source: {0}" },
            { "Yerleşim", "Scaling" }, { "Doldur", "Fill" }, { "Sığdır", "Fit" }, { "Ger", "Stretch" },
            { "Ses", "Volume" }, { "Hız", "Speed" }, { "%{0}", "{0}%" }, { "Kapalı", "Off" }, { "Açık", "On" },
            { "Renk tonu", "Hue" }, { "Asıl renkler", "Original colors" }, { "Fareyle derinlik", "Mouse depth" },
            { "Hareket", "Motion" }, { "Yok", "None" }, { "Süzül", "Drift" }, { "Fareyi izle", "Follow mouse" },
            { "Efekt", "Effect" }, { "Yoğunluk", "Intensity" }, { "Yağmur yoğunluğu", "Rain intensity" }, { "Kar", "Snow" }, { "Yağmur", "Rain" }, { "Kor", "Embers" },
            { "Bu ekrandan kaldır", "Remove from this screen" },

            { "Video ekranından büyük, hafif kopyası hazırlanıyor: %{0}", "This video is larger than your screen. Making a light copy: {0}%" },

            // Yeni sürüm haberi
            { "Yeni sürüm çıkınca haber ver", "Tell me about new versions" }, { "Sürüm {0}", "Version {0}" }, { "İndir", "Download" }, { "Sonra", "Later" },
            { "VivaPaper {0} çıktı. Sende {1} var.", "VivaPaper {0} is out. You have {1}." },
            { "Sayfa tarayıcıda açıldı. VivaPaper.exe'yi indirip aç, eskisi kendiliğinden kapanır.", "Opened in your browser. Download VivaPaper.exe and open it. The old one closes by itself." },
            { "Sayfa tarayıcıda açıldı. VivaPaper.exe'yi indir. Sonra saatin yanındaki simgeden Çıkış'ı seç, dosyayı eskisinin yerine koy ve aç.",
              "Opened in your browser. Download VivaPaper.exe. Then choose Quit from the icon next to the clock, put the new file in place of the old one and open it." },

            // Durum
            { "Hareketli arka plan yok", "No live wallpaper" }, { "Hazırlanıyor", "Preparing" }, { "Oynuyor", "Playing" }, { "Duraklatıldı", "Paused" },
            { "Ekran kilitli, duruyor", "Paused, screen is locked" }, { "Oyun ya da tam ekran açık, duruyor", "Paused, a game or full-screen app is open" },
            { "Pilde, duruyor", "Paused, on battery" }, { "Masaüstü görünmüyor, duruyor", "Paused, desktop is hidden" },
            { "Dosya bulunamadı. Taşınmış ya da silinmiş olabilir.", "File not found. It may have been moved or deleted." },
            { "Bu dosya açılamadı.", "This file couldn't be opened." }, { "Tema bu ekran kartında çizilemedi.", "This theme couldn't be drawn on this graphics card." },
            { "Windows bu video biçimini oynatamıyor. MP4 (H.264) sürümünü dene.", "Windows can't play this video format. Try an MP4 (H.264) version." },
            { "Video açılamadı.", "The video couldn't be opened." },

            // Kitaplık
            { "Kopyalanmaz, yerinde kalır", "Stays where it is, not copied" }, { "Tıkla ya da sürükle", "Click or drop" },
            { "Tema", "Theme" }, { "Video", "Video" }, { "GIF", "GIF" }, { "Fotoğraf", "Photo" }, { "Kaldır", "Remove" },
            { "Kitaplıktan kaldırır", "Removes it from the library" }, { "Kitaplıktan kaldırır, dosyan silinmez", "Removes it from the library, your file is kept" },
            { "\"{0}\" kitaplıktan kaldırıldı. Keşfet'ten yeniden seçebilirsin.", "\"{0}\" was removed from the library. You can pick it again in Discover." },
            { "\"{0}\" kitaplıktan kaldırıldı. Dosya yerinde duruyor.", "\"{0}\" was removed from the library. The file is still there." },
            { "Bu bilgisayardaki Wallpaper Engine'de eklenebilecek {0} video arka plan var.", "Video wallpapers you can add from Wallpaper Engine on this PC: {0}" },
            { "{0} video eklendi.", "Videos added: {0}." },
            { "Sahne ve web türündeki {0} arka plan eklenemedi, onlar yalnızca Wallpaper Engine'in içinde çalışır.", "Scene and web wallpapers only run inside Wallpaper Engine, so these were skipped: {0}." },
            { "Fotoğraf ya da video seç", "Choose photos or videos" }, { "Fotoğraf ve video", "Photos and videos" },
            { "{0} dosya eklenmedi. Fotoğraf (JPG, PNG, WebP, GIF) ve video (MP4, WebM, MKV, MOV, AVI, WMV) ekleyebilirsin.", "Files not added: {0}. You can add photos (JPG, PNG, WebP, GIF) and videos (MP4, WebM, MKV, MOV, AVI, WMV)." },
            { "Ayarlar kaydedilemedi. Diskte yer olduğundan emin ol.", "Settings couldn't be saved. Make sure the disk has free space." },

            // İndirme
            { "Bu arka plan indirilsin mi?", "Download this wallpaper?" }, { "{0}. İnince arka planın olur.", "{0}. It becomes your wallpaper once downloaded." },
            { "Evet", "Yes" }, { "Hayır", "No" },
            { "İndiriliyor", "Downloading" }, { "İndiriliyor, %{0}", "Downloading, {0}%" }, { "İndirildi", "Downloaded" },
            { "\"{0}\" indirilemedi. İnternet bağlantını kontrol edip yeniden dene.", "\"{0}\" couldn't be downloaded. Check your connection and try again." },
            { "{0} dosya, {1} MB", "Files: {0}, {1} MB" }, { "Sil", "Delete" }, { "Dosyayı Geri Dönüşüm Kutusu'na atar", "Moves the file to the Recycle Bin" },
            { "Bu dosya silinsin mi?", "Delete this file?" },
            { "\"{0}\" Geri Dönüşüm Kutusu'na gider, kitaplıktan da kalkar.", "\"{0}\" goes to the Recycle Bin and leaves the library too." },
            { "\"{0}\" Geri Dönüşüm Kutusu'na atıldı.", "\"{0}\" was moved to the Recycle Bin." },
            { "\"{0}\" silinemedi. Başka bir program kullanıyor olabilir.", "\"{0}\" couldn't be deleted. Another program may be using it." },
            { "Henüz bir şey indirmedin", "Nothing downloaded yet" }, { "Keşfet'ten indirdiklerin burada durur.", "What you download in Discover shows up here." },
            { "Keşfet'i aç", "Open Discover" },

            // Keşfet
            { "Canlı çizilir, indirme yok", "Drawn live, no download" }, { "MotionBGs'te aç", "Open on MotionBGs" }, { "Tıkla, indirmeden önce sorulur", "Click it, you'll be asked before it downloads" },
            { "Aranıyor", "Searching" }, { "Kaynak şu an yoğun", "The source is busy" }, { "{0} saniye sonra kendiliğinden devam edecek.", "It will continue by itself in {0} seconds." },
            { "Sonuç çıkmadı", "No results" }, { "Başka bir kelime dene. İngilizce aramalar daha çok sonuç verir.", "Try another word." },
            { "Arka planlar yüklenemedi", "Couldn't load wallpapers" }, { "İnternet bağlantını kontrol et ya da biraz sonra yeniden dene.", "Check your connection or try again in a moment." },
            { "Yeniden dene", "Try again" }, { "Devamı yüklenemedi. Biraz sonra yeniden dene.", "Couldn't load more. Try again in a moment." },
            { "Windows'un İndirilenler klasörü izlenemiyor. İnen videoyu bu pencereye sürükle.", "The Windows Downloads folder can't be watched. Drag the downloaded video into this window." },
            { "Tarayıcıda açıldı. Videoyu indir, inince kendiliğinden arka plan olacak.", "Opened in your browser. Download the video and it becomes your wallpaper by itself." },
            { "\"{0}\" arka plan oldu. Kopyası burada, tarayıcının indirdiği dosyayı silebilirsin.", "\"{0}\" is now your wallpaper. It's copied here, so you can delete the file your browser saved." },
            { "\"{0}\" alınamadı. Dosyayı bu pencereye sürükleyerek ekleyebilirsin.", "\"{0}\" couldn't be added. You can drag the file into this window instead." },
            { "Popüler", "Popular" }, { "Oyunlar", "Games" }, { "Arabalar", "Cars" }, { "Uzay", "Space" }, { "Sade", "Minimal" },
            { "Samuray", "Samurai" }, { "Futbol", "Football" }, { "Fantastik", "Fantasy" }, { "Hareketli arka plan", "Live wallpaper" },
            { "En iyiler", "Best of" }, { "Film ve kahramanlar", "Movies & heroes" }, { "Doğa ve uzay", "Nature & space" }, { "Tarz", "Style" },
            { "Spor arabalar", "Sports cars" }, { "Motosiklet", "Motorcycles" }, { "Yüzüklerin Efendisi", "Lord of the Rings" }, { "Galaksi", "Galaxy" }, { "Dağlar", "Mountains" },
            { "Orman", "Forest" }, { "Deniz", "Sea" }, { "Gün batımı", "Sunset" }, { "Şehir", "City" }, { "Gece şehri", "Night city" }, { "Karanlık", "Dark" }, { "Soyut", "Abstract" },
            { "Ejderha", "Dragons" }, { "Öne çıkanlar", "Featured" }, { "Bütün oyunlar", "All games" }, { "Bütün animeler", "All anime" }, { "Bütün arabalar", "All cars" },
            { "Anime manzaraları", "Anime scenery" }, { "Süper kahramanlar", "Superheroes" }, { "Korku", "Horror" }, { "Doğa", "Nature" }, { "Gece", "Night" }, { "Japonya", "Japan" },
            { "Kuru kafa", "Skulls" }, { "Teknoloji", "Technology" }, { "Kedi", "Cats" },

            // Temalar
            { "Neon Ufuk", "Neon Horizon" }, { "Kara Delik", "Black Hole" }, { "Torii'de Gün Batımı", "Torii Sunset" }, { "Siber Şehir", "Cyber City" },
            { "Kuzey Işıkları", "Northern Lights" }, { "Ateşböcekleri", "Fireflies" }, { "Halkalı Gezegen", "Ringed Planet" }, { "Yağmurlu Cam", "Rainy Window" },
            { "Akışkan Renkler", "Liquid Colors" },

            // Saatin yanındaki simge
            { "Aç", "Open" }, { "Devam et", "Resume" }, { "Duraklat", "Pause" }, { "Çıkış", "Quit" },
            { "Arka plan oynamaya devam ediyor", "Your wallpaper keeps playing" },
            { "Kapatmak için saatin yanındaki VivaPaper simgesine sağ tıkla.", "To close it, right-click the VivaPaper icon next to the clock." },
        };

        static readonly Dictionary<string, Dictionary<string, string>> tables = new Dictionary<string, Dictionary<string, string>> { { "en", en } };

        public static string Now = "en";

        /// <summary>Seçim yapılmadıysa İngilizce açılır.</summary>
        public static void Set(string chosen) { Now = chosen == "tr" || tables.ContainsKey(chosen) ? chosen : "en"; }

        public static string T(string turkish)
        {
            Dictionary<string, string> table;
            string s;
            return turkish != null && tables.TryGetValue(Now, out table) && table.TryGetValue(turkish, out s) ? s : turkish;
        }

        public static string F(string turkish, params object[] values) { return string.Format(T(turkish), values); }
    }
}
