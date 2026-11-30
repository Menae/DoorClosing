"""Author the eighth-floor vista in metres. Stdout is consumed by ExteriorNightViewArt."""

import math
import random
import struct
import sys


rng = random.Random(8051985)
vertices = []
indices = []
traffic = (0.0, 0.0)
ground = -20.8
in_town = False


def shade(rgb, intensity):
    return tuple(min(255, round(channel * intensity)) for channel in rgb)


def face(points, colors, emission=0):
    first = len(vertices)
    if isinstance(colors[0], int):
        colors = [colors] * len(points)
    for pos, color in zip(points, colors):
        if in_town:
            distance = math.hypot(pos[0], pos[2]+7)
            mist = min(.62,max(0,(distance-45)/735))
            if not emission and max(color) < 140:
                # Sodium spill is baked into the vertices of adjacent roofs, walls and lanes.
                warm = 0
                for sx,sz,step,height in ((-22,-170,40,5.4),(-49,-154,40,5.4),(-91,-505,31,9.4)):
                    dx = pos[0]-sx
                    if abs(dx) > 14:
                        continue
                    dz = (pos[2]-sz+step*.5)%step-step*.5
                    dy = pos[1]-ground-height
                    warm += max(0,1-(dx*dx+dy*dy+dz*dz)/190)**2
                color = tuple(min(255,round(c+warm*k)) for c,k in zip(color,(63,34,11)))
            if emission:
                mist *= .43
            color = tuple(round(c*(1-mist)+air*mist) for c,air in zip(color,(48,56,66)))
        vertices.append(struct.pack("<3f4B2f", *pos, *color, emission, *traffic))
    for i in range(1, len(points) - 1):
        indices.extend((first, first + i, first + i + 1))


def rectangle(x, z, width, depth, y, color, emission=0):
    face([(x - width/2, y, z - depth/2), (x - width/2, y, z + depth/2),
          (x + width/2, y, z + depth/2), (x + width/2, y, z - depth/2)], color, emission)


def pool(x, y, z, rx, rz, center, edge):
    for i in range(12):
        a, b = (i * math.tau / 12, (i + 1) * math.tau / 12)
        face([(x, y, z), (x + rx*math.cos(a), y, z + rz*math.sin(a)),
              (x + rx*math.cos(b), y, z + rz*math.sin(b))], [center, edge, edge])


def sky():
    # Pitched bands are continuous at the seam. The far bank of low hills is
    # a silhouette, keeping the suburban horizon below a softly glowing sky.
    radius = 1100.0
    def point(angle, height):
        return (-math.cos(angle)*radius, height, -7 + math.sin(angle)*radius)
    def crest(a):
        return 14 + 12*math.sin(3*a+.8) + 5*math.sin(8*a) + 3*math.sin(19*a+1)
    for i in range(144):
        a, b = i*math.tau/144, (i+1)*math.tau/144
        warm = .5 + .5*math.cos(a*3+.7)
        horizon = (round(60+7*warm), round(69+4*warm), 83)
        bands = [(-120, (35, 41, 49)), (8, horizon), (95, (49, 61, 77)),
                 (340, (33, 44, 61)), (1300, (23, 32, 48)), (3600, (21, 29, 43))]
        for (low, c1), (high, c2) in zip(bands, bands[1:]):
            face([point(a,low), point(b,low), point(b,high), point(a,high)], [c1,c1,c2,c2])
        # Pull the ridge forward of the sky before depth compression.
        def ridge(angle, y):
            x, _, z = point(angle, y)
            return (x*.91, y, (z+7)*.91-7)
        face([ridge(a,-32), ridge(b,-32), ridge(b,crest(b)), ridge(a,crest(a))],
             [(48,56,64), (48,56,64), (48,56,66), (48,56,66)])


def distant_town():
    # Residential lights climb the lower slopes in loose groups; the last row
    # of fully modelled homes therefore never terminates at a straight line.
    for cluster in range(82):
        a = rng.uniform(-1.78,1.78)
        radius = rng.uniform(490,810)
        base = -15 + 10*math.sin(4*a+.6) + 5*math.sin(11*a)
        for _ in range(rng.randint(6,19)):
            angle = a+rng.gauss(0,.021)
            x,z = -radius*math.cos(angle), -7+radius*math.sin(angle)
            y = base+rng.uniform(-5,4)
            size = rng.uniform(.36,1.05)
            c = rng.choice(((223,174,116),(209,192,153),(176,190,188),(207,145,90)))
            face([(x,y,z-size),(x,y+.63*size,z-size),(x,y+.63*size,z+size),(x,y,z+size)],
                 shade(c,rng.uniform(.52,.86)),rng.randint(55,100))


def garden(x, z):
    # Small street-facing masonry wall and a pruned tree. The crown has two
    # overlapping lobes so that its edge breaks up the repeated rooflines.
    length = rng.uniform(2.7, 4.1)
    face([(x,ground,z-length), (x,ground,z), (x,ground+.85,z),
          (x,ground+.85,z-length)], (48,49,48))
    rectangle(x,z-length/2,.21,length,ground+.86,(62,63,61))
    for offset, radius, top in [(-1.4,1.4,3.8),(-2.45,1.0,3.2)]:
        tx, tz = x-.75, z+offset
        rim = []
        for i in range(8):
            angle = i*math.tau/8
            r = radius*rng.uniform(.87,1.1)
            rim.append((tx+math.cos(angle)*r, ground+top*.61+rng.uniform(-.2,.2), tz+math.sin(angle)*r))
        for i,p in enumerate(rim):
            q = rim[(i+1)%len(rim)]
            c = shade((37,46,42),rng.uniform(.87,1.12))
            face([p,q,(tx+.15,ground+top,tz)],c)
            face([p,(tx,ground+.6,tz),q],shade(c,.73))


def house(x, z, far, roadside=False):
    # The two roof slopes, separate eaves and the recessed pairs of windows
    # have different values; the forms remain legible without a scene light.
    w, d = rng.uniform(4.1, 8.7), rng.uniform(4.9, 10.2)
    floors = 1 if roadside else rng.choices((1,2,3), (2,12,1))[0]
    height = floors * rng.uniform(2.55, 2.92)
    angle = math.radians(rng.uniform(-16,16) + rng.choice((0,0,0,90)))
    ca, sa = math.cos(angle), math.sin(angle)
    def at(u,y,v):
        return (x + u*ca-v*sa, ground+y, z + u*sa+v*ca)
    def quad(points, color, emission=0):
        face([at(*p) for p in points], color, emission)
    wall = shade(rng.choice([(49,48,45),(67,60,48),(58,60,60),(43,48,54),(72,71,63)]),rng.uniform(.72,1.1))
    roof = shade(rng.choice([(40,46,57),(54,44,43),(33,47,47),(45,49,62),(54,53,49)]),rng.uniform(.68,1.13))
    corners = [(-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2)]
    for side, ((u,v),(u1,v1)) in enumerate(zip(corners, corners[1:]+corners[:1])):
        c = shade(wall,[.84,1,.68,.79][side])
        quad([(u,0,v),(u1,0,v1),(u1,height,v1),(u,height,v)],
             [shade(c,.57),shade(c,.71),c,shade(c,.90)])
        # Three sides face the corridor at different points along its length.
        if side == 3 or (far and side == 2):
            continue
        for floor in range(floors):
            for bay in range(2):
                lit = rng.random() < (.37 if floor else .29)
                if not lit and far:
                    continue
                c = (shade(rng.choice([(240,183,104),(225,201,154),(181,206,210),(243,157,80),(253,222,159)]),
                           rng.uniform(.57,.99)) if lit else (28,32,38))
                mid = .26 + bay*.49+rng.uniform(-.04,.04)
                y = rng.uniform(.83,1.12) + floor*2.58
                half_width = rng.uniform(.065,.14)
                window_height = rng.uniform(.64,1.28)
                panes = ((-half_width,half_width),) if far else ((-half_width,-.009),(.009,half_width))
                for p,q in panes:
                    def window(t,h):
                        return (u+(u1-u)*t+(v1-v)*.0025, h, v+(v1-v)*t-(u1-u)*.0025)
                    gain = rng.choice((40,62,76,92,116)) if lit else 0
                    quad([window(mid+p,y),window(mid+q,y),window(mid+q,y+window_height),window(mid+p,y+window_height)],
                         [shade(c,.67),shade(c,.83),c,shade(c,.88)],gain)
    e, peak = .36, height + rng.uniform(1.0,2.15)
    u,v = w/2+e, d/2+e
    ridge = v * rng.choice((.38,.65,.99))
    l, r = (0,peak,-ridge), (0,peak,ridge)
    # Gabled and hipped hoods alternate through the blocks.
    quad([(-u,height,-v),(-u,height,v),r,l], shade(roof,.82))
    quad([(u,height,-v),l,r,(u,height,v)], shade(roof,1.18))
    quad([(-u,height,-v),l,(u,height,-v)], roof)
    quad([(-u,height,v),(u,height,v),r], shade(roof,.91))
    if not far:
        # Narrow raised seams run from the eaves to the ridge of the metal/tiled roof.
        # End hips remain unlined. At this height the large roofs are seen from above.
        for j in range(1,6):
            t = j/6
            base_z = -v+t*2*v
            ridge_z = -ridge+t*2*ridge
            for sign, intensity in ((-1,.91),(1,1.27)):
                quad([(sign*u,height+.017,base_z),(sign*u,height+.017,base_z+.035),
                      (0,peak+.017,ridge_z+.035),(0,peak+.017,ridge_z)],shade(roof,intensity))
        quad([(-.065,peak+.015,-ridge),(.065,peak+.015,-ridge),
              (.065,peak+.015,ridge),(-.065,peak+.015,ridge)],shade(roof,1.32))
        quad([(u,height,-v),(u,height,v),(u,height-.17,v),(u,height-.17,-v)],(30,32,35))
        # Concrete aprons and the darker garden soil separate the parcels and the access lanes.
        quad([(-w*.55,.016,-d*.55),(w*.82,.016,-d*.55),(w*.82,.016,d*.6),(-w*.55,.016,d*.6)],
             (42,44,43))
        quad([(w*.5,.024,-d*.43),(w*.82,.024,-d*.43),(w*.82,.024,-d*.08),(w*.5,.024,-d*.08)],
             (57,57,54))
        if floors > 1 and rng.random() < .44:
            # A narrow service balcony faces the adjacent lane.
            y = height / floors
            a,b = -d*.40,d*.16
            quad([(w/2,y,a),(w/2+.72,y,a),(w/2+.72,y,b),(w/2,y,b)],(56,57,55))
            quad([(w/2+.72,y-.10,a),(w/2+.72,y+.56,a),(w/2+.72,y+.56,b),(w/2+.72,y-.10,b)],(49,52,52))
            quad([(w/2+.72,y+.77,a),(w/2+.72,y+.82,a),(w/2+.72,y+.82,b),(w/2+.72,y+.77,b)],(75,78,77))
        if rng.random() < .41:
            garden(x+w*.5+1.3,z+d*.5)


def apartment(x,z, floors):
    # Walk-up blocks have a long gallery, an end stair tower and a lift-overrun
    # silhouette. Individual lit bays remain separated by dark balconies.
    w,d = rng.uniform(7.2,9.6),rng.uniform(12,18)
    y = ground+floors*2.8
    front,back = x+w/2,x-w/2
    near,far = z-d/2,z+d/2
    wall = rng.choice(((56,59,58),(65,62,54),(47,53,58)))
    face([(front,ground,near),(front,ground,far),(front,y,far),(front,y,near)],
         [shade(wall,.57),shade(wall,.65),wall,shade(wall,.87)])
    for end in (near,far):
        face([(front,ground,end),(back,ground,end),(back,y,end),(front,y,end)],shade(wall,.76))
    rectangle(x,z,w+.25,d+.25,y,(49,52,55))
    tx,tz=x-1,z+d*.26
    tw,td=w*.44,d*.20
    rectangle(tx,tz,tw,td,y+1.4,(59,61,60))
    for side in (-1,1):
        xx=tx+side*tw*.5
        zz=tz+side*td*.5
        face([(xx,y,tz-td*.5),(xx,y,tz+td*.5),(xx,y+1.4,tz+td*.5),(xx,y+1.4,tz-td*.5)],(44,47,48))
        face([(tx-tw*.5,y,zz),(tx+tw*.5,y,zz),(tx+tw*.5,y+1.4,zz),(tx-tw*.5,y+1.4,zz)],(42,45,46))
    for story in range(floors):
        sill=ground+story*2.8+.75
        for bay in range(5):
            center = z+(bay-2)*d*.19
            lit = rng.random() < .48
            col = rng.choice(((221,168,100),(220,201,148),(178,196,204))) if lit else (30,35,39)
            size = rng.uniform(.46,.78)
            face([(front+.02,sill,center-size),(front+.02,sill,center+size),
                  (front+.02,sill+1.27,center+size),(front+.02,sill+1.27,center-size)],
                 [shade(col,.64),shade(col,.8),col,col],rng.randint(48,108) if lit else 0)
        rectangle(front+.38,z,.82,d-.3,sill-.39,shade(wall,.82))
        face([(front+.8,sill-.44,near+.15),(front+.8,sill-.44,far-.15),
              (front+.8,sill+.04,far-.15),(front+.8,sill+.04,near+.15)],shade(wall,.78))


def street(x, width, zmin, zmax, arterial=False):
    asphalt = (43,44,47) if arterial else (36,37,40)
    base = ground+2.4 if arterial else ground
    for start in range(zmin,zmax,12):
        end = min(start+12,zmax)
        rectangle(x,(start+end)/2,width,end-start,base+.025,asphalt)
        if arterial:
            for edge in (-1,1):
                bx=x+edge*width/2
                face([(bx+edge*3,ground,start),(bx+edge*3,ground,end),
                      (bx,base,end),(bx,base,start)],(40,42,42))
                rectangle(bx-edge*.28,(start+end)/2,.11,end-start,base+.07,(77,76,69))
    step = 31 if arterial else 40
    for z in range(zmin+5,zmax,step):
        px = x + width/2-.6
        height = 7 if arterial else 5.4
        face([(px-.085,base,z),(px+.085,base,z),(px+.07,base+height,z),
              (px-.07,base+height,z)],(37,38,40))
        face([(px,base,z-.085),(px,base,z+.085),(px,base+height,z+.07),
              (px,base+height,z-.07)],(51,49,46))
        px -= .6
        rectangle(px,z,1.25,.36,base+height,(225,152,74))
        face([(px+.22,base+height-.18,z-.29),(px+.22,base+height-.18,z+.29),
              (px+.22,base+height+.13,z+.29),(px+.22,base+height+.13,z-.29)],(255,170,72),215)
        # The player sees the tops of the lamp heads and the warm pool below.
        pool(x,base+.055,z,width*.49,7.1,(139,89,49),asphalt)
        pool(px,base+height+.04,z,.40,.34,(255,207,113),(202,128,55))
    if arterial:
        for z in range(zmin,zmax,10):
            rectangle(x,z,.14,3.2,base+.07,(106,104,92))
    else:
        # Distribution wires sag between concrete poles on the local streets.
        line = (29,32,34)
        px = x + width/2-.6
        for z in range(zmin+5,zmax-step,step):
            for dx in (-.34,.34):
                for i in range(6):
                    def cable(f,side):
                        return (px+dx+side, ground+4.1-.65*4*f*(1-f),z+step*f)
                    a,b = i/6,(i+1)/6
                    face([cable(a,-.018), cable(b,-.018), cable(b,.018), cable(a,.018)],line)


def car(x,z,direction):
    dark = rng.choice([(44,47,51),(48,45,45),(63,62,59)])
    base=ground+2.4
    rectangle(x,z,1.6,3.75,base+1.09,dark)
    rectangle(x,z-.1*direction,1.25,1.9,base+1.23,shade(dark,1.08))
    for left in (-.61,.61):
        for s,col,gain in [(direction,(255,238,186),240),(-direction,(255,69,36),210)]:
            pos=z+s*1.71
            rectangle(x+left,pos,.42,.42,base+1.12,col,gain)
            face([(x+left+.18,base+.73,pos-.24),(x+left+.18,base+.73,pos+.24),
                  (x+left+.18,base+1.12,pos+.24),(x+left+.18,base+1.12,pos-.24)],col,gain)
    # Headlight spill reaches ahead even when the car is seen almost broadside.
    face([(x-.65,base+.09,z+direction*1.8),(x+.65,base+.09,z+direction*1.8),
          (x+1.15,base+.09,z+direction*6.3),(x-1.15,base+.09,z+direction*6.3)],
         [(138,131,99),(138,131,99),(49,50,50),(49,50,50)])


def neighbourhood():
    global traffic, in_town
    in_town = True
    for u in range(-880,0,44):
        for v in range(-990,990,66):
            rectangle(u+22,v+33,44,66,ground,(30,34,35))
    street(-22,3.9,-175,175)
    street(-49,3.9,-159,175)
    street(-91,9,-510,510,True)
    for row, depth in enumerate((13,32,43,61,74,110,130,155,185,224,280,350)):
        reach = (145 if depth < 90 else min(450,depth*2))
        z = -reach + rng.uniform(1,8)
        while z < reach:
            # Leave occasional transverse streets and breaks in the roofline.
            offset = 1.8*math.sin(z*.08+row)+rng.uniform(-2,2)
            if depth >= 108 and rng.random() < .17:
                apartment(-depth+offset,z,rng.choices((2,3,4,5),(2,7,5,1))[0])
                z += 9
            elif depth in (32,61) and rng.random() < .075:
                apartment(-depth+offset,z,rng.choice((2,3)))
                z += 9
            elif abs((z + 26 + row*1.5) % 72 - 36) > 4 and rng.random() > .09:
                house(-depth+offset,z,depth>100,depth==74)
            z += rng.uniform(10.2,16.7)
    distant_town()
    for direction in (-1,1):
        for i in range(13):
            phase = (i+rng.uniform(.12,.84))/13
            traffic = (direction*rng.uniform(2.7,4.3),phase)
            car(-91+direction*2.2, -7+direction*(phase-.5)*960, direction)
    traffic = (0,0)


if __name__ == "__main__":
    sky()
    neighbourhood()
    out = sys.stdout.buffer
    out.write(struct.pack("<II",len(vertices),len(indices)))
    out.write(b"".join(vertices))
    out.write(struct.pack(f"<{len(indices)}I",*indices))
