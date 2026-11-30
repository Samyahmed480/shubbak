#!/usr/bin/env python3
"""Shubbak CDN bundler: finds http(s) CDN references (css/js/fonts) in a project, downloads them,
rewrites CSS url() to local copies and the references to /_cdn/... . usage: cdnpack.py projectdir"""
import os,re,sys,hashlib,urllib.request,urllib.parse
UA='Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Mobile Safari/537.36'
root=sys.argv[1]; out=os.path.join(root,'_cdn'); os.makedirs(out,exist_ok=True)
CDN=re.compile(r'https?://(?:cdnjs\.cloudflare\.com|cdn\.jsdelivr\.net|fonts\.googleapis\.com|unpkg\.com|stackpath\.bootstrapcdn\.com|maxcdn\.bootstrapcdn\.com|code\.jquery\.com|ajax\.googleapis\.com|use\.fontawesome\.com|cdn\.datatables\.net)/[^\s"\'\)<>]+')
cache={}
def fetch(u):
    u=u.replace('&amp;','&')
    r=urllib.request.Request(u,headers={'User-Agent':UA}); return urllib.request.urlopen(r,timeout=60).read()
def local_name(u,ext_hint=''):
    p=urllib.parse.urlparse(u); base=os.path.basename(p.path) or 'index'
    h=hashlib.sha1(u.encode()).hexdigest()[:8]
    if p.netloc=='fonts.googleapis.com': base='gfont.css'
    return h+'_'+base
def get(u):
    u=u.replace('&amp;','&')
    if u in cache: return cache[u]
    name=local_name(u); data=fetch(u)
    if name.endswith('.css'):
        txt=data.decode('utf-8')
        def sub(m):
            ref=m.group(1).strip('\'" ')
            if ref.startswith('data:'): return m.group(0)
            ab=urllib.parse.urljoin(u,ref); return 'url(%s)'%get(ab)
        txt=re.sub(r'url\(([^)]+)\)',sub,txt)
        # drop non-woff2 fallbacks to save space
        txt=re.sub(r',\s*url\([^)]*\.(?:woff|ttf|eot|svg)[^)]*\)\s*format\([^)]*\)','',txt)
        data=txt.encode('utf-8')
    open(os.path.join(out,name),'wb').write(data)
    cache[u]='/_cdn/'+name; return cache[u]
n=0
for dp,dn,fn in os.walk(root):
    if '_cdn' in dp.split(os.sep) or 'uploads' in dp.split(os.sep) or 'backups' in dp.split(os.sep): continue
    for f in fn:
        if not f.lower().endswith(('.php','.html','.htm','.css','.js')): continue
        p=os.path.join(dp,f); s=open(p,encoding='utf-8',errors='surrogateescape').read()
        urls=set(m.group(0) for m in CDN.finditer(s))
        if not urls: continue
        for u in urls:
            try: s=s.replace(u,get(u)); n+=1
            except Exception as e: print('FAILED',u,e)
        open(p,'w',encoding='utf-8',errors='surrogateescape').write(s)
print('rewrote',n,'refs;',len(cache),'files;',sum(os.path.getsize(os.path.join(out,x)) for x in os.listdir(out)),'bytes')
# prune downloaded files that no css/js/php references any more
allrefs=''.join(open(os.path.join(out,f),encoding='utf-8',errors='ignore').read() for f in os.listdir(out) if f.endswith('.css'))
for dp,dn,fn in os.walk(root):
    if 'uploads' in dp.split(os.sep) or 'backups' in dp.split(os.sep): continue
    for f in fn:
        if f.lower().endswith(('.php','.html','.js')) and '_cdn' not in dp: allrefs+=open(os.path.join(dp,f),encoding='utf-8',errors='ignore').read()
for f in os.listdir(out):
    if f not in allrefs: os.remove(os.path.join(out,f))
print('after prune',sum(os.path.getsize(os.path.join(out,x)) for x in os.listdir(out)),'bytes')
