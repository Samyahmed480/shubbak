package com.shubbak.hwid;

import java.security.MessageDigest;
import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;

// Same fingerprint format as the Windows/Linux tools (shared/Hwid.cs): 15 hash symbols
// plus one checksum symbol, in groups of four. The app checks the very same string, so an
// ID read here is accepted in the subscription's Hardware ID field as-is.
final class Fingerprint {
    static final String ALPHABET = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    static final int BODY_LENGTH = 15;
    static final int LENGTH = 16;
    static final String PREFIX = "shubbak-hwid-v1";

    private static final Set<String> JUNK = new HashSet<String>(Arrays.asList(
        "", "0", "00", "NONE", "NULL", "NA", "NONE SPECIFIED", "UNKNOWN", "DEFAULT STRING",
        "TOBEFILLEDBYOEM", "SYSTEMSERIALNUMBER", "NOTSPECIFIED", "NOTAPPLICABLE",
        "INVALID", "00000000", "0000000000", "0123456789", "123456789", "OEM",
        "XX", "SERIAL", "CHASSISSERIAL", "BASESERIAL", "DEFAULTSERIAL"));

    private Fingerprint() { }

    static String clean(String s) {
        if (s == null) return "";
        StringBuilder b = new StringBuilder();
        for (char ch : s.trim().toUpperCase().toCharArray())
            if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) b.append(ch);
        return b.toString();
    }

    static boolean usable(String s) {
        String c = clean(s);
        if (c.length() < 4) return false;
        for (String j : JUNK) if (c.equals(clean(j))) return false;
        return true;
    }

    static String body(String[] parts) {
        StringBuilder raw = new StringBuilder(PREFIX);
        int used = 0;
        if (parts != null)
            for (String p : parts)
                if (usable(p)) { raw.append('|').append(clean(p)); used++; }
        if (used == 0) return "";
        try {
            byte[] digest = MessageDigest.getInstance("SHA-256").digest(raw.toString().getBytes("UTF-8"));
            StringBuilder out = new StringBuilder(BODY_LENGTH);
            for (int i = 0; i < BODY_LENGTH; i++) out.append(ALPHABET.charAt((digest[i] & 0xFF) % 32));
            return out.toString();
        } catch (Exception e) {
            return "";
        }
    }

    static String check(String body) {
        if (body == null || body.length() != BODY_LENGTH) return "";
        int sum = 0;
        for (int i = 0; i < body.length(); i++) sum += (i + 1) * ALPHABET.indexOf(body.charAt(i));
        return String.valueOf(ALPHABET.charAt(((sum % 32) + 32) % 32));
    }

    static String fromParts(String[] parts) {
        String b = body(parts);
        if (b.length() == 0) return "";
        return format(b + check(b));
    }

    static String format(String raw) {
        String s = raw == null ? "" : raw.trim().toUpperCase();
        if (s.length() != LENGTH) return s;
        return s.substring(0, 4) + "-" + s.substring(4, 8) + "-" + s.substring(8, 12) + "-" + s.substring(12, 16);
    }

    static boolean valid(String id) {
        String s = clean(id);
        if (s.length() != LENGTH) return false;
        for (int i = 0; i < BODY_LENGTH; i++) if (ALPHABET.indexOf(s.charAt(i)) < 0) return false;
        return s.substring(BODY_LENGTH).equals(check(s.substring(0, BODY_LENGTH)));
    }
}
