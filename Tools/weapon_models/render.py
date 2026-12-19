import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFont
def load(path, override=None):
    mtl={}; cur=None
    base=os.path.splitext(path)[0]
    if os.path.exists(base+'.mtl'):
        for l in open(base+'.mtl'):
            p=l.split()
            if not p: continue
            if p[0]=='newmtl': cur=p[1]
            elif p[0]=='Kd': mtl[cur]=[float(x) for x in p[1:4]]
    if override: mtl.update(override)
    V=[];F=[];M=[];cm=None
    for l in open(path):
        p=l.split()
        if not p: continue
        if p[0]=='v': V.append([float(x) for x in p[1:4]])
        elif p[0]=='usemtl': cm=p[1]
        elif p[0]=='f':
            idx=[int(x.split('/')[0])-1 for x in p[1:]]
            for i in range(1,len(idx)-1): F.append([idx[0],idx[i],idx[i+1]]); M.append(cm)
    return np.array(V),np.array(F),M,mtl
def lin2srgb(c): c=np.clip(c,0,1); return np.where(c<=0.0031308,12.92*c,1.055*c**(1/2.4)-0.055)
def render(path,W=480,H=240,yaw=0,pitch=15,override=None):
    V,F,M,mtl=load(path,override)
    V=V-V.mean(0)
    a=np.radians(yaw); b=np.radians(pitch)
    Ry=np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]])
    Rx=np.array([[1,0,0],[0,np.cos(b),-np.sin(b)],[0,np.sin(b),np.cos(b)]])
    P=V@Ry.T@Rx.T
    s=0.9*min(W/(np.ptp(P[:,0])+1e-6),H/(np.ptp(P[:,1])+1e-6))
    img=Image.new('RGB',(W,H),(200,205,210)); d=ImageDraw.Draw(img)
    tri=P[F]; n=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0]); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-9
    L=np.array([0.3,0.6,-0.75]); L/=np.linalg.norm(L)
    order=np.argsort(-tri[:,:,2].mean(1))
    for i in order:
        c=np.array(mtl.get(M[i],[0.5,0.5,0.5]))
        sh=0.35+0.65*abs(n[i]@L)
        col=tuple((lin2srgb(c*sh*2.2)*255).astype(int))
        pts=[(W/2+x*s,H/2-y*s) for x,y,_ in tri[i]]
        d.polygon(pts,fill=col)
    return img
if __name__=='__main__':
    out=sys.argv[1]; files=sys.argv[2:]
    cols=3; W,H=480,240
    sheet=Image.new('RGB',(W*cols,(H+20)*((len(files)+cols-1)//cols)),(255,255,255))
    for k,f in enumerate(files):
        im=render(f,W,H); x=(k%cols)*W; y=(k//cols)*(H+20)
        sheet.paste(im,(x,y)); ImageDraw.Draw(sheet).text((x+5,y+H+3),os.path.basename(f),fill=(0,0,0))
    sheet.save(out)
