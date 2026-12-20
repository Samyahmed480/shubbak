# Shubbak (شبّاك)

[![GitHub stars](https://img.shields.io/github/stars/Samyahmed480/shubbak?style=social)](https://github.com/Samyahmed480/shubbak/stargazers)
[![latest release](https://img.shields.io/github/v/release/Samyahmed480/shubbak?label=release)](https://github.com/Samyahmed480/shubbak/releases/latest)

**شبّاك** بيحوّل موقعك لبرنامج ويندوز EXE واحد، والبرنامج نفسه بيشتغل على ويندوز وأوبونتو.

## التحميل (v10.10.13)

| النسخة | الملف | الحجم |
|---|---|---|
| ويندوز 7 فما فوق | [Shubbak-v10.10.13.exe](https://github.com/Samyahmed480/shubbak/releases/download/v10.10.13/Shubbak-v10.10.13.exe) | 527 KB |
| أوبونتو 22.04 و24.04 (amd64) | [Shubbak_10.10.13_amd64.deb](https://github.com/Samyahmed480/shubbak/releases/download/v10.10.13/Shubbak_10.10.13_amd64.deb) | 12.3 MB |
| أداة بصمة الجهاز (Hardware ID) | [Shubbak-HWID.exe](https://github.com/Samyahmed480/shubbak/releases/download/v10.10.13/Shubbak-HWID.exe) | 10 KB |
| السورس كود | [v10.10.13.zip](https://github.com/Samyahmed480/shubbak/archive/refs/tags/v10.10.13.zip) | 532 KB |

نسخة ويندوز: نزّل الملف ودوس عليه واشتغل. محتاج .NET Framework 4.8، وده موجود أصلاً في ويندوز 10 و11.

نسخة أوبونتو:
```
sudo apt install ./Shubbak_10.10.13_amd64.deb
shubbak
```

كل النسخ والبصمات (SHA-256) على صفحة [Releases](https://github.com/Samyahmed480/shubbak/releases/latest).

The Windows build needs .NET Framework 4.8 (built into Windows 10 and 11). The Ubuntu build is self-contained.

[العربية](#العربية) | [English](#english)

---

## العربية

**شبّاك** برنامج ويندوز (ملف EXE واحد) بيحوّل موقعك لتطبيق جاهز للتسليم للعميل. بتدخل لينك موقع، أو مجلد HTML، أو مشروع PHP + MySQL (مع ملف SQL)، وبتطلّع منه:

| المدخل | EXE (ويندوز) | APK (أندرويد) | AAB (Google Play) |
|---|---|---|---|
| لينك موقع | نعم | نعم | نعم |
| مجلد HTML / ملفات ثابتة | نعم | نعم | نعم |
| مشروع PHP + MySQL | نعم (PHP و MariaDB جوّه البرنامج) | نعم (PHP و MariaDB شغّالين جوّه التطبيق) | نعم |

### المميزات
- يشتغل على أي جهاز ويندوز 7 فما فوق (32 و64 بت) من غير تثبيت حاجة، وأوفلاين.
- تطبيق PHP على الأندرويد بيشغّل PHP و MariaDB جوّه التطبيق نفسه (أوفلاين)، مش مجرد فتح لينك.
- بيحمّل ملفات CDN (Font Awesome، خطوط Google، jQuery...) ويضمّنها تلقائي عشان التطبيق يشتغل من غير نت.
- بيكتشف ملف SQL واسم قاعدة البيانات ويوزر وباسورد القاعدة من إعدادات المشروع نفسه.
- بيعمل مفتاح توقيع لكل تطبيق ويحفظه، ويعيد استخدامه في التحديثات، ورقم البناء بيزيد لوحده.
- نظام اشتراك اختياري (أوفلاين أو بسيرفر PHP)، وملف Setup للعملاء.

### البناء من الكود
المترجم: .NET SDK (Roslyn csc) مع مراجع net48.
```
bash build.sh            # بيطلّع out/Shubbak-v*.exe
```
قوالب الأندرويد للـlink والـstatic (`android/embed/link.apk`, `link.aab`, `static.apk`, `static.aab`) بقت في المستودع عشان البناء يشتغل من أي مكان. قوالب PHP لسه نواتج بناء مش في المستودع (حجمها كبير)، وبتتولّد بـ:
```
python3 android/gen.py --template --kind php --input DIR --dump x.sql --name SHUBBAK_APP_NAME --package com.shubbak.tpl --out OUT
```
وده محتاج Android SDK build-tools و JDK 17 و bundletool. تطبيق الأندرويد بيستخدم ملفات PHP و MariaDB مبنية لأندرويد (من حزم Termux) في `jni/<abi>` ولازم تتجهّز بنفسك.

### نسخة لينكس (أوبونتو)
فيه نسخة من شبّاك بتشتغل على أوبونتو 22.04 و24.04، وتطلّع نفس ملف الـ EXE بتاع ويندوز. المصدر في `linux/`، والحزمة الجاهزة `.deb` بتتثبّت بالأمر:
```
sudo apt install ./Shubbak_10.10.13_amd64.deb
shubbak
```
النسخة دي مدمجة (مش محتاجة تثبيت .NET) وبتحوّل الرابط والمجلدات ومشاريع PHP. **تصدير أندرويد (APK/AAB) على ويندوز بس دلوقتي**، ونسخة أوبونتو بتطلّع ملف EXE ويندوز بس. نظام الاشتراك كمان مش موجود فيها لسه.

### مكوّنات الأندرويد
المصدر في `android/tpl` (خدمة Foreground تشغّل `php -S` و `mariadbd` على unix socket بس، وبيانات المشروع ما بتتمسحش في التحديث). التعبئة والتوقيع بدون Java في `src/AndroidPack.cs` و `src/AndroidBuild.cs`.

### ملاحظات قانونية
البرنامج بيوزّع مع التطبيقات PHP و MariaDB (GPL/LGPL وتراخيص أخرى) وFirefox ESR في نسخة ويندوز. لازم تحط إشعارات التراخيص عند التوزيع.

---

## English

**Shubbak** is a single-EXE Windows tool that turns a website into a ready-to-ship app. Give it a site link, an HTML folder, or a PHP + MySQL project (with a SQL dump), and export it as:

| Input | EXE (Windows) | APK (Android) | AAB (Google Play) |
|---|---|---|---|
| Site link | yes | yes | yes |
| HTML / static folder | yes | yes | yes |
| PHP + MySQL project | yes (PHP and MariaDB inside) | yes (PHP and MariaDB run inside the app) | yes |

### Features
- Runs on any Windows 7+ PC (32 and 64 bit), fully offline, nothing to install.
- The Android PHP app runs PHP and MariaDB inside the app itself, offline. It does not just load a URL.
- Finds CDN assets (Font Awesome, Google Fonts, jQuery, ...) and bundles them so the app works with no internet.
- Detects the SQL dump and reads the database name, user, password and host from the project's own config.
- Creates one signing key per app, stores it, reuses it for updates, and raises the build number automatically.
- Optional subscription/licence gate (offline or PHP server) and a Setup installer for customers.

### Build from source
Needs the .NET SDK (Roslyn `csc`) with net48 reference assemblies.
```
bash build.sh            # produces out/Shubbak-v*.exe
```
The link and static Android templates (`android/embed/link.apk`, `link.aab`, `static.apk`, `static.aab`) are in the repo so the build works anywhere. The PHP templates are still build outputs kept out of the repo (they are large); generate them with:
```
python3 android/gen.py --template --kind php --input DIR --dump x.sql --name SHUBBAK_APP_NAME --package com.shubbak.tpl --out OUT
```
This needs the Android SDK build-tools, JDK 17 and bundletool. The Android PHP/MariaDB binaries (Termux builds) go in `jni/<abi>` and you have to prepare them yourself.

### Linux (Ubuntu) version
Shubbak also runs on Ubuntu 22.04 and 24.04 and produces the same Windows EXE. Source is in `linux/`; the ready package installs with:
```
sudo apt install ./Shubbak_10.10.13_amd64.deb
shubbak
```
It is self-contained (no .NET install needed) and covers link, HTML folder and PHP projects. **Android export (APK/AAB) is Windows-only for now**: the Ubuntu build produces the Windows EXE only. The licence mode is not in the Linux build yet either.

### Android parts
Template source is in `android/tpl`: a foreground service runs `php -S` and `mariadbd` on a unix socket only, and project data is kept across updates. Offline patching and signing (no Java needed) is in `src/AndroidPack.cs` and `src/AndroidBuild.cs`.

### Legal
Apps built with it ship PHP and MariaDB (GPL/LGPL and other licences), and Firefox ESR in the Windows build. Include the licence notices when you distribute.

Built by Samy Ahmed (سامي أحمد).
