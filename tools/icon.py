"""Draws the icon of Tileset Monk: a monk with a bare crown, a band of dark curly hair, closed eyes and a full brown beard, his
hood on his shoulders, in pixels, on a dark square. The browns of the habit, the hair and the beard and the warm skin come from
a painting of a monk; the dark square and its lighter edge are those of the earlier icon. The monk is drawn on a grid of 32
pixels (and a simpler one of 16 for the smallest sizes), without smoothing, and made bigger without smoothing, so the pixels
stay sharp.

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
    '.': BG,                     # the square
    '+': BG_EDGE,                # the edge of the square
    'D': (43, 26, 9, 255),       # habit, deepest fold
    'd': (70, 44, 18, 255),      # habit, dark edge
    'c': (103, 73, 36, 255),     # habit
    'C': (134, 96, 47, 255),     # habit, light
    'L': (163, 124, 71, 255),    # habit, highlight
    'h': (46, 31, 14, 255),      # hair, dark
    'H': (78, 53, 25, 255),      # hair, light curls
    'e': (58, 32, 12, 255),      # beard, dark
    'b': (92, 52, 24, 255),      # beard
    'B': (127, 76, 34, 255),     # beard, reddish light
    'S': (145, 96, 50, 255),     # skin, shade
    's': (193, 141, 74, 255),    # skin
    'l': (219, 164, 106, 255),   # skin, light
}

# The monk on 32 pixels, square and edge included (a space is outside the square), drawn as it is: not mirrored
MONK_32 = [
    "   ++++++++++++++++++++++++++   ",
    "  +..........................+  ",
    " +...........slllss...........+ ",
    "+.......HH.sllllllsss..........+",
    "+........hslSsSslssSssh........+",
    "+.......hHhHhhHhhhHhhhHh.......+",
    "+......hHhhHhhhhhhhhHhhHh......+",
    "+......hhhSlllllllllSShhhH.....+",
    "+....HhHhSHhHllllllHhhhhHhH.H..+",
    "+....hhhhSssssssssssssShhhHh...+",
    "+.....hHhSsDDssssssDDsShHhh....+",
    "+...hH.hhSssssslssssssShh......+",
    "+...h..hhSsssssSSsslsSShh......+",
    "+.......hbBlsssssssssBbh.......+",
    "+.......eBBBssSSSSssBBbe.......+",
    "+.......ebeBBssssssBBbbe.......+",
    "+........eBeBbBssBbBbbe........+",
    "+.....dd.ebbbBbbBBBbbBe.dd.....+",
    "+...ddCc.ebBbbBbbBebbbe.cCdd...+",
    "+..dcCLcd.eebBbbBebbbe.ecLCcd..+",
    "+.dcCLCcd.ebbbbBBbbbbe.dcCLCcd.+",
    "+.dcLCcccd.eBbbbbbBbe.dDccCLcd.+",
    "+dcCLccccdd.ebBbbbbe.dccCccLCcd+",
    "+dcLCccCccDd.eebBee.eDcccdcCCcd+",
    "+dcLccccccccd.eeee.edcccccccCcd+",
    "+dcLcccccccccdDddDdcccccccccCcd+",
    "+dcCcccCccccccdcddccccccccccccd+",
    "+dcCcccccccccccccccccccccCdcCcd+",
    "+dcCccccccCcccccccccccccccccCcd+",
    " +ddccccccccccccccccccccccccdd+ ",
    "  +dddddddddddddddddddddddddd+  ",
    "   ++++++++++++++++++++++++++   ",
]

# The same monk on 16 pixels, simpler: crown, hair band, closed eyes, beard and hood; the square is drawn under it
MONK_16 = [
    "................",
    "......llss......",
    ".....lllssS.....",
    "....hHhhhhHh....",
    "....hSllllSh....",
    "...HhsDssDshH...",
    "....hssssssh....",
    ".....bBssBb.....",
    ".....eBBBBe.....",
    "..dd.ebBBbe.dd..",
    ".dcCd.ebbe.dCcd.",
    ".dcLcd.ee.dcLcd.",
    ".dcLccdDDdccCcd.",
    ".dcCcccccccccCd.",
    ".dccccccccccccd.",
    "..dddddddddddd..",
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
    """The monk on the square: each character a pixel of COLORS; a space, or a pixel left out, keeps the square"""
    n = len(rows)
    img = square(n)
    for y, row in enumerate(rows):
        assert len(row) == n, (y, row)
        for x, ch in enumerate(row):
            if ch == ' ':
                img.putpixel((x, y), (0, 0, 0, 0))
            elif ch in COLORS:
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
