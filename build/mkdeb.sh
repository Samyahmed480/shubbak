#!/bin/bash
# Builds the Ubuntu package from linux/out (run linux/build.sh first).
# Package: /workspace/shubbak/out/shubbak_<version>_amd64.deb
set -e
cd "$(dirname "$0")/.."
VER=$(sed -n 's/.*AppVersion = "\([0-9.]*\)".*/\1/p' linux/app/Ui/MainWindowParts.cs | head -1)
[ -n "$VER" ] || { echo "ERROR: no AppVersion"; exit 1; }
[ -x linux/out/shubbak ] || { echo "ERROR: linux/out/shubbak missing"; exit 1; }
S=/tmp/debstage
rm -rf "$S"
mkdir -p "$S/opt/shubbak" "$S/usr/bin" "$S/usr/share/applications" "$S/DEBIAN"
cp -a linux/out/. "$S/opt/shubbak/"
ln -sf /opt/shubbak/shubbak "$S/usr/bin/shubbak"
# The hardware-ID window, as its own command.
cat > "$S/usr/bin/shubbak-hwid" <<'EOF'
#!/bin/sh
# شبّاك — أداة بصمة الجهاز (نافذة رسومية)
exec /opt/shubbak/shubbak --hwid-gui "$@"
EOF
chmod 755 "$S/usr/bin/shubbak-hwid"
cat > "$S/usr/share/applications/shubbak.desktop" <<'EOF'
[Desktop Entry]
Type=Application
Name=شبّاك
Name[en]=Shubbak
Comment=حوّل موقعك لبرنامج
Comment[en]=Turn your site into an app
Exec=shubbak
Icon=shubbak
Terminal=false
Categories=Development;
StartupWMClass=shubbak
EOF
# Icons: the same icon file the Windows build stamps into its EXE.
for n in 16 24 32 48 64 128 256; do
  d="$S/usr/share/icons/hicolor/${n}x${n}/apps"
  mkdir -p "$d"
  convert build/shubbak.ico[0] -resize ${n}x${n} "$d/shubbak.png" 2>/dev/null || \
    python3 - "$n" <<'PY'
import sys
from PIL import Image
n=int(sys.argv[1])
im=Image.open('build/shubbak.ico'); im.size
frames=[]
try:
    im.seek(0)
except Exception:
    pass
im.convert('RGBA').resize((n,n), Image.LANCZOS).save('/tmp/debstage/usr/share/icons/hicolor/%dx%d/apps/shubbak.png'%(n,n))
PY
done
cat > "$S/DEBIAN/control" <<EOF
Package: shubbak
Version: $VER
Section: devel
Priority: optional
Architecture: amd64
Maintainer: Samy Ahmed <codeandpixel@outlook.com>
Installed-Size: $(du -sk "$S/opt" | cut -f1)
Depends: libx11-6, libice6, libsm6, libfontconfig1, libfreetype6, libstdc++, libgcc-s1
Description: شبّاك - حوّل موقعك لبرنامج
 Builds a single-file Windows app from a site, and reads a machine's Hardware ID.
EOF
find "$S" -type d -exec touch -d '2026-01-01 00:00:00' {} +
mkdir -p out
dpkg-deb --build --root-owner-group "$S" "out/shubbak_${VER}_amd64.deb" >/dev/null
echo "OK out/shubbak_${VER}_amd64.deb $(stat -c%s "out/shubbak_${VER}_amd64.deb") bytes"
