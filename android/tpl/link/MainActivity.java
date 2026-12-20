package %PKG%;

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
        License.gate(this, new Runnable() { public void run() { start(b); } });
    }

    private void start(Bundle b) {
        try { java.io.InputStream in = getAssets().open("url.txt"); byte[] bb = new byte[in.available()]; in.read(bb); in.close(); startUrl = new String(bb, "UTF-8").trim(); } catch (Exception e) { startUrl = "about:blank"; }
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
        Share.install(this, web, startUrl);
        web.setWebViewClient(new WebViewClient() {
            @Override public void onPageFinished(WebView v, String u) { Share.inject(v); }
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

    // Back walks the page history first. With no history it returns to the app's home page
    // instead of dropping the customer out of the site; only a second back at home exits.
    @Override public void onBackPressed() {
        if (License.handleBack(this)) return;
        if (web != null && web.canGoBack()) { web.goBack(); return; }
        if (web != null && startUrl != null && startUrl.length() > 0) {
            String cur = web.getUrl();
            if (cur == null || !samePage(cur, startUrl)) { web.loadUrl(startUrl); return; }
        }
        super.onBackPressed();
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
