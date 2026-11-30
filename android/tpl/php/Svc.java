package %PKG%;

import android.app.*;
import android.content.*;
import android.os.Build;
import android.os.IBinder;

public class Svc extends Service {
    @Override public IBinder onBind(Intent i) { return null; }
    @Override public int onStartCommand(Intent i, int f, int id) {
        Notification.Builder b;
        if (Build.VERSION.SDK_INT >= 26) {
            NotificationChannel ch = new NotificationChannel("rt", "Server", NotificationManager.IMPORTANCE_LOW);
            ((NotificationManager) getSystemService(NOTIFICATION_SERVICE)).createNotificationChannel(ch);
            b = new Notification.Builder(this, "rt");
        } else b = new Notification.Builder(this);
        b.setContentTitle(getString(R.string.app_name)).setContentText("يعمل في الخلفية").setSmallIcon(android.R.drawable.stat_notify_sync).setOngoing(true);
        PendingIntent pi = PendingIntent.getActivity(this, 0, new Intent(this, Main.class), PendingIntent.FLAG_IMMUTABLE);
        b.setContentIntent(pi);
        if (Build.VERSION.SDK_INT >= 34) startForeground(1, b.build(), android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
        else startForeground(1, b.build());
        Rt.start(this);
        return START_STICKY;
    }
    @Override public void onTaskRemoved(Intent r) { new Thread(new Runnable() { public void run() { Rt.stop(); } }).start(); stopSelf(); }
    @Override public void onDestroy() { new Thread(new Runnable() { public void run() { Rt.stop(); } }).start(); super.onDestroy(); }
}
