import struct, sys

def u16(b, o): return struct.unpack_from('<H', b, o)[0]

def parse(b, off, end, depth=0):
    while off + 6 <= end:
        length = u16(b, off); vlen = u16(b, off+2); typ = u16(b, off+4)
        if length < 6: break
        p = off + 6
        key = []
        while p + 1 < off + length:
            c = u16(b, p); p += 2
            if c == 0: break
            key.append(chr(c))
        key = ''.join(key)
        p = (p + 3) & ~3
        val = None
        if typ == 1 and vlen:
            raw = b[p:p+vlen*2]
            val = raw.decode('utf-16-le', 'replace').split('\x00')[0]
        elif key == 'VS_VERSION_INFO' and vlen:
            sig, sv, fms, fls, pms, pls = struct.unpack_from('<IIIIII', b, p)
            val = 'file %d.%d.%d.%d / product %d.%d.%d.%d sig=0x%X' % (
                fms>>16, fms&0xFFFF, fls>>16, fls&0xFFFF,
                pms>>16, pms&0xFFFF, pls>>16, pls&0xFFFF, sig)
            p += vlen
        else:
            p += vlen
        p = (p + 3) & ~3
        if key:
            print('  ' * depth + key + (': ' + val if val is not None else ''))
        if p < off + length - 4:
            parse(b, p, off + length, depth + 1)
        off += length

data = open(sys.argv[1], 'rb').read()
blob = data.find('VS_VERSION_INFO'.encode('utf-16-le'))
if blob < 0:
    print('NO VERSION RESOURCE')
    sys.exit(1)
start = blob - 6
print('version block at', start, 'length', u16(data, start))
parse(data, start, start + u16(data, start))
