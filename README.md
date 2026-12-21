# Totally Real RAM Cleaner

> Cleans 0 MB of RAM. Uses 250. Trust.

![Dancing guys taking over the desktop](docs/preview.gif)

**The #1 RAM cleaner, as recommended by 4,096 dancing guys.**

Is your PC slow? Is your RAM dirty? Did downloading more RAM not work? Good news: this exe has a RAM stick for an icon, and everybody knows a RAM stick icon means legit.

## How it works (science)

1. You open `Ram Cleaner.exe`.
2. It cleans your RAM. There is a progress bar and everything. Very professional.
3. It finds **4,096 dancing guys** living in your memory.
4. It releases them. Onto your desktop. (Okay, 120. Your PC has limits.)
5. Music. On loop. Forever.
6. One guy starts following your mouse. He is yours now.
7. Windows begins to panic: security warnings, red-X errors, Defender screaming about `Trojan:Win32/DancingGuy`. On every monitor you own.
8. After one minute: blue screen. `Stop code: TOO_MANY_DANCING_GUYS`.

## HOW DO I MAKE IT STOP

**Press `Esc`.** Of course.

That is the whole trick. It works any time, from any window, even on the blue screen.

## "bro is this a virus"

No. It is a guy.

| | A real RAM cleaner | This |
|---|---|---|
| Cleans RAM | maybe | no |
| Dancing guys | 0 | 120 |
| Has a RAM icon | yes | yes |
| Touches your files | hopefully not | no |
| Closes with `Esc` | no | of course |

The boring truth, for the worried:

- It touches no files and no settings, and it does not start with Windows.
- It never goes online.
- Every warning is fake. The buttons only close them, and **Show details** snitches on the whole thing.
- The blue screen is a blue window. Nothing crashed. Windows does not even know.
- The "cleaner" cleans nothing. It just looks at your RAM and nods.
- Press `Esc` and it is gone like it never happened.

It does eat about 250 MB of RAM while running. Yes, the RAM cleaner uses RAM. We are aware.

## Reviews

> "my RAM has never been dirtier"
> — a guy

> "who is this man and why is he on both of my monitors"
> — a second guy

> "TOO_MANY_DANCING_GUYS"
> — Windows (it did not say this)

## Download

### One-command install / update

Paste this into **PowerShell** on Windows 10 or 11:

```powershell
& { $ErrorActionPreference='Stop'; $dir="$env:LOCALAPPDATA\TotallyRealRAMCleaner"; New-Item -ItemType Directory -Force -Path $dir | Out-Null; $exe="$dir\Ram.Cleaner.exe"; Invoke-WebRequest -UseBasicParsing 'https://github.com/AlbertinoTheCoder/Totally-Real-RAM-Cleaner/releases/latest/download/Ram.Cleaner.exe' -OutFile "$exe.tmp"; Move-Item "$exe.tmp" $exe -Force; $s=(New-Object -ComObject WScript.Shell).CreateShortcut("$([Environment]::GetFolderPath('Desktop'))\Totally Real RAM Cleaner.lnk"); $s.TargetPath=$exe; $s.WorkingDirectory=$dir; $s.IconLocation="$exe,0"; $s.Save() }
```

This downloads the latest stable release and creates a **Totally Real RAM Cleaner** desktop shortcut. No administrator privileges required. It does not launch the app automatically.

**To update:** close RAM Cleaner and run the same command again. Your desktop shortcut will point to the updated executable.

### Manual download

Grab `Ram.Cleaner.exe` from [Releases](../../releases). One file, Windows 10 and 11, nothing to install.

Windows will warn you about an "unknown publisher". That is fair: the publisher is unknown, it is a guy. Click **More info**, then **Run anyway**.

## Build it yourself (nerd section)

All you need is Windows. It already ships with the compiler.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Out comes `Ram Cleaner.exe`. Want 500 guys, or the blue screen after 5 seconds? The numbers are at the top of [`src/Program.cs`](src/Program.cs).

### New guy, who dis

The files in `assets/` are already built. To swap in your own clip you need Python with `opencv-python`, `numpy` and `pillow`, plus `ffmpeg`.

```powershell
python tools/make_frames.py source.mp4 assets
python tools/make_icon.py assets/ram.ico
ffmpeg -i source.mp4 -vn -ac 2 -ar 44100 -map_metadata -1 -af "atrim=end_sample=614460,afade=t=out:st=13.91:d=0.02" -c:a pcm_s16le assets/music.wav
```

`make_frames.py` prints the number to use for `end_sample`, so the guys stay on beat on every loop.

## The one rule

Prank your friends, not strangers. Your PC, or a friend's who will laugh.

And tell them about `Esc` before they unplug the computer.

---

The clip and the song belong to their original creators. This project is a joke and is not affiliated with them, with Microsoft, or with any actual RAM.
