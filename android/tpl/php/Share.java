package %PKG%;

import android.app.Activity;
import android.content.ContentProvider;
import android.content.ContentValues;
import android.content.Intent;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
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

    public static void install(Activity a, WebView w) {
        act = a;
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

    static String safe(String name) {
        String n = name == null ? "file" : name.replace('/', '_').replace('\\', '_').trim();
        if (n.length() == 0) n = "file";
        if (n.length() > 80) { int dot = n.lastIndexOf('.'); n = dot > 0 ? n.substring(0, 60) + n.substring(dot) : n.substring(0, 80); }
        return n;
    }

    // ---- what the page calls ---------------------------------------------------

    static final class Bridge {
        @JavascriptInterface public boolean canShare() { return true; }

        @JavascriptInterface public String shareText(String title, String text, String url) {
            try { sendText(act, title, text, url); return "ok"; } catch (Exception e) { return "fail"; }
        }

        @JavascriptInterface public String shareFile(String name, String mime, String base64) {
            try {
                if (base64 == null || base64.length() == 0) return "fail";
                if (base64.length() > MAX_BYTES) return "toobig";
                byte[] bytes = Base64.decode(base64, Base64.DEFAULT);
                sendFile(act, safe(name), mime, bytes);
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

        @Override public String getType(Uri u) { return "application/octet-stream"; }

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
        "if(!navigator.canShare)try{navigator.canShare=function(d){return !!(d&&(d.files||d.text||d.url));};}catch(e){}" +
        "if(!navigator.share)try{navigator.share=function(d){return new Promise(function(res,rej){" +
        "try{d=d||{};var fs=d.files||[];" +
        "if(fs.length){var f=fs[0];var r=new FileReader();" +
        "r.onload=function(){try{var s=String(r.result||'');var i=s.indexOf(',');" +
        "var out=B.shareFile(f.name||'file',f.type||'application/octet-stream',i>=0?s.slice(i+1):'');" +
        "if(out==='ok')res();else rej(new Error(out==='toobig'?'الملف كبير للمشاركة':'share failed'));}catch(e){rej(e);}};" +
        "r.onerror=function(){rej(new Error('read failed'));};r.readAsDataURL(f);" +
        "}else{var out=B.shareText(d.title||'',d.text||'',d.url||'');if(out==='ok')res();else rej(new Error('share failed'));}" +
        "}catch(e){rej(e);}});};}catch(e){}" +
        "})();";
}
