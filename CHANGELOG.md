# شبّاك v10.10.2

- تحذير نسخة PHP: لو اخترت PHP 7.x والمشروع فيه كود PHP 8 (match, ?->, enum, str_contains...) بيحذّرك قبل الإنشاء وبيرجّعك لاختيار PHP 8.2.

# شبّاك v10.10.1

- البورت أوتوماتيك: لو البورت المختار مشغول بيجرب اللي بعده (لحد 50) وبعدين أي بورت فاضي، والعنوان وكود QR بيظهروا بالبورت الفعلي.

# شبّاك v10.10.0

## الجديد
- **وضع الشبكة المحلية (اختياري، لبرنامج ويندوز EXE):** خانة في صفحة الإنشاء (كلمة سر اختيارية وبورت). وقت فتح البرنامج بيسأل: وضع السيرفر أو وضع لوحده، وبيفتكر الاختيار (Ctrl عند الفتح لتغييره). في السيرفر: باقي الأجهزة على نفس الراوتر تشوف التطبيق من المتصفح بس، كلها على نفس بيانات PHP وقاعدة البيانات اللي على الجهاز الرئيسي. بيظهر العنوان وكود QR، وكلمة السر بتتحفظ مشفّرة (SHA-256) جوه الـ EXE. حدود: PHP المدمج بيخدم طلب واحد في المرة (مناسب لعدد أجهزة صغير)، والاتصال HTTP عادي من غير تشفير.

# شبّاك v10

## الجديد في v10
1. **الاشتراك (صفحة 7):** مدة بالأيام من أول تشغيل / تاريخ انتهاء / بدون مدة، عدد الأجهزة، طريقة التحقق (أوفلاين جهاز واحد، أو سيرفر PHP)، وبعد الانتهاء يفتح رابط موقع أو صفحة HTML (اسحب الملف) أو رسالة.
   - أوفلاين: بيحفظ أول تشغيل وآخر وقت وبصمة الجهاز في lic.dat، بيرفض لو الساعة رجعت لورا (10 دقايق+) أو لو البصمة اتغيرت. حدود: النسخة المتفرّغة على جهاز تاني تبدأ من الأول، العدد 2+ محتاج سيرفر.
   - سيرفر: بيبعت lic + dev + max لرابط check.php، والملف license-server.php بيتحفظ جنب البرنامج. فترة سماح 3 أيام لو النت قطع.
2. **ملف Setup:** EXE واحد / Setup / الاتنين. الـ Setup بيثبّت في %LocalAppData%\Programs\<الاسم>، اختصار سطح المكتب وقائمة ابدأ، Uninstall في Apps & features، وبرنامج إزالة بيسأل: تمسح البيانات ولا تحتفظ بيها (الافتراضي: احتفظ).
3. تحذير VC++ بيظهر في رسالة مستقلة بعد الإنشاء.

# شبّاك v9.1

## الجديد في v9.1
1. **إصلاح شاشة ERR_CONNECTION_REFUSED** في برامج PHP: مراقب بيعيد تشغيل PHP لو وقع (لحد 5 مرات)، ولو فشل بيعرض صفحة خطأ عربي فيها مكان السجلات وآخر سطور منها بدل صفحة المتصفح الفاضية. stderr بتاع PHP بيتسجل في php-stderr.log.
2. الانتظار على البورت بقى Connect عادي (كان BeginConnect + Connected، وده ماكانش بيكتشف البورت على Wine).
3. نافذة التطبيق: لو المتصفح سلّم النافذة لعملية تانية وخرج، البرنامج مابقاش يقفل السيرفرات (بيستنى قفل ملف lockfile بتاع البروفايل).
4. حقل **رقم الإصدار** في صفحة الإنشاء (الافتراضي 1.0.0)، بيتكتب في File version / Product version للـ EXE الناتج.
5. رقم إصدار شبّاك نفسه في العنوان وفي الشريط الجانبي.

# شبّاك v9

برنامج ويندوز: تحدد مجلد موقعك (أو لينك)، والبرنامج يطلعلك ملف EXE واحد يفتح الموقع في نافذة لوحده،
ومعاه PHP وقاعدة البيانات لو الموقع PHP.

## الجديد في v9

1. **النافذة بتفتح مكبرة (Maximized)** — النافذة بقت قابلة للتكبير وبتفتح على الشاشة كلها،
   والمحتوى بيتوسّط أفقيًا بدل ما يلزق في ناحية ويسيب فراغ كبير.
2. **السحب والإفلات بقى ليه سبب واضح واتصلح**:
   - كل عنصر في الشاشة بقى مسجّل كهدف إفلات لوحده (AllowDrop + DragEnter/DragOver/DragLeave/DragDrop)،
     والإفلات بيتم على الخانة اللي الماوس فوقها بالظبط (مجلد الموقع، ملف SQL، مجلد PHP، مجلد MariaDB).
   - **المسار التاني WM_DROPFILES**: البرنامج بيسمح للرسايل `WM_DROPFILES` و`WM_COPYDATA` و
     `WM_COPYGLOBALDATA` تعدّي من فلتر ويندوز (ChangeWindowMessageFilterEx). ده اللي بيخلي الإفلات
     يشتغل لو البرنامج فتح «كمسؤول» وExplorer مش مفتوح كمسؤول (UIPI كان بيمنع الإفلات تمامًا).
   - **علامة واضحة أثناء السحب**: إطار برتقالي متقطع حوالين الصفحة + شريط «سيبها هنا»،
     وفيه مناطق إفلات ظاهرة (إطار متقطع) في صفحة المحرك وصفحة المشروع.
   - **سجل تشخيص**: كل محاولة إفلات بتتكتب في `%TEMP%\shubbak-drop.log`.
     لو الإفلات لسه مش شغال عندك، ابعتلي الملف ده: لو مفيش سطور فيه يبقى ويندوز نفسه مش بيبعت الرسالة.
3. **الخانات بقت فيها نص إرشادي رمادي حقيقي (Placeholder)** — مش قيمة جوه الخانة.
   النص ده Label رمادي بيتشال أول ما تدوس على الخانة، فمستحيل يدخل في البناء كمسار.
4. **اكتشاف تلقائي للمشروع** — أول ما تختار مجلد (أو تسحبه):
   - يعرف إذا كان موقع PHP ولا ملفات ثابتة ويظبط نوع المشروع لوحده.
   - يدوّر على ملف الإعدادات (`config.php`, `wp-config.php`, `includes/config.php`,
     `application/config/database.php`, `.env` ...) ويقرأ منه اسم القاعدة والمستخدم والباسورد والهوست.
   - يدوّر على ملف `.sql` جوه المجلد ويحطه في خانة SQL لوحده.
   - بيكتبلك سطر أخضر: «اكتشاف تلقائي: ...» فيه اللي لقاه ومن أنهي ملف.
   - الحقول كلها اختيارية: لو مفيش ملف إعدادات، اسم القاعدة بيبقى اسم المجلد والمستخدم `root`.
5. **نافذة اختيار المجلد بقت نافذة Explorer الحديثة** (IFileOpenDialog) بدل النافذة القديمة
   الضيقة اللي كانت بتبان باهتة/معكوسة. لو النافذة الجديدة فشلت لأي سبب، بيرجع للقديمة.
6. **معلومات الملف (Properties → Details) بقت صح** — كل بناء بيكتب Version Resource حقيقي:
   - File description / Product name = اسم المشروع (مثال `mystore`)،
   - Company = `Code & Pixel`، Copyright = الكريديت اللي كتبته + `/ Code & Pixel`،
   - Original filename = اسم ملف الـ EXE الناتج،
   - File/Product version = رقم بيتغير مع كل بناء (`1.0.<يوم>.<ثانية/2>`).
   مفيش حقول جديدة في الواجهة: القيم دي كلها مشتقة من بياناتك.
   (السبب إنها كانت فاضية: الـ launcher اللي بيتحقن كان بياخد نسخة الـ VERSIONINFO الافتراضية
   بتاعة المترجم — 0.0.0.0 وSiteApp.exe — والكود مكانش بيستبدلها.)

## اللي اتأكد فعلاً (Wine 11.22 + wine-mono، مش ويندوز حقيقي)

- البرنامج بيفتح **مكبر** على شاشة 1366×768 والمحتوى متوسّط (صور `v9-type.png`, `v9-site.png`,
  `v9-engine.png`, `v9-build.png` كلها من البرنامج المبني نفسه).
- **الإفلات شغال فعلاً**: اتبعتت رسالة `WM_DROPFILES` حقيقية للنافذة بمجلد موقع تجريبي،
  والخانة اتملت والاكتشاف التلقائي قرأ `includes/config.php`:
  القاعدة `shopdb`، المستخدم `shopuser`، الباسورد، وملف `database/dump.sql`.
  الصورة `v9-drop.png` هي النتيجة بعد الإفلات، والسجل فيه:
  `WM_DROPFILES on BuilderForm -> 1 item(s)` ثم `auto-detect ... db=shopdb user=shopuser`.
- **الاكتشاف التلقائي** اتأكد على مجلد فيه `index.php` + `includes/config.php` (mysqli) + `dump.sql`:
  `php=True config=includes/config.php hasDb=True db=shopdb user=shopuser pass=(set) sql=database/dump.sql`.
- **معلومات الملف**: اتبنى EXE تجريبي واتقرأ الـ VERSIONINFO من جواه بالبايت:
  `FileDescription: Shop Demo`, `CompanyName: Code & Pixel`,
  `LegalCopyright: © 2026 برمجة وتطوير سامي أحمد / Code & Pixel`,
  `OriginalFilename: out-test4.exe`, `FileVersion: 1.0.332.26833`, و`VS_FIXEDFILEINFO` مظبوط.
  وفيه نسخة واحدة بس من الريسورس (الافتراضية اتشالت).
- نص الـ Placeholder ظاهر رمادي في الخانات الفاضية (مش قيمة)، وصور الصفحات بتوضحه.

## اللي لسه محتاج تأكيد على ويندوز حقيقي

- **السحب والإفلات من Explorer الحقيقي**: اتأكد إن البرنامج بيستقبل رسالة الإفلات ويتصرف عليها،
  لكن السحب نفسه من Explorer مش ممكن أعمله على Wine. لو مش شغال: ابعت `%TEMP%\shubbak-drop.log`.
- **سلوك كاش أيقونات ويندوز** و`SHChangeNotify` وزر «امسح كاش الأيقونات» (من v8، ويندوز فقط).
- **شكل نافذة اختيار المجلد الجديدة** على ويندوز 10/11 (على Wine ظهرت، لكن شكلها النهائي على ويندوز مش متأكد).
- **شكل النص العربي** في Properties → Details على ويندوز (الرندر جوه الـ EXE اتأكد بالبايت، والعرض نفسه على ويندوز مش متأكد).

## الملفات

- `Shubbak-v9.exe` — البرنامج (ويندوز 7/10/11، .NET Framework 4.8 الموجود أصلاً).
- `src/` — السورس: `Program.cs` (الواجهة)، `DropKit.cs` (الإفلات + الـ placeholder + نافذة المجلد)،
  `AutoDetect.cs` (اكتشاف المشروع)، `VersionRes.cs` (معلومات الملف)، `BundleBuild.cs`، `BuildCore.cs`،
  `ConfigRewrite.cs`، `Runtimes.cs`، `Launcher.cs`، `Bundle.cs`، `LogoEditor.cs`، `ImageLoader.cs`.
- `build.sh` — طريقة البناء (Roslyn + .NET Framework 4.8 reference assemblies).
- `tools/` — أدوات اختبار: `V9Test.cs` (فحص الاكتشاف + معلومات الملف + إفلات حقيقي)،
  `verdump.py` (قراءة VERSIONINFO)، `pedump.py` (قراءة موارد الـ PE).

## v10.10.3
- Server mode (LAN) in its own section with on/off switch, password, port, auto-select toggle.
- Step 7 scrolls on small screens; status text no longer clipped.
- Real LAN IP first (virtual adapters last), QR in startup window, firewall rule help.

## v10.10.4
- Server mode is its own wizard step (7) before Create (8); summary shows it.

## v10.10.5
- **Ubuntu build fixed:** the GUI threw "Call from invalid thread" on every folder build and never produced an EXE, because StartBuild read the DB text boxes inside Task.Run. The values are captured before the background work starts now.
- **PHP projects build again:** the build used to stop whenever the project's own DB settings already matched the boxes, which is the normal case because the GUI fills them from the project config. It now stops only when the project has no DB name anywhere.
- The DB password gets the same auto-detect fallback from the project that the name and user already had.
- The Ubuntu build produces the Windows EXE only: Android export (APK/AAB) is Windows-only for now.

## v10.10.6
- **نسخة أوبونتو بقت بنفس تصميم نسخة ويندوز:** نفس الشريط الجانبي بالخطوات المرقّمة (نوع التطبيق، المشروع، المحرك، اللوجو، شاشة البداية، الإنشاء)، نفس الألوان (كحلي غامق + أزرق + برتقالي)، نفس ترتيب الصفحات ونفس عناوينها، ونفس أزرار «التالي / رجوع» و«إنشاء البرنامج».
- **مصدر تصميم واحد:** `shared/UiSpec.cs` بيتجمّع في النسختين (ويندوز وأوبونتو)، فالألوان والمقاسات وأسماء الخطوات ونصوص العناوين بتتغيّر من مكان واحد وتظهر في الاتنين.
- نسخة أوبونتو: صفحة «المحرك» بقت فيها اختيار مجلد PHP ومجلد MariaDB زي ويندوز، وصفحة «اللوجو» و«شاشة البداية» بمعاينة للشعار والكريديت.
- خطوتا «الاشتراك والتثبيت» و«وضع السيرفر» ظاهرين في شريط نسخة أوبونتو بلون باهت لأنهم موجودين في ويندوز بس.
- سلوك نسخة ويندوز ما اتغيرش.
