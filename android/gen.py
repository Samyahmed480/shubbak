#!/usr/bin/env python3
"""Shubbak Android generator.
  gen.py --kind php    --input PROJECTDIR --dump file.sql --dbname production_db --name "اسم" --package com.x.app --out DIR [--icon logo.png] [--abis arm64-v8a,armeabi-v7a] [--outputs apk,aab]
  gen.py --kind static --input SITEDIR --name ... --package ... --out DIR
  (link kind: use mkapp.py)
Signing: --keystore K --alias A --storepass-file F (customer's own key). Without it a new key is created in OUT; its password is written to a file, never printed."""
import argparse,os,re,shutil,subprocess,sys,zipfile,glob,json,secrets
from PIL import Image
HOME=os.path.expanduser('~'); AND=os.environ.get('ANDROID_TOOLS',HOME+'/and'); HERE=os.path.dirname(os.path.abspath(__file__))
JH=glob.glob(AND+'/jdk-17*')[0]; BT=AND+'/sdk/build-tools/36.0.0'; AJ=AND+'/sdk/platforms/android-36/android.jar'; BUN=AND+'/bundletool.jar'
ENV=dict(os.environ,JAVA_HOME=JH,PATH=JH+'/bin:'+os.environ['PATH'])
RUNTIME=os.environ.get('SHUBBAK_RUNTIME',AND+'/stage0/jni')
def run(c,**k):
    r=subprocess.run(c,env=ENV,capture_output=True,text=True,**k)
    if r.returncode: sys.exit('FAILED: %s\n%s%s'%(' '.join(c[:3]),r.stdout[-1500:],r.stderr[-1500:]))
    return r.stdout
def esc(s): return s.replace('&','&amp;').replace('<','&lt;').replace('>','&gt;').replace('"','\\"').replace("'","\\'")
ap=argparse.ArgumentParser(); ap.add_argument('--template',action='store_true',help='write unsigned template (literal label SHUBBAK_APP_NAME) for the C# patcher')
for x in ('kind','url','input','dump','dbname','name','package','out','icon','abis','outputs','version','code','keystore','alias','storepass-file','color'): ap.add_argument('--'+x)
a=ap.parse_args()
kind=a.kind; assert kind in('php','static','link'); name=a.name; pkg=a.package; assert re.match(r'^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$',pkg),'bad package id'
outs=(a.outputs or 'apk,aab').split(','); abis=(a.abis or 'arm64-v8a').split(',') if kind=='php' else []
ap2=None
ver=a.version or '1.0'; code=int(a.code or 1); color=a.color or '#0B1B2E'
out=os.path.abspath(a.out); os.makedirs(out,exist_ok=True)
w=os.path.join(out,'_work'); shutil.rmtree(w,ignore_errors=True)
for d in('res/values','res/mipmap-mdpi','res/mipmap-hdpi','res/mipmap-xhdpi','res/mipmap-xxhdpi','res/mipmap-xxxhdpi','src','gen','cls','assets'): os.makedirs(w+'/'+d)
tpl=HERE+'/tpl/'+kind
open(w+'/res/values/strings.xml','w',encoding='utf-8').write('<?xml version="1.0" encoding="utf-8"?>\n<resources><string name="app_name">%s</string><string name="offline_title">مفيش اتصال بالإنترنت</string><string name="offline_text">اتأكد من النت وجرّب تاني.</string><string name="bar_color">%s</string><string name="retry">إعادة المحاولة</string></resources>\n'%(esc(name),color))
open(w+'/res/values/styles.xml','w').write('<?xml version="1.0" encoding="utf-8"?>\n<resources><style name="AppTheme" parent="android:Theme.Material.Light.NoActionBar"><item name="android:statusBarColor">%s</item><item name="android:windowBackground">%s</item></style></resources>\n'%(color,color))
icon=Image.open(a.icon).convert('RGBA') if a.icon else Image.new('RGBA',(192,192),(11,27,46,255))
for d,s in(('mdpi',48),('hdpi',72),('xhdpi',96),('xxhdpi',144),('xxxhdpi',192)): icon.resize((s,s),Image.LANCZOS).save('%s/res/mipmap-%s/ic_launcher.png'%(w,d))
pdir=w+'/src/'+pkg.replace('.','/'); os.makedirs(pdir)
for f in glob.glob(tpl+'/*.java'): open(pdir+'/'+os.path.basename(f),'w',encoding='utf-8').write(open(f,encoding='utf-8').read().replace('%PKG%',pkg))
mf=open(tpl+'/AndroidManifest.xml',encoding='utf-8').read().replace('%PKG%',pkg)
if a.template: mf=mf.replace('@string/app_name','SHUBBAK_APP_NAME')
open(w+'/AndroidManifest.xml','w',encoding='utf-8').write(mf)
# project payload (CDN bundled copy)
if kind=='link':
    open(w+'/assets/url.txt','w',encoding='utf-8').write(a.url)
    proj=w+'/proj'; os.makedirs(proj)
else:
    proj=w+'/proj'; shutil.copytree(a.input,proj)
for junk in('backups','New folder'):
    if kind=='php' and os.path.isdir(proj+'/'+junk) and junk=='backups': shutil.rmtree(proj+'/'+junk)
if kind!='link': run([sys.executable,HERE+'/cdnpack.py',proj])
if kind=='link': pass
elif kind=='static': shutil.copytree(proj,w+'/assets/site')
else:
    if not a.dump: sys.exit('--dump is needed for php')
    shutil.copy(a.dump,w+'/assets/database.sql'); shutil.copytree(HERE+'/tpl/php/mariadb_share',w+'/assets/mariadb'); shutil.copy(HERE+'/tpl/php/cacert.pem',w+'/assets/cacert.pem')
    open(w+'/assets/app.properties','w').write('dbname=%s\ndbuser=root\n'%(a.dbname or 'app'))
    with zipfile.ZipFile(w+'/assets/project.zip','w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
        for r,_,fs in os.walk(proj):
            for f in fs: fp=os.path.join(r,f); z.write(fp,os.path.relpath(fp,proj))
# keystore
ks,alias,pf=a.keystore,a.alias or 'upload',a.storepass_file
if not ks:
    slug=pkg.split('.')[-1]; ks=out+'/%s-upload-keystore.jks'%slug; pf=out+'/%s-upload-keystore.password.txt'%slug
    if not os.path.exists(ks):
        pw=secrets.token_urlsafe(18); open(pf,'w').write(pw+'\n'+pw+'\n'); os.chmod(pf,0o600)
        run([JH+'/bin/keytool','-genkeypair','-keystore',ks,'-alias',alias,'-keyalg','RSA','-keysize','2048','-validity','10000','-storepass:file',pf,'-keypass:file',pf,'-dname','CN=%s,O=Shubbak'%pkg[-30:]])
assert pf,'--storepass-file needed'
# resources + java + dex
run([BT+'/aapt2','compile','--dir',w+'/res','-o',w+'/res.zip'])
common=['-I',AJ,'--manifest',w+'/AndroidManifest.xml','--min-sdk-version','24','--target-sdk-version','36','--version-code',str(code),'--version-name',ver,'-R',w+'/res.zip','--auto-add-overlay','-A',w+'/assets']
run([BT+'/aapt2','link']+common+['--java',w+'/gen','-o',w+'/base.apk'])
run([BT+'/aapt2','link','--proto-format']+common+['-o',w+'/p.apk'])
js=glob.glob(w+'/src/**/*.java',recursive=True)+glob.glob(w+'/gen/**/*.java',recursive=True)
run([JH+'/bin/javac','-encoding','UTF-8','-source','8','-target','8','-Xlint:-options','-bootclasspath',AJ,'-d',w+'/cls']+js)
run([BT+'/d8','--lib',AJ,'--min-api','24','--output',w]+glob.glob(w+'/cls/**/*.class',recursive=True))
slug=re.sub(r'[^A-Za-z0-9_.-]','',pkg.split('.')[-1])+'-'+ver; res={}
if 'apk' in outs:
    shutil.copy(w+'/base.apk',w+'/u.apk')
    with zipfile.ZipFile(w+'/u.apk','a',zipfile.ZIP_DEFLATED) as z:
        z.write(w+'/classes.dex','classes.dex')
        for ab in abis:
            for f in glob.glob('%s/%s/*.so'%(RUNTIME,ab)): z.write(f,'lib/%s/%s'%(ab,os.path.basename(f)))
    run([BT+'/zipalign','-f','-P','16','4',w+'/u.apk',w+'/a.apk'])
    apk=out+'/%s.apk'%slug
    if a.template: shutil.copy(w+'/a.apk',apk)
    else: run([BT+'/apksigner','sign','--ks',ks,'--ks-key-alias',alias,'--ks-pass','file:'+pf,'--key-pass','file:'+pf,'--out',apk,w+'/a.apk']); run([BT+'/apksigner','verify',apk])
    res['apk']=apk
if 'aab' in outs:
    mod=w+'/mod'; os.makedirs(mod+'/manifest'); os.makedirs(mod+'/dex')
    with zipfile.ZipFile(w+'/p.apk') as z:
        for n in z.namelist():
            if n.endswith('/'): continue
            p=os.path.join(mod,'manifest/AndroidManifest.xml' if n=='AndroidManifest.xml' else n); os.makedirs(os.path.dirname(p),exist_ok=True); open(p,'wb').write(z.read(n))
    shutil.copy(w+'/classes.dex',mod+'/dex/classes.dex')
    for ab in abis: shutil.copytree('%s/%s'%(RUNTIME,ab),mod+'/lib/'+ab)
    bz=w+'/base.zip'
    with zipfile.ZipFile(bz,'w',zipfile.ZIP_DEFLATED) as z:
        for r,_,fs in os.walk(mod):
            for f in fs: fp=os.path.join(r,f); z.write(fp,os.path.relpath(fp,mod))
    cfg={"optimizations":{"uncompressNativeLibraries":{"enabled":False}}}; json.dump(cfg,open(w+'/cfg.json','w'))
    aab=out+'/%s.aab'%slug
    if os.path.exists(aab): os.remove(aab)
    run([JH+'/bin/java','-jar',BUN,'build-bundle','--modules='+bz,'--config='+w+'/cfg.json','--output='+aab])
    if not a.template:
        run([JH+'/bin/jarsigner','-keystore',ks,'-storepass:file',pf,'-keypass:file',pf,'-sigalg','SHA256withRSA','-digestalg','SHA-256',aab,alias])
        run([JH+'/bin/java','-jar',BUN,'validate','--bundle='+aab])
    res['aab']=aab
if not os.environ.get('KEEP_WORK'): shutil.rmtree(w,ignore_errors=True)
res.update(keystore=ks,alias=alias,package=pkg,kind=kind,sizes={k:os.path.getsize(v) for k,v in res.items() if k in('apk','aab')}); print(json.dumps(res))
