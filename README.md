# Totally Real RAM Cleaner

> Frees up 0 MB of RAM. Guaranteed.

![Dancing guys taking over the desktop](docs/preview.gif)

It has a RAM stick icon and it is called **Ram Cleaner**, so it must clean RAM.

It does not. It is a harmless prank for Windows: open it, a song starts looping, and dancing guys start multiplying all over the desktop.

**To close it, press `Esc`. Of course.**

## What it does

- Plays a song on loop.
- Puts one dancing guy on the screen, then doubles the crowd every 2 seconds, up to 120.
- Closes the moment you press `Esc`, whatever window has focus.

## Is it a virus?

No. It only pretends to be useful.

- It writes no files and changes no settings.
- It does not start with Windows.
- It does not use the network.
- It is click-through, so the computer stays fully usable underneath.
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

The number of guys and how fast they multiply are constants at the top of [`src/Program.cs`](src/Program.cs).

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
