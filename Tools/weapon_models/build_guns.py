import sys, os, numpy as np
sys.path.insert(0,'/tmp/tools'); from objtool import Obj
SRC="/tmp/dl/ugp/Ultimate Gun Pack - July 2019/OBJ"
OUT=sys.argv[1]; os.makedirs(OUT,exist_ok=True)

class Mesh:
    """Mesh in coordinate sorgente (X avanti, Y su, Z lato), facce come liste di indici con materiale."""
    def __init__(s): s.V=[]; s.F=[]
    def add_obj(s,o,keep=None,M=np.eye(3),t=np.zeros(3),scale=1.0,rename=None):
        base=len(s.V)
        s.V+= [list(M@(np.array(v)*scale)+t) for v in o.V]
        for fi,(m,idx) in enumerate(o.faces):
            if keep is not None and fi not in keep: continue
            s.F.append(((rename or {}).get(m,m),[a+base for a,_,_ in idx]))
    def box(s,c,size,m):
        f0=len(s.F); s._box(c,size,m); s.orient(f0,c)
    def _box(s,c,size,m):
        c=np.array(c); h=np.array(size)/2; b=len(s.V)
        for dx in(-1,1):
            for dy in(-1,1):
                for dz in(-1,1): s.V.append(list(c+h*[dx,dy,dz]))
        # vertici: indice = (dx>0)*4+(dy>0)*2+(dz>0)
        for q in [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)]:
            s.F.append((m,[b+i for i in q]))
    def cyl(s,c,r0,r1,length,m,n=8,axis=0,cap=True,capm=None):
        f0=len(s.F); s._cyl(c,r0,r1,length,m,n,axis,cap,capm); s.orient(f0,c)
    def _cyl(s,c,r0,r1,length,m,n=8,axis=0,cap=True,capm=None):
        """Cilindro/tronco lungo l'asse (0=X avanti, 1=Y su), centrato in c."""
        c=np.array(c,float); b=len(s.V)
        for k,(r,off) in enumerate([(r0,-length/2),(r1,length/2)]):
            for i in range(n):
                a=2*np.pi*(i+0.5)/n; u,v=np.cos(a)*r,np.sin(a)*r
                p=c.copy()
                if axis==0: p+= [off,u,v]
                else: p+= [u,off,v]
                s.V.append(list(p))
        for i in range(n):
            j=(i+1)%n
            s.F.append((m,[b+i,b+j,b+n+j,b+n+i]))
        if cap:
            s.F.append((capm or m,[b+i for i in reversed(range(n))]))
            s.F.append((capm or m,[b+n+i for i in range(n)]))
    def sphere(s,c,r,m,nu=8,nv=6,sy=1.0):
        f0=len(s.F); s._sphere(c,r,m,nu,nv,sy); s.orient(f0,c)
    def _sphere(s,c,r,m,nu=8,nv=6,sy=1.0):
        c=np.array(c,float); b=len(s.V)
        s.V.append(list(c+[0,-r*sy,0]))
        for j in range(1,nv):
            th=np.pi*j/nv-np.pi/2
            for i in range(nu):
                ph=2*np.pi*i/nu
                s.V.append(list(c+[r*np.cos(th)*np.cos(ph), r*np.sin(th)*sy, r*np.cos(th)*np.sin(ph)]))
        top=len(s.V); s.V.append(list(c+[0,r*sy,0]))
        ring=lambda j,i: b+1+(j-1)*nu+(i%nu)
        for i in range(nu): s.F.append((m,[b,ring(1,i+1),ring(1,i)]))
        for j in range(1,nv-1):
            for i in range(nu): s.F.append((m,[ring(j,i),ring(j,i+1),ring(j+1,i+1),ring(j+1,i)]))
        for i in range(nu): s.F.append((m,[ring(nv-1,i),ring(nv-1,i+1),top]))
    def orient(s, start, center):
        """Gira verso l'esterno le facce aggiunte da 'start' (rispetto al centro della primitiva)."""
        c=np.array(center,float)
        for k in range(start,len(s.F)):
            m,idx=s.F[k]; P=np.array([s.V[i] for i in idx])
            n=np.cross(P[1]-P[0],P[2]-P[0])
            if n@(P.mean(0)-c)<0: s.F[k]=(m,list(reversed(idx)))
    def bounds(s): V=np.array(s.V); return V.min(0),V.max(0)
    def fix_winding(s):
        """Orienta ogni faccia verso l'esterno rispetto al centro della sua componente (pezzi convessi semplici)."""
        pass
    def save(s,path):
        V=np.array(s.V)
        name=os.path.splitext(os.path.basename(path))[0]
        with open(path,'w') as o:
            o.write(f'# {name}: da Ultimate Gun Pack di Quaternius (CC0), rielaborato per AR Guns\nmtllib {name}.mtl\no {name}\n')
            # file: x'=z, y'=y, z'=x (Unity poi inverte x): faccia con ordine invertito
            for v in V: o.write('v %.5f %.5f %.5f\n'%(v[2],v[1],v[0]))
            cur=None
            for m,idx in s.F:
                if m!=cur: o.write(f'usemtl {m}\n'); cur=m
                o.write('f '+' '.join(str(i+1) for i in reversed(idx))+'\n')
        mats=sorted(set(m for m,_ in s.F))
        with open(path[:-4]+'.mtl','w') as o:
            for m in mats: o.write(f'newmtl {m}\nKd 0.5 0.5 0.5\nd 1\nillum 1\n\n')
        return mats

def load(n): return Obj(os.path.join(SRC,n+'.obj'))
def comps_of(o): return o.components()

def norm_gun(o, length, keep=None, rename=None):
    """Scala la sorgente alla lunghezza voluta (m). Ritorna (mesh, scale, offset) con origine al centro-retro."""
    V=o.V if keep is None else o.V
    x0,x1=V[:,0].min(),V[:,0].max()
    sc=length/(x1-x0)
    m=Mesh(); m.add_obj(o,keep=keep,scale=sc,t=np.array([-x0*sc,0,0]),rename=rename)
    return m, sc, -x0*sc

def red_dot(m, base, mats=('SightBody','SightLens')):
    """Mirino red dot tipo Aimpoint (tubo su base), base = punto centrale della base sopra il binario (m)."""
    bx,by,bz=base
    m.box([bx,by+0.006,bz],[0.045,0.012,0.026],mats[0])
    m.cyl([bx,by+0.034,bz],0.016,0.016,0.05,mats[0],n=10,capm=mats[1])
    m.box([bx+0.005,by+0.055,bz],[0.012,0.008,0.01],mats[0])  # regolazione
    return by+0.034  # altezza del centro dell'ottica

def acog(m, base, mats=('SightBody','SightLens')):
    bx,by,bz=base
    m.box([bx,by+0.007,bz],[0.07,0.014,0.03],mats[0])
    m.cyl([bx+0.005,by+0.036,bz],0.017,0.021,0.11,mats[0],n=8,capm=mats[1])
    m.box([bx-0.005,by+0.036,bz],[0.05,0.042,0.03],mats[0])
    m.box([bx+0.02,by+0.063,bz],[0.03,0.012,0.012],mats[0])  # fibra/regolazione
    return by+0.036

meta={}
def finish(name, m, sight_y=None, muzzle=None, grip_frac=0.30):
    V=np.array(m.V); x0,x1=V[:,0].min(),V[:,0].max()
    # origine: impugnatura approssimata (frazione della lunghezza dal retro), y = linea di mira
    oy = sight_y if sight_y is not None else V[:,1].max()
    ox = x0+(x1-x0)*grip_frac
    m.V=[[v[0]-ox,v[1]-oy,v[2]] for v in m.V]
    mz = (muzzle[0]-ox, muzzle[1]-oy) if muzzle else (x1-ox, 0)
    mats=m.save(os.path.join(OUT,name+'.obj'))
    meta[name]=dict(length=float(x1-x0), muzzle=(0.0,float(mz[1]),float(mz[0])), mats=mats)

def muzzle_of(m, band=0.03):
    V=np.array(m.V); x1=V[:,0].max(); sel=V[V[:,0]>x1-band]
    return (x1, float(sel[:,1].mean()))

# Pistola
o=load('Pistol_5'); m,sc,off=norm_gun(o,0.17,rename={'LightMetal':'Metal','Metal':'DarkMetal'})
finish('Pistol',m,muzzle=muzzle_of(m),grip_frac=0.25)
# SMG
o=load('SubmachineGun_1'); m,sc,off=norm_gun(o,0.30)
finish('Smg',m,muzzle=muzzle_of(m),grip_frac=0.25)
# Pompa
o=load('Shotgun_3'); m,sc,off=norm_gun(o,0.58)
finish('Shotgun',m,muzzle=muzzle_of(m),grip_frac=0.28)
# Fucile d'assalto (M4) + red dot sul rialzo del binario
o=load('AssaultRifle2_1'); m,sc,off=norm_gun(o,0.52)
mz=muzzle_of(m)
sy=red_dot(m,[0.1*sc+off, 0.95*sc, 0.0])
finish('Assault',m,sight_y=sy,muzzle=mz,grip_frac=0.30)
# Mitragliatrice leggera (AK in legno + bipiede ripiegato + red dot)
o=load('AssaultRifle_2'); m,sc,off=norm_gun(o,0.60)
mz=muzzle_of(m)
b=load('Accessories/Bipod')
a=np.radians(80); Rz=np.array([[np.cos(a),-np.sin(a),0],[np.sin(a),np.cos(a),0],[0,0,1]])
m.add_obj(b,M=Rz,scale=sc*0.55,t=np.array([2.3*sc+off,0.45*sc,0]))
sy=red_dot(m,[0.6*sc+off,0.82*sc,0.0])
finish('Lmg',m,sight_y=sy,muzzle=mz,grip_frac=0.30)
# Fucile di precisione: SniperRifle_5 senza ottica lunga e bipiede + ACOG
o=load('SniperRifle_5'); cs=o.components()
drop=set()
for c in cs:
    vs=np.array([o.V[a] for fi in c for a,_,_ in o.faces[fi][1]])
    mats=set(o.faces[fi][0] for fi in c)
    if 'Glass' in mats: drop|=set(c)                       # ottica lunga
    if vs[:,0].min()>1.5 and vs[:,0].max()<1.8: drop|=set(c) # bipiede
keep=set(range(len(o.faces)))-drop
m=Mesh(); x0,x1=o.V[:,0].min(),o.V[:,0].max(); sc=0.60/(x1-x0); off=-x0*sc
m.add_obj(o,keep=keep,scale=sc,t=np.array([off,0,0]),rename={'LightMetal':'Tan','Metal':'TanDark','Grey':'Black'})
mz=muzzle_of(m)
sy=acog(m,[0.1*sc+off,0.65*sc,0.0])
finish('Marksman',m,sight_y=sy,muzzle=mz,grip_frac=0.32)

# Granate (misure reali)
g=Mesh()
g.sphere([0,0,0],0.032,'OliveDrab',nu=10,nv=8,sy=1.05)
g.cyl([0,0.04,0],0.011,0.009,0.02,'DarkMetal',n=8,axis=1)
g.box([0.012,0.02,0],[0.008,0.05,0.014],'Metal')           # leva (spoon)
for i in range(8):                                          # anello della sicura
    a=2*np.pi*i/8; g.box([-0.018+np.cos(a)*0.011,0.045+np.sin(a)*0.011,0],[0.004,0.004,0.003],'LightMetal')
g.save(os.path.join(OUT,'GrenadeFrag.obj'))
f=Mesh()
f.cyl([0,0,0],0.022,0.022,0.105,'FlashBody',n=10,axis=1)
for y in(-0.03,0.0,0.03): f.cyl([0,y,0],0.0225,0.0225,0.008,'Black',n=10,axis=1)  # fasce con i fori
f.cyl([0,0.06,0],0.011,0.009,0.016,'DarkMetal',n=8,axis=1)
f.box([0.014,0.045,0],[0.008,0.05,0.014],'Metal')
for i in range(8):
    a=2*np.pi*i/8; f.box([-0.018+np.cos(a)*0.011,0.064+np.sin(a)*0.011,0],[0.004,0.004,0.003],'LightMetal')
f.save(os.path.join(OUT,'GrenadeFlash.obj'))

import json; json.dump(meta,open(os.path.join(OUT,'_meta.json'),'w'),indent=1)
for k,v in meta.items(): print(k, round(v['length'],3), [round(x,3) for x in v['muzzle']], v['mats'])
