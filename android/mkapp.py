#!/usr/bin/env python3
"""Shubbak Android export: builds a signed APK and AAB (WebView wrapper) from a site URL + logo.
usage: mkapp.py --url https://site --name "اسم" --logo logo.png --package com.x.app --out outdir
       [--version 1.0.0] [--code 1] [--keystore f.jks --alias a --storepass-file f] [--color #0B1B2E]"""
import argparse, os, re, shutil, subprocess, sys, zipfile, secrets, glob, json
from urllib.parse import urlparse
from PIL import Image

HOME = os.path.expanduser("~")
AND = os.environ.get("ANDROID_TOOLS", os.path.join(HOME, "and"))
SDK = os.path.join(AND, "sdk")
JAVA_HOME = glob.glob(os.path.join(AND, "jdk-17*"))[0]
BT = os.path.join(SDK, "build-tools", "36.0.0")
ANDROID_JAR = os.path.join(SDK, "platforms", "android-36", "android.jar")
BUNDLETOOL = os.path.join(AND, "bundletool.jar")
ENV = dict(os.environ, JAVA_HOME=JAVA_HOME, PATH=os.path.join(JAVA_HOME, "bin") + os.pathsep + os.environ["PATH"])

def run(cmd, **kw):
    r = subprocess.run(cmd, env=ENV, capture_output=True, text=True, **kw)
    if r.returncode != 0:
        raise SystemExit("FAILED: %s\n%s%s" % (" ".join(cmd[:3]), r.stdout[-1500:], r.stderr[-1500:]))
    return r.stdout

def xml_esc(s): return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace('"', '\\"').replace("'", "\\'")

JAVA = r'''package %(pkg)s;

import android.app.Activity;
import android.app.DownloadManager;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.Environment;
import android.view.View;
import android.webkit.*;

public class MainActivity extends Activity {
    private WebView web;
    private ValueCallback<Uri[]> chooser;
    private String startUrl;
    private String startHost;

    private static String bare(String h) { return h == null ? "" : (h.startsWith("www.") ? h.substring(4) : h); }

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        startUrl = getString(R.string.start_url);
        startHost = bare(Uri.parse(startUrl).getHost());
        web = new WebView(this);
        android.widget.FrameLayout box = new android.widget.FrameLayout(this);
        box.setBackgroundColor(android.graphics.Color.parseColor(getString(R.string.bar_color)));
        box.addView(web, new android.widget.FrameLayout.LayoutParams(-1, -1));
        setContentView(box);
        // Android 15+ draws apps edge to edge: keep the page clear of the status bar, nav bar and keyboard
        box.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() {
            @Override public android.view.WindowInsets onApplyWindowInsets(View v, android.view.WindowInsets in) {
                v.setPadding(in.getSystemWindowInsetLeft(), in.getSystemWindowInsetTop(), in.getSystemWindowInsetRight(), in.getSystemWindowInsetBottom());
                return in;
            }
        });
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setDatabaseEnabled(true);
        s.setAllowFileAccess(false);
        s.setUseWideViewPort(true);
        s.setLoadWithOverviewMode(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_COMPATIBILITY_MODE);
        s.setBuiltInZoomControls(false);
        CookieManager cm = CookieManager.getInstance();
        cm.setAcceptCookie(true);
        cm.setAcceptThirdPartyCookies(web, true);
        web.setWebViewClient(new WebViewClient() {
            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) {
                Uri u = r.getUrl();
                String sc = u.getScheme() == null ? "" : u.getScheme();
                if (sc.equals("retry")) { v.loadUrl(startUrl); return true; }
                if (sc.equals("http") || sc.equals("https")) {
                    if (bare(u.getHost()).equals(startHost)) return false;
                    try { startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (Exception e) { }
                    return true;
                }
                try { startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (Exception e) { }
                return true;
            }
            @Override public void onReceivedError(WebView v, WebResourceRequest r, WebResourceError e) {
                if (r.isForMainFrame()) {
                    String html = "<html><head><meta name='viewport' content='width=device-width,initial-scale=1'></head>" +
                        "<body style='font-family:sans-serif;text-align:center;padding:60px 24px;background:#f4f6fa;color:#122'>" +
                        "<h2>" + getString(R.string.offline_title) + "</h2><p>" + getString(R.string.offline_text) + "</p>" +
                        "<p><a href='retry://now' style='display:inline-block;padding:12px 28px;background:#ff6a1a;color:#fff;border-radius:8px;text-decoration:none'>" +
                        getString(R.string.retry) + "</a></p></body></html>";
                    v.loadDataWithBaseURL(null, html, "text/html", "UTF-8", null);
                }
            }
        });
        web.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onShowFileChooser(WebView w, ValueCallback<Uri[]> cb, FileChooserParams p) {
                if (chooser != null) chooser.onReceiveValue(null);
                chooser = cb;
                try { startActivityForResult(p.createIntent(), 7); }
                catch (Exception e) { chooser = null; return false; }
                return true;
            }
        });
        web.setDownloadListener(new DownloadListener() {
            @Override public void onDownloadStart(String url, String ua, String cd, String mime, long len) {
                try {
                    DownloadManager.Request q = new DownloadManager.Request(Uri.parse(url));
                    q.setMimeType(mime);
                    q.addRequestHeader("Cookie", CookieManager.getInstance().getCookie(url));
                    q.addRequestHeader("User-Agent", ua);
                    q.setNotificationVisibility(DownloadManager.Request.VISIBILITY_VISIBLE_NOTIFY_COMPLETED);
                    q.setDestinationInExternalPublicDir(Environment.DIRECTORY_DOWNLOADS, URLUtil.guessFileName(url, cd, mime));
                    ((DownloadManager) getSystemService(DOWNLOAD_SERVICE)).enqueue(q);
                } catch (Exception e) { try { startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); } catch (Exception e2) { } }
            }
        });
        if (b != null) web.restoreState(b); else web.loadUrl(startUrl);
    }

    @Override protected void onSaveInstanceState(Bundle o) { super.onSaveInstanceState(o); web.saveState(o); }

    @Override protected void onActivityResult(int req, int res, Intent d) {
        if (req == 7 && chooser != null) {
            chooser.onReceiveValue(WebChromeClient.FileChooserParams.parseResult(res, d));
            chooser = null;
        } else super.onActivityResult(req, res, d);
    }

    @Override public void onBackPressed() { if (web.canGoBack()) web.goBack(); else super.onBackPressed(); }
    @Override protected void onPause() { super.onPause(); CookieManager.getInstance().flush(); }
}
'''

MANIFEST = '''<?xml version="1.0" encoding="utf-8"?>
<manifest xmlns:android="http://schemas.android.com/apk/res/android" package="%(pkg)s">
    <uses-permission android:name="android.permission.INTERNET" />
    <uses-permission android:name="android.permission.ACCESS_NETWORK_STATE" />
    <uses-permission android:name="android.permission.WRITE_EXTERNAL_STORAGE" android:maxSdkVersion="28" />
    <application android:label="@string/app_name" android:icon="@mipmap/ic_launcher" android:roundIcon="@mipmap/ic_launcher"
        android:allowBackup="false" android:usesCleartextTraffic="true" android:supportsRtl="true"
        android:theme="@style/AppTheme" android:hardwareAccelerated="true">
        <activity android:name=".MainActivity" android:exported="true"
            android:configChanges="orientation|screenSize|keyboardHidden|smallestScreenSize|screenLayout|uiMode|layoutDirection"
            android:windowSoftInputMode="adjustResize">
            <intent-filter>
                <action android:name="android.intent.action.MAIN" />
                <category android:name="android.intent.category.LAUNCHER" />
            </intent-filter>
        </activity>
    </application>
</manifest>
'''

def make_icons(logo, res, color):
    img = Image.open(logo).convert("RGBA")
    # legacy icons: logo on a rounded-free square of the brand colour (keeps transparent logos readable)
    bg = tuple(int(color[i:i + 2], 16) for i in (1, 3, 5))
    def square(size, pad):
        c = Image.new("RGBA", (size, size), bg + (255,))
        inner = int(size * (1 - 2 * pad))
        t = img.copy(); t.thumbnail((inner, inner), Image.LANCZOS)
        c.alpha_composite(t, ((size - t.width) // 2, (size - t.height) // 2))
        return c
    for d, sz in (("mdpi", 48), ("hdpi", 72), ("xhdpi", 96), ("xxhdpi", 144), ("xxxhdpi", 192)):
        os.makedirs(os.path.join(res, "mipmap-" + d), exist_ok=True)
        square(sz, 0.12).save(os.path.join(res, "mipmap-%s" % d, "ic_launcher.png"))
    # adaptive icon (Android 8+): the logo must sit inside the centre 66% safe zone of a 108dp canvas
    os.makedirs(os.path.join(res, "drawable-xxxhdpi"), exist_ok=True)
    fg = Image.new("RGBA", (432, 432), (0, 0, 0, 0))
    t = img.copy(); t.thumbnail((250, 250), Image.LANCZOS)
    fg.alpha_composite(t, ((432 - t.width) // 2, (432 - t.height) // 2))
    fg.save(os.path.join(res, "drawable-xxxhdpi", "ic_fg.png"))
    os.makedirs(os.path.join(res, "mipmap-anydpi-v26"), exist_ok=True)
    open(os.path.join(res, "mipmap-anydpi-v26", "ic_launcher.xml"), "w").write(
        '<?xml version="1.0" encoding="utf-8"?>\n<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">\n'
        '<background android:drawable="@color/icon_bg"/>\n<foreground android:drawable="@drawable/ic_fg"/>\n</adaptive-icon>\n')

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--url", required=True); ap.add_argument("--name", required=True)
    ap.add_argument("--logo", required=True); ap.add_argument("--package", required=True)
    ap.add_argument("--out", required=True); ap.add_argument("--version", default="1.0.0")
    ap.add_argument("--code", type=int, default=1); ap.add_argument("--color", default="#0B1B2E")
    ap.add_argument("--keystore"); ap.add_argument("--alias", default="upload"); ap.add_argument("--storepass-file")
    a = ap.parse_args()
    if not re.match(r"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$", a.package): raise SystemExit("bad package id: " + a.package)
    u = urlparse(a.url)
    if u.scheme not in ("http", "https") or not u.netloc: raise SystemExit("url must start with http:// or https://")
    out = os.path.abspath(a.out); os.makedirs(out, exist_ok=True)
    w = os.path.join(out, "_work"); shutil.rmtree(w, ignore_errors=True)
    res = os.path.join(w, "res"); src = os.path.join(w, "src", *a.package.split(".")); gen = os.path.join(w, "gen"); cls = os.path.join(w, "cls")
    for d in (res, src, gen, cls): os.makedirs(d, exist_ok=True)
    os.makedirs(os.path.join(res, "values"), exist_ok=True)
    open(os.path.join(res, "values", "strings.xml"), "w", encoding="utf-8").write(
        '<?xml version="1.0" encoding="utf-8"?>\n<resources>\n<string name="app_name">%s</string>\n<string name="start_url">%s</string>\n'
        '<string name="offline_title">مفيش اتصال بالإنترنت</string>\n<string name="offline_text">اتأكد من النت وجرّب تاني.</string>\n<string name="bar_color">%s</string>\n<string name="retry">إعادة المحاولة</string>\n</resources>\n'
        % (xml_esc(a.name), xml_esc(a.url), a.color))
    open(os.path.join(res, "values", "colors.xml"), "w").write('<?xml version="1.0" encoding="utf-8"?>\n<resources><color name="icon_bg">%s</color></resources>\n' % a.color)
    open(os.path.join(res, "values", "styles.xml"), "w").write(
        '<?xml version="1.0" encoding="utf-8"?>\n<resources><style name="AppTheme" parent="android:Theme.Material.Light.NoActionBar">'
        '<item name="android:statusBarColor">%s</item><item name="android:windowBackground">@color/icon_bg</item></style></resources>\n' % a.color)
    make_icons(a.logo, res, a.color)
    open(os.path.join(w, "AndroidManifest.xml"), "w").write(MANIFEST % {"pkg": a.package})
    open(os.path.join(src, "MainActivity.java"), "w", encoding="utf-8").write(JAVA % {"pkg": a.package})

    # keystore: reuse or create. The password is generated here and written to a file, never printed.
    ks, alias = a.keystore, a.alias
    if not ks:
        ks = os.path.join(out, "upload-keystore.jks"); pf = os.path.join(out, "upload-keystore.password.txt")
        if not os.path.exists(ks):
            pw = secrets.token_urlsafe(18)
            open(pf, "w").write(pw + "\n" + pw + "\n"); os.chmod(pf, 0o600)
            run([os.path.join(JAVA_HOME, "bin", "keytool"), "-genkeypair", "-keystore", ks, "-alias", alias, "-keyalg", "RSA", "-keysize", "2048",
                 "-validity", "10000", "-storepass:file", pf, "-keypass:file", pf, "-dname", "CN=Shubbak App %s, O=Code and Pixel, C=EG" % re.sub(r"[^a-z0-9]", "", a.package.lower())[-24:]])
        a.storepass_file = pf
    if not a.storepass_file: raise SystemExit("--storepass-file is needed with --keystore")

    flat = os.path.join(w, "res.zip")
    run([os.path.join(BT, "aapt2"), "compile", "--dir", res, "-o", flat])
    base = os.path.join(w, "base.apk")
    common = ["-I", ANDROID_JAR, "--manifest", os.path.join(w, "AndroidManifest.xml"), "--min-sdk-version", "21", "--target-sdk-version", "36",
              "--version-code", str(a.code), "--version-name", a.version, "-R", flat, "--java", gen, "--auto-add-overlay"]
    run([os.path.join(BT, "aapt2"), "link"] + common + ["-o", base])
    run([os.path.join(BT, "aapt2"), "link", "--proto-format"] + common + ["-o", os.path.join(w, "base-proto.apk")])
    javas = glob.glob(os.path.join(w, "src", "**", "*.java"), recursive=True) + glob.glob(os.path.join(gen, "**", "*.java"), recursive=True)
    run([os.path.join(JAVA_HOME, "bin", "javac"), "-source", "8", "-target", "8", "-Xlint:-options", "-bootclasspath", ANDROID_JAR, "-d", cls] + javas)
    classes = [f for f in glob.glob(os.path.join(cls, "**", "*.class"), recursive=True)]
    run([os.path.join(BT, "d8"), "--lib", ANDROID_JAR, "--min-api", "21", "--output", w] + classes)
    dex = os.path.join(w, "classes.dex")

    # APK
    apk_un = os.path.join(w, "app-unsigned.apk"); shutil.copy(base, apk_un)
    with zipfile.ZipFile(apk_un, "a") as z: z.write(dex, "classes.dex")
    aligned = os.path.join(w, "app-aligned.apk")
    run([os.path.join(BT, "zipalign"), "-f", "-p", "4", apk_un, aligned])
    slug = re.sub(r"[^A-Za-z0-9_.-]", "", a.package.split(".")[-1]) or "app"
    apk = os.path.join(out, "%s-%s.apk" % (slug, a.version))
    run([os.path.join(BT, "apksigner"), "sign", "--ks", ks, "--ks-key-alias", alias, "--ks-pass", "file:" + a.storepass_file, "--key-pass", "file:" + a.storepass_file,
         "--out", apk, aligned])
    run([os.path.join(BT, "apksigner"), "verify", "--verbose", apk])

    # AAB: base module from the proto-format link output
    mod = os.path.join(w, "module"); os.makedirs(os.path.join(mod, "manifest"))
    with zipfile.ZipFile(os.path.join(w, "base-proto.apk")) as z:
        for n in z.namelist():
            if n == "AndroidManifest.xml": tgt = "manifest/AndroidManifest.xml"
            elif n == "resources.pb": tgt = "resources.pb"
            else: tgt = n
            p = os.path.join(mod, tgt); os.makedirs(os.path.dirname(p), exist_ok=True)
            open(p, "wb").write(z.read(n))
    os.makedirs(os.path.join(mod, "dex")); shutil.copy(dex, os.path.join(mod, "dex", "classes.dex"))
    basezip = os.path.join(w, "base.zip")
    with zipfile.ZipFile(basezip, "w", zipfile.ZIP_DEFLATED) as z:
        for root, _, files in os.walk(mod):
            for f in files:
                full = os.path.join(root, f); z.write(full, os.path.relpath(full, mod))
    aab = os.path.join(out, "%s-%s.aab" % (slug, a.version))
    if os.path.exists(aab): os.remove(aab)
    run([os.path.join(JAVA_HOME, "bin", "java"), "-jar", BUNDLETOOL, "build-bundle", "--modules=" + basezip, "--output=" + aab])
    run([os.path.join(JAVA_HOME, "bin", "jarsigner"), "-keystore", ks, "-storepass:file", a.storepass_file, "-keypass:file", a.storepass_file,
         "-sigalg", "SHA256withRSA", "-digestalg", "SHA-256", aab, alias])
    shutil.rmtree(w, ignore_errors=True) if not os.environ.get("KEEP_WORK") else None
    print(json.dumps({"apk": apk, "aab": aab, "keystore": ks, "alias": alias, "package": a.package}))

if __name__ == "__main__":
    main()
