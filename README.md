# Totally Real RAM Cleaner

> Frees up 0 MB of RAM. Guaranteed.

![Dancing guys taking over the desktop](docs/preview.gif)

It has a RAM stick icon and it is called **Ram Cleaner**, so it must clean RAM.

It does not. It is a harmless prank for Windows: open it, a song starts looping, and dancing guys start multiplying all over the desktop.

**To close it, press `Esc`. Of course.**

## What it does

- Opens as a believable cleaner: a progress bar counts up "Cleaning RAM… 37%" for a few seconds, next to your real memory usage.
- Then it reports "Found 4,096 dancing guys in memory", and the party starts.
- Plays a song on loop.
- Puts a dancing guy on the screen, then doubles the crowd every 2 seconds, up to 120.
- Sticks one more guy to your mouse cursor.
- Pops up fake Windows warnings at random, every 0.4 to 2 seconds, each with its real Windows sound. Up to 25 stay open at once. There are three kinds:
  - the yellow "Windows Security" warning,
  - red-X error boxes ("Not enough RAM to clean the RAM."),
  - a Microsoft Defender notification ("Threats found: Trojan:Win32/DancingGuy").
- Closes the moment you press `Esc`, whatever window has focus.

Closing the cleaner window before it finishes also quits, with no party.

## Is it a virus?

No. It only pretends to be useful.

- It writes no files and changes no settings.
- It does not start with Windows.
- It does not use the network.
- The dancing guys are click-through, so the computer stays fully usable underneath.
- Every warning is fake. Their buttons only close them, and clicking **Show details** or the Defender notification admits the joke.
- The cleaner cleans nothing. It only reads how much memory is in use.
- Once closed, nothing is left behind.

It does use about 250 MB of RAM while it runs. For a RAM cleaner, that is the joke.

## Download

Get `Ram.Cleaner.exe` from the [Releases](../../releases) page. It is a single file for Windows 10 and 11, with nothing to install.

The file is not signed, so Windows SmartScreen may warn you the first time. Choose **More info**, then **Run anyway**.

## Build it yourself

You only need Windows. The build uses the C# compiler that ships with it.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This writes `Ram Cleaner.exe` next to the script.

The number of guys, how fast they multiply and how often the warnings appear are constants at the top of [`src/Program.cs`](src/Program.cs).

### Rebuilding the assets

The files in `assets/` are already built. To make them again from a source clip you need Python with `opencv-python`, `numpy` and `pillow`, plus `ffmpeg`.

```powershell
python tools/make_frames.py source.mp4 assets
python tools/make_icon.py assets/ram.ico
ffmpeg -i source.mp4 -vn -ac 2 -ar 44100 -map_metadata -1 -af "atrim=end_sample=614460,afade=t=out:st=13.91:d=0.02" -c:a pcm_s16le assets/music.wav
```

`make_frames.py` prints the sample count to use for `end_sample`, so the song and the dancing stay in sync on every loop.

## Be nice

Run it only on your own computer, or on a friend's who will laugh. Tell them about `Esc`.

The clip and the song belong to their original creators. This project is a joke and is not affiliated with them.
