# شبّاك على لينكس | Shubbak on Linux

نسخة أوبونتو من شبّاك. نفس الفكرة: تدخل رابط موقع، أو مجلد HTML، أو مشروع PHP + MySQL، وتطلع منه ملف EXE واحد لعميلك على ويندوز.

The Ubuntu version of Shubbak. Same idea as the Windows builder: give it a site link, an HTML folder, or a PHP + MySQL project, and get a single Windows EXE for your customer.

## التشغيل | Running it

الحزمة الجاهزة (`.deb`) هي الطريقة العادية:

```
sudo apt install ./Shubbak_10.10.10_amd64.deb
shubbak
```

أو من قائمة البرامج: **شبّاك**.

The ready-made `.deb` is the normal way. It is self-contained: no .NET install, no extra packages beyond what a stock Ubuntu desktop already has (`libx11-6`, `libice6`, `libsm6`, `libfontconfig1`, `libfreetype6`, `libstdc++6`, `libgcc-s1`).

## البناء من الكود | Building from source

Needs: `.NET 8 SDK`, `curl`, `unzip`, `python3`. No root and no Windows.

```
cd linux
bash build.sh
```

`build.sh` does three things:

1. Downloads the .NET Framework 4.8 reference assemblies.
2. Compiles the three small **Windows** launcher stubs (`SiteApp.exe`, `BundleApp.exe`, `SetupApp.exe`) from `../src` with the .NET SDK's C# compiler. Every customer EXE is one of these stubs with the site's files appended to it, so they must be built before the app can build anything.
3. Publishes the Linux app itself (trimmed, self-contained) to `linux/out/shubbak`.

## ليه فيه كود ويندوز هنا؟ | Why is there Windows code here?

البرنامج اللي بتستخدمه بيتشغّل على لينكس، لكن الملف اللي بتسلّمه للعميل لازم يشتغل على ويندوز. عشان كده:

* The app you run is Linux-native (Avalonia UI, .NET 8).
* The EXE it produces is assembled from the prebuilt Windows stubs plus a zip payload, so nothing has to be compiled on the fly and no Windows machine is needed at build time.
* Icon and version stamping are written straight into the PE resource section in C# (`app/Core/PeRes.cs`), replacing the Win32 `UpdateResource` calls the Windows build uses.

## إعدادات قاعدة البيانات | Database settings

For a PHP project, Shubbak rewrites the database settings **inside the copy** it bundles; the project folder on disk is never touched. It understands:

* `define('DB_NAME', '...')` and the `wp-config.php` style with spaces
* plain variables (`$dbname`, `$user`, `$pass`), including several on one line
* array keys (`'database' => '...'`, `'username' => ...`)
* connection calls with literal arguments (`mysqli_connect`, `new mysqli`, `new PDO`)
* DSN strings and `.env` files

If it cannot find the database name, the build **stops** with an error instead of producing a copy that points at the wrong database.

## اللي لسه مش موجود | Not there yet

* **تصدير أندرويد (APK / AAB) على ويندوز بس دلوقتي.** نسخة أوبونتو بتطلّع ملف EXE ويندوز بس، ومفيش فيها تصدير APK ولا AAB خالص.
  **Android export (APK / AAB) is Windows-only for now.** The Ubuntu build produces the Windows EXE only; it cannot make an APK or an AAB.
* The owner/licence (subscription) mode from the Windows build is not in the Linux port yet.
