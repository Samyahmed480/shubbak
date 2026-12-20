#!/bin/bash
# Builds the Linux (Ubuntu) version of Shubbak.
#
# What it does:
#   1. fetches the .NET Framework 4.8 reference assemblies (needed to compile the
#      small Windows launcher stubs that every customer EXE is built from)
#   2. compiles those three Windows stubs from ../src with the .NET SDK's C# compiler
#   3. publishes the Linux app, trimmed and self-contained
#
# Needs: curl, unzip, and the .NET 8 SDK (dotnet). No root, no Windows, no Wine.
set -e
cd "$(dirname "$0")"
HERE=$(pwd)
DOTNET=${DOTNET:-dotnet}
CSC=$(ls "$($DOTNET --list-sdks | tail -1 | sed 's/.*\[\(.*\)\]/\1/')"/*/Roslyn/bincore/csc.dll | tail -1)
REF="$HERE/.ref/net48"

# The Ubuntu app and the Windows builder must show the same version number.
WINVER=$(sed -n 's/.*ProgramVersion = "\([0-9.]*\)".*/\1/p' ../src/Program.cs | head -1)
LINVER=$(sed -n 's/.*AppVersion = "\([0-9.]*\)".*/\1/p' app/Ui/MainWindowParts.cs | head -1)
[ -n "$LINVER" ] || { echo "ERROR: no AppVersion in linux/app/Ui/MainWindowParts.cs"; exit 1; }
if [ -n "$WINVER" ] && [ "$WINVER" != "$LINVER" ]; then
  echo "ERROR: linux AppVersion ($LINVER) != windows ProgramVersion ($WINVER)"; exit 1
fi
echo "== version $LINVER"

echo "== 1. reference assemblies"
if [ ! -f "$REF/mscorlib.dll" ]; then
  mkdir -p "$HERE/.ref"
  curl -sSL -o "$HERE/.ref/ref48.nupkg" https://www.nuget.org/api/v2/package/Microsoft.NETFramework.ReferenceAssemblies.net48
  (cd "$HERE/.ref" && unzip -q -o ref48.nupkg && mv build/.NETFramework/v4.8 net48 && rm -rf build ref48.nupkg)
fi

echo "== 2. Windows launcher stubs (compiled here, run on Windows)"
mkdir -p app/Res build
python3 mkres.py build/ver.res
cp build/ver.res build/ver_icon.res
COMMON="-nologo -noconfig -nostdlib -platform:anycpu -optimize+ -langversion:7.3 -debug-"
REFS="-r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll"
GUI="-r:$REF/System.Drawing.dll -r:$REF/System.Windows.Forms.dll"
S=../src
$DOTNET "$CSC" $COMMON -target:winexe -win32res:build/ver.res $REFS $GUI -out:app/Res/SiteApp.exe $S/Launcher.cs
$DOTNET "$CSC" $COMMON -target:winexe -win32res:build/ver.res -main:BundleProgram $REFS $GUI \
  -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll -r:$REF/System.Management.dll -r:$REF/Facades/System.Runtime.dll \
  -resource:../build/qrcode.js,qrcode.js -out:app/Res/BundleApp.exe \
  $S/Launcher.cs $S/Bundle.cs $S/License.cs ../shared/LicenceRule.cs ../shared/TrialDialog.cs ../shared/BackupDialog.cs $S/Compat.cs $S/Lan.cs $S/Qr.cs $S/HwidWin.cs ../shared/Hwid.cs
$DOTNET "$CSC" $COMMON -target:winexe -win32res:build/ver_icon.res $REFS $GUI -out:app/Res/SetupApp.exe $S/Setup.cs
# The hardware-ID tool the vendor sends to customers: embedded in the Ubuntu app so the
# "save the fingerprint tool" button can hand it over without a download.
$DOTNET "$CSC" $COMMON -target:winexe $REFS $GUI -r:$REF/System.Management.dll \
  -out:app/Res/HwidTool.exe $S/HwidWin.cs ../shared/Hwid.cs ../shared/UiSpec.cs ../tools/hwid/HwidTool.cs

echo "== 3. the Linux app"
cd app
$DOTNET publish -c Release -r linux-x64 --self-contained true \
  -p:PublishTrimmed=true -p:TrimMode=partial -p:InvariantGlobalization=true \
  -p:DebugType=none -p:DebugSymbols=false -o "$HERE/out" -v q --nologo
echo "== done: $HERE/out/shubbak"
