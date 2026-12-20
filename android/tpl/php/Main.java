package %PKG%;

import android.app.Activity;
import android.app.DownloadManager;
import android.content.Intent;
import android.net.Uri;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import java.io.*;

public class Main extends Activity {
    WebView web;
    String homeUrl; TextView msg; Button share; FrameLayout box; LinearLayout splash;
    ValueCallback<Uri[]> chooser; Handler h = new Handler(Looper.getMainLooper()); boolean shown = false;

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        box = new FrameLayout(this); box.setBackgroundColor(0xFF0B1B2E);
        splash = new LinearLayout(this); splash.setOrientation(LinearLayout.VERTICAL); splash.setGravity(Gravity.CENTER); splash.setPadding(48, 48, 48, 48);
        ProgressBar pb = new ProgressBar(this); splash.addView(pb);
        msg = new TextView(this); msg.setTextColor(0xFFF4F6FA); msg.setTextSize(18); msg.setGravity(Gravity.CENTER); msg.setPadding(0, 32, 0, 32); msg.setText("جاري التحميل...");
        splash.addView(msg);
        share = new Button(this); share.setText("مشاركة سجل الأخطاء"); share.setVisibility(View.GONE);
        share.setOnClickListener(new View.OnClickListener() { public void onClick(View v) {
            try {
                File d = getFilesDir(); StringBuilder s = new StringBuilder();
                for (String n : new String[]{"shubbak.log", "db.err", "php-error.log", "php.out"}) { File f = new File(d, n); if (f.exists()) { s.append("== ").append(n).append("\n"); BufferedReader r = new BufferedReader(new FileReader(f)); String l; java.util.LinkedList<String> t = new java.util.LinkedList<String>(); while ((l = r.readLine()) != null) { t.add(l); if (t.size() > 80) t.removeFirst(); } r.close(); for (String x : t) s.append(x).append("\n"); } }
                Intent i = new Intent(Intent.ACTION_SEND); i.setType("text/plain"); i.putExtra(Intent.EXTRA_TEXT, s.toString()); startActivity(Intent.createChooser(i, "Log"));
            } catch (Exception e) {}
        }});
        splash.addView(share);
        box.addView(splash, new FrameLayout.LayoutParams(-1, -1));
        setContentView(box);
        box.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() {
            @Override public WindowInsets onApplyWindowInsets(View v, WindowInsets in) {
                v.setPadding(in.getSystemWindowInsetLeft(), in.getSystemWindowInsetTop(), in.getSystemWindowInsetRight(), in.getSystemWindowInsetBottom()); return in; }
        });
        if (Build.VERSION.SDK_INT >= 33) requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"}, 1);
        Intent s = new Intent(this, Svc.class);
        if (Build.VERSION.SDK_INT >= 26) startForegroundService(s); else startService(s);
        poll();
    }

    void poll() {
        h.postDelayed(new Runnable() { public void run() {
            if (shown) return;
            if (Rt.state.equals("ready") && Rt.port > 0) { open(); return; }
            if (Rt.state.equals("error")) { msg.setText(Rt.status); share.setVisibility(View.VISIBLE); }
            else if (Rt.status.length() > 0) msg.setText(Rt.status);
            poll();
        }}, 400);
    }

    void open() {
        License.gate(this, new Runnable() { public void run() { openNow(); } });
    }

    void openNow() {
        shown = true;
        web = new WebView(this);
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true); s.setDomStorageEnabled(true); s.setAllowFileAccess(false);
        s.setUseWideViewPort(true); s.setLoadWithOverviewMode(true); s.setBuiltInZoomControls(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_ALWAYS_ALLOW);
        CookieManager cm = CookieManager.getInstance(); cm.setAcceptCookie(true);
        final String base = "http://127.0.0.1:" + Rt.port + "/";
        homeUrl = base;
        web.setWebViewClient(new WebViewClient() {
            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) {
                Uri u = r.getUrl(); String sc = u.getScheme() == null ? "" : u.getScheme();
                if ((sc.equals("http") || sc.equals("https")) && "127.0.0.1".equals(u.getHost())) return false;
                try { startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (Exception e) {}
                return true;
            }
            @Override public void onPageFinished(WebView v, String u) { Share.inject(v); }
            @Override public void onReceivedError(WebView v, WebResourceRequest r, WebResourceError e) {
                if (r.isForMainFrame()) v.loadDataWithBaseURL(null, "<html><body style='font-family:sans-serif;text-align:center;padding:60px 24px;background:#0B1B2E;color:#fff'><h3>تعذر الاتصال بالخادم المحلي</h3><p>أغلق التطبيق وافتحه مرة أخرى.</p></body></html>", "text/html", "UTF-8", null);
            }
        });
        Share.install(this, web, base);
        web.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onShowFileChooser(WebView w, ValueCallback<Uri[]> cb, FileChooserParams p) {
                if (chooser != null) chooser.onReceiveValue(null); chooser = cb;
                try { startActivityForResult(p.createIntent(), 7); } catch (Exception e) { chooser = null; return false; }
                return true;
            }
        });
        web.setDownloadListener(new DownloadListener() {
            @Override public void onDownloadStart(String url, String ua, String cd, String mime, long len) {
                try {
                    DownloadManager.Request q = new DownloadManager.Request(Uri.parse(url));
                    q.setMimeType(mime); q.addRequestHeader("Cookie", CookieManager.getInstance().getCookie(url)); q.addRequestHeader("User-Agent", ua);
                    q.setNotificationVisibility(DownloadManager.Request.VISIBILITY_VISIBLE_NOTIFY_COMPLETED);
                    q.setDestinationInExternalPublicDir(Environment.DIRECTORY_DOWNLOADS, URLUtil.guessFileName(url, cd, mime));
                    ((DownloadManager) getSystemService(DOWNLOAD_SERVICE)).enqueue(q);
                } catch (Exception e) {}
            }
        });
        box.removeAllViews(); box.addView(web, new FrameLayout.LayoutParams(-1, -1));
        web.loadUrl(base);
    }

    @Override protected void onActivityResult(int req, int res, Intent d) {
        if (req == 7 && chooser != null) { chooser.onReceiveValue(WebChromeClient.FileChooserParams.parseResult(res, d)); chooser = null; } else super.onActivityResult(req, res, d);
    }
    @Override public void onBackPressed() {
        if (License.handleBack(this)) return;
        if (web != null && web.canGoBack()) { web.goBack(); return; }
        // No history: go back to the app's first page instead of leaving the site.
        if (web != null && homeUrl != null) {
            String cur = web.getUrl();
            if (cur == null || !samePage(cur, homeUrl)) { web.loadUrl(homeUrl); return; }
        }
        stopService(new Intent(this, Svc.class));
        finish();
    }

    static boolean samePage(String a, String b) {
        if (a == null || b == null) return false;
        String x = a.split("#")[0], y = b.split("#")[0];
        if (x.endsWith("/") && x.length() > 8) x = x.substring(0, x.length() - 1);
        if (y.endsWith("/") && y.length() > 8) y = y.substring(0, y.length() - 1);
        return x.equalsIgnoreCase(y);
    }
    @Override protected void onPause() { super.onPause(); CookieManager.getInstance().flush(); }
}
