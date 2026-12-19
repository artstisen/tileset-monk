"""Screenshots of Tileset Monk for the README, as PNG images of the window.

    python tools/screenshots.py [--program FOLDER] [scene ...]

Tileset Monk is copied from a build (publish/win-x64, made by publish.ps1 win-x64, unless --program gives another folder) into a
temporary folder, with an empty data folder, so nothing of the user's is shown or changed. The pictures and the project of the
scenes are local files of the author in test-data (PICTURES), not in the repository, and are copied next to it under the names
shown in the window. Each scene starts the window, types commands and keys, and saves the window in docs/screenshots. Run it
again after a change of the screens. Leave the computer alone meanwhile: the window must stay in front while it is typed in and
taken.

Needs Windows, and the Python package Pillow (pip install pillow).
"""
import argparse
import ctypes
import ctypes.wintypes as wt
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time

from PIL import Image, ImageDraw, ImageGrab

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'docs', 'screenshots')
PICTURES = {'street.jpeg': 'test-image.jpeg', 'river.jpg': 'test-image2.jpg', 'ruins.jpg': 'test-image3.jpg',
            'monk.tmonk': 'splash-pixel1.tmonk', 'mixed.tiles': 'screenshots.tiles', 'shapes.tiles': 'test-image2-outlines.tiles',
            'stones.tiles': 'screenshots3.tiles'}

# The window in cells: at start, and as it is made for the pictures, and the part of it that is the view (ScreenLayout)
START_COLUMNS, START_ROWS = 150, 48
COLUMNS, ROWS = 180, 56
VIEW_COLUMNS, VIEW_ROWS = COLUMNS - 30, ROWS - 4

# The scenes: a name and the steps. A step is a command (typed, then Enter), keys (<Esc>), ('look', zoom, x, y) for the zoom and
# the place in the middle of the view (in pixels of the tiles), or ('click', column, row) for a cell of the screen
SCENES = {
    # The tabs, each with another picture
    'tiles': ['tiles mixed.tiles', 'grid 140', 'colors 48', 'open street.jpeg', ('look', 4.2, 235, 215)],
    'river': ['grid 280', 'colors 64', 'open river.jpg', ('look', 2.3, 510, 215)],
    'pre': ['grid 240', 'open ruins.jpg', 'tab pre', 'pre contrast 25', 'pre sharpen 50', 'pre saturation 30',
            'pre change #2b6bd0 #d08a4a 60', ('look', 2.3, 440, 255)],
    'pixel': ['open monk.tmonk', 'tab pixel', ('look', 15.5, 96, 92)],
    # (the Out tab scrolls as far before the drawing as the frame is large, 160 x 80 tile pixels: added here)
    'out': ['open monk.tmonk', 'tab out', ('look', 7, 160 + 96, 80 + 95)],
    # The detail of the tiles: the corner between the dark background and the colored tiles
    'detail': ['open monk.tmonk', ('look', 27, 74, 108)],
    # The editors
    'manager': ['open monk.tmonk', 'tileset add', 'tiles letters', 'tileset 1', 'tileset manage',
                # (the < of the tileset at the right: the letters)
                ('click', 76, 4)],
    'tile-editor': ['open monk.tmonk', 'fg 9', 'bg 8', 'edit 18'],
    'color-editor': ['grid 240', 'colors 64', 'open street.jpeg', ('look', 2.2, 350, 370), 'color 40', '<Up>', '<Up>', '<Right>'],
    # Other looks
    'outline': ['tiles stones.tiles', 'grid 145', 'open ruins.jpg', 'outline color #0f0f0f', ('look', 10.25, 332, 100)],
    'outline-color': ['tiles shapes.tiles', 'grid 120', 'open river.jpg', 'outline color #75360a', ('look', 8.2, 228, 147)],
    'black-and-white': ['grid 280', 'pre bw', 'pre mid 12', 'open river.jpg', 'tab tiles', ('look', 2.3, 510, 215)],
    'help': ['help'],
}

user32 = ctypes.WinDLL('user32', use_last_error=True)
dwmapi = ctypes.WinDLL('dwmapi')
# (the pixels of the screen, not scaled: the picture is the window as it is drawn)
ctypes.windll.shcore.SetProcessDpiAwareness(2)
user32.GetForegroundWindow.restype = wt.HWND

KEYUP, UNICODE = 0x0002, 0x0004
VK = {'Enter': 0x0D, 'Esc': 0x1B, 'Up': 0x26, 'Down': 0x28, 'Left': 0x25, 'Right': 0x27}
VK_SHIFT, VK_CONTROL, VK_MENU = 0x10, 0x11, 0x12


class KeyInput(ctypes.Structure):
    _fields_ = [('vk', wt.WORD), ('scan', wt.WORD), ('flags', wt.DWORD), ('time', wt.DWORD), ('extra', ctypes.c_size_t)]


class Input(ctypes.Structure):
    class Union(ctypes.Union):
        # (as large as the largest of the kinds of input, that of the mouse)
        _fields_ = [('key', KeyInput), ('room', ctypes.c_byte * 32)]

    _fields_ = [('type', wt.DWORD), ('input', Union)]


def type_text(text):
    """Text typed as characters, whatever the layout of the keyboard is (the clipboard of the user is left alone)"""
    for letter in text:
        for flags in UNICODE, UNICODE | KEYUP:
            event = Input(1)
            event.input.key = KeyInput(0, ord(letter), flags, 0, 0)
            user32.SendInput(1, ctypes.byref(event), ctypes.sizeof(Input))
        time.sleep(0.004)


def press(name, *held):
    for vk in held:
        user32.keybd_event(vk, 0, 0, 0)
    user32.keybd_event(VK[name], 0, 1, 0)
    user32.keybd_event(VK[name], 0, 1 | KEYUP, 0)
    for vk in reversed(held):
        user32.keybd_event(vk, 0, KEYUP, 0)


def window_of(pid, seconds=15):
    """The main window of a process, once it is shown"""
    found = []

    def each(hwnd, _):
        owner = wt.DWORD()
        user32.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid and user32.IsWindowVisible(hwnd) and user32.GetWindowTextLengthW(hwnd) > 0:
            found.append(hwnd)
        return True

    end = time.time() + seconds
    while time.time() < end:
        user32.EnumWindows(ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)(each), 0)
        if found:
            return found[0]
        time.sleep(0.2)
    sys.exit('The window of Tileset Monk was not shown')


def to_front(hwnd):
    if user32.GetForegroundWindow() == hwnd:
        return
    # (Alt pressed and let go: Windows lets a program bring another window to the front after a key)
    user32.keybd_event(VK_MENU, 0, 0, 0)
    user32.keybd_event(VK_MENU, 0, KEYUP, 0)
    user32.SetForegroundWindow(hwnd)
    time.sleep(0.3)
    if user32.GetForegroundWindow() != hwnd:
        sys.exit('The window of Tileset Monk is not in front: leave the computer alone while the script runs')


def cell_size(hwnd):
    """The size of a cell in pixels of the screen, and how many of those a pixel of the app is"""
    rect = wt.RECT()
    user32.GetClientRect(hwnd, ctypes.byref(rect))
    return rect.right / COLUMNS, rect.bottom / ROWS, user32.GetDpiForWindow(hwnd) / 96


def enlarge(hwnd):
    """The window made as large as COLUMNS x ROWS cells, at the top-left corner of the screen"""
    window, client = wt.RECT(), wt.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(window))
    user32.GetClientRect(hwnd, ctypes.byref(client))
    # (a pixel more: a part of a cell does not count as one)
    width = round(client.right / START_COLUMNS * COLUMNS) + 1 + window.right - window.left - client.right
    height = round(client.bottom / START_ROWS * ROWS) + 1 + window.bottom - window.top - client.bottom
    user32.MoveWindow(hwnd, 20, 20, width, height, True)
    time.sleep(0.8)


def look(hwnd, zoom, x, y):
    """The zoom, and the tile pixel x, y in the middle of the view: from the top-left corner, by the scroll keys"""
    command('zoom fit')
    command('zoom %s' % zoom)
    width, height, scale = cell_size(hwnd)
    for key in 'Left', 'Up':
        for _ in range(80):
            press(key, VK_CONTROL, VK_SHIFT)
    time.sleep(0.5)
    for key, cells in (('Right', x * zoom * scale / width - VIEW_COLUMNS / 2), ('Down', y * zoom * scale / height - VIEW_ROWS / 2)):
        tens, ones = divmod(max(0, round(cells)), 10)
        for _ in range(tens):
            press(key, VK_CONTROL, VK_SHIFT)
        for _ in range(ones):
            press(key, VK_CONTROL)
        time.sleep(0.3)


def command(text):
    press('Esc')
    type_text(text)
    time.sleep(0.15)
    press('Enter')
    time.sleep(0.5)


def grab(hwnd):
    """The window as it is on the screen, without what is behind it: Windows draws the border of one pixel half transparent, and
    the corners round. The border is painted, and the corners outside it are transparent"""
    rect = wt.RECT()
    # (DWMWA_EXTENDED_FRAME_BOUNDS: the window without its invisible border)
    dwmapi.DwmGetWindowAttribute(hwnd, 9, ctypes.byref(rect), ctypes.sizeof(rect))
    image = ImageGrab.grab(bbox=(rect.left, rect.top, rect.right, rect.bottom), all_screens=True)
    scale, radius = 8, 8

    def rounded(inset):
        mask = Image.new('L', (image.width * scale, image.height * scale), 0)
        box = [inset * scale, inset * scale, (image.width - inset) * scale - 1, (image.height - inset) * scale - 1]
        ImageDraw.Draw(mask).rounded_rectangle(box, (radius - inset) * scale, fill=255)
        return mask.resize(image.size, Image.Resampling.BOX)

    framed = Image.new('RGB', image.size, (63, 63, 63))
    framed.paste(image.convert('RGB'), (0, 0), rounded(1).point(lambda value: 255 if value == 255 else 0))
    framed.putalpha(rounded(0))
    return framed


def take(program, name, steps):
    with tempfile.TemporaryDirectory(prefix='tileset-monk-shots-', ignore_cleanup_errors=True) as work:
        app = os.path.join(work, 'app')
        shutil.copytree(program, app, ignore=shutil.ignore_patterns('data'))
        for shown, local in PICTURES.items():
            shutil.copy(os.path.join(ROOT, 'test-data', local), os.path.join(work, shown))
        process = subprocess.Popen([os.path.join(app, 'TilesetMonk.exe')], cwd=work)
        try:
            hwnd = window_of(process.pid)
            time.sleep(1.5)
            user32.SetCursorPos(0, 0)
            to_front(hwnd)
            enlarge(hwnd)
            for step in steps:
                to_front(hwnd)
                if isinstance(step, tuple) and step[0] == 'look':
                    look(hwnd, *step[1:])
                elif isinstance(step, tuple):
                    point = wt.POINT(*(int((at + 0.5) * size) for at, size in zip(step[1:], cell_size(hwnd))))
                    user32.ClientToScreen(hwnd, ctypes.byref(point))
                    user32.SetCursorPos(point.x, point.y)
                    time.sleep(0.2)
                    user32.mouse_event(2, 0, 0, 0, 0)
                    user32.mouse_event(4, 0, 0, 0, 0)
                    time.sleep(0.4)
                    user32.SetCursorPos(0, 0)
                elif re.fullmatch(r'<\w+>', step):
                    press(step[1:-1])
                    time.sleep(0.3)
                else:
                    command(step)
                    # (a picture takes a moment to convert)
                    time.sleep(2 if step.startswith(('open', 'pre', 'tiles', 'colors', 'grid')) else 0.3)
            time.sleep(1.5)
            to_front(hwnd)
            os.makedirs(OUT, exist_ok=True)
            path = os.path.join(OUT, name + '.png')
            image = grab(hwnd)
            image.save(path, optimize=True)
            print('%s: %d x %d, %d KB' % (os.path.relpath(path, ROOT), *image.size, os.path.getsize(path) // 1024))
        finally:
            process.kill()
            process.wait()


def main():
    parser = argparse.ArgumentParser(description='Screenshots of Tileset Monk for the README')
    parser.add_argument('--program', default=os.path.join(ROOT, 'publish', 'win-x64'), help='the folder of the build')
    parser.add_argument('scenes', nargs='*', help='the scenes to take (all without any): ' + ', '.join(SCENES))
    given = parser.parse_args()
    if not os.path.exists(os.path.join(given.program, 'TilesetMonk.exe')):
        sys.exit('TilesetMonk.exe is not in %s: build it with ./publish.ps1 win-x64' % given.program)
    missing = [name for name in PICTURES.values() if not os.path.exists(os.path.join(ROOT, 'test-data', name))]
    if missing:
        sys.exit('Not in test-data: ' + ', '.join(missing))
    unknown = [name for name in given.scenes if name not in SCENES]
    if unknown:
        sys.exit('No such scene: ' + ', '.join(unknown))
    for name in given.scenes or SCENES:
        take(given.program, name, SCENES[name])


if __name__ == '__main__':
    main()
