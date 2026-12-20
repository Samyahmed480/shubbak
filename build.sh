#!/bin/bash
set -e
cd "$(dirname "$0")"
DOTNET=${DOTNET:-$HOME/dotnet/dotnet}
CSC=$(ls $HOME/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)
REF=${REF:-$HOME/refasm/build/.NETFramework/v4.8}
mkdir -p out build

COMMON="-nologo -noconfig -nostdlib -platform:anycpu -optimize+ -langversion:7.3 -debug-"
REFS="-r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll"
GUI="-r:$REF/System.Drawing.dll -r:$REF/System.Windows.Forms.dll"

$DOTNET $CSC $COMMON -target:winexe -win32res:build/ver.res $REFS $GUI -out:out/SiteApp.exe src/Launcher.cs
$DOTNET $CSC $COMMON -target:winexe -win32res:build/ver.res -main:BundleProgram $REFS $GUI -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll -r:$REF/System.Management.dll -r:$REF/Facades/System.Runtime.dll -resource:build/qrcode.js,qrcode.js -out:out/BundleApp.exe src/Launcher.cs src/Bundle.cs src/License.cs src/Compat.cs src/Lan.cs src/Qr.cs src/HwidWin.cs shared/Hwid.cs
$DOTNET $CSC $COMMON -target:winexe -win32res:build/ver_icon.res $REFS $GUI -out:out/SetupApp.exe src/Setup.cs
# The standalone hardware-ID tool: a customer runs it and reads the four groups out to
# you, and you put them in the subscription's Hardware ID field.
$DOTNET $CSC $COMMON -target:exe $REFS $GUI -r:$REF/System.Management.dll \
  -out:out/Shubbak-HWID.exe shared/Hwid.cs src/HwidWin.cs tools/hwid/HwidTool.cs

$DOTNET $CSC $COMMON -target:winexe $REFS $GUI \
  -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll -r:$REF/System.Management.dll -r:$REF/Facades/System.Runtime.dll \
  -win32icon:build/shubbak.ico \
  -resource:out/SiteApp.exe,SiteApp.exe \
  -resource:out/BundleApp.exe,BundleApp.exe -resource:out/SetupApp.exe,SetupApp.exe \
  -resource:build/shubbak.ico,shubbak.ico \
  -resource:android/embed/link.apk,tpl.link.apk -resource:android/embed/link.aab,tpl.link.aab -resource:android/embed/static.apk,tpl.static.apk -resource:android/embed/static.aab,tpl.static.aab \
  -out:out/Shubbak-v10.10.11.exe src/HwidWin.cs shared/Hwid.cs src/Program.cs src/LogoEditor.cs src/BuildCore.cs src/ImageLoader.cs src/BundleBuild.cs src/Runtimes.cs src/ConfigRewrite.cs src/DropKit.cs src/AutoDetect.cs src/VersionRes.cs src/ServerGuide.cs src/Skin.cs src/AssetBundler.cs src/AndroidBuild.cs src/AndroidPack.cs src/AndroidForm.cs src/PhpScan.cs shared/UiSpec.cs
ls -la out/
