"""What the game's grading makes of a cloth, and which cloth comes out as a wanted colour.

  python dye.py "#364055" ...          what the places draw it as, by day and in shade
  python dye.py --want "#2e4363" ...   the cloth that comes out nearest to it by day

URP's HDR grading (LutBuilderHdr.shader ColorGrade, then AcesTonemap) as its source has it, without split toning and curves (none are on). Checked on stills of 2026-12-25: #2b4a80 at Sarhu is
drawn #154896, here #0b4996. The places' numbers are the director's look line; DAY is the light on a coat by day, fitted to those stills."""
import sys
import numpy as np
from scipy.optimize import minimize
A=np.array
S2AP0=A([[.4397010,.3829780,.1773350],[.0897923,.8134230,.0967616],[.0175440,.1115440,.8707040]])      # unity_to_ACES
AP02AP1=A([[1.4514393161,-.2365107469,-.2149285693],[-.0765537734,1.1762296998,-.0996759264],[.0083161484,-.0060324498,.9977163014]])
AP12AP0=np.linalg.inv(AP02AP1)
XYZ=A([[.6624541811,.1340042065,.1561876870],[.2722287168,.6740817658,.0536895174],[-.0055746495,.0040607335,1.0103391003]])
CAT=A([[.98722400,-.00611327,.0159533],[-.00759836,1.00186000,.00533002],[.00307257,-.00509595,1.08168000]])
R709=A([[3.2409699419,-1.5373831776,-.4986107603],[-.9692436363,1.8759675015,.0415550574],[.0556300797,-.2039769589,1.0569715142]])
Y1=A([.2722287168,.6740817658,.0536895174])
def lin(h):
    c=A([int(h[i:i+2],16)/255 for i in(1,3,5)]) if isinstance(h,str) else A(h,float); return np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def srgb(c): c=np.clip(c,0,1); return np.where(c<=.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055)
def hx(c): return '#%02x%02x%02x'%tuple(int(round(x*255)) for x in srgb(c))
cc=lambda x:np.where(x<=0,(np.log2(2**-16)+9.72)/17.52,np.where(x<2**-15,(np.log2(2**-16+np.maximum(x,0)*.5)+9.72)/17.52,(np.log2(np.maximum(x,1e-12))+9.72)/17.52))
uncc=lambda x:np.where(x<-.3013698630,(2**(x*17.52-9.72)-2**-16)*2,2**(x*17.52-9.72))
def sig(x): t=max(1-abs(x/2),0); return .5*(1+np.sign(x)*(1-t*t))
def aces(a):
    mx,mn=max(a),min(a); sat=(max(mx,1e-4)-max(mn,1e-4))/max(mx,1e-2)
    r,g,b=a; ch=np.sqrt(max(b*(b-g)+g*(g-r)+r*(r-b),0)); yc=(b+g+r+1.75*ch)/3; s=sig((sat-.4)/.2); gg=.05*s; mid=.08
    glow=gg if yc<=2/3*mid else 0 if yc>=2*mid else gg*(mid/yc-.5); a=a*(1+glow)
    r,g,b=a; hue=0 if r==g==b else np.degrees(np.arctan2(np.sqrt(3)*(g-b),2*r-g-b)); hue=hue%360; h=hue-360 if hue>180 else hue
    t=np.clip(1-abs(2*h/135),0,1); w=(t*t*(3-2*t))**2; a=a.copy(); a[0]+=w*sat*(.03-a[0])*(1-.82)
    c=np.maximum(0,AP02AP1@a); c=(c@Y1)+.96*(c-(c@Y1))
    p=(c*(c+.0245786)-.000090537)/(c*(.983729*c+.4329510)+.238081)
    x=XYZ@p; tot=max(x.sum(),1e-4); Y=max(x[1],0)**.9811; xy=x/tot; x=A([xy[0]*Y/max(xy[1],1e-4),Y,xy[2]*Y/max(xy[1],1e-4)]); p=np.linalg.inv(XYZ)@x
    p=(p@Y1)+.93*(p-(p@Y1)); return R709@(CAT@(XYZ@p))
def grade(c,contrast,saturation,filt=(1,1,1)):
    a=S2AP0@c; k=.4135884; a=uncc((cc(a)-k)*(1+contrast/100)+k); g=np.maximum(0,AP02AP1@a)*A(filt)
    y=g@A([.2126729,.7151522,.0721750]); g=np.maximum(0,y+(1+saturation/100)*(g-y)); return aces(AP12AP0@g)
# places: contrast, saturation, filter, exposure (stops), the sun, the sky's fill (colour x strength)
P={'sarhu':(27,-29,(.956,1,1.046),1.45,A([.535,.508,.444])*.73,A([.100,.105,.113])),'pyongyang':(29.6,-41.8,(1.005,1,.995),.15,A([.636,.575,.444])*1.5,A([.17,.18,.20])),
   'canal town':(55,-8,(.956,1,1.046),-.56,A([.555,.521,.444])*6.18,A([.443,.464,.504])*4),'meadow dusk':(66.5,-16.7,(.958,1,.983),-1.27,A([.988,.601,.167])*17.16,A([2.5,2.3,1.8]))}
def drawn(h,place,sun=.5,fill=1.,k=1.):
    c,s,f,ev,S,F=P[place]; return grade(lin(h)*(S*sun+F*fill)*2**ev*k,c,s,f)
M1=A([[.4122214708,.5363325363,.0514459929],[.2119034982,.6806995451,.1073969566],[.0883024619,.2817188376,.6299787005]]); M2=A([[.2104542553,.7936177850,-.0040720468],[1.9779984951,-2.4285922050,.4505937099],[.0259040371,.7827717662,-.8086757660]])
def lab(c): return M2@np.cbrt(np.maximum(M1@np.clip(c,0,1),0))
# the light on a coat by day in each place, from the stills (grade.py fit)
DAY={'canal town':.92,'sarhu':3.0,'pyongyang':3.0}
def show(h,places=DAY,k=1): return [hx(drawn(h,p,k=DAY[p]*k)) for p in places]
def solve(target,start):
    t=lab(lin(target))
    def e(x):
        h=np.clip(x,0,1); v=0
        for p in DAY: d=lab(np.clip(drawn(h,p,k=DAY[p]),0,1))-t; v+=.35*d[0]**2+d[1]**2+d[2]**2
        return v
    r=minimize(e,np.where(lin(start)<=.0031308,lin(start)*12.92,1.055*lin(start)**(1/2.4)-.055),method='Nelder-Mead',options=dict(xatol=1e-4,fatol=1e-9,maxiter=2000)); return hx(lin(np.clip(r.x,0,1)))


if __name__ == '__main__':
    want = '--want' in sys.argv
    for h in [a for a in sys.argv[1:] if a.startswith('#')]:
        c = solve(h, h) if want else h
        print(('wanted %s: cloth ' % h if want else '') + c, 'by day', dict(zip(DAY, show(c))), 'in shade', show(c, k=.25))
