package com.shubbak.hwid;

import android.app.Activity;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.graphics.Color;
import android.graphics.Typeface;
import android.os.Bundle;
import android.provider.Settings;
import android.util.TypedValue;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;
import android.widget.Toast;

// The Android twin of Shubbak-HWID.exe: one window, the device ID in a big selectable line,
// a copy button, and the credit line. The ID is a hash of ANDROID_ID (no permissions), in
// the same format and with the same checksum as the Windows and Linux tools.
public class MainActivity extends Activity {
    private static final int BG = Color.rgb(8, 20, 36);
    private static final int FIELD = Color.rgb(9, 26, 47);
    private static final int TEXT = Color.rgb(230, 241, 255);
    private static final int MUTED = Color.rgb(143, 169, 196);
    private static final int BLUE = Color.rgb(78, 161, 255);
    private static final int GREEN = Color.rgb(70, 200, 140);
    private static final int RED = Color.rgb(255, 106, 90);
    private static final int RULE = Color.rgb(30, 58, 92);

    private String id = "";
    private TextView state;
    private Button copyBtn;

    private int dp(float v) {
        return (int) TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v, getResources().getDisplayMetrics());
    }

    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);

        String androidId = "";
        try {
            androidId = Settings.Secure.getString(getContentResolver(), Settings.Secure.ANDROID_ID);
        } catch (Exception e) {
            androidId = "";
        }
        id = Fingerprint.fromParts(new String[] { androidId });
        boolean ok = id.length() > 0;

        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(BG);
        root.setLayoutDirection(View.LAYOUT_DIRECTION_RTL);
        int pad = dp(24);
        root.setPadding(pad, dp(28), pad, dp(18));

        TextView title = new TextView(this);
        title.setText("بصمة الجهاز");
        title.setTextColor(BLUE);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        title.setTextSize(TypedValue.COMPLEX_UNIT_SP, 24);
        root.addView(title);

        TextView sub = new TextView(this);
        sub.setText(ok ? "الرقم ده بيخص الجهاز اللي التطبيق شغال عليه."
                       : "التطبيق مقدرش يقرا رقم الجهاز. شغّله تاني، ولو لسه بتحصل ابعت الصورة دي للمطوّر.");
        sub.setTextColor(MUTED);
        sub.setTextSize(TypedValue.COMPLEX_UNIT_SP, 14);
        sub.setPadding(0, dp(6), 0, dp(18));
        root.addView(sub);

        TextView idBox = new TextView(this);
        idBox.setText(ok ? id : "— — — —");
        idBox.setTextColor(ok ? TEXT : MUTED);
        idBox.setTypeface(Typeface.MONOSPACE, Typeface.BOLD);
        idBox.setTextSize(TypedValue.COMPLEX_UNIT_SP, 22);
        idBox.setGravity(Gravity.CENTER);
        idBox.setBackgroundColor(FIELD);
        idBox.setPadding(dp(10), dp(16), dp(10), dp(16));
        idBox.setTextIsSelectable(true);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        root.addView(idBox, lp);

        state = new TextView(this);
        state.setText(ok ? "دوس «نسخ الرقم» وابعته للمطوّر." : "مفيش رقم مقروء على الجهاز ده.");
        state.setTextColor(ok ? GREEN : RED);
        state.setTextSize(TypedValue.COMPLEX_UNIT_SP, 14);
        state.setTypeface(Typeface.DEFAULT_BOLD);
        state.setPadding(0, dp(14), 0, dp(18));
        root.addView(state);

        copyBtn = new Button(this);
        copyBtn.setText("نسخ الرقم");
        copyBtn.setAllCaps(false);
        copyBtn.setTextColor(Color.WHITE);
        copyBtn.setTextSize(TypedValue.COMPLEX_UNIT_SP, 16);
        copyBtn.setTypeface(Typeface.DEFAULT_BOLD);
        copyBtn.setBackgroundColor(Color.rgb(20, 70, 120));
        copyBtn.setEnabled(ok);
        copyBtn.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) { copyId(); }
        });
        LinearLayout.LayoutParams btnLp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, dp(52));
        root.addView(copyBtn, btnLp);

        View rule = new View(this);
        rule.setBackgroundColor(RULE);
        LinearLayout.LayoutParams ruleLp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT, dp(1));
        ruleLp.topMargin = dp(22);
        root.addView(rule, ruleLp);

        TextView footer = new TextView(this);
        footer.setText("برمجة وتطوير سامي أحمد  •  01508090753");
        footer.setTextColor(MUTED);
        footer.setTextSize(TypedValue.COMPLEX_UNIT_SP, 12);
        footer.setGravity(Gravity.CENTER);
        footer.setPadding(0, dp(10), 0, 0);
        root.addView(footer);

        setContentView(root);
    }

    private void copyId() {
        try {
            ClipboardManager cm = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
            cm.setPrimaryClip(ClipData.newPlainText("Hardware ID", id));
            copyBtn.setText("اتنسخ ✓");
            state.setTextColor(GREEN);
            state.setText("اتنسخ. الصقه في واتساب أو إيميل وابعته للمطوّر.");
            Toast.makeText(this, "اتنسخ", Toast.LENGTH_SHORT).show();
        } catch (Exception e) {
            state.setTextColor(RED);
            state.setText("مقدرتش أنسخ لوحده. علّم على الرقم فوق وانسخه بإيدك.");
        }
    }
}
