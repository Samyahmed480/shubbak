package %PKG%;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Color;
import android.graphics.Typeface;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.security.MessageDigest;
import java.util.ArrayList;
import java.util.Calendar;

// شبّاك — بوابة الترخيص على أندرويد | Shubbak — licence gate for Android.
//
// The desktop build checks the licence before it opens anything; this is the same check on
// the phone, and it runs before the WebView loads. Everything it shows comes from
// assets/license.json, which the builder writes from step 6 — no text is fixed here.
//
//   mode=sub      the device must be one of hwids[]
//   mode=trial    no device binding; days counted from the first open, which is stored in
//                 SharedPreferences AND in a file, and the earliest of the two wins
public final class License {

    // Same alphabet and checksum as shared/Hwid.cs: 15 symbols + 1 checksum.
    static final String ALPHABET = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    static final int BODY = 15, LENGTH = 16;
    static final String PREFIX = "shubbak-hwid-v1";

    static final int BG = 0xFF081424, FIELD = 0xFF091A2F, TEXT = 0xFFE6F1FF,
            MUTED = 0xFF8FA9C4, BLUE = 0xFF4EA1FF, ACCENT = 0xFF29A3FF;

    private License() { }

    // ---- fingerprint ---------------------------------------------------------
    static String clean(String s) {
        if (s == null) return "";
        StringBuilder b = new StringBuilder();
        for (char c : s.trim().toUpperCase().toCharArray())
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) b.append(c);
        return b.toString();
    }

    static String body(String[] parts) {
        StringBuilder raw = new StringBuilder(PREFIX);
        int used = 0;
        if (parts != null) for (String p : parts) {
            String c = clean(p);
            if (c.length() >= 4) { raw.append('|').append(c); used++; }
        }
        if (used == 0) return "";
        try {
            byte[] d = MessageDigest.getInstance("SHA-256").digest(raw.toString().getBytes("UTF-8"));
            StringBuilder o = new StringBuilder(BODY);
            for (int i = 0; i < BODY; i++) o.append(ALPHABET.charAt((d[i] & 0xFF) % 32));
            return o.toString();
        } catch (Exception e) { return ""; }
    }

    static String check(String b) {
        if (b == null || b.length() != BODY) return "";
        int sum = 0;
        for (int i = 0; i < b.length(); i++) sum += (i + 1) * ALPHABET.indexOf(b.charAt(i));
        return String.valueOf(ALPHABET.charAt(((sum % 32) + 32) % 32));
    }

    static String format(String raw) {
        if (raw == null || raw.length() != LENGTH) return raw == null ? "" : raw;
        return raw.substring(0, 4) + "-" + raw.substring(4, 8) + "-" + raw.substring(8, 12) + "-" + raw.substring(12, 16);
    }

    // The phone's fingerprint: ANDROID_ID hashed exactly like the desktop tool hashes the
    // disk serial, so the number the customer sends is the same format everywhere.
    public static String deviceId(Context c) {
        String androidId = "";
        try { androidId = Settings.Secure.getString(c.getContentResolver(), Settings.Secure.ANDROID_ID); } catch (Exception e) { }
        String b = body(new String[] { androidId });
        return b.length() == 0 ? "" : format(b + check(b));
    }

    // ---- state ---------------------------------------------------------------
    static SharedPreferences prefs(Context c) { return c.getSharedPreferences("shubbak", Context.MODE_PRIVATE); }
    static File stateFile(Context c) { return new File(c.getFilesDir(), "lic.dat"); }

    static long readLong(File f, String key) {
        try {
            if (!f.exists()) return 0;
            InputStream in = new FileInputStream(f);
            ByteArrayOutputStream out = new ByteArrayOutputStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
            in.close();
            for (String line : new String(out.toByteArray(), "UTF-8").split("\n")) {
                int e = line.indexOf('=');
                if (e > 0 && line.substring(0, e).trim().equals(key)) return Long.parseLong(line.substring(e + 1).trim());
            }
        } catch (Exception e) { }
        return 0;
    }

    static void writeLong(File f, String key, long value) {
        try {
            StringBuilder b = new StringBuilder();
            boolean seen = false;
            if (f.exists()) {
                InputStream in = new FileInputStream(f);
                ByteArrayOutputStream out = new ByteArrayOutputStream();
                byte[] buf = new byte[4096];
                int n;
                while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
                in.close();
                for (String line : new String(out.toByteArray(), "UTF-8").split("\n")) {
                    int e = line.indexOf('=');
                    if (e > 0 && line.substring(0, e).trim().equals(key)) { b.append(key).append('=').append(value).append('\n'); seen = true; }
                    else if (line.trim().length() > 0) b.append(line).append('\n');
                }
            }
            if (!seen) b.append(key).append('=').append(value).append('\n');
            FileOutputStream fo = new FileOutputStream(f, false);
            fo.write(b.toString().getBytes("UTF-8"));
            fo.close();
        } catch (Exception e) { }
    }

    // Earliest first-open seen anywhere; both places are written when it is new.
    static long firstOpen(Context c, long now) {
        SharedPreferences p = prefs(c);
        long a = p.getLong("first", 0), b = readLong(stateFile(c), "first");
        long first = a == 0 ? b : (b == 0 ? a : Math.min(a, b));
        if (first == 0) first = now;
        p.edit().putLong("first", first).apply();
        writeLong(stateFile(c), "first", first);
        return first;
    }

    // ---- config --------------------------------------------------------------
    static JSONObject config(Context c) {
        try {
            InputStream in = c.getAssets().open("license.json");
            ByteArrayOutputStream out = new ByteArrayOutputStream();
            byte[] buf = new byte[4096];
            int n;
            while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
            in.close();
            return new JSONObject(new String(out.toByteArray(), "UTF-8"));
        } catch (Exception e) {
            return null;
        }
    }

    static String s(JSONObject o, String k, String d) {
        if (o == null) return d;
        String v = o.optString(k, "");
        return v == null || v.length() == 0 ? d : v;
    }

    static String who(JSONObject o) {
        String name = s(o, "devname", ""), phone = s(o, "devphone", "");
        if (name.length() == 0) return phone;
        if (phone.length() == 0) return name;
        return name + "  —  " + phone;
    }

    static String waUrl(JSONObject o) {
        String digits = "";
        String raw = s(o, "wa", s(o, "devphone", ""));
        for (char ch : raw.toCharArray()) if (ch >= '0' && ch <= '9') digits += ch;
        if (digits.length() == 0) return "";
        String text = s(o, "wamsg", "");
        try { return "https://wa.me/" + digits + (text.length() > 0 ? "?text=" + Uri.encode(text) : ""); }
        catch (Exception e) { return "https://wa.me/" + digits; }
    }

    static void openWa(Activity a, JSONObject o) {
        String url = waUrl(o);
        if (url.length() == 0) return;
        try { a.startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url))); }
        catch (Exception e) { Toast.makeText(a, "مفيش تطبيق يفتح اللينك ده.", Toast.LENGTH_LONG).show(); }
    }

    // Once the app is locked the back button closes it for good, the same way closing the
    // window ends the desktop build.
    static boolean locked;

    public static boolean handleBack(Activity a) {
        if (!locked) return false;
        a.finishAffinity();
        System.exit(0);
        return true;
    }

    // ---- the gate ------------------------------------------------------------
    // Runs before anything opens. Calls proceed.run() only when the app may open.
    public static void gate(final Activity a, final Runnable proceed) {
        final JSONObject cfg = config(a);
        if (cfg == null) { proceed.run(); return; }          // no licence block: behave as before
        boolean trial = "trial".equals(s(cfg, "mode", "sub"));
        long now = System.currentTimeMillis();

        if (!trial) {
            String id = deviceId(a);
            JSONArray list = cfg.optJSONArray("hwids");
            boolean ok = list == null || list.length() == 0;
            if (!ok) {
                String mine = clean(id);
                for (int i = 0; i < list.length(); i++) {
                    if (clean(list.optString(i, "")).equals(mine) && mine.length() > 0) { ok = true; break; }
                }
            }
            if (!ok) { showDenied(a, cfg); return; }
            proceed.run();
            return;
        }

        long first = firstOpen(a, now);
        int days = cfg.optInt("days", 14);
        if (days > 0 && now > first + days * 86400000L) { showEnded(a, cfg); return; }
        boolean always = "always".equals(s(cfg, "welcomemode", "once"));
        boolean firstTime = !prefs(a).getBoolean("welcomed", false);
        if (always || firstTime) {
            prefs(a).edit().putBoolean("welcomed", true).apply();
            showWelcome(a, cfg, proceed);
            return;
        }
        proceed.run();
    }

    // ---- screens -------------------------------------------------------------
    static LinearLayout column(Activity a) {
        LinearLayout l = new LinearLayout(a);
        l.setOrientation(LinearLayout.VERTICAL);
        l.setBackgroundColor(BG);
        l.setLayoutDirection(View.LAYOUT_DIRECTION_RTL);
        int p = (int) (a.getResources().getDisplayMetrics().density * 22);
        l.setPadding(p, p, p, p);
        return l;
    }

    static TextView text(Activity a, String s, float size, int color, boolean bold) {
        TextView t = new TextView(a);
        t.setText(s == null ? "" : s);
        t.setTextSize(size);
        t.setTextColor(color);
        t.setGravity(Gravity.RIGHT);
        if (bold) t.setTypeface(Typeface.DEFAULT_BOLD);
        return t;
    }

    static Button button(Activity a, String label, int bg, int fg) {
        Button b = new Button(a);
        b.setText(label);
        b.setAllCaps(false);
        b.setTextColor(fg);
        b.setBackgroundColor(bg);
        return b;
    }

    static void showWelcome(final Activity a, final JSONObject cfg, final Runnable proceed) {
        LinearLayout root = column(a);
        ScrollView sc = new ScrollView(a);
        sc.setBackgroundColor(BG);
        root.addView(text(a, s(cfg, "welcometitle", "مرحباً في النسخة التجريبية"), 20, BLUE, true));
        root.addView(text(a, s(cfg, "welcometext", ""), 14, TEXT, false));
        String w = who(cfg);
        if (w.length() > 0) root.addView(text(a, "للاشتراك: " + w, 14, BLUE, true));
        Bitmap qr = qrBitmap(a, cfg);
        if (qr != null) {
            ImageView iv = new ImageView(a);
            iv.setImageBitmap(qr);
            LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(360, 360);
            lp.topMargin = 18;
            lp.gravity = Gravity.CENTER_HORIZONTAL;
            root.addView(iv, lp);
            root.addView(text(a, "امسح الكود وشوف الفيديو", 12, MUTED, false));
        }
        Button go = button(a, "تمام", ACCENT, 0xFF04121F);
        go.setOnClickListener(new View.OnClickListener() { public void onClick(View v) { proceed.run(); } });
        LinearLayout.LayoutParams gp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        gp.topMargin = 24;
        root.addView(go, gp);
        sc.addView(root);
        a.setContentView(sc);

        // The card closes itself after the seconds the vendor set.
        int secs = cfg.optInt("welcomesecs", 5);
        if (secs > 0) {
            final android.os.Handler h = new android.os.Handler(android.os.Looper.getMainLooper());
            h.postDelayed(new Runnable() {
                public void run() { try { proceed.run(); } catch (Exception e) { } }
            }, Math.min(secs, 120) * 1000L);
        }
    }

    // The welcome card's QR is generated by the builder and shipped as an asset.
    static Bitmap qrBitmap(Context c, JSONObject cfg) {
        try {
            String name = s(cfg, "qr", "");
            if (name.length() == 0) return null;
            InputStream in = c.getAssets().open(name);
            Bitmap b = BitmapFactory.decodeStream(in);
            in.close();
            return b;
        } catch (Exception e) { return null; }
    }

    static void showEnded(final Activity a, final JSONObject cfg) {
        locked = true;
        LinearLayout root = column(a);
        ScrollView sc = new ScrollView(a);
        sc.setBackgroundColor(BG);
        root.addView(text(a, s(cfg, "endtitle", "انتهت الفترة التجريبية"), 20, BLUE, true));
        root.addView(text(a, s(cfg, "endtext", ""), 14, TEXT, false));
        String w = who(cfg);
        if (w.length() > 0) root.addView(text(a, "للتواصل: " + w, 14, BLUE, true));
        Button wa = button(a, "اشترك — كلم المطور", ACCENT, 0xFF04121F);
        wa.setOnClickListener(new View.OnClickListener() { public void onClick(View v) { openWa(a, cfg); } });
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.topMargin = 20;
        root.addView(wa, lp);
        Button close = button(a, "تمام", FIELD, BLUE);
        close.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) { a.finishAffinity(); System.exit(0); }
        });
        root.addView(close, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT));
        sc.addView(root);
        a.setContentView(sc);
    }

    static void showDenied(final Activity a, final JSONObject cfg) {
        locked = true;
        LinearLayout root = column(a);
        ScrollView sc = new ScrollView(a);
        sc.setBackgroundColor(BG);
        root.addView(text(a, "البرنامج مش هيشتغل على الجهاز ده", 20, BLUE, true));
        root.addView(text(a, s(cfg, "deniedtext", "هذا البرنامج غير مخصص لهذا الجهاز."), 15, TEXT, false));
        String w = who(cfg);
        if (w.length() > 0) root.addView(text(a, "للتواصل: " + w, 14, BLUE, true));
        Button wa = button(a, "تواصل مع المطور", ACCENT, 0xFF04121F);
        wa.setOnClickListener(new View.OnClickListener() { public void onClick(View v) { openWa(a, cfg); } });
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        lp.topMargin = 22;
        root.addView(wa, lp);
        sc.addView(root);
        a.setContentView(sc);
    }
}
