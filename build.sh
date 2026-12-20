#!/bin/bash
set -e
cd "$(dirname "$0")"
DOTNET=${DOTNET:-$HOME/dotnet/dotnet}
CSC=$(ls $HOME/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)
REF=${REF:-$HOME/refasm/build/.NETFramework/v4.8}
mkdir -p out build

# The number shown in the window and the number in the file name must be the same, or a
# release goes out carrying the old version (happened once with 10.10.14 screenshots).
VER=$(sed -n 's/.*ProgramVersion = "\([0-9.]*\)".*/\1/p' src/Program.cs | head -1)
[ -n "$VER" ] || { echo "ERROR: no ProgramVersion in src/Program.cs"; exit 1; }
echo "== version $VER"

COMMON="-nologo -noconfig -nostdlib -platform:anycpu -optimize+ -langversion:7.3 -debug-"
REFS="-r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll"
GUI="-r:$REF/System.Drawing.dll -r:$REF/System.Windows.Forms.dll"

$DOTNET $CSC $COMMON -target:winexe -win32res:build/ver.res $REFS $GUI -out:out/SiteApp.exe src/Launcher.cs
$DOTNET $CSC $COMMON -target:winexe -win32res:build/ver.res -main:BundleProgram $REFS $GUI -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll -r:$REF/System.Management.dll -r:$REF/Facades/System.Runtime.dll -resource:build/qrcode.js,qrcode.js -out:out/BundleApp.exe src/Launcher.cs src/Bundle.cs src/License.cs shared/TrialDialog.cs shared/BackupDialog.cs src/Compat.cs src/Lan.cs src/Qr.cs src/HwidWin.cs shared/Hwid.cs shared/LicenceRule.cs
$DOTNET $CSC $COMMON -target:winexe -win32res:build/ver_icon.res $REFS $GUI -out:out/SetupApp.exe src/Setup.cs
# The standalone hardware-ID tool: a customer runs it and reads the four groups out to
# you, and you put them in the subscription's Hardware ID field.
$DOTNET $CSC $COMMON -target:winexe $REFS $GUI -r:$REF/System.Management.dll \
  -out:out/Shubbak-HWID.exe shared/Hwid.cs shared/UiSpec.cs src/HwidWin.cs tools/hwid/HwidTool.cs

# The Android templates go into the EXE as resources. A missing or empty one used to be
# embedded as a placeholder, and every APK export then failed with "not a zip", so refuse
# to build a release EXE without real templates (ALLOW_EMPTY_TEMPLATES=1 is for a
# compile-only check on a machine that has no android/embed).
for f in link.apk link.aab static.apk static.aab; do
  if [ ! -s "android/embed/$f" ] || [ "$(stat -c%s "android/embed/$f")" -lt 1024 ]; then
    if [ "${ALLOW_EMPTY_TEMPLATES:-0}" = "1" ]; then
      echo "WARNING: android/embed/$f is missing or empty - this EXE is compile-only and must not be released."
    else
      echo "ERROR: android/embed/$f is missing or too small to be a real Android template."
      echo "       Generate it with android/gen.py (or copy the templates in), or set ALLOW_EMPTY_TEMPLATES=1 for a compile-only build."
      exit 1
    fi
  fi
done

$DOTNET $CSC $COMMON -target:winexe $REFS $GUI \
  -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll -r:$REF/System.Management.dll -r:$REF/Facades/System.Runtime.dll \
  -win32icon:build/shubbak.ico \
  -resource:out/SiteApp.exe,SiteApp.exe \
  -resource:out/BundleApp.exe,BundleApp.exe -resource:out/SetupApp.exe,SetupApp.exe \
  -resource:build/shubbak.ico,shubbak.ico \
  -resource:out/Shubbak-HWID.exe,hwidtool.exe \
  -resource:android/embed/link.apk,tpl.link.apk -resource:android/embed/link.aab,tpl.link.aab -resource:android/embed/static.apk,tpl.static.apk -resource:android/embed/static.aab,tpl.static.aab \
  -out:out/Shubbak-v$VER.exe src/HwidWin.cs src/AndroidLicense.cs shared/Hwid.cs shared/TrialDialog.cs src/Qr.cs src/Program.cs src/LogoEditor.cs src/BuildCore.cs src/ImageLoader.cs src/BundleBuild.cs src/Runtimes.cs src/ConfigRewrite.cs src/DropKit.cs src/AutoDetect.cs src/VersionRes.cs src/Skin.cs src/AssetBundler.cs src/AndroidBuild.cs src/AndroidPack.cs src/AndroidForm.cs src/PhpScan.cs shared/UiSpec.cs
ls -la out/
