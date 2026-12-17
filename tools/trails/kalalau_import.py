import json, math, os, subprocess, sys
import numpy as np
from PIL import Image
P = json.load(open('/tmp/geo/prof.json'))
pts = np.array(P['pts'][:144])  # parking lot to the Hanakapi'ai junction
LAT0, LON0 = pts[0][1], pts[0][0]
MX = 111320*math.cos(math.radians(LAT0)); MZ = 110574
tiles={}
def tile(Z,x,y):
    if (Z,x,y) not in tiles:
        fn=f'/tmp/geo/t_{Z}_{x}_{y}.png'
        if not os.path.exists(fn):
            subprocess.run(['curl','-sS','-m','60','-o',fn,f'https://elevation-tiles-prod.s3.amazonaws.com/terrarium/{Z}/{x}/{y}.png'],check=True)
        a=np.asarray(Image.open(fn).convert('RGB')).astype(np.float64)
        tiles[(Z,x,y)]=a[:,:,0]*256+a[:,:,1]+a[:,:,2]/256-32768
    return tiles[(Z,x,y)]
def elev_z(Z,lon,lat):
    n=2**Z
    fx=(lon+180)/360*n*256-0.5
    fy=(1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n*256-0.5
    x0,y0=math.floor(fx),math.floor(fy); tx,ty=fx-x0,fy-y0
    def px(x,y): return tile(Z,x//256,y//256)[y%256,x%256]
    return (px(x0,y0)*(1-tx)+px(x0+1,y0)*tx)*(1-ty)+(px(x0,y0+1)*(1-tx)+px(x0+1,y0+1)*tx)*ty
def elev_ll(lon,lat):
    # Zoom 15 has the finest land, but its sea tiles are junk; zoom 13 is clean everywhere.
    c=elev_z(13,lon,lat)
    if c<=1.0: return c
    f=elev_z(15,lon,lat)
    return f if abs(f-c)<40 else c
def elev(x,z): return elev_ll(LON0+x/MX, LAT0+z/MZ)
xy = np.stack([(pts[:,0]-LON0)*MX, (pts[:,1]-LAT0)*MZ],1)
def resample(xy, step):
    seg=np.hypot(*np.diff(xy,axis=0).T); cum=np.concatenate([[0],np.cumsum(seg)])
    d=np.arange(0,cum[-1],step)
    return np.stack([np.interp(d,cum,xy[:,0]),np.interp(d,cum,xy[:,1])],1), cum[-1]
def gauss(a, s):
    r=int(3*s); k=np.exp(-0.5*(np.arange(-r,r+1)/s)**2); k/=k.sum()
    return np.convolve(np.pad(a,(r,r),mode='edge'),k,mode='valid')
def med(a, w):
    h=w//2; return np.array([np.median(a[max(0,i-h):i+h+1]) for i in range(len(a))])
# where is the sea from the junction?
jx,jz = xy[-1]
best=None
for b in range(0,360,10):
    for r in range(10,400,10):
        if elev(jx+math.sin(math.radians(b))*r, jz+math.cos(math.radians(b))*r) <= 0.5:
            print('bearing',b,'sea at',r); 
            if best is None or r<best[1]: best=(b,r)
            break
print('nearest sea', best, 'last heading', math.degrees(math.atan2(*(xy[-1]-xy[-4]))))
if '--probe' in sys.argv: sys.exit()

# ---- smooth line, scale to the official 2.0 miles from Ke'e to Hanakapi'ai ----
r2,_ = resample(xy, 2.0)
sm = np.stack([gauss(r2[:,0],3.5), gauss(r2[:,1],3.5)],1)
sm[0]=r2[0]; sm[-1]=r2[-1]
# open out any hairpin tighter than about a 6 m radius, so the walker's view never whips round
for it in range(60):
    hd = np.unwrap(np.arctan2(np.gradient(sm[:,0]), np.gradient(sm[:,1])))
    turn = np.abs(np.gradient(hd))/2.0
    tight = turn > 0.11
    if not tight.any(): break
    w = np.clip(gauss(tight.astype(float),4)*3,0,1)[:,None]
    soft = np.stack([gauss(sm[:,0],3), gauss(sm[:,1],3)],1)
    sm = sm*(1-w)+soft*w
    sm[0]=r2[0]; sm[-1]=r2[-1]
print('hairpin passes', it)
seg=np.hypot(*np.diff(sm,axis=0).T); cum=np.concatenate([[0],np.cumsum(seg)])
kee = np.array([(-159.5829-LON0)*MX,(22.2203-LAT0)*MZ])
ikee = np.argmin(np.hypot(*(sm-kee).T))
K = 3218.7/(cum[-1]-cum[ikee])
print('smoothed length', cum[-1], 'kee at', cum[ikee], 'scale', K)
app = sm*K
# beach tail: turn right to the sea bearing and walk down to the sand
h = math.atan2(*(app[-1]-app[-6])); target = math.radians(310)
turn = ((target-h+math.pi)%(2*math.pi))-math.pi
tail=[]; p=app[-1].copy(); TURN=60.0; STRAIGHT=38.0
n=int((TURN+STRAIGHT)/1.0)
for i in range(n):
    s=(i+0.5)*1.0
    t=min(1,s/TURN); hh=h+turn*(t*t*(3-2*t))
    p=p+np.array([math.sin(hh),math.cos(hh)])*1.0; tail.append(p.copy())
JUNCTION = None
app = np.vstack([app, np.array(tail)])
line,total = resample(app, 5.0)
seg=np.hypot(*np.diff(app,axis=0).T); cumA=np.concatenate([[0],np.cumsum(seg)])
junction_d = cumA[len(sm)-1]; kee_d = cum[ikee]*K
N=len(line); d=np.arange(N)*5.0
print('samples',N,'length',d[-1],'kee',kee_d,'junction',junction_d)
raw = np.array([elev(x/K,z/K) for x,z in line])
e = gauss(med(raw,41),10)
# the boardwalk is flat; the end runs down to the sand
e[d<kee_d-40] = raw[0]
endfix = np.clip((d-(junction_d-60))/ (d[-1]-(junction_d-60)),0,1)
stream_i = int(np.argmin(np.where((d>junction_d-150)&(d<junction_d+5), raw, 1e9)))
print('stream at', d[stream_i], raw[stream_i])
e = np.where(d>junction_d-60, e*(1-endfix)+ (2.2)*endfix, e)
e = gauss(e,4)
g = np.diff(e)/5
gb = np.convolve(np.pad(g,(12,12),mode='edge'), np.ones(25)/25, mode='valid')
e2 = np.concatenate([[e[0]], e[0]+np.cumsum(gb*5)])
e2 += (e - e2).mean()*0  # keep start pinned
# pin the end to 2.2 m by spreading the drift over the last 300 m
drift = e2[-1]-2.2
e2 -= drift*np.clip((d-(d[-1]-300))/300,0,1)
e=e2
gr=np.diff(e)/5*100
print('elev start',e[0],'max',e.max(),'at',d[e.argmax()],'end',e[-1],'grade max',gr.max(),'min',gr.min(),'ascent',np.clip(np.diff(e),0,None).sum(),'descent',-np.clip(np.diff(e),None,0).sum())
# ---- cross sections from the real land ----
hx = gauss(np.gradient(line[:,0]),6); hz = gauss(np.gradient(line[:,1]),6)
nrm = np.hypot(hx,hz); hx/=nrm; hz/=nrm
rx, rz = hz, -hx
OFF = [-90,-60,-35,-15,15,35,60,90]
shore = np.full(N, 400.0)
def right_of(i, r): return elev((line[i,0]+rx[i]*r)/K, (line[i,1]+rz[i]*r)/K)
# The sea in this data is junk fill, not zero: the shore is where the land has run
# down to the water, or where the numbers jump back up after falling.
for i in range(N):
    low = 1e9
    for r in range(5,400,5):
        v = right_of(i, r)
        if v <= 3.0 or (v - low > 20 and low < 0.5*e[i] + 15): shore[i]=r; break
        low = min(low, v)
shore = np.where(e < 9, 400.0, shore)   # the flat fields at the start are land
shore_s = gauss(med(shore,9),4)
cliff = np.clip((e-25)/30,0,1)
squeeze = 1 + (np.clip(shore_s/72,1,3)-1)*cliff
A = np.zeros((N,len(OFF)))
for i in range(N):
    for j,o in enumerate(OFF):
        oo = o*squeeze[i] if o>0 else o
        A[i,j] = -5.0 if (o>0 and oo>=shore[i]) else right_of(i, oo)
for j in range(len(OFF)): A[:,j] = gauss(med(A[:,j],9),4)
D = A - e[:,None]
lim = {15:13, 35:42, 60:85, 90:130}
for j,o in enumerate(OFF): D[:,j] = np.clip(D[:,j], -lim[abs(o)] if o<0 else -200, lim[abs(o)])
# the sea side never climbs above the path on the cliffs
for j,o in enumerate(OFF):
    if o>0: D[:,j] = np.where(cliff>0.5, np.minimum(D[:,j], -o*0.25), D[:,j])
# the last stretch is the beach: open, nearly level sand to both sides, running down to the water ahead
beach = np.array([4.0, 2.5, 1.2, 0.4, -0.2, -0.5, -0.9, -1.4])
wb = np.clip((d-(junction_d+10))/35,0,1); wb = wb*wb*(3-2*wb)
D = D*(1-wb[:,None]) + beach[None,:]*wb[:,None]
ocean_bearing = math.degrees(math.atan2((rx*cliff).sum(), (rz*cliff).sum()))%360
print('ocean bearing', ocean_bearing, 'shore dist min/med', shore.min(), np.median(shore))
gul = [(d[i], raw[i]) for i in range(13,N-13) if raw[i]==raw[i-12:i+13].min() and kee_d+300<d[i]<junction_d-300 and e[i]-raw[i]>25]
print('gulches', gul)
json.dump({'d':d.tolist(),'x':line[:,0].tolist(),'z':line[:,1].tolist(),'e':e.tolist(),'raw':raw.tolist(),'D':D.tolist(),'A':A.tolist(),'kee':kee_d,'junction':junction_d,'stream':float(d[stream_i]),'ocean':ocean_bearing,'shore':shore.tolist()}, open('/tmp/geo/kalalau.json','w'))
print(' '.join(f"{int(a)}:{b:.0f}" for a,b in zip(d[::20],e[::20])))
for i in range(0,N,20): print(int(d[i]), round(e[i]), [round(v) for v in D[i]], round(shore[i]))

# ---- write the C# data ----
def arr(name, vals, fmt, per=20, typ='float'):
    suf = 'f' if typ=='float' else ''
    rows = [', '.join((fmt % v)+suf for v in vals[i:i+per]) for i in range(0,len(vals),per)]
    return '        public static readonly %s[] %s =\n        {\n            %s,\n        };\n' % (typ, name, ',\n            '.join(rows))
out = sys.argv[sys.argv.index('--out')+1] if '--out' in sys.argv else None
if out:
    cs = '''// Generated by tools/trails/kalalau_import.py. Do not edit by hand.
// Path line: OpenStreetMap contributors (ODbL), via Overture Maps.
// Heights: Mapzen/AWS Terrain Tiles (USGS 3DEP and others).
namespace Treadmill.Core.Routes.Data
{
    /// <summary>
    /// The Kalalau Trail on Kaua'i from the Ha'ena car park to Hanakapi'ai Beach:
    /// the real line on the map, the real height of the path, and the real shape
    /// of the land to each side. One sample every StepM metres along the path.
    /// </summary>
    public static class KalalauData
    {
        public const double StepM = 5.0;

        /// <summary>Route distance of the Ke'e Beach trailhead, where the famous two miles begin.</summary>
        public const double TrailheadM = %.0f;

        /// <summary>Route distance where the path crosses Hanakapi'ai Stream.</summary>
        public const double StreamM = %.0f;

        /// <summary>Compass bearing from the trail out to sea, in degrees.</summary>
        public const double OceanBearingDeg = %.0f;

        /// <summary>Small gulches the path dips into.</summary>
        public static readonly double[] GulchesM = { %s };

        /// <summary>Metres to the right of the path (negative is left) at which the land's height is given.</summary>
        public static readonly float[] CrossOffsetsM = { %s };

''' % (kee_d, d[stream_i], ocean_bearing, ', '.join('%.0f' % g[0] for g in gul), ', '.join('%df' % o for o in OFF))
    cs += '        /// <summary>Metres east of the start.</summary>\n' + arr('X', line[:,0].tolist(), '%.1f')
    cs += '\n        /// <summary>Metres north of the start.</summary>\n' + arr('Z', line[:,1].tolist(), '%.1f')
    cs += '\n        /// <summary>Height of the path above the sea, in metres.</summary>\n' + arr('ElevationM', e.tolist(), '%.1f')
    cs += '\n        /// <summary>Height of the land relative to the path, CrossOffsetsM.Length values per sample.</summary>\n' + arr('CrossM', np.round(D).astype(int).flatten().tolist(), '%d', per=24, typ='short')
    cs += '    }\n}\n'
    open(out,'w').write(cs)
    print('wrote', out, len(cs))
