#!/usr/bin/env python3
"""mkres.py out.res [icon.ico]  -> .res with VERSIONINFO (fixed-width slots), manifest, optional icon.
The builder patches the slots in place (VersionPatch in BuildCore.cs), no resource API needed."""
import struct, sys
SLOT=128; VSLOT=32
FIELDS=["CompanyName","FileDescription","FileVersion","InternalName","LegalCopyright","OriginalFilename","ProductName","ProductVersion"]
def w(s): return s.encode("utf-16-le")
def al(b): return b+b"\0"*((4-len(b)%4)%4)
def blk(vlen,typ,key,children=b"",value=b""):
    b=struct.pack("<HHH",0,vlen,typ)+w(key+"\0"); b=al(b)+value; b=al(b)+children; b=al(b)
    return struct.pack("<H",len(b))+b[2:]
def sentry(key,slot):
    v="\u2022"*0  # placeholder
    return blk(1,1,key,value=b"\0"*(slot*2+2))   # wValueLength patched by builder
def build():
    fixed=struct.pack("<13I",0xFEEF04BD,0x10000,0x10000,0,0x10000,0,0x3F,0,0x40004,1,0,0,0)
    ents=b"".join(sentry(k,VSLOT if "Version" in k else SLOT) for k in FIELDS)
    st=blk(0,1,"040904B0",ents)
    sfi=blk(0,1,"StringFileInfo",st)
    tr=blk(4,0,"Translation",value=struct.pack("<HH",0x409,1200))
    vfi=blk(0,1,"VarFileInfo",tr)
    return blk(len(fixed),0,"VS_VERSION_INFO",sfi+vfi,fixed)
def ent(typ,name,lang,data):
    h=struct.pack("<IIHHHHIHHII",len(data),32,0xFFFF,typ,0xFFFF,name,0,0x30,lang,0,0)
    return h+al(data)
MAN=b'''<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0">
  <assemblyIdentity version="1.0.0.0" name="Shubbak.App"/>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2"><security><requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3"><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges></security></trustInfo>
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1"><application>
    <supportedOS Id="{e2011457-1546-43c5-a5fe-008deee3d3f0}"/>
    <supportedOS Id="{35138b9a-5d96-4fbd-8e2d-a2440225f93a}"/>
    <supportedOS Id="{4a2f28e3-53b9-4441-ba9c-d69d4a4a6e38}"/>
    <supportedOS Id="{1f676c76-80e1-4239-95bb-83d0f6d0da78}"/>
    <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/>
  </application></compatibility>
</assembly>
'''
out=sys.argv[1]
r=struct.pack("<IIHHHHIHHII",0,32,0xFFFF,0,0xFFFF,0,0,0,0,0,0)
r+=ent(16,1,0x409,build())
r+=ent(24,1,0x409,MAN)
if len(sys.argv)>2:
    ico=open(sys.argv[2],"rb").read(); n=struct.unpack_from("<H",ico,4)[0]
    grp=ico[:6]
    for i in range(n):
        e=ico[6+i*16:6+i*16+16]; grp+=e[:12]+struct.pack("<H",i+1)
        sz,off=struct.unpack_from("<II",e,8); r+=ent(3,i+1,0,ico[off:off+sz])
    r+=ent(14,32512,0,grp)
open(out,"wb").write(r)
