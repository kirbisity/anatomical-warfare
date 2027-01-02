# Offline: how often a careless man crossing a corporal's round is caught, and how long the crossing lies dark.
# The minds' own rule of sight (range by the light on him, glare by the watcher's own light, a 140 degree cone); walls not counted.
import math, sys, json
NEAR, RANGE, DARK, GLARE, CONE = 2.5, 24, 0.05, 0.6, 140
def run(patrol, lantern, lights, area, path, pace=0.65, speed=1.3, tries=400):
    legs=[(patrol[i], patrol[(i+1)%len(patrol)]) for i in range(len(patrol))]
    lens=[math.dist(a,b) for a,b in legs]; total=sum(lens)
    def corporal(s):
        s%=total
        for (a,b),l in zip(legs,lens):
            if s<=l: t=s/l; return (a[0]+(b[0]-a[0])*t, a[1]+(b[1]-a[1])*t), math.atan2(b[1]-a[1], b[0]-a[0])
            s-=l
    def lit(p, c):
        v=area
        for (x,z,reach,l) in lights:
            d=math.dist(p,(x,z))
            if d<reach: v=max(v,l*(1-d/reach))
        d=math.dist(p,c)
        if d<lantern[0]: v=max(v,lantern[1]*(1-d/lantern[0]))
        return v
    plen=sum(math.dist(path[i],path[i+1]) for i in range(len(path)-1))
    def at(d):
        for i in range(len(path)-1):
            l=math.dist(path[i],path[i+1])
            if d<=l: t=d/l; return (path[i][0]+(path[i+1][0]-path[i][0])*t, path[i][1]+(path[i+1][1]-path[i][1])*t)
            d-=l
        return path[-1]
    def seen(p, c, yaw):
        l=lit(p,c); own=lantern[1]
        share=max(0,min(1,(l-DARK)/(1-DARK)))
        if own>l: share*=max(0,1-GLARE*(own-l))
        rng=NEAR+(RANGE-NEAR)*share
        d=math.dist(p,c)
        if d>rng: return False
        a=math.atan2(p[1]-c[1],p[0]-c[0])-yaw
        a=(a+math.pi)%(2*math.pi)-math.pi
        return abs(math.degrees(a))<=CONE/2
    caught=0; dark=0; n=0
    for k in range(tries):
        s0=total*k/tries; hit=False; t=0
        while t*speed<plen:
            c,yaw=corporal(s0+t*pace)
            if seen(at(t*speed),c,yaw): hit=True; break
            t+=0.1
        caught+=hit
        # the dark spell: the middle of the crossing unseen from where he is now
        c,yaw=corporal(s0); n+=1; dark+= not any(seen(at(plen*f),c,yaw) for f in (0.2,0.5,0.8))
    return caught/tries, dark/n, total/pace
if __name__=='__main__':
    court=dict(lantern=[7,0.8], lights=[(31,2.6,6,0.85),(24,0,16,0.5)], area=0.1)
    cross=[(42,-5),(42,-4),(46,0),(52,0)]
    for name,p in (('gate now',[[35,-1],[44.5,0],[44.5,3.6],[36.6,3.8],[31,-3]]),('gate tighter',[[36,-1],[44.5,-2.5],[45,2.5],[40,3.8]]),('gate tightest',[[39,-2.5],[45,-2.5],[45,2.5],[39,2.5]])):
        print(name, 'caught %.2f, dark %.2f of the time, a round %.0f s' % run(p, cross=None or court['lantern'], lights=court['lights'], area=court['area'], path=cross) if False else (name,)+tuple(round(v,2) for v in run(p, court['lantern'], court['lights'], court['area'], cross)))
    pend=dict(lantern=[7,0.8], lights=[(76.9,-4.1,4,0.8)], area=0.05)
    cross2=[(74,0),(76.3,1.8),(77.5,4),(84,3.6)]
    for name,p in (('pend now',[[81,0],[81,6],[81,28],[81,6]]),('pend short',[[81,0],[81,6],[81,16],[81,6]]),('pend room',[[81,-2],[83.5,2],[81,6],[81,14],[81,6],[78.5,2]])):
        print((name,)+tuple(round(v,2) for v in run(p, pend['lantern'], pend['lights'], pend['area'], cross2)))
