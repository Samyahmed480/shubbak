package %PKG%;

/**
 * The device decision, on its own: no Android types, so it can be exercised by a plain test
 * program. This is what decides whether the app opens on a phone.
 */
final class LicRule {

    /** The same cleaning the desktop tool uses: letters and digits only, upper case. */
    static String clean(String s) {
        if (s == null) return "";
        StringBuilder b = new StringBuilder(s.length());
        for (char c : s.toUpperCase().toCharArray())
            if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) b.append(c);
        return b.toString();
    }

    /**
     * true only when the phone's fingerprint is on the vendor's list.
     * No list at all means nowhere, and a phone that reports no fingerprint is a mismatch.
     */
    static boolean deviceAllowed(String[] registered, String mine) {
        if (registered == null || registered.length == 0) return false;
        String m = clean(mine);
        if (m.length() == 0) return false;
        for (String r : registered) if (clean(r).equals(m)) return true;
        return false;
    }
}
