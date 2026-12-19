#!/bin/sh
# Tileset Monk as a program of the desktop of Linux, for the user who runs it (no root): in the menu of programs with the monk
# icon, as the program that opens projects (.tmonk), in "Open with" of the file manager for pictures, and "tilesetmonk
# picture.png" in a terminal (a link in ~/.local/bin). Run it in the folder of Tileset Monk, next to the program, once, and
# again after the folder is moved:
#
#   sh install-desktop.sh            add Tileset Monk
#   sh install-desktop.sh --remove   take it away again (the folder of Tileset Monk stays)
#
# It writes tileset-monk.desktop with the path of this folder, the file type of projects and the link ~/.local/bin/tilesetmonk.
# Nothing else is changed: pictures open with the program chosen for them
set -eu

# (CDPATH empty: with it, cd writes the folder, and it would be in the path twice)
folder=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
data="${XDG_DATA_HOME:-$HOME/.local/share}"
apps="$data/applications"
mime="$data/mime"
bin="$HOME/.local/bin"
desktop="$apps/tileset-monk.desktop"
type="$mime/packages/tileset-monk.xml"
link="$bin/tilesetmonk"

# The link is one to a program TilesetMonk (of this folder or another), as this script makes it. Another program of that name
# is left as it is
ours() {
    [ -L "$link" ] && [ "$(basename -- "$(readlink -- "$link")")" = TilesetMonk ]
}

# The menu and the file types are read again (a desktop without these programs does it by itself)
refresh() {
    update-desktop-database "$apps" 2>/dev/null || true
    update-mime-database "$mime" 2>/dev/null || true
}

case "${1:-}" in
    --remove)
        rm -f "$desktop" "$type"
        if ours; then rm -f "$link"; fi
        refresh
        echo "Tileset Monk is taken out of the menu, Open with and ~/.local/bin"
        exit 0
        ;;
    "")
        ;;
    *)
        echo "Usage: sh install-desktop.sh (add Tileset Monk), sh install-desktop.sh --remove (take it away)" >&2
        exit 2
        ;;
esac

if [ ! -f "$folder/TilesetMonk" ]; then
    echo "Run it in the folder of Tileset Monk: the program TilesetMonk is not next to it ($folder)" >&2
    exit 1
fi
# The permission to run is in the archive, but is lost when it is unpacked on Windows or on a USB stick, say
[ -x "$folder/TilesetMonk" ] || chmod +x "$folder/TilesetMonk" 2>/dev/null || true
if [ ! -x "$folder/TilesetMonk" ]; then
    echo "The program cannot be given the permission to run in $folder: move the folder to your home folder, and try again" >&2
    exit 1
fi

mkdir -p "$apps" "$mime/packages" "$bin"
# The path in Exec, in quotes: a blank in it stays, and \, ", \`, $ and % are written as the desktop file wants them (a
# backslash first: four of them, as the file reads two as one, and a quoted argument two as one again)
program=$(printf '%s' "$folder/TilesetMonk" | sed -e 's/\\/\\\\\\\\/g' -e 's/["`$]/\\\\&/g' -e 's/%/%%/g')
# (the path in Icon is a string: a backslash written as two)
plain=$(printf '%s' "$folder" | sed -e 's/\\/\\\\/g')
cat > "$desktop" <<EOF
[Desktop Entry]
Type=Application
Name=Tileset Monk
GenericName=Tile Art Editor
Comment=Turn pictures into tile art
Exec="$program" %f
Icon=$plain/tileset-monk.png
Terminal=false
MimeType=application/x-tileset-monk;image/png;image/jpeg;image/webp;image/bmp;image/gif;
Categories=Graphics;2DGraphics;RasterGraphics;
StartupWMClass=TilesetMonk
EOF
cat > "$type" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<mime-info xmlns="http://www.freedesktop.org/standards/shared-mime-info">
  <mime-type type="application/x-tileset-monk">
    <comment>Tileset Monk project</comment>
    <glob pattern="*.tmonk"/>
  </mime-type>
</mime-info>
EOF
# (a file, folder or link of that name made otherwise is left, as --remove leaves it)
if { [ -e "$link" ] || [ -L "$link" ]; } && ! ours; then
    echo "$link is there already, and is not a link to Tileset Monk: left as it is" >&2
else
    ln -sfn "$folder/TilesetMonk" "$link"
fi
refresh

echo "Tileset Monk is in the menu of programs, opens projects (.tmonk), and is in Open with for pictures"
case ":$PATH:" in
    *":$bin:"*) echo "In a terminal: tilesetmonk picture.png" ;;
    *) echo "In a terminal: ~/.local/bin/tilesetmonk picture.png (or add ~/.local/bin to your PATH)" ;;
esac
