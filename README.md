# VivaPaper

Free, lightweight live wallpaper app for Windows. It pauses by itself when you open a game.

[Türkçe](README.tr.md)

![VivaPaper window](screenshot.png)

## Download

1. Get `VivaPaper.exe` from the [latest release](https://github.com/DeadWolf1481/VivaPaper/releases/latest).
2. Double-click it. There is no installer and it doesn't ask for admin rights.

**If you see "Windows protected your PC":** the app isn't digitally signed yet, so Windows says it doesn't recognize it. If you downloaded it from here, click **More info**, then **Run anyway**. Don't download it from other sites. If **Smart App Control** is on in Windows 11, unsigned apps may not open at all.

For 64-bit Windows 10 and 11. So far it has only been tested on Windows 11.

## Features

- **Images:** Popular, games, anime, cars, movies, nature and more, over 90 categories. Click one you like, say "Yes", and it downloads and becomes your wallpaper.
- **Live videos:** Sorted into categories. Click one and MotionBGs opens in your browser. When you download a video there, VivaPaper notices it and sets it as your wallpaper.
- **Themes:** 9 original themes drawn live on your graphics card. Nothing to download.
- **Your own files:** drag a photo, GIF or video into the window.
- **Light on your PC:** if a video is much larger than your screen, or runs at 60 fps while Smoothness is set to 30, VivaPaper makes a lighter copy once and plays that. Your own file is not touched.
- **Downloads:** everything you downloaded in one place, to pick again or delete.
- A different wallpaper on each screen. Add snow, rain or embers to photos, GIFs and videos, and set how heavy they are. Photos can also drift or follow your mouse.
- Opens in English. You can switch to Turkish at the bottom right.

## Uninstall

Right-click the icon next to the clock, choose **Quit** and delete `VivaPaper.exe`. If "Start with Windows" is on, turn it off first. Settings and downloads are in `%LOCALAPPDATA%\VivaPaper`, which you can delete too.

If you put an `ayarlar.json` containing `{}` next to `VivaPaper.exe`, everything stays in that folder, so you can carry it on a USB stick.

## Privacy

No account, ads or usage tracking. The app connects to two places only: wallhaven.cc in the **Images** section (your search word goes out, images come back), and GitHub when you open the window, to see if there is a new version. You can turn that check off in the settings on the right.

## Who owns the wallpapers

This repository and the app contain no one else's artwork. Images on Wallhaven and MotionBGs belong to their owners and are for personal use, so don't redistribute them. VivaPaper isn't affiliated with these sites, Wallpaper Engine, or the games and anime mentioned.

## Build from source

Nothing to install, it uses the compiler that comes with Windows:

```powershell
powershell -ExecutionPolicy Bypass -File kaynak\derle.ps1
```

To add a language, see `kaynak\Lang.cs`.

## License

[MIT](LICENSE)
