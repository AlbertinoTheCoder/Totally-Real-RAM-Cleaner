"""Draw a RAM stick icon. Usage: python make_icon.py <out.ico>"""
import sys

from PIL import Image, ImageDraw

S = 256
img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# PCB
d.rounded_rectangle((8, 72, 248, 176), radius=10, fill=(24, 140, 70), outline=(12, 84, 42), width=4)
# Side latch notches
for x in (8, 236):
    d.rectangle((x, 108, x + 12, 128), fill=(0, 0, 0, 0))
# Memory chips
for i in range(4):
    x = 30 + i * 52
    d.rounded_rectangle((x, 88, x + 40, 140), radius=4, fill=(28, 28, 32), outline=(70, 70, 78), width=2)
# Gold contacts, with the key notch between the two groups
for x in range(20, 236, 12):
    if 116 <= x <= 128:
        continue
    d.rectangle((x, 152, x + 7, 184), fill=(232, 186, 60))
d.rectangle((118, 160, 132, 190), fill=(0, 0, 0, 0))

img.save(sys.argv[1], sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
