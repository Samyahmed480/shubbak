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
    WebView web; FrameLayout box; ValueCallback<Uri[]> chooser;
    static final String HOST = "appassets.local";

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        License.gate(this, new Runnable() { public void run() { start(b); } });
    }

    private void start(Bundle b) {
        box = new FrameLayout(this); box.setBackgroundColor(0xFF0B1B2E);
        web = new WebView(this); box.addView(web, new FrameLayout.LayoutParams(-1, -1)); setContentView(box);
        box.setOnApplyWindowInsetsListener(new View.OnApplyWindowInsetsListener() {
            @Override public WindowInsets onApplyWindowInsets(View v, WindowInsets in) {
                v.setPadding(in.getSystemWindowInsetLeft(), in.getSystemWindowInsetTop(), in.getSystemWindowInsetRight(), in.getSystemWindowInsetBottom()); return in; } });
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true); s.setDomStorageEnabled(true); s.setAllowFileAccess(false);
        s.setUseWideViewPort(true); s.setLoadWithOverviewMode(true); s.setBuiltInZoomControls(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_COMPATIBILITY_MODE);
        Share.install(this, web, "https://" + HOST + "/index.html");
        web.setWebViewClient(new WebViewClient() {
            @Override public void onPageFinished(WebView v, String u) { Share.inject(v); }
            @Override public WebResourceResponse shouldInterceptRequest(WebView v, WebResourceRequest r) {
                Uri u = r.getUrl();
                if (!HOST.equals(u.getHost())) return null;
                String p = u.getPath(); if (p == null || p.equals("/") || p.length() == 0) p = "/index.html"; if (p.endsWith("/")) p += "index.html";
                try {
                    String path = "site" + Uri.decode(p);
                    InputStream in = getAssets().open(path);
                    String ext = MimeTypeMap.getFileExtensionFromUrl(p).toLowerCase(); String mime = MimeTypeMap.getSingleton().getMimeTypeFromExtension(ext);
                    if (ext.equals("js") || ext.equals("mjs")) mime = "text/javascript"; if (ext.equals("wasm")) mime = "application/wasm";
                    if (ext.equals("json")) mime = "application/json"; if (ext.equals("woff2")) mime = "font/woff2"; if (mime == null) mime = "application/octet-stream";
                    boolean text = mime.startsWith("text/") || mime.equals("application/json");
                    WebResourceResponse res = new WebResourceResponse(mime, text ? "UTF-8" : null, in);
                    return res;
                } catch (IOException e) {
                    return new WebResourceResponse("text/plain", "UTF-8", 404, "Not Found", new java.util.HashMap<String, String>(), new ByteArrayInputStream("404".getBytes()));
                }
            }
            @Override public boolean shouldOverrideUrlLoading(WebView v, WebResourceRequest r) {
                Uri u = r.getUrl();
                if (HOST.equals(u.getHost())) return false;
                try { startActivity(new Intent(Intent.ACTION_VIEW, u)); } catch (Exception e) {}
                return true;
            }
        });
        web.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onShowFileChooser(WebView w, ValueCallback<Uri[]> cb, FileChooserParams p) {
                if (chooser != null) chooser.onReceiveValue(null); chooser = cb;
                try { startActivityForResult(p.createIntent(), 7); } catch (Exception e) { chooser = null; return false; }
                return true; }
        });
        web.setDownloadListener(new DownloadListener() {
            @Override public void onDownloadStart(String url, String ua, String cd, String mime, long len) {
                try { startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); } catch (Exception e) {} } });
        if (b != null) web.restoreState(b); else web.loadUrl("https://" + HOST + "/index.html");
    }
    @Override protected void onSaveInstanceState(Bundle o) { super.onSaveInstanceState(o); web.saveState(o); }
    @Override protected void onActivityResult(int req, int res, Intent d) {
        if (req == 7 && chooser != null) { chooser.onReceiveValue(WebChromeClient.FileChooserParams.parseResult(res, d)); chooser = null; } else super.onActivityResult(req, res, d); }
    // Back walks the page history first, then returns to the app's first page; only a
    // second back at the first page exits.
    @Override public void onBackPressed() {
        if (License.handleBack(this)) return;
        if (web != null && web.canGoBack()) { web.goBack(); return; }
        String home = "https://" + HOST + "/index.html";
        if (web != null) {
            String cur = web.getUrl();
            if (cur == null || !samePage(cur, home)) { web.loadUrl(home); return; }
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
}
