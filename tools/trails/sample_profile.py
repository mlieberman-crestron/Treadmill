import json, math, io, os, subprocess
from PIL import Image
import numpy as np
segs = json.load(open('/tmp/geo/segs.json'))
k = [s for s in segs if s['name']=='Kalalau Trail'][0]
pts = k['pts']
def hav(a,b):
    R=6371008.8
    la1,la2=math.radians(a[1]),math.radians(b[1])
    dlo=math.radians(b[0]-a[0]); dla=la2-la1
    h=math.sin(dla/2)**2+math.cos(la1)*math.cos(la2)*math.sin(dlo/2)**2
    return 2*R*math.asin(math.sqrt(h))
cum=[0]
for i in range(1,len(pts)): cum.append(cum[-1]+hav(pts[i-1],pts[i]))
def near(p):
    i=min(range(len(pts)), key=lambda i: hav(pts[i],p)); return i, cum[i], hav(pts[i],p)
print('total', cum[-1])
print('kee', near((-159.5829,22.2203)))
print('hanakapiai jct', near((-159.5975585,22.2079826)))
Z=15
tiles={}
def tile(x,y):
    if (x,y) not in tiles:
        fn=f'/tmp/geo/t_{Z}_{x}_{y}.png'
        if not os.path.exists(fn):
            subprocess.run(['curl','-sS','-m','60','-o',fn,f'https://elevation-tiles-prod.s3.amazonaws.com/terrarium/{Z}/{x}/{y}.png'],check=True)
        a=np.asarray(Image.open(fn).convert('RGB')).astype(np.float64)
        tiles[(x,y)]=a[:,:,0]*256+a[:,:,1]+a[:,:,2]/256-32768
    return tiles[(x,y)]
def elev(lon,lat):
    n=2**Z
    fx=(lon+180)/360*n*256
    fy=(1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n*256
    fx-=0.5; fy-=0.5
    x0,y0=math.floor(fx),math.floor(fy); tx,ty=fx-x0,fy-y0
    def px(x,y): return tile(x//256,y//256)[y%256,x%256]
    return (px(x0,y0)*(1-tx)+px(x0+1,y0)*tx)*(1-ty)+(px(x0,y0+1)*(1-tx)+px(x0+1,y0+1)*tx)*ty
# resample every 5 m for first 4500 m
out=[]
d=0
j=0
while d<=4600:
    while cum[j+1]<d: j+=1
    t=(d-cum[j])/(cum[j+1]-cum[j])
    lon=pts[j][0]+(pts[j+1][0]-pts[j][0])*t; lat=pts[j][1]+(pts[j+1][1]-pts[j][1])*t
    out.append((d,lon,lat,elev(lon,lat)))
    d+=5
json.dump({'pts':pts,'cum':cum,'prof':out}, open('/tmp/geo/prof.json','w'))
for o in out[::20]: print(round(o[0]), round(o[1],5), round(o[2],5), round(o[3],1))
