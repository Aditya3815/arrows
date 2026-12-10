"""Head size check used for the mockup measurements: python3 Tools/compare/heads.py <png> ... prints (count, median [short, long] px at 780 wide) of the silver head blobs."""
import sys, numpy as np, cv2
from PIL import Image
def heads(path, plate=None):
    im=Image.open(path).convert('RGB'); s=780/im.width
    if im.width!=780: im=im.resize((780,round(im.height*s)),Image.LANCZOS)
    a=np.asarray(im).astype(np.int16); mx=a.max(2); mn=a.min(2)
    sat=(mx-mn)/np.maximum(mx,1); lum=(a[...,0]*.299+a[...,1]*.587+a[...,2]*.114)
    m=((sat<0.18)&(lum>95)).astype(np.uint8)
    m[:440]=0; m[1200:]=0
    m=cv2.morphologyEx(m,cv2.MORPH_CLOSE,np.ones((5,5),np.uint8))
    n,lab,st,_=cv2.connectedComponentsWithStats(m)
    out=[]
    for i in range(1,n):
        x,y,w,h,ar=st[i]
        if 150<ar<2500 and max(w,h)<70 and min(w,h)>8 and ar/(w*h)>0.45: out.append((min(w,h),max(w,h)))
    out=np.array(out)
    return len(out), np.median(out,axis=0) if len(out) else None
for p in sys.argv[1:]: print(p, heads(p))
