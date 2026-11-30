package %PKG%;

import android.content.Context;
import android.net.LocalSocket;
import android.net.LocalSocketAddress;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.zip.*;

/** Runs the bundled PHP + MariaDB. One instance per app process. */
public class Rt {
    public static volatile String state = "idle";   // idle, working, ready, error
    public static volatile String status = "";
    public static volatile int port = 0;
    static Process db, web;
    static Context ctx;
    static boolean tcp; static int dbport = 3306; static String cfgpass = "", rootpw = "", oldpass = "", nat, files, sock, php, mdb, dbname, dbuser;
    static Thread worker;
    static final int VER = 1;

    public static synchronized void start(Context c) {
        if (state.equals("working") || state.equals("ready")) return;
        ctx = c.getApplicationContext(); state = "working"; status = "";
        worker = new Thread(new Runnable() { public void run() { try { go(); state = "ready"; } catch (Throwable t) { state = "error"; log("FATAL " + t); status = "تعذر التشغيل: " + t.getMessage(); } } });
        worker.start();
    }

    static void log(String s) {
        try { FileWriter w = new FileWriter(files + "/shubbak.log", true); w.write(new Date() + " " + s + "\n"); w.close(); } catch (Exception e) {}
    }
    static void say(String s) { status = s; log(s); }

    static List<String> L(String... a) { return new ArrayList<String>(Arrays.asList(a)); }
    static String Ph() { return ""; }

    static List<String> P(String... a) {
        List<String> l = L(php, "-n", "-d", "opcache.enable=0", "-d", "opcache.enable_cli=0", "-d", "opcache.lock_path=" + ctx.getCacheDir(),
            "-d", "sys_temp_dir=" + ctx.getCacheDir(), "-d", "upload_tmp_dir=" + ctx.getCacheDir(), "-d", "session.save_path=" + files + "/sessions",
            "-d", "date.timezone=" + TimeZone.getDefault().getID(), "-d", "error_log=" + files + "/php-error.log", "-d", "log_errors=1", "-d", "display_errors=0",
            "-d", "mysqli.default_socket=" + sock, "-d", "pdo_mysql.default_socket=" + sock, "-d", "upload_max_filesize=128M", "-d", "post_max_size=128M",
            "-d", "memory_limit=256M", "-d", "max_execution_time=120", "-d", "default_charset=UTF-8",
            "-d", "curl.cainfo=" + files + "/cacert.pem", "-d", "openssl.cafile=" + files + "/cacert.pem");
        l.addAll(Arrays.asList(a)); return l;
    }

    static ProcessBuilder pb(List<String> cmd) {
        ProcessBuilder p = new ProcessBuilder(cmd);
        Map<String, String> e = p.environment();
        e.put("LD_LIBRARY_PATH", nat); e.put("HOME", files); e.put("TMPDIR", ctx.getCacheDir().getAbsolutePath());
        e.put("DB_HOST", "localhost"); e.put("DB_USER", dbuser); e.put("DB_PASS", cfgpass); e.put("DB_NAME", dbname); e.put("RPW", rootpw); e.put("DBU", dbuser); e.put("DBP", cfgpass); e.put("DB_PORT", "" + dbport);
        e.put("PHP_CLI_SERVER_WORKERS", "4");
        p.redirectErrorStream(true); p.directory(new File(files));
        return p;
    }

    static String run(List<String> cmd, String stdin, int timeoutSec) throws Exception {
        Process p = pb(cmd).start();
        if (stdin != null) { OutputStream o = p.getOutputStream(); o.write(stdin.getBytes("UTF-8")); o.close(); } else p.getOutputStream().close();
        final StringBuilder sb = new StringBuilder(); final InputStream in = p.getInputStream();
        Thread rd = new Thread(new Runnable() { public void run() { try { byte[] b = new byte[4096]; int n; while ((n = in.read(b)) > 0) sb.append(new String(b, 0, n, "UTF-8")); } catch (Exception x) {} } });
        rd.start();
        long end = System.currentTimeMillis() + timeoutSec * 1000L;
        while (System.currentTimeMillis() < end) { try { int ec = p.exitValue(); rd.join(2000); return "[exit " + ec + "] " + sb; } catch (IllegalThreadStateException x) { Thread.sleep(150); } }
        p.destroy(); return "[TIMEOUT] " + sb;
    }

    static boolean sockUp() {
        try { LocalSocket s = new LocalSocket(); s.connect(new LocalSocketAddress(sock, LocalSocketAddress.Namespace.FILESYSTEM)); s.close(); return true; } catch (Exception e) { return false; }
    }
    static boolean portUp(int p) {
        try { Socket s = new Socket(); s.connect(new InetSocketAddress("127.0.0.1", p), 500); s.close(); return true; } catch (Exception e) { return false; }
    }

    static void copyAsset(String path, File dst) throws IOException {
        String[] l = ctx.getAssets().list(path);
        if (l != null && l.length > 0) { for (String f : l) copyAsset(path + "/" + f, new File(dst, f)); return; }
        dst.getParentFile().mkdirs();
        InputStream in = ctx.getAssets().open(path); OutputStream o = new FileOutputStream(dst);
        byte[] buf = new byte[65536]; int n; while ((n = in.read(buf)) > 0) o.write(buf, 0, n); o.close(); in.close();
    }

    static void unzipProject(File www) throws IOException {
        ZipInputStream z = new ZipInputStream(ctx.getAssets().open("project.zip")); ZipEntry e; byte[] buf = new byte[65536];
        String root = www.getCanonicalPath() + File.separator;
        while ((e = z.getNextEntry()) != null) {
            File f = new File(www, e.getName());
            if (!f.getCanonicalPath().startsWith(root)) continue;
            if (e.isDirectory()) { f.mkdirs(); continue; }
            String n = e.getName();
            // never overwrite the customer's data on an app update
            if ((n.startsWith("uploads/") || n.startsWith("backups/")) && f.exists()) continue;
            f.getParentFile().mkdirs();
            OutputStream o = new FileOutputStream(f); int r; while ((r = z.read(buf)) > 0) o.write(buf, 0, r); o.close();
        }
        z.close();
    }

    static String slurp(File f) throws IOException {
        BufferedReader br = new BufferedReader(new InputStreamReader(new FileInputStream(f), "UTF-8")); StringBuilder s = new StringBuilder(); String l;
        while ((l = br.readLine()) != null) s.append(l).append("\n"); br.close(); return s.toString();
    }

    static void go() throws Exception {
        nat = ctx.getApplicationInfo().nativeLibraryDir; files = ctx.getFilesDir().getAbsolutePath();
        sock = files + "/db.sock"; php = nat + "/libphpbin.so"; mdb = files + "/mariadb";
        Properties pr = new Properties(); pr.load(ctx.getAssets().open("app.properties"));
        dbname = pr.getProperty("dbname", "app"); dbuser = pr.getProperty("dbuser", "root");
        new File(files, "sessions").mkdirs();
        cfgpass = pr.getProperty("dbpass", ""); tcp = "1".equals(pr.getProperty("tcp", "0"));
        try { dbport = Integer.parseInt(pr.getProperty("dbport", "3306").trim()); } catch (Exception e) { dbport = 3306; }
        File pf = new File(files, ".dbpass");
        if (pf.exists()) oldpass = slurp(pf).trim();
        if (dbuser.equals("root")) rootpw = cfgpass;
        else if (tcp) {
            if (oldpass.length() > 0) rootpw = oldpass;
            else { byte[] rb = new byte[18]; new java.security.SecureRandom().nextBytes(rb); StringBuilder sb = new StringBuilder(); for (byte x : rb) sb.append(Integer.toString((x & 0xff) % 36, 36)); rootpw = sb.toString(); FileWriter w0 = new FileWriter(pf); w0.write(rootpw); w0.close(); }
        } else rootpw = "";
        File mark = new File(files, ".installed");
        String cur = mark.exists() ? slurp(mark).trim() : "";
        File www = new File(files, "www");
        if (!cur.equals("" + VER)) {
            say("جاري تجهيز البرنامج لأول مرة...");
            unzipProject(www); copyAsset("mariadb", new File(mdb)); copyAsset("cacert.pem", new File(files, "cacert.pem"));
            FileWriter w = new FileWriter(mark); w.write("" + VER); w.close();
        }
        File data = new File(files, "data");
        List<String> common = L("--no-defaults", "--basedir=" + files, "--datadir=" + data, "--lc-messages-dir=" + mdb, "--lc-messages=en_US",
            "--character-sets-dir=" + mdb + "/charsets", "--tmpdir=" + ctx.getCacheDir(), (tcp ? "--bind-address=127.0.0.1" : "--skip-networking"), (tcp ? "--port=" + dbport : "--skip-name-resolve"), "--socket=" + sock, "--pid-file=" + files + "/db.pid",
            "--innodb-use-native-aio=0", "--innodb-buffer-pool-size=32M", "--key-buffer-size=4M", "--aria-pagecache-buffer-size=8M", "--max-connections=30",
            "--performance-schema=OFF", "--skip-name-resolve", "--max-allowed-packet=64M", "--character-set-server=utf8mb4", "--collation-server=utf8mb4_unicode_ci",
            "--log-error=" + files + "/db.err");
        if (!new File(data, "mysql/global_priv.MAD").exists()) {
            say("جاري إنشاء قاعدة البيانات...");
            StringBuilder sql = new StringBuilder("create database if not exists mysql;\nuse mysql;\n");
            for (String f : new String[]{"mariadb_system_tables.sql", "mariadb_system_tables_data.sql", "maria_add_gis_sp_bootstrap.sql"}) sql.append(slurp(new File(mdb, f)));
            deleteRec(data); data.mkdirs();
            List<String> c = L(nat + "/libmariadbdbin.so"); c.addAll(common); c.add("--bootstrap"); c.add("--max_allowed_packet=8M");
            String r = run(c, sql.toString(), 300); log("bootstrap: " + r);
            if (!new File(data, "mysql/global_priv.MAD").exists()) throw new IOException("فشل إنشاء قاعدة البيانات (الكود في الملف shubbak.log)");
            new File(files, ".imported").delete();
        }
        if (!sockUp()) {
            say("جاري تشغيل قاعدة البيانات...");
            new File(sock).delete();
            List<String> c = L(nat + "/libmariadbdbin.so"); c.addAll(common);
            db = pb(c).redirectOutput(new File(files + "/db.out")).start();
            long end = System.currentTimeMillis() + 120000;
            while (!sockUp()) {
                if (System.currentTimeMillis() > end) throw new IOException("قاعدة البيانات لم تبدأ");
                try { db.exitValue(); throw new IOException("قاعدة البيانات توقفت (راجع db.err)"); } catch (IllegalThreadStateException x) {}
                Thread.sleep(250);
            }
        }
        String credKey = dbuser + "|" + cfgpass + "|" + rootpw + "|" + tcp;
        File pw = new File(files, ".cred");
        if (!pw.exists() || !slurp(pw).equals(credKey)) {
            String code = "mysqli_report(MYSQLI_REPORT_OFF);$m=null;foreach([getenv('RPW'),'',getenv('OLDPW')] as $p){$t=new mysqli('localhost','root',(string)$p,'',0,'" + sock + "');if(!$t->connect_errno){$m=$t;break;}}"
                + "if(!$m){echo 'ERR '.$t->connect_error;exit(1);}"
                + "$rp=$m->real_escape_string(getenv('RPW'));$u=$m->real_escape_string(getenv('DBU'));$p=$m->real_escape_string(getenv('DBP'));"
                + "$m->query(\"ALTER USER 'root'@'localhost' IDENTIFIED BY '$rp'\");"
                + "foreach(" + (tcp ? "['localhost','127.0.0.1']" : "['localhost']") + " as $h){"
                + "$m->query(\"CREATE USER IF NOT EXISTS '$u'@'$h' IDENTIFIED BY ''\");$m->query(\"ALTER USER '$u'@'$h' IDENTIFIED BY '\".($u==='root'?$rp:$p).\"'\");"
                + "$m->query(\"GRANT ALL PRIVILEGES ON *.* TO '$u'@'$h' WITH GRANT OPTION\");}"
                + "$m->query('FLUSH PRIVILEGES');echo 'OK';";
            List<String> cmd = P("-r", code);
            ProcessBuilder pbd = pb(cmd); pbd.environment().put("OLDPW", oldpass);
            Process pp = pbd.start(); pp.getOutputStream().close();
            StringBuilder o = new StringBuilder(); BufferedReader br = new BufferedReader(new InputStreamReader(pp.getInputStream(), "UTF-8")); String ln; while ((ln = br.readLine()) != null) o.append(ln); pp.waitFor();
            log("creds: " + o);
            if (!o.toString().contains("OK")) throw new IOException("فشل تجهيز بيانات الدخول لقاعدة البيانات");
            FileWriter w = new FileWriter(pw); w.write(credKey); w.close();
        }
        File imp = new File(files, ".imported");
        if (!imp.exists()) {
            say("جاري استيراد البيانات...");
            copyAsset("database.sql", new File(files, "database.sql"));
            String code = "mysqli_report(MYSQLI_REPORT_OFF);$m=new mysqli('localhost','root',getenv('RPW'),'',0,'" + sock + "');if($m->connect_errno){echo 'ERR '.$m->connect_error;exit(1);}"
                + "$m->set_charset('utf8mb4');$m->query('CREATE DATABASE IF NOT EXISTS `" + dbname + "` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci');$m->select_db('" + dbname + "');"
                + "$sql=file_get_contents('" + files + "/database.sql');if($sql!==''&&$m->multi_query($sql)){do{if($r=$m->store_result())$r->free();}while($m->more_results()&&$m->next_result());}"
                + "if($m->errno){echo 'ERR '.$m->error;exit(1);}echo 'OK';";
            String r = run(P("-r", code), null, 300); log("import: " + r);
            if (!r.contains("OK")) throw new IOException("فشل استيراد البيانات: " + r);
            FileWriter w = new FileWriter(imp); w.write("1"); w.close();
        }
        // web server
        port = ctx.getSharedPreferences("rt", 0).getInt("port", 0);
        if (port == 0) { ServerSocket ss = new ServerSocket(0, 1, InetAddress.getByName("127.0.0.1")); port = ss.getLocalPort(); ss.close(); ctx.getSharedPreferences("rt", 0).edit().putInt("port", port).apply(); }
        if (!portUp(port)) {
            say("جاري تشغيل الخادم...");
            try { web = pb(P("-S", "127.0.0.1:" + port, "-t", www.getAbsolutePath())).redirectOutput(new File(files + "/php.out")).start(); }
            catch (Exception e) { throw e; }
            long end = System.currentTimeMillis() + 30000;
            while (!portUp(port)) {
                if (System.currentTimeMillis() > end) { ctx.getSharedPreferences("rt", 0).edit().remove("port").apply(); throw new IOException("الخادم لم يبدأ"); }
                Thread.sleep(200);
            }
        }
        say("جاهز");
    }

    static void deleteRec(File f) { File[] k = f.listFiles(); if (k != null) for (File x : k) deleteRec(x); f.delete(); }

    public static synchronized void stop() {
        try { if (web != null) web.destroy(); } catch (Exception e) {}
        try {
            if (sockUp()) run(P("-r", "$m=new mysqli('localhost','root',getenv('RPW'),'',0,'" + sock + "');$m->query('SHUTDOWN');"), null, 20);
            Thread.sleep(1500);
        } catch (Throwable e) {}
        try { if (db != null) db.destroy(); } catch (Exception e) {}
        web = null; db = null; state = "idle"; port = 0;
    }
}
