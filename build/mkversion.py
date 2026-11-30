#!/usr/bin/env python3
"""Builds a Win32 VERSIONINFO .res file for the Shubbak launchers.

The launchers are compiled once and then patched per build, so every text field
here is a fixed-width slot that starts with a marker (__DESC_BEGIN__ ...). The
builder app overwrites the marker + the rest of the slot in place, which keeps
the resource section the same size (nothing has to be re-laid-out).

usage: mkversion.py out.res [--real "desc|product|company|copyright|orig|1.0.0.0"]
"""
import struct
import sys

SLOT = 128          # characters reserved per text field
VSLOT = 32          # characters reserved for version strings

FIELDS = [
    ("CompanyName", "__COMPANY_BEGIN__"),
    ("FileDescription", "__DESC_BEGIN__"),
    ("FileVersion", "__FVER_BEGIN__"),
    ("InternalName", "__INTERNAL_BEGIN__"),
    ("LegalCopyright", "__COPY_BEGIN__"),
    ("OriginalFilename", "__ORIG_BEGIN__"),
    ("ProductName", "__PROD_BEGIN__"),
    ("ProductVersion", "__PVER_BEGIN__"),
]


def wstr(s):
    return s.encode("utf-16-le")


def align4(b):
    return b + b"\x00" * ((4 - len(b) % 4) % 4)


def string_entry(key, value, slot):
    v = value + " " * max(0, slot - len(value))
    body = struct.pack("<HHH", 0, len(v) + 1, 1) + wstr(key + "\x00")
    body = align4(body) + wstr(v + "\x00")
    body = align4(body)
    return struct.pack("<H", len(body)) + body[2:]


def string_table(lang, entries):
    body = struct.pack("<HHH", 0, 0, 1) + wstr(lang + "\x00")
    body = align4(body)
    for e in entries:
        body += e
    body = align4(body)
    return struct.pack("<H", len(body)) + body[2:]


def string_file_info(entries):
    body = struct.pack("<HHH", 0, 0, 1) + wstr("StringFileInfo\x00")
    body = align4(body) + string_table("040904B0", entries)
    body = align4(body)
    return struct.pack("<H", len(body)) + body[2:]


def version_info(ms, ls, sfi):
    fixed = struct.pack(
        "<13I",
        0xFEEF04BD, 0x00010000, ms, ls, ms, ls,
        0x3F, 0, 0x40004, 1, 0, 0, 0,
    )
    body = struct.pack("<HHH", 0, len(fixed), 0) + wstr("VS_VERSION_INFO\x00")
    body = align4(body) + fixed
    body = align4(body) + sfi
    body = align4(body)
    return struct.pack("<H", len(body)) + body[2:]


def res_file(data):
    head = struct.pack("<IIIIIHHII", len(data), 32, 0xFFFF, 0xFFFF, 0, 0, 0, 0, 0)
    entry = struct.pack("<IIIIIHHII", len(data), 32, 16, 1, 0, 0x0030, 0x0409, 0, 0)
    out = head + entry + data
    if len(out) % 4:
        out += b"\x00" * (4 - len(out) % 4)
    return out


def main():
    out = sys.argv[1]
    real = None
    if "--real" in sys.argv:
        real = sys.argv[sys.argv.index("--real") + 1].split("|")
    entries = []
    for key, marker in FIELDS:
        slot = VSLOT if "Version" in key else SLOT
        entries.append(string_entry(key, marker, slot))
    ms, ls = 0x00010000, 0
    if real:
        desc, product, company, copyright_, orig, ver = real
        values = {
            "CompanyName": company,
            "FileDescription": desc,
            "FileVersion": ver,
            "InternalName": product,
            "LegalCopyright": copyright_,
            "OriginalFilename": orig,
            "ProductName": product,
            "ProductVersion": ver,
        }
        entries = [string_entry(k, values[k], VSLOT if "Version" in k else SLOT) for k, _ in FIELDS]
        parts = [int(p) for p in ver.split(".")]
        while len(parts) < 4:
            parts.append(0)
        ms = (parts[0] << 16) | parts[1]
        ls = (parts[2] << 16) | parts[3]
    data = version_info(ms, ls, string_file_info(entries))
    with open(out, "wb") as f:
        f.write(res_file(data))
    print("wrote", out, len(data), "bytes of version data")


if __name__ == "__main__":
    main()
