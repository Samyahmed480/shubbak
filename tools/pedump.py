import struct, sys
for f in sys.argv[1:]:
    d=open(f,'rb').read()
    n='VS_VERSION_INFO'.encode('utf-16-le')
    print(f, 'blocks:', d.count(n))
    e_lfanew=struct.unpack_from('<I',d,0x3c)[0]
    nsec=struct.unpack_from('<H',d,e_lfanew+6)[0]
    optsz=struct.unpack_from('<H',d,e_lfanew+20)[0]
    opt=e_lfanew+24
    magic=struct.unpack_from('<H',d,opt)[0]
    ddir = opt + (96 if magic==0x10b else 112)
    rsrc_rva, rsrc_size = struct.unpack_from('<II', d, ddir+2*8)
    sec=e_lfanew+24+optsz
    rsrc_off=None
    for i in range(nsec):
        s=sec+i*40
        vsize,vaddr,rawsize,rawptr=struct.unpack_from('<IIII',d,s+8)
        if vaddr<=rsrc_rva<vaddr+max(vsize,rawsize): rsrc_off=rawptr+(rsrc_rva-vaddr)
    if rsrc_off is None:
        print('  no rsrc'); continue
    out=[]
    def walk(off, level, path):
        nnamed, nid = struct.unpack_from('<HH', d, off+12)
        for i in range(nnamed+nid):
            e=off+16+i*8
            nameid, dataoff = struct.unpack_from('<II', d, e)
            nm = 'str' if (nameid & 0x80000000) else (nameid & 0xFFFF)
            if dataoff & 0x80000000:
                walk(rsrc_off + (dataoff & 0x7FFFFFFF), level+1, path+[nm])
            else:
                rva,size,cp,res=struct.unpack_from('<IIII', d, rsrc_off+dataoff)
                if level==2: out.append((path[0], path[1], hex(nm), size))
    walk(rsrc_off,0,[])
    for o in out: print('   type',o[0],'id',o[1],'lang',o[2],'size',o[3])
