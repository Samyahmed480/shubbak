// شبّاك — مصدر التصميم الواحد | Shubbak — single source of design truth.
//
// This file is compiled into BOTH builds: the Windows EXE (src/, via build.sh) and
// the Ubuntu build (linux/app/, via ShubbakLinux.csproj). Every colour, size, step
// name and page title lives here, so a design change is made once and shows up on
// both platforms instead of drifting apart.
//
// No System.Drawing / Avalonia types here on purpose: the file has to compile in
// both projects, so colours are plain ARGB ints and sizes are plain numbers.
namespace Shubbak.Design
{
    // Code & Pixel palette: deep navy, bright blue, orange accent, white text.
    public static class Palette
    {
        public const int Bg = unchecked((int)0xFF050E1B);        // page background
        public const int BgGlow = unchecked((int)0xFF0A1E36);    // soft glow at the top of the page
        public const int GridLine = unchecked((int)0x0C182B);    // faint grid over the page
        public const int Sidebar = unchecked((int)0xFF081426);   // right sidebar + bottom wizard bar
        public const int SidebarLine = unchecked((int)0x142A44); // 1px divider beside the sidebar
        public const int Card = unchecked((int)0xFF0B1B31);      // card fill
        public const int CardBorder = unchecked((int)0xFF17304F); // card outline
        public const int Field = unchecked((int)0xFF071220);     // text box fill
        public const int FieldBorder = unchecked((int)0xFF244469); // text box / secondary button outline
        public const int FieldHover = unchecked((int)0xFF102842); // secondary button hover
        public const int Note = unchecked((int)0xFF0C223A);      // info bar fill
        public const int Selected = unchecked((int)0xFF0E2844);  // selected card / active nav item
        public const int Text = unchecked((int)0xFFF2F7FF);      // primary text
        public const int Muted = unchecked((int)0xFF93A9C7);     // secondary text
        public const int Hint = unchecked((int)0xFF7E96B6);      // hints, notes, captions
        public const int Blue = unchecked((int)0xFF29A3FF);      // primary action
        public const int BlueHover = unchecked((int)0xFF46B2FF);
        public const int BlueLight = unchecked((int)0xFF7AC8FF);
        public const int OnBlue = unchecked((int)0xFF04121F);    // text on the blue button
        public const int Orange = unchecked((int)0xFFFF6A1A);    // version, step pill
        public const int PillFill = unchecked((int)0xFF341809);
        public const int PillBorder = unchecked((int)0x78FF6A1A);
        public const int PillText = unchecked((int)0xFFFFBA8C);
        public const int Green = unchecked((int)0xFF35D07F);     // done step, success
        public const int Red = unchecked((int)0xFFFF6B6B);       // errors, wizard hint
        public const int FooterText = unchecked((int)0xFFCEDEF2); // sidebar credit
        public const int NavCircle = unchecked((int)0xFF244062);  // idle step circle
    }

    // Font families. Segoe UI is the Windows UI font: the Windows build uses it
    // directly, and the Ubuntu build asks for it first and falls back to the closest
    // Arabic-capable face a stock Ubuntu desktop has (Segoe UI itself is not shipped
    // with Ubuntu and cannot be bundled).
    public static class Fonts
    {
        public const string WindowsUi = "Segoe UI";
        public const string Ui = "Segoe UI, Noto Sans Arabic, DejaVu Sans";
        public const string Mono = "Consolas, DejaVu Sans Mono, monospace";
    }

    // Font sizes in points, same numbers on both platforms.
    public static class TypeScale
    {
        public const float Body = 9.75f;
        public const float CardTitle = 10f;
        public const float PageTitle = 16f;
        public const float PageSub = 9f;
        public const float FieldLabel = 9f;
        public const float OptionTitle = 9.75f;
        public const float OptionSub = 8.25f;
        public const float Note = 8.5f;
        public const float Nav = 9.75f;
        public const float Brand = 14f;
        public const float BrandVersion = 8.25f;
        public const float Pill = 8f;
        public const float WizButton = 11f;
        public const float BuildButton = 12f;
        public const float SecondaryButton = 9f;
    }

    // Geometry shared by both builds.
    public static class Metrics
    {
        public const int WindowWidth = 980;      // same window size on both platforms
        public const int WindowHeight = 640;
        public const int MinWindowWidth = 980;
        public const int MinWindowHeight = 640;
        public const int SidebarWidth = 212;
        public const int PageWidth = 708;
        public const int PageTopPad = 24;
        public const int PageSidePad = 30;
        public const int CardRadius = 10;
        public const int OptionRadius = 9;
        public const int NavHeight = 40;
        public const int NavGap = 44;
        public const int NavTop = 80;
        public const int WizardBarHeight = 64;
        public const int HeaderHeight = 66;   // title + step pill + subtitle block above the first card
    }

    // Wizard steps, in the order the sidebar shows them.
    public static class Steps
    {
        public const string Type = "نوع التطبيق";
        public const string Site = "المشروع";
        public const string Engine = "المحرك";
        public const string Logo = "اللوجو";
        public const string Splash = "شاشة البداية";
        public const string License = "الاشتراك والتثبيت";
        public const string Server = "وضع السيرفر";
        public const string Build = "الإنشاء";

        // Sidebar order (the numbers are the ones printed inside the circles).
        public static readonly string[] All = { Type, Site, Engine, Logo, Splash, License, Server, Build };
        public static readonly int[] Numbers = { 1, 2, 3, 4, 5, 6, 7, 8 };
    }

    // Page copy shared by both builds: titles, subtitles, step pills and buttons.
    // Long explanatory notes stay per-platform because they describe different things.
    public static class Copy
    {
        public const string AppName = "شبّاك";
        public const string VersionPrefix = "الإصدار ";
        public const string StepPillPrefix = "الخطوة ";
        public const string About = "عن شبّاك";

        // Printed on the generated app's start screen and in the sidebar footer.
        public const string DefaultCredit = "برمجة وتطوير سامي أحمد";
        public const string DefaultPhone = "01508090753";
        // Where a customer's fingerprint lands when they tap "send" in Shubbak-HWID.exe.
        public const string DefaultEmail = "codeandpixel@outlook.com";

        // Trial builds: every one of these is a default the vendor can change on step 6,
        // and the value he writes is what the customer's app shows.
        public const string DefaultDevName = "سامي أحمد";
        public const string TrialMessage = "انتهت الفترة التجريبية للبرنامج. للاستمرار في الاستخدام كلّم المطوّر.";
        public const string TrialWelcome = "أهلاً بيك. النسخة دي تجريبية — جرّبها براحتك، ولو عجبتك كلّم المطوّر للاشتراك.";
        public const int TrialWelcomeSeconds = 5;
        public const string TrialWelcomeTitle = "مرحباً في النسخة التجريبية";
        public const string TrialEndTitle = "انتهت الفترة التجريبية";

        // The subscription screen a trial customer sees: title, text, contact line, button.
        public const string SubTitle = "اشترك في نسخة كاملة";
        public const string SubText = "لو حابب تكمل على طول، كلّم المطوّر وهو يفعّلك نسخة كاملة.";
        public const string SubButton = "انسخ رقم المطوّر";

        // The WhatsApp call on the trial-ended screen: international digits + ready message.
        public const string WaNumber = "201508090753";
        public const string WaText = "التجربة بتاعة البرنامج خلصت، وعايز أشترك.";

        // Shown instead of the app when the machine's fingerprint is not in the subscription.
        public const string DeviceMismatch = "هذا البرنامج غير مخصص لهذا الجهاز.";

        public const string TypeTitle = "نوع التطبيق";
        public const string TypeSub = "إيه اللي هتحوّله لبرنامج ويندوز؟";

        public const string SiteTitle = "الموقع";
        public const string SiteSub = "اللينك أو مجلد الملفات اللي البرنامج الناتج هيفتحه.";

        public const string EngineTitle = "المحرك";
        public const string EngineSub = "نسخة PHP ومصدر ملفات PHP وقاعدة البيانات.";

        public const string LogoTitle = "لوجو البرنامج";
        public const string LogoSub = "الصورة اللي هتبقى أيقونة البرنامج الناتج، وتظهر في شاشة البداية.";

        public const string SplashTitle = "شاشة البداية";
        public const string SplashSub = "اللي بتظهر أول ما البرنامج الناتج يفتح، قبل ما الموقع يظهر.";

        public const string LicenseTitle = "الاشتراك والتثبيت";
        public const string LicenseSub = "مدة تشغيل البرنامج عند العميل، وشكل الملف النهائي (EXE أو Setup).";

        public const string ServerTitle = "وضع السيرفر";
        public const string ServerSub = "خلّي أجهزة تانية على نفس الراوتر تفتح التطبيق من المتصفح.";

        public const string BuildTitle = "إنشاء البرنامج";
        public const string BuildSub = "راجع اختياراتك، وبعدين اضغط زر الإنشاء واختار مكان حفظ ملف الـ EXE.";

        public const string Next = "التالي";
        public const string NextToBuild = "التالي: الإنشاء";
        public const string Back = "رجوع";
        public const string StartBuild = "إنشاء البرنامج";

        public static string StepPill(int step) { return StepPillPrefix + step; }

        // Title + subtitle + pill for a step, keyed by the step number used in Steps.Numbers.
        public static void Header(int step, out string title, out string sub)
        {
            switch (step)
            {
                case 1: title = TypeTitle; sub = TypeSub; return;
                case 2: title = SiteTitle; sub = SiteSub; return;
                case 3: title = EngineTitle; sub = EngineSub; return;
                case 4: title = LogoTitle; sub = LogoSub; return;
                case 5: title = SplashTitle; sub = SplashSub; return;
                case 6: title = LicenseTitle; sub = LicenseSub; return;
                case 7: title = ServerTitle; sub = ServerSub; return;
                default: title = BuildTitle; sub = BuildSub; return;
            }
        }
    }
}
