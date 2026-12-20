#!/bin/bash
# Builds Shubbak-HWID.apk — the Android hardware-ID window (aapt2 + javac + d8 + apksigner).
set -e
cd "$(dirname "$0")"
T=${ANDROID_TOOLS:-$HOME/and}
BT=$T/sdk/build-tools/36.0.0
JAR=$T/sdk/platforms/android-36/android.jar
JAVA=$T/jdk-17.0.21.1+2/bin
OUT=../../out
mkdir -p "$OUT" build/gen build/classes build/dex
"$BT/aapt2" compile --dir res -o build/res.zip
"$BT/aapt2" link -o build/base.apk -I "$JAR" --manifest AndroidManifest.xml build/res.zip \
  --java build/gen --min-sdk-version 21 --target-sdk-version 34
"$JAVA/javac" -source 8 -target 8 -encoding UTF-8 -nowarn -classpath "$JAR" -d build/classes $(find src build/gen -name '*.java')
"$BT/d8" --lib "$JAR" --min-api 21 --output build/dex $(find build/classes -name '*.class')
cp build/base.apk build/unsigned.apk
(cd build && zip -q -j unsigned.apk dex/classes.dex)
"$BT/zipalign" -f 4 build/unsigned.apk build/aligned.apk

KS=$OUT/shubbak-hwid.jks
PW=$OUT/shubbak-hwid.password.txt
if [ ! -f "$KS" ]; then
  P=$(head -c 18 /dev/urandom | base64 | tr -d '/+=')
  printf '%s\n%s\n' "$P" "$P" > "$PW"
  "$JAVA/keytool" -genkeypair -keystore "$KS" -alias shubbak -keyalg RSA -keysize 2048 -validity 10000 \
    -storepass:file "$PW" -keypass:file "$PW" -dname "CN=Shubbak HWID,O=Shubbak,C=EG"
fi
"$BT/apksigner" sign --ks "$KS" --ks-key-alias shubbak --ks-pass file:"$PW" --key-pass file:"$PW" \
  --out "$OUT/Shubbak-HWID.apk" build/aligned.apk
"$BT/apksigner" verify "$OUT/Shubbak-HWID.apk"
echo "OK $OUT/Shubbak-HWID.apk $(stat -c%s "$OUT/Shubbak-HWID.apk") bytes"
