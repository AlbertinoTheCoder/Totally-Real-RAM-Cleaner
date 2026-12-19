"""Key the grey background out of the source video and pack the frames.

Usage: python make_frames.py <video> <outdir>
Writes <outdir>/frames.bin: int32 count, then (int32 length, PNG bytes) per frame.
Prints the audio length in samples that matches the exported frames exactly.
"""
import struct
import sys

import cv2
import numpy as np

video, outdir = sys.argv[1], sys.argv[2]
SIZE = 288   # exported sprite size (source is 576)
STEP = 2     # keep every 2nd frame: 30 fps -> 15 fps
# (x0, y0, x1, y1) in source pixels: TikTok top-left, TikTok bottom-right, Alight Motion pill.
WATERMARK_BOXES = [(0, 0, 170, 110), (410, 470, 576, 576), (120, 495, 460, 560)]

cap = cv2.VideoCapture(video)
fps = cap.get(cv2.CAP_PROP_FPS)
frames = []
while True:
    ok, f = cap.read()
    if not ok:
        break
    frames.append(f)

# The TikTok outro is a near-black card: the first dark frame after 10 s is the cut.
cut = next(i for i, f in enumerate(frames) if i > 10 * fps and f.mean() < 60)


def key(f):
    hsv = cv2.cvtColor(f, cv2.COLOR_BGR2HSV)
    s, v = hsv[..., 1], hsv[..., 2]
    # Background is unsaturated light grey; the guy is skin/teal (saturated) or mic (dark).
    m = ((s > 45) | (v < 70)).astype(np.uint8) * 255
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    # Watermark pixels: white, inside a known box. Cut them out so a logo cannot hang off the guy;
    # where the watermark sits on top of him, the contour fill below closes the hole again.
    white = ((s < 60) & (v > 190)).astype(np.uint8) * 255
    mark = np.zeros_like(m)
    for x0, y0, x1, y1 in WATERMARK_BOXES:
        mark[y0:y1, x0:x1] = white[y0:y1, x0:x1]
    mark = cv2.dilate(mark, np.ones((5, 5), np.uint8))
    m &= ~mark
    # Drop small blobs (watermark fringes), fill holes (teeth, highlights).
    cnts, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    out = np.zeros_like(m)
    for c in cnts:
        x, y, w, h = cv2.boundingRect(c)
        is_logo = any(x >= x0 and y >= y0 and x + w <= x1 and y + h <= y1 for x0, y0, x1, y1 in WATERMARK_BOXES)
        if cv2.contourArea(c) > 2500 and not is_logo:
            cv2.drawContours(out, [c], -1, 255, cv2.FILLED)
    # Paint over the watermark text that is left on top of the guy.
    f = cv2.inpaint(f, mark & out, 3, cv2.INPAINT_TELEA)
    out = cv2.GaussianBlur(out, (5, 5), 0)
    return np.dstack([f, out])


count = cut // STEP
with open(f"{outdir}/frames.bin", "wb") as fh:
    fh.write(struct.pack("<i", count))
    for n in range(count):
        rgba = cv2.resize(key(frames[n * STEP]), (SIZE, SIZE), interpolation=cv2.INTER_AREA)
        png = cv2.imencode(".png", rgba, [cv2.IMWRITE_PNG_COMPRESSION, 9])[1].tobytes()
        fh.write(struct.pack("<i", len(png)))
        fh.write(png)

seconds = count * STEP / fps
print(f"cut_time={cut / fps:.3f} frames={count} seconds={seconds:.4f} samples_44100={round(seconds * 44100)}")
