import numpy as np, os, re
class Obj:
    def __init__(s, path):
        s.V=[];s.VN=[];s.VT=[];s.faces=[]  # faces: (mtl, [(vi,ti,ni),...])
        s.mtllib=None; cm=None
        for l in open(path):
            p=l.split()
            if not p: continue
            if p[0]=='v': s.V.append([float(x) for x in p[1:4]])
            elif p[0]=='vn': s.VN.append([float(x) for x in p[1:4]])
            elif p[0]=='vt': s.VT.append([float(x) for x in p[1:3]])
            elif p[0]=='usemtl': cm=p[1]
            elif p[0]=='mtllib': s.mtllib=p[1]
            elif p[0]=='f':
                idx=[]
                for t in p[1:]:
                    q=(t.split('/')+['',''])[:3]
                    idx.append(tuple(int(x)-1 if x else -1 for x in q))
                s.faces.append((cm,idx))
        s.V=np.array(s.V); s.VN=np.array(s.VN) if s.VN else np.zeros((0,3))
        s.mtl={}
        mp=os.path.join(os.path.dirname(path), s.mtllib) if s.mtllib else None
        if mp and os.path.exists(mp):
            cur=None
            for l in open(mp):
                p=l.split()
                if p and p[0]=='newmtl': cur=p[1]
                elif p and p[0]=='Kd': s.mtl[cur]=[float(x) for x in p[1:4]]
    def components(s):
        n=len(s.V); par=list(range(n))
        def f(a):
            while par[a]!=a: par[a]=par[par[a]]; a=par[a]
            return a
        # merge also coincident positions
        key={}
        for i,v in enumerate(np.round(s.V,5)):
            k=tuple(v)
            if k in key: par[f(i)]=f(key[k])
            else: key[k]=i
        for _,idx in s.faces:
            for a,_,_ in idx[1:]: par[f(a)]=f(idx[0][0])
        comp={}
        for fi,(_,idx) in enumerate(s.faces): comp.setdefault(f(idx[0][0]),[]).append(fi)
        return list(comp.values())
    def merge(s, other, offset=np.zeros(3), scale=1.0):
        nv=len(s.V); nn=len(s.VN)
        s.V=np.vstack([s.V, other.V*scale+offset]); s.VN=np.vstack([s.VN, other.VN]) if len(other.VN) else s.VN
        for m,idx in other.faces:
            s.faces.append((m,[(a+nv,-1,(c+nn) if c>=0 else -1) for a,b,c in idx]))
        for k,v in other.mtl.items(): s.mtl.setdefault(k,v)
    def save(s, path, keep=None, mtlname=None):
        base=os.path.splitext(os.path.basename(path))[0]
        mtlname=mtlname or base+'.mtl'
        with open(path,'w') as o:
            o.write(f'mtllib {mtlname}\no {base}\n')
            for v in s.V: o.write('v %.5f %.5f %.5f\n'%tuple(v))
            for v in s.VN: o.write('vn %.5f %.5f %.5f\n'%tuple(v))
            cur=None
            for fi,(m,idx) in enumerate(s.faces):
                if keep is not None and fi not in keep: continue
                if m!=cur: o.write(f'usemtl {m}\n'); cur=m
                o.write('f '+' '.join(f'{a+1}//{c+1}' if c>=0 else f'{a+1}' for a,b,c in idx)+'\n')
        with open(os.path.join(os.path.dirname(path),mtlname),'w') as o:
            for k,v in s.mtl.items(): o.write(f'newmtl {k}\nKd {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\nKs 0 0 0\nd 1\nillum 2\n\n')
