"""Sechs ruhige Stuecke fuer Selfcraft, selbst komponiert und selbst gerechnet (Instrumente und Raum: instrumente.py).
  py -3.12 -X utf8 rechnen.py pruefe [nr ...]       Notentext pruefen: Taktsummen, Leiter, Spruenge, Reibungen, Dichte
  py -3.12 -X utf8 rechnen.py rechne [nr ...]       rechnen, abmischen, mp3 und ogg schreiben (hoechstens 2 Vorgaenge, float32)
  py -3.12 -X utf8 rechnen.py rechne 1 --einzeln X  zusaetzlich jede Stimme als WAV nach X
Notentext: Ton:Schlaege, [Ton,Ton]:Schlaege gerollter Zusammenklang, r:Schlaege Pause, | Taktstrich (wird geprueft), {.5} Staerke,
  {.4<} von hier bis zur naechsten Angabe gleitend, ~ an den naechsten Ton gebunden, ! betont, ' zart, ^ am Ende abgedaempft,
  * kurzer Vorschlag von oben, % von unten (Leiterton)."""
import sys,os,subprocess
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from instrumente import *
from stuecke import STUECKE
HIER=os.path.dirname(os.path.abspath(__file__))

# ---------------------------------------------------------------- Notentext
def lies(text,takt,start):
    """-> Liste (schlag, [midi], dauer, staerke, zeichen); start in Schlaegen"""
    b=start; aus=[]; marken=[]; takt0=start; fehler=[]
    for w in text.split():
        if w=="|":
            if abs((b-takt0)/takt-max(1,round((b-takt0)/takt)))>1e-6: fehler.append(f"Takt {int(takt0/takt)+1}: {b-takt0:g} statt {takt} Schlaege")
            takt0=b; continue
        if w[0]=="{": g=w.strip("{}"); marken.append((b,float(g.strip("<")),g.endswith("<"))); continue
        z=""
        while w[-1] in"~!'^*%": z+=w[-1]; w=w[:-1]
        t,d=w.split(":"); d=float(d)
        if t!="r": aus.append([b,[midi(v) for v in t.strip("[]").split(",")],d,.5,z])
        b+=d
    if abs((b-takt0)/takt-round((b-takt0)/takt))>1e-6: fehler.append(f"letzter Takt {int(takt0/takt)+1}: {b-takt0:g}")
    for n in aus:
        for i,(q,v,gl) in enumerate(marken):
            if q<=n[0]+1e-9:
                n[3]=v
                if gl and i+1<len(marken): n[3]=v+(marken[i+1][1]-v)*(n[0]-q)/(marken[i+1][0]-q)
        n[3]+=.14*n[4].count("!")-.13*n[4].count("'")
    return aus,fehler
def stimmen(s):
    o={}; f=[]
    for name,teile in s["noten"].items():
        l=[]
        for t0,text in teile:
            a,e=lies(text,s["takt"],(t0-1)*s["takt"]); l+=a; f+=[f"{name}: {x}" for x in e]
        o[name]=sorted(l,key=lambda n:n[0])
    return o,f
def zeitkarte(s):
    """Schlag -> Sekunde mit Tempoverlauf (Stuetzstellen in Takten) und Atempausen"""
    ende=s["takte"]*s["takt"]; b=np.linspace(0,ende+8,(ende+8)*16+1); x,y=zip(*[((t-1)*s["takt"],v) for t,v in s["tempo"]]); v=np.interp(b,x,y)
    z=np.concatenate([[0],np.cumsum(60/s["bpm"]/((v[1:]+v[:-1])/2)*np.diff(b))])
    for t,p in s.get("atem",[]): z=z+np.where(b>=(t-1)*s["takt"]-1e-6,p,0)
    return lambda q:float(np.interp(q,b,z))+1.2

# ---------------------------------------------------------------- Pruefung
def pruefe(nr):
    s=STUECKE[nr]; st,f=stimmen(s); T=zeitkarte(s); leiter={TON[k[0]]+k.count("#")-k[1:].count("b") for k in s["leiter"].split()}; leiter={k%12 for k in leiter}
    mel=0; alle=[]
    for name,l in st.items():
        art=s["stimmen"][name]["art"]; vor=None
        if art in("fell","rassel"): continue
        for b,ms,d,v,z in l:
            for m in ms:
                if m%12 not in leiter: f.append(f"{name} Takt {b/s['takt']+1:.2f}: Ton {m} ausserhalb der Leiter")
                if art in("floete","streich"): e=T(b+d)
                elif art=="stab": e=T(b)+(2.2 if s["stimmen"][name]["sorte"]=="stein" else .5)
                else: e=T(b)+{0:1.6,1:2.4}[m<55]                     # so lange ist eine Saite deutlich zu hoeren
                if "^" in z: e=min(e,T(b+d))
                alle.append([T(b),e,m,name,b,v])
            if art=="floete" or name.endswith("m") or art=="streich":
                h=max(ms)
                if vor is not None and b-vor[1]<3:
                    g=abs(h-vor[0])
                    if g>12: f.append(f"{name} Takt {b/s['takt']+1:.2f}: Sprung {g}")
                    elif g in(6,10,11): f.append(f"{name} Takt {b/s['takt']+1:.2f}: harter Sprung {g}")
                    if g>7: mel+=1
                vor=(h,b+d)
    # Saiteninstrument: Halbtonnachbarn und alte Baesse werden beim naechsten Ton gedaempft
    for a in alle:
        for c in alle:
            if c[3]==a[3] and c is not a and c[0]>a[0]+.02 and abs(c[2]-a[2])==1: a[1]=min(a[1],c[0]+.05)
            if c[3]==a[3] and c is not a and c[0]>a[0]+.02 and c[2]<50 and a[2]<50 and (c[2]-a[2])%12 not in(0,7,5): a[1]=min(a[1],c[0]+.05)
    reib={}
    for i,a in enumerate(alle):
        for c in alle[i+1:]:
            zus=min(a[1],c[1])-max(a[0],c[0]); g=abs(a[2]-c[2]); 
            if zus<=.12 or a[2]==c[2]: continue
            hart=g in(1,13) or (g==11 and min(a[2],c[2])>=60) or g==25; schlamm=g<5 and min(a[2],c[2])<48; trit=g%12==6
            if hart and zus>.12: reib.setdefault("Halbton/None",[]).append((a,c,zus))
            elif schlamm: reib.setdefault("tiefes enges Intervall",[]).append((a,c,zus))
            elif trit and zus>.5: reib.setdefault("Tritonus",[]).append((a,c,zus))
    for k,l in reib.items():
        for a,c,zus in l: f.append(f"{k}: {a[3]} {a[2]} / {c[3]} {c[2]} Takt {max(a[4],c[4])/s['takt']+1:.2f}, {zus:.2f} s")
    an=sorted({round(T(b),2) for l in st.values() for b,*_ in l}); end=T(s["takte"]*s["takt"]); io=np.diff(an); ho=[a[2] for a in alle]
    print(f"\n{nr} {s['titel']}: {end:.0f} s, {len(an)} Einsaetze = {len(an)/end*60:.0f}/min, Abstand Mitte {np.median(io):.2f} s, 90 % {np.percentile(io,90):.2f}, groesster {io.max():.1f}; Umfang {min(ho)}..{max(ho)}; grosse Melodiespruenge {mel}")
    for x in f: print("   ",x)
    return f

# ---------------------------------------------------------------- Spielen
def menschlich(rg,n,streu):
    """zusammenhaengende kleine Zeitfehler"""
    x=np.zeros(n); 
    for i in range(1,n): x[i]=.72*x[i-1]+rg.normal(0,1)
    return x*streu/1.44
def quelltext(fn):
    """die Abschnitte von instrumente.py, von denen ein Instrument abhaengt"""
    t=open(os.path.join(HIER,"instrumente.py"),encoding="utf8").read().split("\n# -----"); o=t[0]
    for x in t[1:]:
        if f"def {fn.__name__}(" in x or ("def korpus(" in x and fn.__name__ in("zupfinstrument","streich","stab")): o+=x
    return o
def lager(fn,*a,**k):
    """schon gerechnete Stimmen wiederverwenden (nur wenn KLANG_LAGER gesetzt ist)"""
    o=os.environ.get("KLANG_LAGER")
    if not o: return fn(*a,**k)
    import hashlib; p=os.path.join(o,hashlib.sha1(quelltext(fn).encode()+repr((fn.__name__,a,sorted(k.items()))).encode()).hexdigest()+".npy")
    if os.path.exists(p): return np.load(p)
    x=fn(*a,**k); os.makedirs(o,exist_ok=True); np.save(p+".teil.npy",x.astype(np.float32)); os.replace(p+".teil.npy",p); return x
def spiele(nr,name,s,st,T,dauer):
    a=s["stimmen"][name]; l=st[name]; rg=saat(nr,name); art=a["art"]; k=f"{nr}{name}"; ver=menschlich(rg,len(l),a.get("zeit",.014)); aus=[]
    if art=="zupf":
        for i,(b,ms,d,v,z) in enumerate(l):
            t=T(b)+ver[i]; ms=sorted(ms); schwer=.05 if b%s["takt"]==0 else 0; roll=rg.uniform(.022,.048) if len(ms)>1 else 0
            for j,m in enumerate(ms):
                q=float(np.clip(v+schwer+rg.normal(0,.045)-(.10 if len(ms)>1 and j<len(ms)-1 else 0),.12,1.1)); e=None
                if "^" in z: e=T(b+d)
                nahe=float(np.clip(a.get("stelle",.2)+.07*(.55-q)+rg.normal(0,.012),.09,.34))
                aus.append([t+j*roll*(1+.25*rg.normal())-(len(ms)-1)*roll*.6,m,q,nahe,a.get("finger",1200)*rg.uniform(.85,1.15),e])
        for x in aus:                                              # Halbtonnachbarn und alte Baesse abdaempfen
            for y in aus:
                if y[0]>x[0]+.05 and (abs(y[1]-x[1])==1 or (y[1]<50 and x[1]<50 and (y[1]-x[1])%12 not in(0,5,7))): x[5]=min(x[5] or 1e9,y[0]+.03)
        letzte=max(x[0] for x in aus); return lager(zupfinstrument,[tuple(x) for x in aus],dauer,k,a.get("sorte","darm"),a.get("bass",True),a.get("rumpf","leier"),a.get("mit",.010),chor=a.get("chor",0.))
    if art=="floete":
        ph=[]; neu=True; leiter=sorted({(TON[q[0]]+q.count("#")-q[1:].count("b"))%12 for q in s["leiter"].split()})
        for i,(b,ms,d,v,z) in enumerate(l):
            t=T(b)+ver[i]*(.5 if not neu else 1); e=T(b+d); n=(t,ms[0],max(.12,e-t-(0 if "~" in z else .07)),float(np.clip(v+rg.normal(0,.025),.3,1.15)),"-" if not neu and l[i-1][4].count("~") else ".")
            if neu: ph.append([])
            if "*" in z or "%" in z:                                # Vorschlag auf den Schlag, der Hauptton rueckt nach
                g=ms[0]+(1 if "*" in z else -1)
                while g%12 not in leiter: g+=1 if "*" in z else -1
                w=rg.uniform(.065,.095); ph[-1].append((n[0],g,w,n[3]*.95,n[4])); n=(n[0]+w,n[1],n[2]-w,n[3],"-")
            ph[-1].append(n)
            neu="~" not in z
        ganz=[]                                                     # kurze Abstaende bleiben ein Atemzug (angestossen)
        for p in ph:
            if ganz and p[0][0]-(ganz[-1][-1][0]+ganz[-1][-1][2])<.12 and p[0][0]-ganz[-1][0][0]<7: ganz[-1]+=p
            else: ganz.append(p)
        return lager(floete,ganz,dauer,k,a.get("luft",1.8),a.get("vib",1.),a.get("hell",1.))
    if art=="streich": return lager(streich,[(T(b)+ver[i]-.08,m,T(b+d)-T(b),float(np.clip(v+rg.normal(0,.03),.1,1))) for i,(b,ms,d,v,z) in enumerate(l) for m in ms],dauer,k,ansatz=a.get("ansatz",.55),vib=a.get("vib",.5))
    if art=="stab": return lager(stab,[(T(b)+ver[i]+j*.035,m,float(np.clip(v+rg.normal(0,.05),.1,1))) for i,(b,ms,d,v,z) in enumerate(l) for j,m in enumerate(ms)],dauer,k,a["sorte"])
    if art=="fell": return lager(fell,[(T(b)+ver[i],float(np.clip(v+rg.normal(0,.04),.1,1)),.18 if ms[0]<48 else .72) for i,(b,ms,d,v,z) in enumerate(l)],dauer,k,a.get("f0",78.))
    if art=="rassel": return lager(rassel,[(T(b)+ver[i]-.05,float(np.clip(v+rg.normal(0,.06),.1,1)),.13 if ms[0]<60 else .09) for i,(b,ms,d,v,z) in enumerate(l)],dauer,k)

# ---------------------------------------------------------------- Lautheit, Mischung, Ausgabe
def bewertet(x):
    f=schnell(len(x)+R//4); z=np.exp(-2j*np.pi*np.fft.rfftfreq(f))
    def bi(b,a): return (b[0]+b[1]*z+b[2]*z*z)/(a[0]+a[1]*z+a[2]*z*z)
    K=np.tan(np.pi*1681.974450955533/R); Q=.7071752369554196; Vh=10**(3.999843853973347/20); Vb=Vh**.4996667741545416; a0=1+K/Q+K*K
    h=bi(((Vh+Vb*K/Q+K*K)/a0,2*(K*K-Vh)/a0,(Vh-Vb*K/Q+K*K)/a0),(1,2*(K*K-1)/a0,(1-K/Q+K*K)/a0)); K=np.tan(np.pi*38.13547087602444/R); Q=.5003270373238773; a0=1+K/Q+K*K
    h=h*bi((1,-2,1),(1,2*(K*K-1)/a0,(1-K/Q+K*K)/a0)); return np.fft.irfft(np.fft.rfft(x.astype(np.float32),f,axis=0)*h[:,None].astype(np.complex64),f,axis=0)[:len(x)]
def bloecke(x):
    y=(bewertet(x).astype(np.float64)**2).sum(1); c=np.concatenate([[0],np.cumsum(y)]); w=int(.4*R); i=np.arange(0,len(y)-w,w//4); return (c[i+w]-c[i])/w
def lufs(x):
    p=bloecke(x); l=-.691+10*np.log10(p+1e-15); p=p[l>-70]; l=-.691+10*np.log10(p.mean()+1e-15)-10; return -.691+10*np.log10(p[-.691+10*np.log10(p)>l].mean())
def spielpegel(x):
    """Pegel der lauteren Augenblicke einer Stimme (oberes Fuenftel der hoerbaren 400-ms-Fenster)"""
    p=np.sort(bloecke(x)); p=p[p>p[-1]*1e-3]; return -.691+10*np.log10(p[int(len(p)*.8):].mean())
def wahre_spitze(x):
    o=0.
    for i in range(0,len(x),R*8):
        b=x[max(0,i-64):i+R*8+64]; f=len(b); F=np.fft.rfft(b,axis=0); y=np.fft.irfft(np.concatenate([F,np.zeros((f*2-len(F)+1,2))]),4*f,axis=0)*4; o=max(o,np.abs(y[128:-128]).max())
    return 20*np.log10(o+1e-12)
def begrenze(x,spitze):
    """weicher Begrenzer, 3 ms voraus; Rueckkehr ueber 120 ms durch gleitendes Mittel, greift nur an einzelnen Spitzen"""
    top=10**(spitze/20); a=np.abs(x).max(1); g=np.minimum(1,top/np.maximum(a,1e-9))
    if g.min()>=1: return x,0.
    z=np.nonzero(g<1)[0]; h=np.zeros(len(g)); n=int(.05*R); k=np.concatenate([np.hanning(2*int(.003*R))[:int(.003*R)],np.exp(-np.arange(int(.12*R))/(.035*R))]); d=1-g
    for i in z[np.argsort(-d[z])]:
        q=i-int(.003*R)
        if h[i]>=d[i]: continue
        u=max(0,q); v=min(len(h),q+len(k)); h[u:v]=np.maximum(h[u:v],d[i]*k[u-q:v-q])
    w=np.hanning(133)[1:-1]; h=np.convolve(h,w/w.sum(),"same"); return x*(1-h)[:,None],20*np.log10(1-h.max())
def rechne(nr,einzeln=None):
    import time; t0=time.time(); s=STUECKE[nr]; st,f=stimmen(s); T=zeitkarte(s); dauer=T(s["takte"]*s["takt"])+s.get("ausklang",9.); n=int(dauer*R); mix=np.zeros((n,2),np.float32); nass=np.zeros((n+R*8,2),np.float32); einz={}
    ir=[q.astype(np.float32) for q in raum(**s["raum"])]
    for name,a in s["stimmen"].items():
        x=spiele(nr,name,s,st,T,dauer).astype(np.float32); x=ort(x,a.get("seite",0.))[:n].astype(np.float32); x=x*10**((a["pegel"]-spielpegel(x))/20); fern=a.get("fern",.35)
        if fern>.4: x=form(x,lambda f:1/np.sqrt(1+(f/(9000*(1.3-fern)))**2))
        mix+=x*np.sqrt(1-fern**1.5); w=verhalle(x,ir)*fern*1.0; m=min(len(w),len(nass)); nass[:m]+=w[:m]
        if einzeln: einz[name]=x.astype(np.float32)
        del x,w
    x=mix+form(nass,lambda f:(f/(f+110))*1.)[:n]; del mix,nass; x=x.astype(np.float32)
    x=form(x,lambda f:(f/(f+1e-9))*1/np.sqrt(1+(32/np.maximum(f,1))**6)); g=int(.02*R); x[:g]*=np.linspace(0,1,g)[:,None]; g=int(3.5*R); x[-g:]*=(np.cos(np.linspace(0,np.pi/2,g))**2)[:,None]
    red=0.
    for _ in range(6):
        x=x*10**((-20-lufs(x))/20); p=wahre_spitze(x)
        if p<=-1.8: break
        x,r=begrenze(x,-2.2); red+=r
    os.makedirs(HIER,exist_ok=True); name=f"{nr}_{s['datei']}"; dith=np.random.default_rng(1).uniform(-1,1,x.shape)/2**17
    for z,c in((name+".mp3",["-c:a","libmp3lame","-b:a","192k"]),(name+".ogg",["-c:a","libvorbis","-q:a","6"])):
        subprocess.run(["ffmpeg","-v","error","-y","-f","f32le","-ar",str(R),"-ac","2","-i","-","-map_metadata","-1","-metadata","title="+s["titel"],*c,os.path.join(HIER,z)],input=(x+dith).astype("<f4").tobytes(),check=True)
    if einzeln:
        os.makedirs(einzeln,exist_ok=True)
        for k,v in einz.items(): subprocess.run(["ffmpeg","-v","error","-y","-f","f32le","-ar",str(R),"-ac","2","-i","-",os.path.join(einzeln,f"{nr}_{k}.wav")],input=v.astype("<f4").tobytes(),check=True)
    return f"{name}: {dauer:.1f} s, {lufs(x):.1f} LUFS, {wahre_spitze(x):.1f} dBTP, Begrenzer {red:.1f} dB, gerechnet in {time.time()-t0:.0f} s"
if __name__=="__main__":
    a=sys.argv[1:]; einz=None
    if "--einzeln" in a: i=a.index("--einzeln"); einz=a[i+1]; del a[i:i+2]
    nrn=[int(v) for v in a[1:]] or list(STUECKE)
    if a[:1]==["pruefe"]: [pruefe(n) for n in nrn]
    elif a[:1]==["rechne"]:
        from multiprocessing import Pool
        with Pool(min(2,len(nrn)),maxtasksperchild=1) as p:
            for z in p.starmap(rechne,[(n,einz) for n in nrn],chunksize=1): print(z)
    else: print(__doc__)
