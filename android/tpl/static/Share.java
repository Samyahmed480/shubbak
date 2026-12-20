package %PKG%;

import android.app.Activity;
import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Intent;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import android.print.PrintAttributes;
import android.print.PrintDocumentAdapter;
import android.print.PrintManager;
import android.provider.OpenableColumns;
import android.util.Base64;
import android.webkit.JavascriptInterface;
import android.webkit.WebView;

import java.io.File;
import java.io.FileOutputStream;

/**
 * Web Share for the app's WebView.
 *
 * Android's WebView does not implement navigator.share, so every page that offers a share
 * button silently loses it. This adds the two functions the page expects and turns them into
 * a normal Android share sheet; a file is written to the app's own cache and handed out
 * through ShareProvider, so the receiving app gets a real attachment.
 */
public final class Share {

    static final String DIR = "shared";
    static final long MAX_BYTES = 12L * 1024 * 1024;

    static Activity act;
    static WebView web;
    static String home;

    public static void install(Activity a, WebView w, String homeUrl) {
        act = a;
        web = w;
        home = homeUrl;
        w.addJavascriptInterface(new Bridge(), "ShubbakShare");
    }

    /** Called when a page finishes loading: defines navigator.share / canShare if missing. */
    public static void inject(WebView w) {
        w.evaluateJavascript(POLYFILL, null);
    }

    static File dir(Activity a) {
        File d = new File(a.getCacheDir(), DIR);
        if (!d.exists()) d.mkdirs();
        return d;
    }

    static Uri uriFor(Activity a, String name) {
        return Uri.parse("content://" + a.getPackageName() + ".share/" + Uri.encode(name));
    }

    static void sendFile(final Activity a, final String name, final String mime, final byte[] bytes) {
        File f = new File(dir(a), name);
        try {
            FileOutputStream o = new FileOutputStream(f);
            o.write(bytes);
            o.close();
        } catch (Exception e) { return; }
        Uri u = uriFor(a, name);
        Intent i = new Intent(Intent.ACTION_SEND);
        i.setType(mime == null || mime.length() == 0 ? "application/octet-stream" : mime);
        i.putExtra(Intent.EXTRA_STREAM, u);
        i.putExtra(Intent.EXTRA_TITLE, f.getName());
        i.putExtra(Intent.EXTRA_SUBJECT, f.getName());
        i.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
        final Intent chooser = Intent.createChooser(i, "مشاركة");
        chooser.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
        a.runOnUiThread(new Runnable() { public void run() {
            try { a.startActivity(chooser); } catch (Exception e) {}
        }});
    }

    static void sendText(final Activity a, final String title, final String text, final String url) {
        StringBuilder b = new StringBuilder();
        if (text != null) b.append(text);
        if (url != null && url.length() > 0) { if (b.length() > 0) b.append('\n'); b.append(url); }
        Intent i = new Intent(Intent.ACTION_SEND);
        i.setType("text/plain");
        if (title != null && title.length() > 0) i.putExtra(Intent.EXTRA_SUBJECT, title);
        i.putExtra(Intent.EXTRA_TEXT, b.toString());
        final Intent chooser = Intent.createChooser(i, "مشاركة");
        a.runOnUiThread(new Runnable() { public void run() {
            try { a.startActivity(chooser); } catch (Exception e) {}
        }});
    }

    static boolean sameUrl(String a, String b) {
        if (a == null || b == null) return false;
        String x = a.split("#")[0], y = b.split("#")[0];
        if (x.endsWith("/") && x.length() > 8) x = x.substring(0, x.length() - 1);
        if (y.endsWith("/") && y.length() > 8) y = y.substring(0, y.length() - 1);
        return x.equalsIgnoreCase(y);
    }

    static String extFor(String mime) {
        if (mime == null) return "";
        String m = mime.toLowerCase();
        if (m.equals("image/png")) return ".png";
        if (m.equals("image/jpeg") || m.equals("image/jpg")) return ".jpg";
        if (m.equals("image/webp")) return ".webp";
        if (m.equals("image/gif")) return ".gif";
        if (m.equals("application/pdf")) return ".pdf";
        if (m.equals("text/plain")) return ".txt";
        if (m.equals("text/csv")) return ".csv";
        if (m.equals("application/zip")) return ".zip";
        if (m.startsWith("video/")) return ".mp4";
        if (m.startsWith("audio/")) return ".mp3";
        return "";
    }

    static String mimeFor(String name) {
        String n = name == null ? "" : name.toLowerCase();
        if (n.endsWith(".png")) return "image/png";
        if (n.endsWith(".jpg") || n.endsWith(".jpeg")) return "image/jpeg";
        if (n.endsWith(".webp")) return "image/webp";
        if (n.endsWith(".gif")) return "image/gif";
        if (n.endsWith(".pdf")) return "application/pdf";
        if (n.endsWith(".txt")) return "text/plain";
        if (n.endsWith(".csv")) return "text/csv";
        if (n.endsWith(".zip")) return "application/zip";
        return "";
    }

    static String safe(String name) {
        String n = name == null ? "file" : name.replace('/', '_').replace('\\', '_').trim();
        if (n.length() == 0) n = "file";
        if (n.length() > 80) { int dot = n.lastIndexOf('.'); n = dot > 0 ? n.substring(0, 60) + n.substring(dot) : n.substring(0, 80); }
        return n;
    }

    // ---- what the page calls ---------------------------------------------------

    static final class Bridge {
        @JavascriptInterface public boolean canShare() { return true; }

        /**
         * Back for pages that draw their own back control: one step through the history, then
         * the app's first page. The page never needs to know how Android navigation works.
         */
        @JavascriptInterface public String goBack() {
            final WebView w = web;
            if (w == null || act == null) return "fail";
            final boolean canGo = w.canGoBack();
            final boolean atHome = !canGo && home != null && sameUrl(w.getUrl(), home);
            if (atHome) return "home";
            act.runOnUiThread(new Runnable() { public void run() {
                try {
                    if (canGo) w.goBack();
                    else if (home != null) w.loadUrl(home);
                } catch (Exception e) {}
            }});
            return "ok";
        }

        /**
         * window.print() does nothing inside a WebView. This opens the system print dialog,
         * which is also where "Save as PDF" lives, so a page can print without knowing
         * anything about Android.
         */
        @JavascriptInterface public String print() {
            final WebView w = web;
            if (w == null || act == null) return "fail";
            act.runOnUiThread(new Runnable() { public void run() {
                try {
                    String title = w.getTitle();
                    if (title == null || title.trim().length() == 0) title = "document";
                    PrintManager pm = (PrintManager) act.getSystemService(android.content.Context.PRINT_SERVICE);
                    if (pm == null) return;
                    PrintDocumentAdapter adapter = w.createPrintDocumentAdapter(title);
                    pm.print(title, adapter, new PrintAttributes.Builder().build());
                } catch (Exception e) {}
            }});
            return "ok";
        }

        @JavascriptInterface public String shareText(String title, String text, String url) {
            try { sendText(act, title, text, url); return "ok"; } catch (Exception e) { return "fail"; }
        }

        @JavascriptInterface public String shareFile(String name, String mime, String base64) {
            try {
                if (base64 == null || base64.length() == 0) return "fail";
                if (base64.length() > MAX_BYTES) return "toobig";
                byte[] bytes = Base64.decode(base64, Base64.DEFAULT);
                String n = safe(name);
                String m = mime == null ? "" : mime.trim();
                // The page often hands over a blob whose name has no extension (or no name at
                // all). Without one the receiving app saves the file as DOC-...bin, so the
                // extension is restored from the type, and the type from the name.
                String ext = extFor(m);
                if (ext.length() == 0) {
                    String own = n.lastIndexOf('.') > 0 ? n.substring(n.lastIndexOf('.')).toLowerCase() : "";
                    if (mimeFor(n).length() > 0) m = mimeFor(n);
                    else if (own.length() > 0) { /* keep the page's own extension */ }
                    else { m = "application/octet-stream"; }
                } else if (!n.toLowerCase().endsWith(ext)) {
                    n = n + ext;
                }
                if (m.length() == 0) m = "application/octet-stream";
                sendFile(act, safe(n), m, bytes);
                return "ok";
            } catch (Exception e) { return "fail"; }
        }
    }

    // ---- the provider that hands the file out ----------------------------------

    public static final class ShareProvider extends ContentProvider {
        @Override public boolean onCreate() { return true; }

        File fileFor(Uri u) {
            String name = safe(u.getLastPathSegment());
            return new File(new File(getContext().getCacheDir(), DIR), name);
        }

        @Override public ParcelFileDescriptor openFile(Uri u, String mode) {
            try { return ParcelFileDescriptor.open(fileFor(u), ParcelFileDescriptor.MODE_READ_ONLY); }
            catch (Exception e) { return null; }
        }

        @Override public String getType(Uri u) {
            String t = mimeFor(fileFor(u).getName());
            return t.length() > 0 ? t : "application/octet-stream";
        }

        @Override public Cursor query(Uri u, String[] proj, String sel, String[] args, String sort) {
            File f = fileFor(u);
            MatrixCursor c = new MatrixCursor(new String[] { OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE });
            c.addRow(new Object[] { f.getName(), f.length() });
            return c;
        }

        @Override public Uri insert(Uri u, ContentValues v) { return null; }
        @Override public int delete(Uri u, String s, String[] a) { return 0; }
        @Override public int update(Uri u, ContentValues v, String s, String[] a) { return 0; }
    }

    // ---- the shim the page sees -------------------------------------------------

    static final String POLYFILL =
        "(function(){" +
        "if(window.__shubbakShareShim)return;window.__shubbakShareShim=1;" +
        "var B=window.ShubbakShare;if(!B)return;" +
        "var __p=window.print;window.print=function(){try{if(B.print&&B.print()==='ok')return;}catch(e){}if(__p)try{__p.call(window);}catch(e){}};" +
        "if(!navigator.canShare)try{navigator.canShare=function(d){return !!(d&&(d.files||d.text||d.url));};}catch(e){}" +
        "if(!navigator.share)try{navigator.share=function(d){return new Promise(function(res,rej){" +
        "try{d=d||{};var fs=d.files||[];" +
        "if(fs.length){var f=fs[0];var r=new FileReader();" +
        "r.onload=function(){try{var s=String(r.result||'');var i=s.indexOf(',');" +
        "var nm=(f.name&&f.name.length)?f.name:(d.title||'file');" +
        "var out=B.shareFile(nm,f.type||'',i>=0?s.slice(i+1):'');" +
        "if(out==='ok')res();else rej(new Error(out==='toobig'?'الملف كبير للمشاركة':'share failed'));}catch(e){rej(e);}};" +
        "r.onerror=function(){rej(new Error('read failed'));};r.readAsDataURL(f);" +
        "}else{var out=B.shareText(d.title||'',d.text||'',d.url||'');if(out==='ok')res();else rej(new Error('share failed'));}" +
        "}catch(e){rej(e);}});};}catch(e){}" +
        "})();";
}
