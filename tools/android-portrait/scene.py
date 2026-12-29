"""Szene der Androidin für Blender (Modul bpy); siehe README.md."""
import os, sys, bpy
RESOURCES = bpy.utils.resource_path('LOCAL')
sys.path.append(os.path.join(RESOURCES, 'python/lib/python%d.%d/site-packages' % sys.version_info[:2]))
import bpy, bmesh, sys, math, random, argparse, numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
sys.path.insert(0,os.getcwd()); import headmesh as h
ap=argparse.ArgumentParser(); ap.add_argument('--layer',default='all'); ap.add_argument('--out',default='look'); ap.add_argument('--w',type=int,default=960); ap.add_argument('--h',type=int,default=540)
ap.add_argument('--spp',type=int,default=24); ap.add_argument('--angle',type=float,default=34); ap.add_argument('--lens',type=float,default=61); ap.add_argument('--crop',default=''); ap.add_argument('--close',type=float,default=.10); ap.add_argument('--hair',type=int,default=26000); ap.add_argument('--roll',type=float,default=7)
ap.add_argument('--ax',type=float,default=-.42); ap.add_argument('--az',type=float,default=6.5); ap.add_argument('--cz',type=float,default=6.45); ap.add_argument('--sx',type=float,default=0); ap.add_argument('--sy',type=float,default=0); A=ap.parse_args(); random.seed(4); np.random.seed(4)
bpy.ops.wm.read_factory_settings(use_empty=True); S=bpy.context.scene; S.render.engine='CYCLES'; S.cycles.shading_system=True
col=S.collection
def link(name,me): o=bpy.data.objects.new(name,me); col.objects.link(o); return o
layers=A.layer.split(',')
def on(name): return 'all' in layers or name in layers

# ---------- Materialien ----------
def mat(name,base,metal=0,rough=.4,coat=0,coatrough=.05,emit=None,strength=0,sss=0,trans=0,aniso=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; I=b.inputs
    I['Base Color'].default_value=(*base,1); I['Metallic'].default_value=metal; I['Roughness'].default_value=rough; I['Coat Weight'].default_value=coat; I['Coat Roughness'].default_value=coatrough
    I['Transmission Weight'].default_value=trans; I['Anisotropic'].default_value=aniso
    if emit: I['Emission Color'].default_value=(*emit,1); I['Emission Strength'].default_value=strength
    if sss: I['Subsurface Weight'].default_value=sss; I['Subsurface Radius'].default_value=(1,.35,.2); I['Subsurface Scale'].default_value=.06
    return m
def osl(m,file):
    t=bpy.data.texts.new(file); t.write(open(file).read()); n=m.node_tree.nodes.new('ShaderNodeScript'); n.script=t; return n
CLOSE=A.close
OE=0 if CLOSE>.5 else 1
v,f=h.build({'eyes/l-eye-height2-incr':.45*OE,'eyes/r-eye-height2-incr':.45*OE,'eyes/l-eye-scale-incr':.35*OE,'eyes/r-eye-scale-incr':.35*OE,'eyes/l-eye-corner2-up':.25,'eyes/r-eye-corner2-up':.25,'cheek/l-cheek-bones-incr':.3,'cheek/r-cheek-bones-incr':.3,'mouth/mouth-scale-horiz-incr':.10,'mouth/mouth-lowerlip-volume-incr':.3,'mouth/mouth-upperlip-volume-incr':.3,'chin/chin-width-decr':.3,'chin/chin-prominent-incr':.25,'chin/chin-height-incr':.12,'nose/nose-scale-horiz-decr':.2,'expression/units/caucasian/mouth-corner-puller':.12},CLOSE)
to=lambda p:(p[0],-p[2],p[1])
V=np.array([to(p) for p in v])
eyec={s:V[sorted({i for q in f[f'helper-{s}-eye'] for i in q})].mean(0) for s in 'lr'}
rim=[]
for s in 'lr':
    for k in ('1' if CLOSE>.5 else '12'):
        L=V[sorted({i for q in f[f'helper-{s}-eyelashes-{k}'] for i in q})]; d=np.linalg.norm(L-eyec[s],axis=1); R=L[d<np.percentile(d,40)]; ax=R[:,0]; g=np.linspace(ax.min(),ax.max(),160); rim.append(np.c_[g,np.polyval(np.polyfit(ax,R[:,1],4),g),np.polyval(np.polyfit(ax,R[:,2],4),g)])
rim=np.concatenate(rim)
def subdivided(zmin):
    quads=[q for q in f['body'] if all(V[i][2]>zmin and abs(V[i][0])<2.6 for i in q)]
    ids=sorted({i for a in quads for i in a}); mp={i:n for n,i in enumerate(ids)}; m=bpy.data.meshes.new('b'); m.from_pydata([tuple(V[i]) for i in ids],[],[[mp[i] for i in a] for a in quads]); o=link('b',m); md=o.modifiers.new('s','SUBSURF'); md.levels=md.render_levels=3
    e=bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    P=np.empty(len(e.vertices)*3,'f'); e.vertices.foreach_get('co',P); Q=np.empty(len(e.loops),'i'); e.loops.foreach_get('vertex_index',Q); return P.reshape(-1,3).astype(float),Q.reshape(-1,4)
P,Q=subdivided(4.2)
def smooth(points,num=24):
    pts=np.array(points,float); out=[]
    for n in range(len(pts)):
        a,b,c,d=pts[n-1],pts[n],pts[(n+1)%len(pts)],pts[(n+2)%len(pts)]
        for t in np.linspace(0,1,num,endpoint=False): out.append(.5*((2*b)+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    return np.array(out)
import cv2
def signed(poly,yz):
    c=(poly*1000).astype(np.float32).reshape(-1,1,2); return np.array([cv2.pointPolygonTest(c,(float(a),float(b)),True)/1000 for a,b in yz*1000])
OPEN=smooth([(-.52,7.33),(-.73,7.12),(-.775,6.86),(-.76,6.62),(-.97,6.40),(-1.03,6.30),(-.86,6.27),(-.62,6.20),(-.30,6.22),(.05,6.30),(.20,6.60),(.16,7.0),(-.10,7.30)])
def clip(P,Q,F):
    keep=F>0; k=keep[Q]; full=k.all(1); part=k.any(1)&~full; pts=[*P]; faces=[tuple(q) for q in Q[full]]; cache={}
    def cross(a,b):
        key=(min(a,b),max(a,b))
        if key not in cache: t=F[a]/(F[a]-F[b]); cache[key]=len(pts); pts.append(P[a]+(P[b]-P[a])*t)
        return cache[key]
    for q in Q[part]:
        res=[]
        for n in range(4):
            a,b=int(q[n]),int(q[(n+1)%4])
            if keep[a]: res.append(a)
            if keep[a]!=keep[b]: res.append(cross(a,b))
        if len(res)>2: faces.append(tuple(res))
    pts=np.array(pts); used=np.unique(np.concatenate([np.array(x) for x in faces])); mp=np.full(len(pts),-1); mp[used]=np.arange(len(used)); return pts[used],[tuple(int(mp[i]) for i in x) for x in faces]
ja=P[:,2]-(5.95+(P[:,1]+.86)*.42); jb=-(P[:,1]+.84); hh=np.clip(.5+.5*(ja-jb)/.12,0,1); jaw=jb*(1-hh)+ja*hh+.12*hh*(1-hh); side=np.full(len(P),9.); near=(np.abs(P[:,0])>.33)&(P[:,2]>6)&(P[:,2]<7.6); side[near]=-signed(OPEN,P[near][:,1:3])
Fh=np.minimum(jaw,side); Fh[P[:,2]<5.5]=-1
collar=5.02+.05*np.cos(np.arctan2(P[:,0],-(P[:,1]+.25)))-P[:,2]; Fs=np.where(P[:,2]<5.6,collar,-1)
def solid(name,data,material,thick=.034):
    pts,faces=data; m=bpy.data.meshes.new(name); m.from_pydata([tuple(p) for p in pts],[],faces); m.shade_smooth(); o=link(name,m); m.materials.append(material)
    dr=np.full(len(pts),9.); s=(pts[:,1]<-.9)&(pts[:,2]>6.6)&(pts[:,2]<7.1)
    if s.any(): dr[s]=[np.linalg.norm(rim-p,axis=1).min() for p in pts[s]]
    a=m.attributes.new('rim','FLOAT','POINT'); a.data.foreach_set('value',dr.astype('f'))
    if thick: md=o.modifiers.new('t','SOLIDIFY'); md.thickness=thick; md.offset=-1; md.use_even_offset=False; md.use_rim=True
    return o
m=mat('shell',(.78,.79,.80),rough=.13,coat=1,coatrough=.03,sss=.08); nt=m.node_tree; N=nt.nodes; L=nt.links; B=N['Principled BSDF']; o=osl(m,'shell.osl'); O=o.outputs
tc=N.new('ShaderNodeNewGeometry'); L.new(tc.outputs['Position'],o.inputs['P0'])
def mix(fac,a,b,kind='RGBA'):
    n=N.new('ShaderNodeMix'); n.data_type=kind; i=[x for x in n.inputs if x.enabled]; 
    L.new(fac,i[0])
    for sock,val in ((i[1],a),(i[2],b)):
        if hasattr(val,'links') : L.new(val,sock)
        else: sock.default_value=val
    return [x for x in n.outputs if x.enabled][0]
def attr(n): a=N.new('ShaderNodeAttribute'); a.attribute_name=n; return a.outputs['Fac']
def ramp(src,a,b,lo=0,hi=1):
    r=N.new('ShaderNodeMapRange'); r.interpolation_type='SMOOTHSTEP'; L.new(src,r.inputs[0]); r.inputs[1].default_value=a; r.inputs[2].default_value=b; r.inputs[3].default_value=lo; r.inputs[4].default_value=hi; return r.outputs[0]
lin=ramp(attr('rim'),.009,.016,0 if CLOSE>.5 else 1,0)
c=mix(O['Screw'],(.78,.79,.80,1),(.25,.25,.27,1)); c=mix(O['Seam'],c,(.012,.012,.014,1)); c=mix(lin,c,(.012,.012,.014,1)); c=mix(O['Inner'],c,(.01,.01,.012,1)); L.new(c,B.inputs['Base Color'])
L.new(mix(O['Inner'],.13,.8,'FLOAT'),B.inputs['Roughness']); L.new(mix(O['Inner'],1.0,0.0,'FLOAT'),B.inputs['Coat Weight'])
bev=N.new('ShaderNodeBevel'); bev.samples=4; bev.inputs['Radius'].default_value=.010
bump=N.new('ShaderNodeBump'); bump.inputs['Distance'].default_value=.010; L.new(O['Height'],bump.inputs['Height']); L.new(bev.outputs[0],bump.inputs['Normal']); L.new(bump.outputs[0],B.inputs['Normal']); L.new(bump.outputs[0],B.inputs['Coat Normal'])
B.inputs['Emission Color'].default_value=(1,1,1,1) if not on('all') else (.15,.75,1,1)
mul=N.new('ShaderNodeMath'); mul.operation='MULTIPLY'; L.new(O['Led'],mul.inputs[0]); mul.inputs[1].default_value=9 if on('face') else 0; L.new(mul.outputs[0],B.inputs['Emission Strength'])
body=solid('head',clip(P,Q,Fh),m); solid('shoulders',clip(P,Q,Fs),m)
# dunkler Innenkern
core=mat('core',(.03,.032,.036),metal=.7,rough=.38); fc=np.where((P[:,2]>6.2)&(P[:,1]>-.86+.9*np.maximum(0,P[:,2]-7.0)),1.,-1.); co=solid('core',clip(P,Q,fc),core,0); dm=co.modifiers.new('d','DISPLACE'); dm.strength=-.115; dm.mid_level=0
# Augen
for s in 'lr':
    q=f[f'helper-{s}-eye']; c0=eyec[s]; r=np.linalg.norm(V[sorted({i for a in q for i in a})]-c0,axis=1).max()
    bpy.ops.mesh.primitive_uv_sphere_add(segments=96,ring_count=64,radius=r*(.985 if CLOSE<.5 else .93),location=c0); e=bpy.context.object; e.data.shade_smooth()
    m=mat('eye'+s,(1,1,1),rough=.25,coat=1,coatrough=.0)
    if CLOSE>.5: e.data.materials.append(mat('lid',(.012,.012,.014),rough=.7)); continue
    n=osl(m,'eye.osl'); nt=m.node_tree; n.inputs['Center'].default_value=c0; n.inputs['Gaze'].default_value=(.34,-1,.0)
    g=nt.nodes.new('ShaderNodeNewGeometry'); nt.links.new(g.outputs['Position'],n.inputs['P0']); b=nt.nodes['Principled BSDF']; nt.links.new(n.outputs['Col'],b.inputs['Base Color'])
    b.inputs['Emission Color'].default_value=(.2,.85,1,1) if on('all') else (1,1,1,1)
    mu=nt.nodes.new('ShaderNodeMath'); mu.operation='MULTIPLY'; nt.links.new(n.outputs['Glow'],mu.inputs[0]); mu.inputs[1].default_value=1.1 if on('eyes') else 0; nt.links.new(mu.outputs[0],b.inputs['Emission Strength']); e.data.materials.append(m)

# ---------- Kopfhörer ----------
white=mat('phones',(.028,.029,.034),metal=.3,rough=.30,coat=.5,coatrough=.12); chrome=mat('chrome',(.75,.76,.8),metal=1,rough=.12); dark=mat('dark',(.012,.012,.016),rough=.3,coat=.8); leather=mat('leather',(.018,.016,.02),rough=.55)
gold=mat('gold',(.95,.55,.38),metal=1,rough=.2)
def lathe(name,profile,material,M,steps=128):
    bm=bmesh.new(); vs=[bm.verts.new((r,0,z)) for r,z in profile]; es=[bm.edges.new((a,b)) for a,b in zip(vs,vs[1:])]
    bmesh.ops.spin(bm,geom=vs+es,cent=(0,0,0),axis=(0,0,1),angle=2*math.pi,steps=steps,use_merge=True); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5); bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    me=bpy.data.meshes.new(name); bm.to_mesh(me); me.shade_smooth(); o=link(name,me); me.materials.append(material); o.matrix_world=M
    b=o.modifiers.new('e','EDGE_SPLIT'); b.split_angle=math.radians(50); return o
def circle(cr,cz,r,a0,a1,n=14): return [(cr+r*math.cos(a0+(a1-a0)*k/n),cz+r*math.sin(a0+(a1-a0)*k/n)) for k in range(n+1)]
ledm=mat('cupled',(.1,.1,.1),emit=(.1,.75,1) if on('all') else (1,1,1),strength=11 if on('cup') else 0)
led2=mat('cupled2',(.1,.1,.1),emit=(1,.12,.45) if on('all') else (1,1,1),strength=8 if on('cup') else 0)
CY,CZ=-.24,6.76
for sg in (1,-1):
    M=Matrix.Translation((sg*.80,CY,CZ))@Matrix.Rotation(sg*math.radians(4),4,'Y')@Matrix.Rotation(math.radians(-8 if sg>0 else 8)*1,4,'Z')@Matrix.Rotation(sg*math.pi/2,4,'Y')@Matrix.Diagonal((1.12,1,1,1))
    lathe('cushion',circle(.335,.02,.105,-math.pi,math.pi,32),leather,M)
    lathe('ring',[(.30,.09),(.415,.09),(.43,.10),(.435,.12),(.43,.14),(.40,.15)],gold,M)
    lathe('shell',[(.38,.14),(.425,.15)]+circle(.36,.21,.065,-.6,math.pi/2,14)+[(.315,.272),(.310,.262)],white,M)
    lathe('plate',[(.312,.262),(.29,.262)],dark,M); lathe('disc',[(.225,.262),(.215,.272),(.12,.285),(.115,.292),(.0001,.296)],dark,M); lathe('trim',[(.232,.258),(.228,.272),(.222,.272),(.218,.258)],chrome,M)
    lathe('cuplight2',[(.108,.2895),(.112,.291),(.116,.2895)],led2,M)
    # Segmentring
    bm=bmesh.new(); cnt=48
    for k in range(cnt):
        a0=2*math.pi*(k+.16)/cnt; a1=2*math.pi*(k+.84)/cnt; vs=[bm.verts.new((r*math.cos(a),r*math.sin(a),.268)) for r,a in ((.238,a0),(.284,a0),(.284,(a0+a1)/2),(.284,a1),(.238,a1))]; bm.faces.new(vs)
    me=bpy.data.meshes.new('seg'); bm.to_mesh(me); me.materials.append(ledm); link('seg',me).matrix_world=M
def tube(name,pts,bev,material,flat=1):
    cu=bpy.data.curves.new(name,'CURVE'); cu.dimensions='3D'; sp=cu.splines.new('NURBS'); sp.points.add(len(pts)-1); sp.use_endpoint_u=True; sp.order_u=4
    for p,q in zip(sp.points,pts): p.co=(*q,1)
    sp.resolution_u=12; cu.bevel_depth=bev; cu.bevel_resolution=8; cu.use_fill_caps=True; o=link(name,cu); cu.materials.append(material); return o
def arch(rx,top,y,a0,a1,n=30): return [(rx*math.sin(a),y,6.95+(top-6.95)*math.cos(a)) for a in np.linspace(math.radians(a0),math.radians(a1),n)]
def band(name,rx,top,width,thick,a0,a1,material,y=CY+.02):
    pts=arch(rx,top,y,a0,a1,60); bm=bmesh.new(); rows=[]
    for n,p in enumerate(pts):
        a=math.radians(a0+(a1-a0)*n/59); no=Vector((math.sin(a),0,math.cos(a))); wd=width*(1-.35*abs(n/29.5-1)**2); row=[]
        for t in np.linspace(0,2*math.pi,24,endpoint=False):
            cx=math.copysign(abs(math.cos(t))**.5,math.cos(t))*wd; cz=math.copysign(abs(math.sin(t))**.7,math.sin(t))*thick; row.append(bm.verts.new(Vector(p)+Vector((0,cx,0))+no*cz))
        rows.append(row)
    for r0,r1 in zip(rows,rows[1:]):
        for k in range(24): bm.faces.new((r0[k],r0[(k+1)%24],r1[(k+1)%24],r1[k]))
    bm.faces.new(rows[0]); bm.faces.new(rows[-1]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); me=bpy.data.meshes.new(name); bm.to_mesh(me); me.shade_smooth(); me.materials.append(material); return link(name,me)
band('band',.985,8.13,.135,.035,-72,72,white); band('pad',.93,8.07,.11,.035,-60,60,leather); band('bandled',.987,8.133,.012,.036,-66,66,mat('bl',(.1,.1,.1),emit=(.1,.75,1) if on('all') else (1,1,1),strength=5 if on('cup') else 0))
for sg in (1,-1):
    a=math.radians(70); top=Vector((sg*.985*math.sin(a),CY+.02,6.95+1.18*math.cos(a)))
    tube('arm',[top,top+Vector((sg*.05,0,-.12)),(sg*1.03,CY,7.12),(sg*1.02,CY,6.98)],.032,chrome); tube('sleeve',[top+Vector((-sg*.03,0,.08)),top,top+Vector((sg*.03,0,-.07))],.058,gold)

# ---------- Technik ----------
steel=mat('steel',(.42,.43,.45),metal=1,rough=.28); black=mat('blackpart',(.014,.014,.016),rough=.42,coat=.3); rubber=mat('rubber',(.010,.010,.011),rough=.5); copper=mat('copper',(.75,.35,.18),metal=1,rough=.3); board=mat('board',(.012,.06,.035),rough=.4,coat=.4); red=mat('red',(.30,.01,.012),rough=.4); grey=mat('greyc',(.35,.35,.37),rough=.45)
glow={}
for name,c in (('low',(1,.12,.45)),('mid',(.5,.2,1)),('high',(.1,.75,1))): glow[name]=mat(name,(.1,.1,.1),emit=c if on('all') else (1,1,1),strength=6 if on(name) else 0)
def rod(a,b,r,material,steps=24):
    a,b=Vector(a),Vector(b); d=b-a; M=Matrix.Translation(a)@d.to_track_quat('Z','Y').to_matrix().to_4x4(); l=d.length; e=min(r*.18,l*.2); return lathe('rod',[(.0001,0),(r-e,0),(r,e),(r,l-e),(r-e,l),(.0001,l)],material,M,steps)
def axis(t): return Vector((0,-.30-.12*t-.10*t*t,4.95+1.42*t))
def box(c,s3,material,rot=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=c,rotation=(0,0,rot)); o=bpy.context.object; o.scale=s3; o.data.materials.append(material); return o
titan=mat('titan',(.50,.50,.52),metal=1,rough=.24,aniso=.4); rnd=random.Random(11)
def hose(p0,p3,bulge,r,material,ribs=0):
    p0,p3=Vector(p0),Vector(p3); num=ribs*4 if ribs else 40; cu=bpy.data.curves.new('hose','CURVE'); cu.dimensions='3D'; sp=cu.splines.new('POLY'); sp.points.add(num); sp.use_smooth=True
    for n,p in enumerate(sp.points):
        t=n/num; p.co=(*(p0.lerp(p3,t)+bulge*math.sin(math.pi*t)),1); p.radius=(1.0,1.0,.80,.80)[n%4] if ribs else 1
    cu.bevel_depth=r; cu.bevel_resolution=6; cu.use_fill_caps=True; o=link('hose',cu); cu.materials.append(material); return o
NV=9
for n in range(NV):                                       # Wirbelsäule aus Titan
    t=(n+.15)/NV; a=axis(t); d=(axis(t+.02)-axis(t-.02)).normalized(); M=Matrix.Translation(a)@d.to_track_quat('Z','Y').to_matrix().to_4x4(); hgt=.108; w=.185-.035*t
    lathe('wirbel',[(.0001,0),(w-.012,0),(w,.010),(w,.022),(w*.80,.040),(w*.76,.054),(w*.80,.068),(w,.086),(w,.098),(w-.012,hgt),(.0001,hgt)],titan,M,64)
    lathe('scheibe',[(.0001,hgt),(w*.88,hgt),(w*.90,hgt+.012),(w*.90,hgt+.034),(w*.88,hgt+.046),(.0001,hgt+.046)],black,M,48)
    lathe('leuchtring',[(w*.895,hgt+.014),(w*.925,hgt+.018),(w*.925,hgt+.028),(w*.895,hgt+.032)],glow['low' if n<3 else 'mid' if n<6 else 'high'],M,64)
    c=a+d*.054; fr=Vector((0,-1,0)); fr=(fr-d*fr.dot(d)).normalized()
    box(c+fr*w*.80,(.085,.05,.060),steel); 
    for sg in (1,-1):
        rod(c+fr*(w*.80+.02)+Vector((sg*.026,0,0)),c+fr*(w*.80+.032)+Vector((sg*.026,0,0)),.010,black,16)
        tip=c+Vector((sg*(w+.115),.05,-.035)); rod(c+Vector((sg*w*.6,0,0)),tip,.026,titan); rod(tip-d*.028,tip+d*.028,.036,chrome,24)
def hull(t,an,r): a=axis(t); return Vector((a.x+r*math.sin(an),a.y-r*math.cos(an),a.z))
for sg in (1,-1):
    hose(axis(0)+Vector((sg*.30,.05,0)),axis(.96)+Vector((sg*.265,.05,0)),Vector((0,.045,0)),.013,chrome)     # Zugstange durch die Querfortsätze
    for (x0,y0,x1,y1,r) in ((.40,-.66,.26,-.80,.036),(.47,-.22,.40,-.42,.042)):                      # Kolben
        a=Vector((sg*x0,y0,5.05)); b=Vector((sg*x1,y1,6.16)); mid=a.lerp(b,.50); rod(a,mid,r*1.45,titan,40); rod(mid-(b-a)*.02,mid+(b-a)*.03,r*1.7,steel,40); rod(mid,b,r*.75,chrome,32)
        for q in (.08,.40): rod(a.lerp(b,q),a.lerp(b,q+.025),r*1.6,black,40)
        rod(b-Vector((sg*.06,0,0)),b+Vector((sg*.06,0,0)),r*1.5,steel)
    ms=(chrome,titan,copper,titan,chrome)
    for n,mt in enumerate(ms):                             # parallele Metallleitungen
        an=sg*(.78+.115*n); hose(hull(0,an,.44),hull(.92,an*1.02,.33),Vector((sg*.02,-.02,0)),(.013,.017,.013,.017,.013)[n],mt)
    for t in (.30,.62): box(hull(t,sg*1.01,.44-.10*t),(.235,.034,.05),black,sg*1.01)
    for n in range(2): hose(hull(0,sg*(1.95+.35*n),.46),hull(.95,sg*(1.9+.33*n),.36),Vector((sg*.05,.03,0)),.036,titan if n==0 else steel,34)
    for n in range(3): hose((sg*(.50-.05*n),-.02+.09*n,6.36),(sg*(.60+.08*n),.02+.12*n,5.0),Vector((sg*(.14+.03*n),.04,0)),.014,rubber if n!=1 else chrome)
# Abschluss oben und unten
M=Matrix.Translation((0,-.46,6.12))@Matrix.Rotation(math.radians(22),4,'X')@Matrix.Diagonal((1.0,.92,1,1)); lathe('platte',[(.0001,-.02),(.40,-.02),(.42,0),(.42,.03),(.0001,.03)],black,M,96)
M=Matrix.Translation((0,-.24,5.02))@Matrix.Rotation(math.radians(6),4,'X'); lathe('kragen',[(.0001,-.03),(.56,-.03),(.60,0),(.60,.03),(.575,.045),(.55,.03),(.53,0),(.0001,0)],titan,M,128)
box((0,-1.06,6.22),(.62,.05,.34),core)
# Seitliche Öffnung: Zylinder, Bausteine und Leitungen auf dem Innenkern
bv=BVHTree.FromObject(co,bpy.context.evaluated_depsgraph_get())
def on_core(sg,y,z):
    hit=bv.ray_cast(Vector((sg*3,y,z)),Vector((-sg,0,0))); return hit[0] if hit[0] else Vector((sg*.5,y,z))
for sg in (1,-1):
    inside=[]
    for n in range(4000):
        y,z=rnd.uniform(-1.02,.2),rnd.uniform(6.2,7.32)
        if len(inside)<95 and signed(OPEN,np.array([[y,z]]))[0]>.02 and all((y-a)**2+(z-b)**2>.052**2 for a,b in inside): inside.append((y,z))
    for (y,z) in inside:
        p=on_core(sg,y,z); hgt=rnd.uniform(.02,.085); r=rnd.uniform(.014,.040); kind=rnd.random(); mt=rnd.choice((steel,steel,black,black,chrome,copper)); X=Vector((sg,0,0))
        if kind<.6: rod(p-X*.02,p+X*hgt,r,mt,20); rod(p+X*hgt,p+X*(hgt+.012),r*.5,rnd.choice((black,steel)),16)
        elif kind<.85: box(p+X*hgt*.4,(hgt,rnd.uniform(.03,.07),rnd.uniform(.02,.06)),mt)
        else: rod(p+X*.03+Vector((0,-.05,-.03)),p+X*.03+Vector((0,.05,.03)),.014,chrome,16)
    for n in range(16):
        a,b=rnd.sample(inside,2)
        if (a[0]-b[0])**2+(a[1]-b[1])**2>.45**2: continue
        A0,B0=on_core(sg,*a),on_core(sg,*b); C0=on_core(sg,(a[0]+b[0])/2,(a[1]+b[1])/2)+Vector((sg*.10,0,0)); tube('wire',[A0,A0.lerp(C0,.6)+Vector((sg*.05,0,0)),C0,B0.lerp(C0,.6)+Vector((sg*.05,0,0)),B0],rnd.choice((.007,.010,.014)),rnd.choice((rubber,rubber,red,grey,glow['low'],glow['mid'],glow['high'])))
if on('inner'):
    for p in ((.60,-.80,6.55),(.55,-.62,7.15),(.35,-.6,6.2),(-.60,-.80,6.55),(0,-.75,5.75),(.42,-.15,5.6),(-.42,-.3,5.6)):
        l=bpy.data.lights.new('in','POINT'); l.energy=2.2; l.shadow_soft_size=.03; l.color=(1,.25,.12) if on('all') else (1,1,1); link('in',l).location=p
# ---------- Licht ----------
tgt=link('tgt',None); tgt.location=(0,-.9,6.75)
def area(name,p,e,sx,c=(1,1,1),target=tgt):
    if not on(name): return
    l=bpy.data.lights.new(name,'AREA'); l.shape='RECTANGLE'; l.size=sx[0]; l.size_y=sx[1]; l.energy=e; l.color=c if on('all') else (1,1,1); o=link(name,l); o.location=p; k=o.constraints.new('TRACK_TO'); k.target=target; k.track_axis='TRACK_NEGATIVE_Z'; k.up_axis='UP_Y'; o.visible_camera=False
area('key',(-3.4,-5.6,9.8),380,(1.8,3.4),(1,.95,.90)); area('key',(3.6,-8.6,7.6),7,(.5,.5)); area('key',(7,-6,6.0),40,(4,4),(.75,.85,1))
area('rimleft',(-5.3,-2.6,7.4),520,(1.0,5),(1,.15,.5)); area('rimright',(.4,6.2,8.4),620,(1.0,5),(.12,.65,1))
W=bpy.data.worlds.new('w'); S.world=W; W.use_nodes=True; nw=W.node_tree; bg=nw.nodes['Background']; bg.inputs[1].default_value=.09 if on('key') else 0
if on('key'):
    ev=nw.nodes.new('ShaderNodeTexEnvironment'); ev.image=bpy.data.images.load(os.path.join(RESOURCES,'datafiles/studiolights/world/interior.exr')); nw.links.new(ev.outputs[0],bg.inputs[0])
cam=bpy.data.cameras.new('c'); cam.lens=A.lens; cam.shift_x=A.sx; cam.shift_y=A.sy; co=link('cam',cam); S.camera=co; an=math.radians(A.angle); co.location=(9.5*math.sin(an),-.6-9.5*math.cos(an),A.cz); aim=link('aim',None); aim.location=(A.ax,-.45,A.az); k=co.constraints.new('TRACK_TO'); k.target=aim; k.track_axis='TRACK_NEGATIVE_Z'; k.up_axis='UP_Y'
bpy.context.view_layer.update(); mw=co.matrix_world.copy(); co.constraints.clear(); co.matrix_world=mw@Matrix.Rotation(math.radians(A.roll),4,'Z')
cam.dof.use_dof=True; cam.dof.focus_distance=8.55; cam.dof.aperture_fstop=1.2
R=S.render; R.resolution_x=A.w; R.resolution_y=A.h; R.film_transparent=True; R.image_settings.file_format='PNG' if on('all') else 'OPEN_EXR'; R.image_settings.color_depth='16'; R.image_settings.color_mode='RGBA'; S.view_settings.view_transform='AgX' if on('all') else 'Raw'; S.view_settings.look='AgX - Medium High Contrast' if on('all') else 'None'; S.view_settings.exposure=.35 if on('all') else 0
if A.crop: x0,x1,y0,y1=map(float,A.crop.split(',')); R.use_border=True; R.use_crop_to_border=True; R.border_min_x,R.border_max_x,R.border_min_y,R.border_max_y=x0,x1,y0,y1
C=S.cycles; C.samples=A.spp; C.use_adaptive_sampling=True; C.adaptive_threshold=.02; C.use_denoising=True; C.denoiser='OPENIMAGEDENOISE'; C.max_bounces=5; C.sample_clamp_indirect=4; C.caustics_reflective=False; C.caustics_refractive=False
R.filepath=os.path.abspath(A.out); bpy.ops.render.render(write_still=True)
