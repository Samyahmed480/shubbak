import struct, sys

SLOT = 128  # chars reserved per string slot (PatchInPlace fills these in place)

def pad4(b):
    while len(b) % 4: b += b'\0'
    return b

def vsfixed(ver=(1,0,0,0)):
    ms = (ver[0]<<16)|ver[1]; ls=(ver[2]<<16)|ver[3]
    return struct.pack('<13I', 0xFEEF04BD, 0x00010000, ms, ls, ms, ls,
                       0x3F, 0, 0x40004, 1, 0, 0, 0)

def string_block(key, value):
    head = struct.pack('<HHH', 0, len(value)+1, 1) + key.encode('utf-16-le') + b'\0\0'
    head = pad4(head)
    v = value.encode('utf-16-le') + b'\0\0'
    area = v + b'\0' * ((SLOT+1)*2 - len(v))
    body = head + area
    total = 6 + len(body)
    return struct.pack('<HHH', total, len(value)+1, 1) + body[6:]

def container(key, children, value_len=0, typ=1):
    head = struct.pack('<HHH', 0, value_len, typ) + key.encode('utf-16-le') + b'\0\0'
    head = pad4(head)
    body = head + b''.join(children)
    total = len(body)
    return struct.pack('<HHH', total, value_len, typ) + body[6:]

def build(desc, product, company, copyright, original, version):
    keys = [("CompanyName", company), ("FileDescription", desc), ("FileVersion", version),
            ("InternalName", product), ("LegalCopyright", copyright), ("OriginalFilename", original),
            ("ProductName", product), ("ProductVersion", version)]
    st = container("040904B0", [string_block(k, v) for k, v in keys])
    sfi = container("StringFileInfo", [st])
    head = struct.pack('<HHH', 0, 52, 0) + "VS_VERSION_INFO".encode('utf-16-le') + b'\0\0'
    head = pad4(head)
    body = head + vsfixed() + sfi
    return struct.pack('<HHH', len(body), 52, 0) + body[6:]

def resfile(blob, rid=1):
    out = struct.pack('<IIHHHH', 0, 0x20, 0xFFFF, 0, 0xFFFF, 0)
    hdr = struct.pack('<HHHH', 0xFFFF, 16, 0xFFFF, rid) + struct.pack('<IHHII', 0, 0x1030, 0, 0, 0)
    data = blob + b'\0' * ((4 - len(blob) % 4) % 4)
    out += struct.pack('<II', len(blob), len(hdr)) + hdr + data
    return out

if __name__ == '__main__':
    out = sys.argv[1]
    blob = build("Shubbak", "Shubbak", "Code & Pixel", "\u00a9 2026 Samy Ahmed / Code & Pixel", "SiteApp.exe", "1.0.0.0")
    open(out, 'wb').write(resfile(blob))
    print(out, len(blob), "blob bytes")
