"""Instrumente und Raum fuer die Selfcraft-Hoerproben: alles gerechnet, nur numpy.
  Saite   erweiterter Karplus-Strong: Verzoegerungsleitung mit angepasstem Schleifenfilter (Verlust je Frequenz, Bruchteile, Steife),
          zwei Schwingungsebenen, Anschlagstelle, Finger oder Nagel, Daempfen, Mitschwingen der uebrigen Saiten, Korpus
  Floete  Rohr als Wellenleiter mit Luftstrahl (Laufzeit, Saettigung, Wirbelrauschen), ganze Atemphrasen am Stueck, echtes Legato
  Streich Saite mit Reibungskennlinie des Bogens (Helmholtz-Bewegung), Bogenrauschen, langsame Ansaetze
  Stab    Biegeschwinger aus Holz oder Stein mit Schlegelkontakt
  Fell    runde Membran mit Luftlast, Handschlag
  Raum    Rueckkopplungsnetz mit 32 Leitungen, Daempfung je Frequenz, fruehe Rueckwuerfe, stereo"""
import os
for _k in("OPENBLAS_NUM_THREADS","OMP_NUM_THREADS","MKL_NUM_THREADS"): os.environ.setdefault(_k,"1")
import numpy as np, functools, zlib
R=44100
TON={"C":0,"D":2,"E":4,"F":5,"G":7,"A":9,"B":11}
def midi(n):
    """C4 = 60; Fis = F#, B = H (englische Namen)"""
    s=n[0]; i=1; h=TON[s]
    while n[i] in"#b": h+=1 if n[i]=="#" else -1; i+=1
    return h+12*(int(n[i:])+1)
def hz(m): return 440.*2**((m-69)/12)
def saat(*a): return np.random.default_rng(zlib.crc32(repr(a).encode()))
def schnell(n):
    """naechste gerade Zahl mit kleinen Primteilern"""
    n+=n%2
    while True:
        m=n
        for p in(2,3,5,7):
            while m%p==0: m//=p
        if m==1: return n
        n+=2
def falte(x,h):
    """Faltung ueber das Spektrum; x (n,) oder (n,k), h (m,) oder (m,k)"""
    n=len(x)+len(h)-1; f=schnell(n)
    if x.ndim<h.ndim: x=x[:,None]
    if h.ndim<x.ndim: h=h[:,None]
    h=h.astype(x.dtype)                                         # einfache Genauigkeit bleibt einfach (Speicher)
    return np.fft.irfft(np.fft.rfft(x,f,axis=0)*np.fft.rfft(h,f,axis=0),f,axis=0)[:n]
def form(x,kurve):
    """Nullphasiges Filter: kurve(f) -> Verstaerkung"""
    n=len(x); f=schnell(n+4096); g=kurve(np.fft.rfftfreq(f,1/R)).astype(x.dtype)
    if x.ndim>1: g=g[:,None]
    return np.fft.irfft(np.fft.rfft(x,f,axis=0)*g,f,axis=0)[:n]
def rausch(rg,n,tief,hoch,neig=0.):
    """Rauschen zwischen tief und hoch (weiche Raender), neig dB je Oktave"""
    f=schnell(n); fr=np.fft.rfftfreq(f,1/R); g=1/np.sqrt(1+(tief/np.maximum(fr,1))**4)/np.sqrt(1+(fr/hoch)**4)*np.maximum(fr/1000,.02)**(neig/6.02)
    x=np.fft.irfft(np.fft.rfft(rg.standard_normal(f))*g,f)[:n]; return x/np.sqrt((x**2).mean()+1e-20)
def unruhe(rg,n,takt,schnellste=6.):
    """langsame menschliche Schwankung, Mittel 0, Streuung 1: n Werte im Abstand takt Sekunden"""
    m=schnell(max(n,int(8/takt))); f=np.fft.rfftfreq(m,takt); g=1/np.maximum(f,.15)**.8/(1+(f/schnellste)**4); g[0]=0
    x=np.fft.irfft(np.fft.rfft(rg.standard_normal(m))*g,m)[:n]; return x/(x.std()+1e-12)
def warp(x,ort):
    """x an gebrochenen Stellen lesen (kubisch, Catmull-Rom)"""
    i=np.floor(ort).astype(np.int64); t=ort-i; p=np.pad(x,(2,4)); i=np.clip(i,0,len(x))+2
    a,b,c,d=p[i-1],p[i],p[i+1],p[i+2]
    return b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)))

# ---------------------------------------------------------------- Korpus
@functools.lru_cache(None)
def korpus(art):
    """Stossantwort des Holzkorpus, stereo: wenige tiefe Eigentoene, oben dichtes Feld; gemessen wird Schalldruck ueber Stegkraft"""
    rg=saat("korpus",art)
    tief,kipp,dauer,hell,brust={
      "leier":  ([(84,10,.75),(128,13,.85),(214,18,1.0),(287,22,.7),(392,24,.75),(512,26,.6)],2000,.30,1.0,300),
      "laute":  ([(72,10,.6),(102,13,1.0),(187,17,1.0),(231,20,.6),(334,24,.65),(431,26,.6),(566,28,.5)],2300,.30,1.2,260),
      "bass":   ([(74,12,1.0),(118,14,1.0),(171,17,.8),(243,20,.7),(352,24,.5)],900,.35,.7,200),
      "hackbrett":([(147,14,.6),(263,19,.9),(371,23,.8),(498,26,.7),(690,30,.6)],2900,.30,1.3,320),
      "streich":([(86,12,.8),(142,16,1.0),(196,18,.9),(265,22,.7),(410,26,.55),(560,28,.4)],1100,.32,.7,230)}[art]
    n=int(R*dauer); t=np.arange(n)/R; o=np.zeros((n,2))
    def eigen(f,q,a,l,r):
        d=np.exp(-np.pi*f/q*t)
        o[:,0]+=a*l*d*np.sin(2*np.pi*f*t); o[:,1]+=a*r*d*np.sin(2*np.pi*f*t+.25*rg.uniform(-1,1))
    for f,q,a in tief: eigen(f,q,a*(f/300)**.55,1+.12*rg.uniform(-1,1),1+.12*rg.uniform(-1,1))
    f=tief[-1][0]*1.18
    while f<11000:
        a=.42*f/600/np.sqrt(1+(f/kipp)**3.4)*np.exp(.45*rg.standard_normal())*hell
        s=rg.choice([-1,1]); br=min(1,f/2500); eigen(f,rg.uniform(22,42),a,s*(1+.4*rg.uniform(-1,1)),s*(1+.4*rg.uniform(-1,1))*(1 if rg.random()>br*.35 else -1))
        f*=1+rg.exponential(1)*max(.018,40/f)+.004
    o*=np.minimum(1,np.arange(n)/8)[:,None]*np.minimum(1,(n-np.arange(n))/(n*.2))[:,None]
    # Ausreisser baendigen: kein Ton soll allein vom Korpus herausstechen (Kerbe und Spitze gegen den Verlauf auf etwa ein Drittel)
    f=16384*4; F=np.fft.rfft(o,f,axis=0); M=np.log(np.sqrt((np.abs(F)**2).mean(1))+1e-9); fr=np.fft.rfftfreq(f,1/R); q=np.geomspace(40,16000,900); L=np.interp(q,fr,M)
    def glatt(y,b): k=np.hanning(2*b+3)[1:-1]; return np.convolve(np.pad(y,b,mode="edge"),k/k.sum(),"valid")
    L=glatt(L,4); g=np.interp(fr,q,.68*(glatt(L,95)-L)*np.clip(np.log2(q/75),0,1)-.22*np.clip(np.log2(q/520),0,3.5)); C=np.fft.irfft(g,f)     # kleinstphasig, damit nichts vor dem Zupfen klingt
    w=np.zeros(f); w[0]=1; w[1:f//2]=2; w[f//2]=1; o=np.fft.irfft(F*np.exp(np.fft.rfft(C*w))[:,None],f,axis=0)[:n]; o*=np.minimum(1,(n-np.arange(n))/(n*.2))[:,None]
    H=np.abs(np.fft.rfft(o,8192*4,axis=0)); fr=np.fft.rfftfreq(8192*4,1/R); z=(fr>150)&(fr<1200); return o/np.sqrt((H[z]**2).mean())

# ---------------------------------------------------------------- gezupfte Saite
SAITEN={ # s0 Grundverlust 1/s, s1 je kHz, s2 je kHz^2, B Steife, zweite Ebene (Pegel, Verlust, Cent)
  "darm":   dict(s0=.85,s1=2.0,s2=.75,B=2.2e-5,eb=(.42,.55,.55)),
  "bass":   dict(s0=.62,s1=3.0,s2=2.2,B=3.5e-5,eb=(.40,.55,.4)),
  "draht":  dict(s0=.80,s1=1.05,s2=.34,B=6e-5,eb=(.45,.55,.5))}
@functools.lru_cache(4096)
def schleife(f0,s0,s1,s2,B):
    """Schleifenfilter nach kleinsten Quadraten: Betrag = Verlust je Umlauf, Phase = Umlaufzeit mit Steife"""
    N=R/f0; taps=int(np.clip(N*.42,18,130)); D=int(round(N-taps/2)); f=np.concatenate([np.linspace(0,3000,300),np.linspace(3000,22050,260)[1:]])
    n=f/f0                                                     # Ordnung als stetige Groesse: f = n f0 sqrt(1+B n^2) umkehren
    for _ in range(12): n=f/f0/np.sqrt(1+B*n*n/(1+(n/55)**2))
    k=f/1000; g=np.exp(-(s0+s1*k+s2*k*k)/f0)/np.sqrt(1+(f/14000)**10)
    ziel=g*np.exp(-2j*np.pi*n)                                 # ganzer Umlauf
    ziel=ziel*np.exp(2j*np.pi*f*D/R)                           # davon traegt die Leitung D
    w=1/(1+(f/1200)**1.5)+.01; w[0]*=8
    A=np.exp(-2j*np.pi*np.outer(f,np.arange(taps))/R)*w[:,None]; b=ziel*w
    A=np.concatenate([A.real,A.imag,1e-5*np.eye(taps)]); b=np.concatenate([b.real,b.imag,np.zeros(taps)])
    h=np.linalg.lstsq(A,b,rcond=None)[0]; m=np.abs(np.fft.rfft(h,8192)).max()
    return D,(h/m*.99998 if m>=1 else h)
def zupf(rg,f0,st,stelle,finger,geraeusch=1.):
    """Anregung eines Zupfers: Stegkraft der ausgelenkten Saite = Rechteck mit Tastgrad 'stelle', verrundet durch den Finger
       (finger = Grenze in Hz, 700 weiche Kuppe .. 4000 Nagel; kraeftiger gezupft klingt heller), davor kurzes Schleifen der Haut"""
    N=R/f0; n=int(round(N)); b=stelle*N; i=np.arange(n)+.5; e=np.clip(b-i+.5,0,1); e=e-e.mean()
    g=R/(2*np.pi*finger*(.65+.5*min(1.4,st))); w=int(9*g)+6; k=(np.arange(w)+.5)*np.exp(-np.arange(w)/g); k/=k.sum()
    v=int(R*.018); e=np.concatenate([np.zeros(v),np.convolve(e,k)])
    h=rausch(rg,v+w,700,3800); u=np.concatenate([np.linspace(0,1,v)**2.5,np.linspace(1,0,w)**1.5]); q=.045*geraeusch*(.5+.5*st)
    e[:v+w]+=q*h*u; return 1.25*st**1.45*e,v
def mitklang(name,f0,F,f,n):
    """dieselbe Saite, nur vom Steg angeregt (F = Spektrum der Stegkraft, Laenge f): geschlossene Loesung der Schleife im Spektrum"""
    q=SAITEN[name]; D,h=schleife(round(f0,4),q["s0"],q["s1"],q["s2"],q["B"]); k=np.arange(f//2+1,dtype=np.int64)
    H=np.fft.rfft(h.astype(np.float32),f)*np.exp(-2j*np.pi*((k*D)%f)/f).astype(np.complex64); return np.fft.irfft(F*(H/(1-H)),f)[:n]
def saite(name,f0,ereignisse,dauer,kopf,schweb=0.):
    """eine Saite ueber das ganze Stueck. ereignisse: (zeit, art, staerke, stelle, finger); art 'zupf' oder 'aus'. Liefert Stegkraft."""
    q=SAITEN[name]; n=int(dauer*R); aus=np.zeros(n); rg=saat(kopf,round(f0,2))
    x=np.zeros(n); wechsel=[(0,1.)]                             # (Probe, Daempfung)
    for z,art,st,stelle,finger in ereignisse:
        i=int(z*R)
        if i>=n: continue
        if art=="zupf":
            e,v=zupf(rg,f0,st,stelle*(1+.12*rg.uniform(-1,1)),finger); a=max(0,i-v); m=min(len(e),n-a); x[a:a+m]+=e[:m]
            wechsel+=[(max(0,i-int(R*.045)),9.),(max(1,i-int(R*.002)),1.)]   # der Finger liegt kurz auf der Saite, bevor er sie loslaesst
        else: wechsel+=[(i,st)]
    wechsel.sort(); ebenen=[(1.,1.,0.),q["eb"]]
    for pegel,verl,cent in ebenen:
        y=np.zeros(n+4096); fe=f0*2**((cent+schweb)/1200); teile=[(a,min(n,b),d) for (a,d),(b,_) in zip(wechsel,wechsel[1:]+[(n,1.)]) if b>a]
        for a,b,d in teile:
            zus=0 if d<=1 else d*1.6
            D,h=schleife(round(fe,4),q["s0"]*verl+zus,q["s1"]*(1+.35*(verl-1))+zus*1.5,q["s2"],q["B"]); K=len(h); p=a; zahl=0
            while p<b:
                m=min(D,b-p); l=p-D-K+1; s=y[l:l+m+K-1] if l>=0 else np.concatenate([np.zeros(-l),y[0:max(0,l+m+K-1)]])[:m+K-1]
                zahl+=1
                if zahl%8==0 and np.abs(s).max()<3e-7 and np.abs(x[p:p+m]).max()<1e-8: p+=m; continue
                y[p:p+m]=x[p:p+m]*pegel+np.convolve(s,h,"valid"); p+=m
        aus+=y[:n]
    # Tonhoehe sinkt nach kraeftigem Zupfen ein wenig ab (Spannung)
    ver=np.zeros(n)
    for z,art,st,_,_ in ereignisse:
        if art=="zupf":
            i=int(z*R); m=min(n-i,int(R*1.2))
            if m>0: ver[i:i+m]=np.maximum(ver[i:i+m],.0030*min(1.4,st)**2*np.exp(-np.arange(m)/R/.16))
    if ver.max()>2e-4: aus=warp(aus,np.arange(n)+np.cumsum(ver)-np.cumsum(ver)[-1]*0)
    return aus
@functools.lru_cache(None)
def eigenlaut(so,rumpf,m,finger):
    """wie laut diese Saite auf diesem Korpus bei gleichem Zupfen ist (dB, erste 0,4 s)"""
    y=falte(saite(so,hz(m),[(.05,"zupf",.6,.2,finger)],.6,"eich"),korpus(rumpf))[int(.05*R):int(.45*R)]; return 10*np.log10((y**2).mean()+1e-12)
def zupfinstrument(noten,dauer,kopf,sorte="darm",bass=None,rumpf="leier",mitschwingen=.010,schweb=0.,chor=0.,grenze=52):
    """noten: (zeit, midi, staerke, stelle, finger, aus_zeit oder None). Jede Tonhoehe ist eine eigene Saite. Stereo zurueck."""
    n=int(dauer*R); je={}
    for z,m,st,stelle,fi,az in noten: je.setdefault(m,[]).append((z,st,stelle,fi,az))
    rg=saat(kopf); saiten=[]
    for m,l in sorted(je.items()):
        l.sort(); er=[]
        for i,(z,st,stelle,fi,az) in enumerate(l):
            er.append((z,"zupf",st,stelle,fi))
            if az is not None and (i+1==len(l) or az<l[i+1][0]-.06): er.append((az,"aus",3.2,0,0))
        saiten.append((m,"bass" if bass and m<grenze else sorte,er,hz(m)*2**(rg.normal(0,1.3)/1200)))
    s=np.zeros(n,np.float32); teil={}; eigen={m:eigenlaut(so,rumpf,m,1200)+.10*(m-57) for m,so,_,_ in saiten}; mitte=float(np.median(list(eigen.values())))
    for m,so,er,f0 in saiten:
        y=saite(so,f0,er,dauer,kopf)
        if chor: y=y*.62+.55*saite(so,f0*2**(chor*(1+.3*rg.uniform(-1,1))/1200),[(z+.004+.006*rg.random(),a,st*rg.uniform(.75,1),b*.96,c) if a=="zupf" else (z,a,st,b,c) for z,a,st,b,c in er],dauer,kopf+"c")
        teil[m]=(y*10**(-.75*(eigen[m]-mitte)/20)).astype(np.float32); s+=teil[m]      # der Spieler gleicht seine Saiten aus, Baesse bleiben etwas voller
    if mitschwingen:                                            # der Steg traegt alles auf die uebrigen, offen liegenden Saiten
        f=schnell(n+8*R); fr=np.fft.rfftfreq(f,1/R); k=(mitschwingen*1.15/np.sqrt(1+(fr/1400)**4)*(fr/(fr+60))).astype(np.float32); S=np.fft.rfft(s,f)*k
        for m,so,er,f0 in saiten: s=s+mitklang(so,f0,S-.9*np.fft.rfft(teil.pop(m),f)*k,f,n)
    return falte(s,korpus(rumpf))[:n]

# ---------------------------------------------------------------- Holzfloete
F2=2*R
def tiefpass(f,gain,grenze,taps,pot=2.):
    """linearphasiger Verlust der Rohrreflexion: gain unten, ab 'grenze' weicher Abfall"""
    fr=np.fft.rfftfreq(4096,1/f); g=gain/np.sqrt(1+(fr/grenze)**pot); h=np.fft.irfft(g); h=np.concatenate([h[-(taps//2):],h[:taps//2+1]])*np.hanning(taps+2)[1:-1]
    return h*gain/h.sum()
def rohr(N1,N2,a,druck,wirbel,offen=.90,g=.885,grenze=2300.,strahl=.43,antrieb=.18,steil=3.2,taps=31):
    """Kern der Floete (Rate F2). N1,N2: Umlaufzeit des alten und neuen Griffs, a: Ueberblendung (Loch schliesst), druck: Blasdruck 0..1.3, wirbel: Rauschen im Strahl"""
    n=len(druck); lp=tiefpass(F2,g,grenze*min(1.15,(F2/N1.min()/420)**.75),taps); h=taps//2; V=4096; b=np.zeros(n+V); s=np.zeros(n+V); r=np.zeros(n+V)
    Nj=strahl*((1-a)*N1+a*N2)/np.sqrt(np.clip(druck,.45,1.6)/.8)**.4; A=antrieb*druck; G=steil/np.sqrt(np.clip(druck,.2,2)); m0=0.; e0=0.; p=0
    def les(q,ort):
        i=np.floor(ort).astype(np.int64); t=ort-i; u,v,w,x=q[i-1],q[i],q[i+1],q[i+2]
        return v+.5*t*(w-u+t*(2*u-5*v+4*w-x+t*(3*(v-w)+x-u)))
    idx=np.arange(n)+V
    while p<n:
        z=min(n,p+64); B=int(min(Nj[p:z].min()-4,N1[p:z].min()-h-4,N2[p:z].min()-h-4)); q=min(n,p+max(8,B)); k=idx[p:q]
        o1=k-N1[p:q]+0.; R1=les(s,o1); aa=a[p:q]
        if aa.any(): R1=(1-aa)*R1+aa*les(s,k-N2[p:q])
        r[p+V:q+V]=R1; j=les(r,k-Nj[p:q]); m1=m0+(j.mean()-m0)*min(1,(q-p)/900); j=j-np.linspace(m0,m1,q-p); m0=m1
        e1=e0+(np.sqrt(2*(j*j).mean())-e0)*min(1,(q-p)/1200); of=offen*G[p:q]*np.linspace(e0,e1,q-p); e0=e1   # der Strahl legt sich mit wachsender Schwingung schief auf die Kante: gerade Teiltoene
        w=wirbel[p:q]; b[p+V:q+V]=R1+A[p:q]*np.tanh(of-G[p:q]*j+w)
        # b durch den Verlustfilter; s ist um h Proben verspaetet abgelegt und wird hier zurueckgerueckt
        s[p+V-h:q+V-h]=np.convolve(b[p+V-2*h:q+V],lp,"valid"); p=q
    return b[V:]
@functools.lru_cache(None)
def griff(m,dr=.8,**kw):
    """Umlaufzeit, die bei Blasdruck dr genau die Tonhoehe m ergibt (eingeblasen und nachgemessen)"""
    f=hz(m); N=F2/f; n=int(.55*F2); d=dr*np.minimum(1,np.arange(n)/(.03*F2)); rg=saat("griff",m)
    for _ in range(3):
        o=rohr(np.full(n,N),np.full(n,N),np.zeros(n),d,.02*rg.standard_normal(n)); x=o[-int(.3*F2):]; x=x-x.mean(); F=np.abs(np.fft.rfft(x*np.hanning(len(x)),2**19)); fr=np.fft.rfftfreq(2**19,1/F2)
        z=(fr>f*.7)&(fr<f*1.4); i=np.nonzero(z)[0][0]+F[z].argmax(); y=np.log(F[i-1:i+2]); fi=fr[i]+(y[0]-y[2])/(y[0]-2*y[1]+y[2])/2*fr[1]; N*=fi/f
    return N
def floete(phrasen,dauer,kopf,luft=1.8,vib=1.,hell=1.):
    """phrasen: Liste von Atemzuegen; Atemzug = Liste (zeit, midi, dauer, staerke, bindung) mit bindung '-' gebunden, '.' angestossen.
       Stereo-los (mono); Raum kommt spaeter"""
    n=int(dauer*R); aus=np.zeros(n); rg=saat(kopf)
    for nr,ph in enumerate(phrasen):
        t0=ph[0][0]-.12; t1=ph[-1][0]+ph[-1][2]+.35; nn=int((t1-t0)*F2); t=np.arange(nn)/F2+t0
        N1=np.empty(nn); N2=np.empty(nn); a=np.zeros(nn); d=np.zeros(nn); ver=np.zeros(nn); vor=None
        for i,(z,m,l,st,bi) in enumerate(ph):
            N=griff(m); k=int((z-t0)*F2) if i else 0; e=int((ph[i+1][0]-t0)*F2) if i+1<len(ph) else nn
            N1[k:e]=N; N2[k:e]=N
            if i and vor!=m:
                w=int(F2*(.016 if bi=="-" else .008)*rg.uniform(.8,1.3)); u=min(e-k,w); N1[k:k+u]=griff(vor); a[k:k+u]=.5-.5*np.cos(np.pi*np.arange(u)/w)
            # Ansatz von unten: der Ton wird ein wenig angeschliffen
            if bi!="-": 
                u=min(e-k,int(.16*F2)); c=1+.0055*rg.uniform(.5,1.3)*np.exp(-np.arange(u)/F2/.045); N1[k:k+u]*=c; N2[k:k+u]*=c
            vor=m
            # Blasdruck: Schwellen des einzelnen Tons
            te=z+l; q=(t>=z-.02)&(t<(ph[i+1][0]-.02 if i+1<len(ph) else te+.3)); s=(t[q]-z)/max(l,.05); lang=min(1,l/1.4)
            h=st*(1-.36*lang+.36*lang*np.sin(np.pi*np.clip(s*.80+.12,0,1)))
            if i+1==len(ph) and l>.6: h=h*(1-.58*np.clip((s-.40)/.60,0,1)**1.3)      # der letzte Ton eines Atems laesst nach
            d[q]=h
        # Uebergaenge glaetten, Anstoss und Ende
        w=int(.045*F2)|1; k=np.hanning(w+2)[1:-1]; k/=k.sum(); d=np.convolve(np.pad(d,w//2,mode="edge"),k,"valid")
        for i,(z,m,l,st,bi) in enumerate(ph):
            if bi=="." and i: d*=1-.82*np.exp(-((t-z+.022)/.020)**2)
        laut=np.maximum(d,1e-6)**1.45; d=.40+.58*d; an=rg.uniform(.05,.09); d*=np.clip((t-ph[0][0]+.03)/an,0,1)**1.3; te=ph[-1][0]+ph[-1][2]; d*=np.clip((te+.16-t)/rg.uniform(.22,.32),0,1)**1.25
        # Vibrato aus dem Atem: setzt spaet ein, Tempo und Tiefe schwanken
        ve=np.zeros(nn)
        for i,(z,m,l,st,bi) in enumerate(ph):
            if l>.55:
                q=(t>=z)&(t<z+l+.2); ve[q]=np.maximum(ve[q],np.clip((t[q]-z-.28)/max(.5,l*.4),0,1)*min(1,l/1.8))
        ve=np.convolve(np.pad(ve,w//2,mode="edge"),k,"valid"); lang=np.interp(t,t0+np.arange(int((t1-t0)/.05)+2)*.05,unruhe(rg,int((t1-t0)/.05)+2,.05,1.5))
        ph_v=np.cumsum(2*np.pi*(4.75+.35*lang))/F2; p0=rg.uniform(0,6); laut*=1+vib*ve*(.15+.04*lang)*np.sin(ph_v+p0-.5); d*=1+vib*ve*(.085+.03*lang)*np.sin(ph_v+p0)+.018*np.interp(t,t0+np.arange(int((t1-t0)/.02)+2)*.02,unruhe(rg,int((t1-t0)/.02)+2,.02,9))
        lg=1-vib*ve*.0040*np.sin(ph_v+p0-.3)-.0011*lang+.0075*np.clip((t-te+.22)/.3,0,1)**1.5; N1*=lg; N2*=lg   # Tonhoehe schwebt mit, wandert langsam und sinkt am Ende
        d=np.maximum(d,0)
        # Wirbel im Strahl: Rauschen, dessen Mitte mit dem Druck steigt
        def r2(tief,hoch):
            f=schnell(nn); fr=np.fft.rfftfreq(f,1/F2); g=1/np.sqrt(1+(tief/np.maximum(fr,1))**4)/np.sqrt(1+(fr/hoch)**4); x=np.fft.irfft(np.fft.rfft(rg.standard_normal(f))*g,f)[:nn]; return x/x.std()
        wi=r2(250,5200); b=rohr(N1,N2,a,d,.18*luft*np.sqrt(d)*wi)
        f=schnell(nn+2048); fr=np.fft.rfftfreq(f,1/F2); g=(fr/(fr+90))**2*np.sqrt((1+(fr/1400)**2)/(1+(fr/2600)**2))/np.sqrt(1+(fr/(4300*hell))**4)
        o=np.fft.irfft(np.fft.rfft(b,f)*g,f)[:nn]; hauch=r2(900,4200)*d**1.6*.011*luft+r2(300,1500)*d*.004*luft
        o=(o+hauch)*laut*1.6*np.clip(d/.42,0,1); F=np.fft.rfft(np.pad(o,(0,schnell(nn+4096)//2*2-nn))); L=(len(F)-1)*2; o=np.fft.irfft(F[:L//4+1],L//2)*.5; m=nn//2; i0=int(t0*R)
        x=o[:m]; u=max(0,-i0); v=min(m,n-i0)
        if v>u: aus[i0+u:i0+v]+=x[u:v]
    return aus

# ---------------------------------------------------------------- tiefes Streichinstrument
def bogen(f0,v,kraft,rau,stelle=.115,s0=2.6,s1=5.5,s2=3.0,B=1e-5):
    """Saite unter dem Bogen: v Bogengeschwindigkeit, kraft 0..1, rau: Rauschen der Haare. Liefert die Kraftwelle am Steg."""
    n=len(v); D,h=schleife(round(f0,4),s0,s1,s2,B); K=len(h); N=R/f0; Nb=max(24,int(stelle*N)); Dn=D-Nb; V=4096
    hin=np.zeros(n+V); her=np.zeros(n+V); aus=np.zeros(n); p=0; steil=5.2-4.1*kraft; m0=0.
    while p<n:
        q=min(n,p+Nb); a=p+V; e=q+V; vb=-hin[a-Nb:e-Nb]; vn=-np.convolve(her[a-Dn-K+1:e-Dn],h,"valid")
        dv=v[p:q]-(vb+vn); x=(np.abs(dv*steil[p:q]*(1+rau[p:q]))+.75)**-4; nv=dv*np.clip(x,.01,.98)
        hin[a:e]=vn+nv; her[a:e]=vb+nv; aus[p:q]=hin[a-Nb:e-Nb]; p=q
    return aus
@functools.lru_cache(None)
def bogenstimmung(m):
    f=hz(m); g=f; n=int(1.6*R); v=.11*np.minimum(1,np.arange(n)/(.25*R)); 
    for _ in range(2):
        x=bogen(g,v,np.full(n,.55),np.zeros(n)); x=x[-int(.8*R):]; x=x-x.mean(); F=np.abs(np.fft.rfft(x*np.hanning(len(x)),2**19)); fr=np.fft.rfftfreq(2**19,1/R)
        z=(fr>f*.8)&(fr<f*1.25); i=np.nonzero(z)[0][0]+F[z].argmax(); y=np.log(F[i-1:i+2]); g*=f/(fr[i]+(y[0]-y[2])/(y[0]-2*y[1]+y[2])/2*fr[1])
    return g
def streich(noten,dauer,kopf,rumpf="streich",ansatz=.55,vib=.5):
    """noten: (zeit, midi, dauer, staerke 0..1). Langsame Ansaetze, An- und Abschwellen in einem Bogenstrich. Stereo zurueck."""
    n=int(dauer*R); s=np.zeros(n); rg=saat(kopf)
    for z,m,l,st in noten:
        k=int((l+.9)*R); t=np.arange(k)/R; an=ansatz*rg.uniform(.8,1.25)*min(1,l/1.5); ab=min(1.1,l*.35)
        h=np.clip(t/an,0,1); h=h*h*(3-2*h); r=np.clip((l+.25-t)/ab,0,1); h=h*r*r*(3-2*r)*(.58+.42*np.sin(np.pi*np.clip(t/l*.9+.08,0,1)))
        takt=.02; u=np.interp(t,np.arange(int(k/R/takt)+2)*takt,unruhe(rg,int(k/R/takt)+2,takt,7))
        v=(.035+.085*st)*h*(1+.05*u); kr=np.clip((.30+.42*st)*(.55+.45*h)+.03*u,.05,.95); rau=rausch(rg,k,400,6500)*(.16+.10*(1-st))
        x=bogen(bogenstimmung(m)*2**(rg.normal(0,1.5)/1200),v,kr,rau)
        haar=rausch(rg,k,900,5200,-3)*v*.016*(1+.5*np.abs(u)); x=x+haar
        tiefe=vib*.0046*np.clip((t-.7)/1.4,0,1); w=np.interp(t,np.arange(int(k/R/.05)+2)*.05,unruhe(rg,int(k/R/.05)+2,.05,1.5))
        x=warp(x,np.arange(k)+np.cumsum(tiefe*np.sin(np.cumsum(2*np.pi*(4.6+.3*w))/R)+.0005*w)); x*=np.clip((l+.85-t)/.3,0,1)*np.maximum(h,1e-4)**.3; x=form(x,lambda f:1/np.sqrt(1+(.72*hz(m)/np.maximum(f,1))**8))
        i=int(z*R); a=max(0,i); e=min(n,i+k)
        if e>a: s[a:e]+=x[a-i:e-i]
    return falte(s.astype(np.float32),korpus(rumpf))[:n]

# ---------------------------------------------------------------- Klangstaebe
STAEBE={ # Verhaeltnisse der Biegetoene, Guete unten, Abnahme der Guete je kHz, Aufspaltung in Hz, Kontaktzeit in s, Sockel
  "stein": ((1,2.756,5.404,8.933,13.34,2.13,3.71,6.4),820,.10,.42,.00105,.06),
  "holz":  ((1,2.71,5.15,8.25,1.87,3.6),112,.05,.0,.00165,.55),
  "tief":  ((1,3.93,9.1,13.,2.4,5.8),78,.08,.0,.0030,.7)}
def stab(noten,dauer,kopf,art):
    """noten: (zeit, midi, staerke). Biegeschwinger auf zwei Schnueren, Schlegel mit weichem Kopf. Stereo zurueck."""
    n=int(dauer*R); o=np.zeros((n,2),np.float32); rg=saat(kopf); V,Q0,ab,spalt,kont,sock=STAEBE[art]; sockel=korpus("leier")
    eig={}
    for z,m,st in noten:
        if m not in eig:                                       # jeder Stab ist ein wenig anders gewachsen
            r=saat(kopf,m); eig[m]=([v*(1+(0 if i==0 else r.normal(0,.012))) for i,v in enumerate(V)],[r.uniform(.4,1.) for _ in V],r.uniform(.3,.7),r.normal(0,1.5))
        ver,sp,seite,cent=eig[m]; f0=hz(m)*2**(cent/1200); T=kont*(1.15-.35*min(1,st))*(440/f0)**.25*rg.uniform(.9,1.1); ort=.5+rg.normal(0,.05)
        L=min(n-int(z*R),int(R*min(9,1.3*2.2*Q0/f0*2+.2))); 
        if L<=0: continue
        t=np.arange(L)/R; x=np.zeros((L,2))
        for i,v in enumerate(ver):
            f=f0*v
            if f>15000: break
            q=Q0/(1+ab*f/1000)*(1 if i==0 else .75); u=f*T; puls=np.cos(np.pi*u)/(1-4*u*u) if abs(2*u-1)>1e-3 else np.pi/4   # Spektrum des Halbsinus
            quer=v!=V[0] and i>=len(V)-(3 if art=="stein" else 2); k=(i+1.5)*np.pi; form_=.22 if quer else abs(np.cos(k*(ort-.5)) if i%2==0 else np.sin(k*(ort-.5))); a=abs(puls)*(.3+.7*form_)*(.8 if quer else 1/(1+.12*i))*(1 if i==0 else 1.25)*(1 if art=="stein" or i==0 else (1+f/2500)**.5)
            for c,w in(((0,1.),) if spalt==0 else ((-1,.80),(1,.22))):
                y=a*w*np.exp(-np.pi*f/q*t)*np.sin(2*np.pi*(f+c*spalt*sp[i]*(1+.4*i))*t+ (0 if c<=0 else .6)); d=.18*np.sin(2.1*i+seite*6); x[:,0]+=y*(1+d); x[:,1]+=y*(1-d)
        k=max(4,int(T*R)); p=np.sin(np.pi*np.arange(k)/k); p=p*(1+.35*rausch(rg,k+8,800,5000)[:k]); s=falte(np.concatenate([p/k,np.zeros(8)]),sockel)[:L]; x[:len(s)]+=sock*s*.9
        an=min(L,int(.0006*R)); x[:an]*=np.linspace(0,1,an)[:,None]; w=min(L,int(.05*R)); x[-w:]*=np.linspace(1,0,w)[:,None]; i=int(z*R); o[i:i+L]+=st**1.15*x
    return o
# ---------------------------------------------------------------- Rahmentrommel und Samenrassel
def fell(schlaege,dauer,kopf,f0=78.):
    """schlaege: (zeit, staerke, ort 0 Mitte .. 1 Rand). Membran mit Luftlast, weiche Hand."""
    n=int(dauer*R); o=np.zeros((n,2)); rg=saat(kopf); mod=((1,0,1.),(1.52,1,.75),(2.02,2,.6),(2.23,0,.5),(2.51,3,.45),(2.88,1,.4),(3.02,4,.33),(3.55,2,.3),(3.62,0,.25),(4.1,1,.22),(4.9,3,.15))
    for z,st,ort in schlaege:
        L=min(n-int(z*R),int(1.6*R)); 
        if L<=0: continue
        t=np.arange(L)/R; T=.0075*(1.2-.4*st)*(1-.45*ort); x=np.zeros((L,2)); gl=np.cumsum(1+.045*st*np.exp(-t/.05))/R
        for i,(v,m,a) in enumerate(mod):
            f=f0*v*(1+rg.normal(0,.004)); g=(1-ort*.8 if m==0 else ort**(.6*m)*.8)*a; u=f*T; pu=abs(np.cos(np.pi*u)/(1-4*u*u)) if abs(2*u-1)>1e-3 else .785
            y=g*pu*np.exp(-t*(6.908/(.62/(1+.55*(v-1)))))*np.sin(2*np.pi*f*gl); w=.25*rg.uniform(-1,1)*(m>0); x[:,0]+=y*(1+w); x[:,1]+=y*(1-w)
        h=rausch(rg,L,180,1700,-3)*np.exp(-t/.011)*np.minimum(1,t/.0016)*.10*(.5+st); x+=h[:,None]; x*=np.minimum(1,t/.0014)[:,None]; i=int(z*R); o[i:i+L]+=st*x
    return o
def rassel(schlaege,dauer,kopf):
    """Samen in einer Kalebasse: viele kleine Stoesse, deren Dichte mit dem Schwung abklingt"""
    n=int(dauer*R); rg=saat(kopf); s=np.zeros(n+R)
    for z,st,l in schlaege:
        k=int(l*R); t=np.arange(k)/R; h=np.sin(np.pi*np.clip(t/l,0,1))**1.5+.35*np.exp(-((t-l*.62)/.018)**2); w=rg.random(k)<h*2600/R; s[int(z*R):int(z*R)+k]+=st*w*rg.exponential(1,k)*rg.choice([-1,1],k)
    t=np.arange(int(.02*R))/R; h=sum(a*np.exp(-np.pi*f/q*t)*np.sin(2*np.pi*f*t+p) for f,q,a,p in((2350,7,.7,0),(3600,8,1.,1),(5200,8,.55,2),(980,6,.35,1.)))
    return form(falte(s,h)[:n],lambda f:1/np.sqrt(1+(900/np.maximum(f,1))**6))*.12

# ---------------------------------------------------------------- Raum
@functools.lru_cache(None)
def raum(t60=3.0,groesse=1.,hell=1.,kopf="raum",vor=.012):
    """Stossantworten [Eingang links/rechts][Probe, Ausgang links/rechts]. 32 Leitungen, Hadamard-Verteilung, je Leitung ein Filter fuer
       die Nachhallzeit je Frequenz; davor dichte, unregelmaessige fruehe Rueckwuerfe. Alles linear und zeitfest, darum einmal gerechnet und gefaltet."""
    rg=saat(kopf); K=32; taps=191; h=taps//2; H=np.array([[1.]])
    while len(H)<K: H=np.block([[H,H],[H,-H]])
    H=H/np.sqrt(K); H=H[rg.permutation(K)][:,rg.permutation(K)]*rg.choice([-1,1],K)
    l=np.geomspace(1370,4300,K)*groesse*(1+.03*rg.uniform(-1,1,K)); L=[]
    for v in l:                                                 # Primzahlen, damit sich keine Umlaeufe treffen
        v=int(v)|1
        while any(v%p==0 for p in range(3,int(v**.5)+1,2)) or v in L: v+=2
        L.append(v)
    fr=np.fft.rfftfreq(4096,1/R); k=np.maximum(fr,20)/1000; T=t60/(1+(k/(3.1*hell))**1.35)/np.sqrt(1+(.07/k)**2); T=np.maximum(T,.05)
    F=[]
    for v in L: g=10**(-3*v/R/T); x=np.fft.irfft(g); F.append(np.concatenate([x[-h:],x[:h+1]])*np.hanning(taps+2)[1:-1])
    F=np.array(F); n=int((t60*1.25+.3)*R); B=min(L)-h-1; V=max(L)+taps; aus=[]
    for ohr in(0,1):
        # fruehe Rueckwuerfe: 26 je Seite, Abstand waechst dichter, Hoehen nehmen ab, eigene Folge je Ohr
        ein=np.zeros((n,K)); frueh=np.zeros((n,2)); 
        for o in(0,1):
            z=vor+np.sort(rg.uniform(0,1,26)**1.35)*.085*groesse; 
            for q in z:
                i=int(q*R); w=1/(1+q*38)*rg.choice([-1,1],p=(.35,.65))*(1. if o==ohr else .68)*rg.uniform(.6,1); b=int(3+q*160); c=np.hanning(b+2)[1:-1]; frueh[i:i+b,o]+=w*c/c.sum()
        e=frueh.sum(1)*.5; 
        for j in range(K):                                       # Eingang verschmiert: jede Leitung bekommt eigene kurze Stossfolge
            i=(rg.uniform(0,.028,9)*R).astype(int); s=np.zeros(n); s[i]=rg.choice([-1,1],9)/3; ein[:10399,j]=falte(s[:1400],e[:9000])
        y=np.zeros((n+V,K)); p=0
        while p<n:
            q=min(n,p+B); r=np.empty((q-p,K))
            for j in range(K):
                a=p+V-L[j]-h; r[:,j]=np.convolve(y[a:a+(q-p)+taps-1,j],F[j],"valid")
            y[p+V:q+V]=ein[p:q]+r@H.T; p=q
        y=y[V:]; s1,s2=rg.choice([-1,1],K),rg.choice([-1,1],K); spaet=np.stack([y@s1,y@s2],1)/np.sqrt(K)
        spaet=spaet*np.minimum(1,np.arange(n)/(.03*R))[:,None]; g=np.sqrt((frueh**2).sum()/(spaet**2).sum()); 
        x=frueh*.62+spaet*g*1.25; x*=np.minimum(1,(n-np.arange(n))/(.3*R))[:,None]; aus.append(x/np.sqrt((x**2).sum()/2))
    return aus
def verhalle(x,ir):
    """x stereo -> nur Hall"""
    return falte(x[:,:1],ir[0])+falte(x[:,1:],ir[1])
def ort(x,seite):
    """Ort im Bild, -1 links .. 1 rechts: Pegel und kleine Laufzeit (Kopf)"""
    if x.ndim==1: x=np.stack([x,x],1)
    w=(seite+1)*np.pi/4; d=int(abs(seite)*.00042*R); y=x*np.array([np.cos(w),np.sin(w)])*np.sqrt(2)
    if d: k=1 if seite<0 else 0; y[:,k]=np.concatenate([np.zeros(d),y[:-d,k]])
    return y
