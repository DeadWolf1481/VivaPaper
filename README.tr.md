# VivaPaper

Windows için ücretsiz, hafif, hareketli duvar kağıdı programı. Oyun açılınca kendiliğinden durur.

[English](README.md)

![VivaPaper penceresi](ekran.png)

## İndir

1. [Son sürümün sayfasından](https://github.com/DeadWolf1481/VivaPaper/releases/latest) `VivaPaper.exe` dosyasını indir.
2. Çift tıkla. Kurulum yok, yönetici izni istemez.

**"Windows kişisel bilgisayarınızı korudu" uyarısı çıkarsa:** program henüz dijital olarak imzalı değil, Windows bu yüzden tanımadığını söylüyor. Buradan indirdiysen **Ek bilgi**, sonra **Yine de çalıştır**'a bas. Başka sitelerden indirme. Windows 11'de **Akıllı Uygulama Denetimi** açıksa imzasız program hiç açılmayabilir.

Windows 10 ve 11, 64 bit içindir. Şimdiye kadar yalnızca Windows 11'de denendi.

## Neler var

- **Resimler:** Popüler, oyunlar, anime, arabalar, filmler, doğa ve daha fazlası, 90'dan çok kategori. Beğendiğine tıkla, "Evet" dersen iner ve arka plan olur.
- **Hareketli videolar:** Kategorilere ayrılmış. Tıklayınca MotionBGs tarayıcında açılır. Videoyu oradan indirince VivaPaper fark eder ve arka plan yapar.
- **Temalar:** Ekran kartında canlı çizilen 9 özgün tema. İndirme gerektirmez.
- **Kendi dosyaların:** Fotoğraf, GIF ya da videoyu pencereye sürükle.
- **Bilgisayarı yormaz:** Video ekranından çok büyükse ya da Akıcılık 30 karedeyken 60 kareyse VivaPaper bir kez daha hafif bir kopya hazırlar ve onu oynatır. Senin dosyana dokunmaz.
- **İndirilenler:** İnen her şey tek yerde. Oradan yeniden seçebilir ya da silebilirsin.
- Her ekrana ayrı arka plan. Fotoğraf, GIF ve videolara kar, yağmur ya da kor ekleme, yoğunluğunu ayarlama. Fotoğraflar ayrıca süzülebilir ya da fareyi izleyebilir.
- İngilizce açılır, dili sağ alttan Türkçe yapabilirsin.

## Kaldırma

Saatin yanındaki simgeye sağ tıkla, **Çıkış**'ı seç, `VivaPaper.exe`'yi sil. "Windows açılınca başlat" açıksa önce onu kapat. Ayarlar ve indirilenler `%LOCALAPPDATA%\VivaPaper` klasöründedir, onu da silebilirsin.

`VivaPaper.exe`'nin yanına içinde `{}` yazan bir `ayarlar.json` koyarsan her şey o klasörde kalır, USB bellekte taşıyabilirsin.

## Gizlilik

Üyelik, reklam ve kullanım takibi yok. Program yalnızca iki yere bağlanır: **Resimler** bölümünde wallhaven.cc (arama kelimen gider, görseller gelir) ve pencereyi açınca yeni sürüm var mı diye GitHub. Bu kontrolü sağdaki ayarlardan kapatabilirsin.

## Görsellerin sahibi

Bu depoda ve programın içinde başkasına ait görsel yoktur. Wallhaven ve MotionBGs'teki görseller sahiplerine aittir ve kişisel kullanım içindir, yeniden dağıtma. VivaPaper'ın bu sitelerle, Wallpaper Engine ile ve adı geçen oyun ve animelerle bağlantısı yoktur.

## Kaynaktan derleme

Ek kurulum gerekmez, Windows'un içindeki derleyici kullanılır:

```powershell
powershell -ExecutionPolicy Bypass -File kaynak\derle.ps1
```

Yeni dil eklemek için `kaynak\Lang.cs` dosyasına bak.

## Lisans

[MIT](LICENSE)
