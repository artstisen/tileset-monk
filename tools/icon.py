"""Draws the icon of Tileset Monk: a bald monk with closed eyes and hands together, in pixels, in a teal robe with a yellow
collar and belt, on a dark terminal square. The colors and the square are the same as in Beeline's icon (Windows
Terminal "Campbell" colors), with a warm skin for the face. The monk is drawn on a grid of 32 pixels (and a simpler one
of 16 for the smallest sizes), without smoothing, and made bigger without smoothing, so the pixels stay sharp.

    python tools/icon.py [directory]

writes src/TilesetMonk.App/Assets/TilesetMonk.ico (16 to 256 pixels, the icon of the program file on Windows),
TilesetMonk.png next to it (256 pixels, the icon of the window on every system) and TilesetMonk.svg (the icon of 32
pixels as SVG, for a web site or print). With a directory given, it writes them there instead, with each size as PNG
and a preview of them all. Needs Pillow (pip install pillow): only to draw the icon, not to build Tileset Monk.
"""
import os
import sys
from PIL import Image, ImageDraw

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
OUT = sys.argv[1] if len(sys.argv) > 1 else None
if OUT:
    os.makedirs(OUT, exist_ok=True)

BG = (16, 20, 24, 255)
BG_EDGE = (52, 62, 70, 255)
COLORS = {
    'c': (97, 214, 214, 255),    # teal: the robe
    'C': (160, 236, 236, 255),   # light teal: light on the robe
    'd': (40, 150, 160, 255),    # dark teal: the edge and folds of the robe
    'y': (249, 241, 165, 255),   # yellow: the collar
    'Y': (214, 196, 96, 255),    # dark yellow: the belt
    'h': (62, 76, 86, 255),      # slate: the closed eyes
    'H': (98, 116, 128, 255),    # light slate: the beads at the collar
    's': (236, 190, 146, 255),   # skin
    'l': (250, 220, 186, 255),   # light skin: light on the head
    'S': (190, 128, 92, 255),    # skin shade: the edge of the head, the mouth, the hands
}

# The monk on 32 pixels, the left half: each row is mirrored to the right
MONK_32 = [
    "................",
    "................",
    "................",
    "............SSSS",
    "..........SSssss",
    ".........Sssllll",
    ".........Ssslsss",
    "........SSssssss",
    "........Sssshhss",
    "........SSssssss",
    ".........SsssssS",
    "..........SSssss",
    "............SSSS",
    "...........dyyyy",
    ".........ddcHyyy",
    "........dcccCHyy",
    ".......dcccccCHs",
    "......dcccCccdss",
    "......dccCcccdss",
    ".....dccCccccdss",
    ".....dcCcccccdss",
    ".....dcCccccccdS",
    "......dcccccccdd",
    "......dYYYYYYYYY",
    "......dcccccccYy",
    "......dccccccccY",
    "......dcccccccdc",
    "......dccccccdcc",
    ".......dccccdccc",
    ".......dddddddd.",
    "................",
    "................",
]

# The same monk on 16 pixels, simpler: head, closed eyes, collar, hands together, belt
MONK_16 = [
    "........",
    "........",
    ".....SSS",
    "....Ssll",
    "....Ssss",
    "....Sshs",
    "....SssS",
    ".....SSS",
    "....dcyy",
    "...dcCcs",
    "...dCccs",
    "..dcCcdS",
    "..dYYYYY",
    "...dcccc",
    "...ddddd",
    "........",
]


def square(n):
    """The dark terminal square of n pixels, the corners cut in steps, with a lighter edge of one pixel (from 32)"""
    img = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    cut = max(1, n // 10)
    for y in range(n):
        for x in range(n):
            if max(0, cut - x, x - (n - 1 - cut)) + max(0, cut - y, y - (n - 1 - cut)) <= cut:
                img.putpixel((x, y), BG)
    if n >= 32:
        inner = img.copy()
        for y in range(n):
            for x in range(n):
                if inner.getpixel((x, y))[3] and any(
                        not (0 <= x + a < n and 0 <= y + b < n) or inner.getpixel((x + a, y + b))[3] == 0
                        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))):
                    img.putpixel((x, y), BG_EDGE)
    return img


def monk(rows):
    """The monk on the square: the rows are the left half, mirrored to the right"""
    n = len(rows)
    img = square(n)
    for y, row in enumerate(rows):
        assert len(row) == n // 2, (y, row)
        for x, ch in enumerate(row + row[::-1]):
            if ch in COLORS:
                img.putpixel((x, y), COLORS[ch])
    return img


def svg(img):
    """The icon as SVG: a rectangle for each run of pixels of one color in a row, on a grid of 32"""
    n = img.width
    out = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 %d %d" width="512" height="512" '
           'shape-rendering="crispEdges">' % (n, n), '<title>Tileset Monk</title>']
    for y in range(n):
        x = 0
        while x < n:
            color = img.getpixel((x, y))
            run = 1
            while x + run < n and img.getpixel((x + run, y)) == color:
                run += 1
            if color[3]:
                out.append('<rect x="%d" y="%d" width="%d" height="1" fill="#%02x%02x%02x"/>' % (x, y, run, *color[:3]))
            x += run
    out += ['</svg>', '']
    return '\n'.join(out)


big = monk(MONK_32)
small = monk(MONK_16)
# 256, 128, 64 and 32 are whole multiples of the monk of 32, and 48 and 16 of the monk of 16: every pixel the same size.
# 24 has no grid that fits: it is the monk of 32 made smaller, as evenly as it can be
sizes = [256, 128, 64, 48, 32, 24, 16]
frames = []
for size in sizes:
    if size == 24:
        frames.append(big.resize((size, size), Image.BOX))
    else:
        frames.append((small if size in (16, 48) else big).resize((size, size), Image.NEAREST))

folder = OUT or os.path.join(ROOT, 'src', 'TilesetMonk.App', 'Assets')
os.makedirs(folder, exist_ok=True)
ico = os.path.join(folder, 'TilesetMonk.ico')
frames[0].save(ico, sizes=[(s, s) for s in sizes], append_images=frames[1:])
print('Written:', os.path.normpath(ico))
png = os.path.join(folder, 'TilesetMonk.png')
frames[0].save(png)
print('Written:', os.path.normpath(png))
vector = os.path.join(folder, 'TilesetMonk.svg')
with open(vector, 'w', encoding='utf-8', newline='\n') as file:
    file.write(svg(big))
print('Written:', os.path.normpath(vector))
if not OUT:
    sys.exit(0)

big.resize((1024, 1024), Image.NEAREST).save(os.path.join(OUT, 'tilesetmonk-1024.png'))
for f in frames:
    f.save(os.path.join(OUT, 'tilesetmonk-%d.png' % f.size[0]))

# A preview of all the sizes side by side, on a light and a dark background, at their real size and enlarged
sheet = Image.new('RGBA', (1400, 760), (255, 255, 255, 255))
d = ImageDraw.Draw(sheet)
d.rectangle([0, 380, 1400, 760], fill=(32, 32, 32, 255))
for y in (40, 420):
    x = 20
    for f in frames:
        sheet.alpha_composite(f, (x, y))
        x += f.size[0] + 16
    # The small ones enlarged 4 times, as pixels
    x = 900
    for f in frames[-3:]:
        e = f.resize((f.size[0] * 4, f.size[1] * 4), Image.NEAREST)
        sheet.alpha_composite(e, (x, y + 160))
        x += e.size[0] + 16
sheet.save(os.path.join(OUT, 'preview.png'))
print('Written:', os.path.normpath(os.path.join(OUT, 'preview.png')))
