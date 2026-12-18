"""Rebuild the quay porter, seated passenger, cake trolley and detective's case.

Run Blender in background mode with --python Tools/Arrival/cast.py.
Layout uses metres. In this file depth is positive towards the face/front;
Blender -Y points forward and imports as Unity +Z.
"""
import math
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ArtSource/Arrival"
EXPORT = ROOT / "Assets/Resources/Arrival"
TAU = math.tau
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
bpy.context.preferences.filepaths.save_version = 0

# Pigments are display-space swatches; the FBX stores the same sRGB values.
def rgb(value):
    value = value.lstrip('#')
    return tuple(int(value[k:k+2], 16)/255.0 for k in (0,2,4)) + (1.0,)

def pt(x, depth, h):
    return Vector((x, -depth, h))

def select(obj):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

paint = bpy.data.materials.new("Station paint • vertex palette")
paint.use_nodes = True
color_node = paint.node_tree.nodes.new('ShaderNodeVertexColor')
color_node.layer_name = 'Paint'
paint.node_tree.links.new(color_node.outputs['Color'], paint.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
paint.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .82

def collection(name):
    group = bpy.data.collections.new(name)
    scene.collection.children.link(group)
    return group

def prepare(obj, name, tint, smooth=False):
    obj.name = name
    for col in list(obj.users_collection): col.objects.unlink(obj)
    active.objects.link(obj)
    obj.data.name = name
    obj.data.materials.clear()
    obj.data.materials.append(paint)
    layer = obj.data.color_attributes.new(name='Paint', type='BYTE_COLOR', domain='CORNER')
    rgba = rgb(tint) if isinstance(tint,str) else None
    for face in obj.data.polygons:
        face.use_smooth = smooth
        if rgba is None:
            centre = obj.matrix_world @ face.center
            col = rgb(tint(centre.x, -centre.y, centre.z, face.index))
        else: col = rgba
        for li in face.loop_indices: layer.data[li].color_srgb = col
    return obj

def mesh(name, verts, faces, tint, smooth=False):
    data = bpy.data.meshes.new(name)
    data.from_pydata([pt(*p) for p in verts], [], faces)
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(data)
    bm.free()
    data.update()
    obj = bpy.data.objects.new(name, data)
    return prepare(obj,name,tint,smooth)

def ring(name, x, d, sections, tint, sides=16, smooth=False):
    # Sections are height, half-width, half-depth and optional lateral/depth shifts.
    verts = []
    for z, rx, rd, *shift in sections:
        dx, dd = shift if shift else (0,0)
        for i in range(sides):
            a=TAU*i/sides
            verts.append((x+dx+rx*math.sin(a),d+dd+rd*math.cos(a),z))
    faces = [tuple(reversed(range(sides)))]
    for k in range(len(sections)-1):
        for i in range(sides):
            j=(i+1)%sides
            f=k*sides
            faces.append((f+i,f+j,f+sides+j,f+sides+i))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    return mesh(name,verts,faces,tint,smooth)

def ball(name, pos, radii, tint, smooth=True, seg=12, rows=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg,ring_count=rows,location=pt(*pos))
    o=bpy.context.object
    o.scale=radii
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    return prepare(o,name,tint,smooth)

def block(name, pos, dims, tint, edge=.006):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pt(*pos))
    o=bpy.context.object
    o.dimensions=dims
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if edge:
        b=o.modifiers.new("Planed edges",'BEVEL')
        b.width=edge
        b.segments=1
        bpy.ops.object.modifier_apply(modifier=b.name)
    return prepare(o,name,tint)

def tube(name, path, radii, tint, sides=7, smooth=False):
    """Tapered sweep on an arbitrary path, parallel-transported round corners."""
    p=[pt(*v) for v in path]
    verts=[]
    ref=Vector((1,0,0))
    if isinstance(radii,(int,float)): radii=[radii]*len(p)
    for i,point in enumerate(p):
        tangent=(p[min(len(p)-1,i+1)]-p[max(0,i-1)]).normalized()
        if abs(tangent.dot(ref))>.97: ref=Vector((0,1,0))
        ref=(ref-tangent*ref.dot(tangent)).normalized()
        side=tangent.cross(ref).normalized()
        for j in range(sides):
            a=TAU*j/sides
            q=point+radii[i]*(ref*math.cos(a)+side*math.sin(a))
            verts.append((q.x,-q.y,q.z))
    faces=[tuple(range(sides))]
    for i in range(len(p)-1):
        for j in range(sides):
            k=i*sides
            faces.append((k+j,k+(j+1)%sides,k+sides+(j+1)%sides,k+sides+j))
    faces.append(tuple(range(len(verts)-sides,len(verts))))
    return mesh(name,verts,faces,tint,smooth)

def patch(name,points,tint):
    # A single sheet; the runtime paint shader supports two-sided detail.
    return mesh(name,points,[tuple(reversed(range(len(points))))],tint)

def lettering(name, value, pos, size, tint, plane='front'):
    data=bpy.data.curves.new(name,'FONT')
    data.body=value
    data.align_x='CENTER'
    data.align_y='CENTER'
    data.size=size
    data.space_character=1.06
    data.extrude=.00045
    data.resolution_u=3
    obj=bpy.data.objects.new(name,data)
    active.objects.link(obj)
    obj.location=pt(*pos)
    if plane=='front': obj.rotation_euler.x=math.pi/2
    select(obj)
    bpy.ops.object.convert(target='MESH')
    return prepare(obj,name,tint)

# Station uniform and facial pigments.
INK='263632'; CAP='264D4E'; CAPLIGHT='456A67'; TEAL='38665F'
COAT='AA773E'; LIGHT='BF8B4C'; SEAM='D5A368'; DARK='815632'
TROUSER='405056'; LEATHER='574234'; GOLD='E6BF76'; BRASS='B58B50'
SKIN='C89069'; LIP='A76758'; HAIR='614C41'; SILVER='AA9C83'
CREAM='F4E4B6'; BERRY='913D45'; OAK='A57649'; WOOD='765338'

active = collection("01 • Arden, quay porter")
porter = active

def sculpt_porter():
    for s in (-1,1):
        x=s*.115
        dz=.034 if s<0 else -.015
        ring("Leather sole and heel",x,dz,[(.008,.095,.156),(.034,.105,.168),(.047,.101,.162)],'302F2A',14)
        ring("Resoled walking boot",x,dz,[(.044,.101,.160),(.064,.104,.163),(.10,.093,.148),(.145,.077,.10,0,-.026),(.23,.07,.077,0,-.028)],LEATHER,14,True)
        tube("Toe cap welt",[(x-.076,dz+.101,.072),(x-.049,dz+.144,.070),(x,dz+.157,.069),(x+.052,dz+.141,.070),(x+.079,dz+.099,.072)],.004,'AA845C')
        ring("Wool trouser",x,dz-.012,[(.17,.075,.083),(.205,.092,.101),(.222,.085,.092),(.38,.080,.09),(.48,.095,.099,0,.024),(.53,.089,.09,0,.025),(.68,.103,.108),(.735,.098,.100),(.755,.090,.089)],TROUSER,12,True)
        tube("Trouser side seam",[(x+s*.076,dz-.006,.23),(x+s*.089,dz+.009,.49),(x+s*.105,dz-.007,.77)],.0038,'566162')
    torso=[(.70,.255,.162),(.725,.266,.17),(.81,.257,.164),(.96,.219,.152),(1.10,.234,.161),(1.23,.270,.171),(1.30,.265,.15),(1.335,.22,.129),(1.37,.11,.084)]
    ring("Weatherproof station coat",0,0,torso,COAT,20,True)
    def coat_depth(x, z):
        # Match the actual polygonal shell, including the narrowing waist.
        k=next((i for i in range(1,len(torso)) if z<=torso[i][0]),len(torso)-1)
        a,b=torso[k-1],torso[k]
        t=max(0,min(1,(z-a[0])/(b[0]-a[0])))
        rx=a[1]*(1-t)+b[1]*t
        rd=a[2]*(1-t)+b[2]*t
        return rd*math.sqrt(max(.025,1-(x/rx)**2))
    def tailored_panel(name, rows, color, lift=.005):
        # Crosswise subdivisions allow broad pieces to wrap around the ribs.
        points=[]; faces=[]; width=7
        for i,(z,left,right) in enumerate(rows):
            for j in range(width):
                x=left+(right-left)*j/(width-1)
                points.append((x,coat_depth(x,z)+lift,z))
                if i and j:
                    n=i*width+j
                    faces.append((n-width-1,n-width,n,n-1))
        return mesh(name,points,faces,color,True)
    def cloth_edge(name, coords, radius, pigment, lift=.008):
        return tube(name,[(x,coat_depth(x,z)+lift,z) for x,z in coords],radius,pigment,6,True)
    for side in (-1,1):
        # Angled pocket lips narrow into their stitched-down ends.
        tailored_panel("Pocket with slanted flap",[(.976,.135*side,.153*side),
                       (.990,.128*side,.200*side),(1.020,.125*side,.212*side),
                       (1.039,.199*side,.213*side)],DARK,.005)
        cloth_edge("Pocket topstitch",[(.126*side,1.019),(.157*side,1.028),
                       (.181*side,1.033),(.210*side,1.039)],.0032,SEAM)
        cloth_edge("Raised hem piping",[(.012*side,.732),(.12*side,.732),
                       (.21*side,.730),(.25*side,.730)],.0037,LIGHT)
    placket=[(.715,-.019,.051),(.730,-.020,.052),(.810,-.023,.050),
             (.96,-.021,.045),(1.10,-.020,.041),(1.18,-.015,.031),(1.235,-.012,.020)]
    tailored_panel("Overlapping storm front",placket,LIGHT,.004)
    cloth_edge("Placket seam",[(right,z) for z,_,right in placket],.0028,DARK)
    for z in (.815,.937,1.058,1.18):
        ball("Domed brass fastener",(.013,coat_depth(.013,z)+.011,z),(.012,.007,.013),BRASS,seg=10,rows=6)
    ring("Neckerchief",0,.006,[(1.29,.122,.10),(1.34,.124,.104),(1.393,.098,.085)],'874944',20,True)
    tailored_panel("Fold in scarf",[(1.217,-.006,.004),(1.23,-.018,.018),
                   (1.28,-.043,.055),(1.31,-.075,.075),(1.33,-.065,.076),
                   (1.35,-.049,.061)],'994F46',.009)
    for side in (-1,1):
        rows=[(1.177,.025,.029),(1.200,.031,.057),(1.247,.048,.131),
              (1.265,.055,.104),(1.277,.057,.146),(1.289,.062,.183),
              (1.32,.072,.165),(1.34,.078,.136),(1.363,.062,.078)]
        tailored_panel("Turned wool collar",[(z,left*side,right*side) for z,left,right in rows],'785538',.013)
        cloth_edge("Collar worn edge",[(right*side,z) for z,left,right in rows[5:]],
                   .0029,'CCA073',.016)
    # Asymmetrical arms. One hand waits to take the far end of the tray.
    for s in (-1,1):
        if s<0:
            shoulder=(-.232,.004,1.282); elbow=(-.341,.061,1.066); wrist=(-.382,.262,1.043)
            palm=(-.385,.315,1.054)
        else:
            shoulder=(.238,-.006,1.278); elbow=(.334,-.021,1.037); wrist=(.258,.129,.909)
            palm=(.246,.154,.882)
        inside=(s*.172,shoulder[1],1.281)
        tube("Cut wool sleeve",[inside,shoulder,((shoulder[0]+elbow[0])*.5,
             (shoulder[1]+elbow[1])*.5,(shoulder[2]+elbow[2])*.5),elbow,wrist],
             [.064,.084,.093,.083,.069],COAT,12,True)
        to_elbow=Vector(elbow)-Vector(wrist); edge=Vector(wrist)+to_elbow*.17
        tube("Bound brass-button cuff",[tuple(edge),wrist],[.076,.074],DARK,12)
        ball("Cuff stud",(wrist[0]+s*.054,wrist[1]+.027,wrist[2]+.015),(.011,.009,.011),GOLD)
        tube("Wrist",[wrist,palm],[.048,.048],SKIN)
        ball("Palm",palm,(.063,.068,.031 if s<0 else .056),SKIN,seg=12)
        for j in range(4):
            xx=palm[0]+(j-1.5)*.023
            if s<0:
                coords=[(xx,palm[1]+.026,1.046),(xx-.004,palm[1]+.073,1.059),(xx-.004,palm[1]+.094-.009*abs(1-j),1.077)]
            else:
                coords=[(xx,palm[1]+.009,.865),(xx-.006,palm[1]+.034,.836),(xx-.013,palm[1]+.040,.826)]
            tube("Curled finger",coords,[.015,.014,.010],'C58A65',8,True)
        tube("Thumb",[(palm[0]-s*.029,palm[1]-.012,palm[2]),(palm[0]-s*.072,palm[1]+.025,palm[2]+.015),(palm[0]-s*.078,palm[1]+.048,palm[2]+.013)],[.022,.018,.012],SKIN,8,True)
    block("Railway badge backing",(.126,.151,1.203),(.097,.016,.039),CAP,.006)
    lettering("Staff number","17",(.126,.162,1.202),.033,GOLD)
    ring("Neck",0,-.012,[(1.33,.068,.070),(1.447,.069,.069)],'B47F61',16,True)

    # Hand-shaped rings describe the chin, heavy jaw, high cheekbones, brow and skull.
    head=[(1.385,.051,.070),(1.402,.073,.089),(1.432,.104,.098),(1.472,.119,.105),
          (1.507,.133,.117),(1.531,.134,.121),(1.561,.130,.120),(1.584,.138,.124),
          (1.621,.140,.119),(1.655,.129,.103),(1.683,.09,.078),(1.694,.04,.035)]
    def face_depth(x,z):
        k=next((i for i in range(1,len(head)) if z<=head[i][0]),len(head)-1)
        low,hi=head[k-1],head[k]; t=max(0,min(1,(z-low[0])/(hi[0]-low[0])))
        rx=low[1]+(hi[1]-low[1])*t; rd=low[2]+(hi[2]-low[2])*t
        return rd*math.sqrt(max(.01,1-(x/rx)**2))
    def flesh(x,d,z,index):
        if z<1.425: return 'B88064'
        if 1.485<z<1.53 and abs(x)>.066 and d>.065: return 'CA9070'
        if z>1.53 and d<.015: return HAIR
        return SKIN
    ring("Sculpted head",0,0,head,flesh,24,True)
    for s in (-1,1):
        ball("Ear", (s*.132,.001,1.523),(.031,.029,.052),'C88A69')
        ball("Pinna fold",(s*.148,.014,1.53),(.014,.018,.033),'AB7158')
        tube("Silvering sideburn",[(s*.130,.06,1.627),(s*.124,.050,1.586),(s*.132,.024,1.515)],[.018,.023,.011],SILVER,8)
        # Almond eyes follow the curved surface of the cheek; warm whites and a hooded upper lid.
        cx=s*.060; cz=1.550; w=.040
        boundary=[]; lower=[]; upper=[]
        for j in range(9):
            u=(j-4)/4; x=cx+w*u
            arc=(1-u*u)
            ya=cz+.012*arc+s*u*.002; yb=cz-.010*arc+s*u*.002
            upper.append((x,face_depth(x,ya)+.007,ya))
            lower.append((x,face_depth(x,yb)+.007,yb))
        boundary=upper+lower[-2:0:-1]
        centre=(cx,face_depth(cx,cz)+.011,cz)
        count=len(boundary)
        mesh("Almond eye", [centre]+boundary, [(0,1+j,1+(j+1)%count) for j in range(count)],'EEE0BA',True)
        # Both irises glance toward the detective.
        ex=cx+.001
        ball("Hazel iris",(ex,face_depth(ex,cz)+.0125,cz),(.0105,.0045,.011),'524C36',True,12,6)
        ball("Pupil",(ex,face_depth(ex,cz)+.016,cz),(.005,.0028,.007),'292D29',True,10,6)
        ball("Eye glint",(ex-.003,face_depth(ex,cz)+.019,cz+.004),(.0025,.0015,.0025),'FBEBCC',True,8,4)
        tube("Upper eyelid",upper,[.0015,.003,.004,.004,.004,.004,.0035,.003,.0015],HAIR,6)
        tube("Lower eyelid",lower,[.001,.002,.002,.0025,.0025,.002,.002,.0015,.001],'D59F7D',6)
        brow=[]
        for u,zz in [(-.88,.022),(-.49,.029),(.03,.031),(.56,.026),(1.0,.018)]:
            x=cx+s*u*w
            z=cz+zz+(.005 if s>0 else 0)
            brow.append((x,face_depth(x,z)+.003,z))
        tube("Arched grey eyebrow",brow,[.007,.010,.010,.008,.002],HAIR,8)
        tube("Grey threads in brow",[(x,d+.006,z+.001) for x,d,z in brow[1:4]],[.002,.0025,.001],SILVER,5)
        fold=[(s*.043,1.522),(s*.072,1.52),(s*.092,1.523)]
        tube("Laughter line",[(x,face_depth(x,z)+.003,z) for x,z in fold],[.0025,.002,.0007],'B57B61',5)
    ring("Crooked nose and bridge",-.002,.107,[(1.482,.014,.017,0,.018),(1.492,.034,.025,0,.021),(1.507,.030,.041,-.001,.023),(1.525,.018,.028,-.002,.018),(1.567,.015,.019,0,.004),(1.579,.013,.012)],'D29A75',12,True)
    for s in (-1,1):
        ball("Nostril",(-.002+s*.022,.143,1.490),(.009,.004,.0045),'94634F')
        path=[(s*.003,.115,1.476),(s*.021,.116,1.472),(s*.043,.104,1.465),(s*.066,.086,1.466)]
        tube("Tapered moustache",path,[.009,.013,.009,.002],HAIR,9,True)
        tube("Salt strand",[(x,d+.009,z+.002) for x,d,z in path[:3]],[.001,.0025,.001],SILVER,5)
    tube("Mouth",[(-.046,.101,1.453),(-.018,.109,1.451),(.005,.111,1.45),(.032,.108,1.454),(.050,.096,1.458)],[.001,.0028,.003,.0024,.001],LIP,6)
    ring("Cap leather sweatband",0,-.004,[(1.607,.136,.127),(1.624,.15,.136),(1.646,.148,.136)],INK,24,True)
    ring("Railway cap crown",0,-.008,[(1.639,.152,.141),(1.659,.168,.155),(1.681,.173,.159),(1.699,.161,.15),(1.720,.109,.110),(1.725,.041,.043)],CAP,24,True)
    ring("Cap crown welt",0,-.008,[(1.674,.171,.158),(1.680,.174,.16),(1.684,.171,.158)],CAPLIGHT,24,True)
    verts=[]; faces=[]
    for j in range(13):
        a=-1.24+2.48*j/12; c=math.cos(a)
        verts.extend([(.142*math.sin(a),.13*c-.002,1.623),(.149*math.sin(a),(.145+.052*c)*c,1.616-.018*c*c)])
        if j: faces.append((2*j-2,2*j-1,2*j+1,2*j))
    mesh("Curved patent peak",verts,faces,'34413B',True)
    tube("Worn edge of cap peak",[verts[j] for j in range(1,len(verts),2)],.0037,'807458')
    cord=[]
    for j in range(17):
        a=-1.38+j*2.76/16
        cord.append((.149*math.sin(a),.139*math.cos(a),1.643-.011*math.cos(a)))
    tube("Gilt twisted cap cord",cord,.0046,BRASS)
    for s in (-1,1):
        ball("Cap cord button",(s*.147,.029,1.644),(.007,.008,.009),GOLD)
        patch("Wing of cap badge",[(s*.005,.153,1.662),(s*.035,.146,1.676),(s*.029,.149,1.666),(s*.011,.154,1.657)],GOLD)
    ball("Cap badge wheel",(0,.155,1.661),(.012,.005,.012),GOLD)
    ball("Badge inset",(0,.161,1.661),(.005,.002,.005),CAP)
sculpt_porter()

active = collection("02 • Elias's birthday cake and trolley")
cake = active

def sculpt_cake():
    # Station tea trolley with iron spine, spoked wheels and two ash shelves.
    for x in (-.29,.29):
        for d in (-.195,.195):
            tube("Caster fork",[(x,d,.185),(x+.012,d,.062)],[.017,.013],INK)
            bpy.ops.mesh.primitive_torus_add(major_segments=20,minor_segments=6,location=pt(x,d,.071),
                                           rotation=(0,math.pi/2,0),major_radius=.054,minor_radius=.012)
            prepare(bpy.context.object,"Iron-rimmed caster",'454B43')
            for angle in (0,TAU/3,2*TAU/3):
                tube("Wheel spoke",[(x,d,.071),(x,d+.055*math.cos(angle),.071+.055*math.sin(angle))],.005,BRASS,6)
            ball("Caster hub",(x,d,.071),(.017,.013,.013),GOLD)
            ring("Turned trolley leg",x,d,[(.14,.018,.018),(.161,.03,.03),(.185,.025,.025),
                 (.25,.020,.020),(.31,.028,.028),(.338,.025,.025),(.35,.031,.031),(.37,.025,.025),
                 (.64,.019,.019),(.755,.026,.026),(.82,.029,.029)],OAK,10,True)
    for z in (.31,.79):
        block("Rail mortise", (0,0,z),(.672,.448,.043),WOOD)
        for k in range(4):
            block("Ash shelf board",(0,(k-1.5)*.113,z+.031),(.704,.111,.026),['B38C61','AF8559','B99061','AC8157'][k])
    for x in (-.344,.344):
        tube("Tray grip",[(x,0,.79),(x*1.13,0,.81),(x*1.13,0,.865),(x,0,.873)],.012,BRASS)
    global trolley_parts
    trolley_parts = set(active.objects)
    block("Cake carrier rim",(0,0,.86),(.68,.46,.03),OAK,.008)
    # Folded gingham towel under the cake. Stripes are woven panels, not texture lookups.
    block("Linen cloth",(-.02,.008,.883),(.596,.411,.015),'E9DABA',.006)
    for x in (-.268,-.254,.221,.235):
        block("Woven vermilion selvedge",(x,.008,.892),(.005,.40,.003),'A95548',.001)
    ring("Enamel cake platter",0,0,[(.891,.23,.23),(.898,.247,.247),(.908,.25,.25),(.912,.246,.246)],'587270',32,True)
    ring("Platter ivory lip",0,0,[(.907,.249,.249),(.912,.251,.251),(.915,.247,.247)],CREAM,32,True)
    ring("Honey sponge",0,0,[(.914,.207,.207),(.921,.216,.216),(.963,.219,.219),(.977,.213,.213),
         (.983,.218,.218),(1.038,.216,.216),(1.064,.202,.202)],'CC955C',32,True)
    ring("Damson and cream",0,0,[(.963,.217,.217),(.97,.22,.22),(.978,.219,.219),(.981,.216,.216)],'8B4B47',32,True)
    ring("Buttercream filling",0,0,[(.974,.219,.219),(.98,.22,.22),(.986,.215,.215)],'F6DBA1',32,True)
    steps=72; vertices=[]; faces=[]
    for i in range(steps):
        a=TAU*i/steps
        r=.216+.002*math.sin(7*a+.2)
        drip=.012*(.5+.5*math.cos(9*a-.8))**3+.013*(.5+.5*math.cos(5*a+.2))**9
        for rad,z in [(r,1.036-drip),(r+.004,1.042),(r-.001,1.060),(r-.018,1.073),(.122,1.076)]:
            vertices.append((rad*math.sin(a),rad*math.cos(a),z))
    for i in range(steps):
        for layer in range(4):
            j=(i+1)%steps
            faces.append((5*i+layer,5*j+layer,5*j+layer+1,5*i+layer+1))
    faces.append(tuple(5*i+4 for i in reversed(range(steps))))
    mesh("Hand-spread dripping icing",vertices,faces,'F2D7A3',True)
    # Fluted pastry stars with asymmetric crowns; enough silhouette for close-up VR.
    for i in range(18):
        a=TAU*i/18
        x=.187*math.sin(a); d=.187*math.cos(a)
        vs=[]
        for z,rr,twist in [(1.060,.017,0),(1.073,.029,0),(1.092,.024,.19),(1.108,.011,.46),(1.116,.003,.77)]:
            for j in range(12):
                theta=TAU*j/12+twist
                r=rr*(1 if j%2==0 else .66)
                vs.append((x+r*math.sin(theta),d+r*math.cos(theta),z))
        fs=[(12*k+j,12*k+(j+1)%12,12*(k+1)+(j+1)%12,12*(k+1)+j) for k in range(4) for j in range(12)]
        fs.append(tuple(range(48,60)))
        mesh("Piped cream shell",vs,fs,'FFEAC2')
    for x,d in [(-.130,-.072),(-.099,-.115),(-.143,-.110),(.115,.096),(.151,.068)]:
        ball("Glazed sour cherry",(x,d,1.107),(.022,.022,.022),BERRY,seg=12,rows=8)
        ball("Cherry glaze",(x-.006,d+.013,1.118),(.004,.003,.0035),'D48575',seg=8,rows=5)
        tube("Cherry stem",[(x,d,1.119),(x+.004,d-.004,1.139),(x+.012,d-.009,1.153)],[.0018,.0024,.001],WOOD,5)
    # A wire plaque faces the waiting detective; the birthday name remains readable at eye height.
    block("Iced name tablet",(0,.211,1.002),(.225,.015,.075),'D1A365',.012)
    block("Name tablet centre",(0,.222,1.002),(.215,.008,.067),'FAE6B5',.010)
    lettering("Piped name on front","MARTIN",(0,.228,1.004),.053,'783D41')
    lettering("Icing across crown","MARTIN",(0,0,1.078),.076,'914F48','top')
    for x,d,angle in [(-.108,-.09,-.5),(.126,.096,1.9)]:
        for j in range(3):
            a=angle+j*.55
            def leaf(u,v):
                return (x+u*math.sin(a)+v*math.cos(a),d+u*math.cos(a)-v*math.sin(a),1.082+u*.15)
            patch("Candied angelica leaf",[leaf(0,0),leaf(.024,.008),leaf(.049,0),leaf(.024,-.008)],'79936D')
sculpt_cake()

active = collection("03 • Detective's travelling case")
case = active

def sculpt_case():
    block("Walnut leather shell",(0,0,.187),(.471,.157,.306),'784C36',.019)
    for d in (-.074,.074):
        block("Rolled panel binding",(0,d,.187),(.456,.017,.292),'9F7350',.008)
        block("Recessed hide",(0,d*1.12,.187),(.433,.008,.268),'80533B',.006)
        for s in (-1,1):
            for z in (.068,.306):
                x=s*.197
                patch("Stitched corner guard",[(x+s*.020,d*1.21,z-.022),(x+s*.020,d*1.21,z+.024),(x-s*.032,d*1.21,z+.021 if z>.2 else z-.021)],'AF8460')
    for x in (-.143,.143):
        block("Reinforced strap",(x,0,.19),(.036,.178,.30),LEATHER,.005)
        block("Clasp mount",(x,.096,.275),(.055,.012,.058),BRASS,.005)
        block("Clasp barrel",(x,.108,.285),(.044,.012,.014),GOLD,.004)
        for xx in (-.017,.017):
            ball("Buckle rivet",(x+xx,.104,.254),(.0035,.002,.0035),GOLD)
    tube("Wrapped handle",[(-.066,0,.335),(-.066,0,.369),(-.047,0,.397),(0,0,.401),(.047,0,.397),(.066,0,.369),(.066,0,.335)],[.013,.014,.015,.016,.015,.014,.013],LEATHER,9,True)
    for x in (-.066,.066):
        block("Handle foot",(x,0,.342),(.041,.044,.018),BRASS)
    tube("Linen tag tie",[(.145,.062,.343),(.156,.096,.313),(.171,.105,.295)],.0025,'D3B48B',5)
    block("Arrival luggage label",(.169,.106,.255),(.073,.007,.092),'E6CCA0',.006)
    lettering("Detective luggage stamp","D.I.",(.169,.112,.262),.025,CAP)
    for i in range(2): block("Tag ruling",(.169,.112,.24-i*.006),(.037,.002,.0015),BRASS,.0005)
sculpt_case()

active = collection("04 • Mera, morning passenger")
passenger = active
passenger_leg_parts = {}

def sculpt_passenger():
    # Cast-iron bench, ash slats and two arched ends.
    for x in (-.44,.44):
        for d in (-.16,.16):
            tube("Cast bench foot",[(x,d*1.23,.016),(x,d*.89,.103),(x,d*.7,.417)],[.040,.032,.040],CAP,8)
            ball("Bolted foot plate",(x,d*1.25,.018),(.063,.046,.017),INK)
        tube("Back standard",[(x,-.13,.34),(x,-.213,.57),(x,-.25,.90)],[.031,.032,.023],CAP,8)
        tube("Scrolled arm rest",[(x,.157,.42),(x,.174,.591),(x,.13,.627),(x,-.12,.642),(x,-.20,.70)],[.018,.026,.025,.023,.018],BRASS,8)
    for j,d in enumerate((-.16,-.057,.046,.149)):
        block("Seat slat",(0,d,.432),(.95,.095,.035),['A17954','9A744F','AB8055','B08963'][j])
    for j in range(3):
        block("Back slat",(0,-.198-.018*j,.597+j*.105),(.98,.040,.080),[WOOD,OAK,'BA9064'][j],.010)
    # The upper body and skirt stay seated as the shins lift about knee pivots.
    ring("Gathered coat",0,-.047,[(.45,.203,.129),(.48,.225,.146),(.56,.223,.165),(.69,.187,.146),(.77,.175,.135),(.858,.198,.135),(.927,.201,.127),(.964,.149,.089),(.981,.094,.070)],'56756D',18,True)
    ring("Skirt over knees",0,.119,[(.422,.204,.202),(.436,.233,.232),(.490,.223,.242),(.542,.197,.23),(.559,.177,.173)],'445B5A',18,True)
    for j in range(7):
        x=(j-3)*.051; d=.285-.30*x*x
        tube("Skirt fold",[(x,d,.484),(x+.010,d+.042,.450),(x+.014,d+.041,.432)],[.008,.009,.004],'5E7470',6)
    ring("Cream blouse collar",0,-.031,[(.917,.076,.081),(.968,.084,.081),(1.019,.054,.06)],'D6C5A2',14,True)
    for side in (-1,1):
        patch("Wool lapel",[(side*.071,.015,.986),(side*.143,.048,.944),(side*.121,.081,.898),(side*.134,.073,.882),(side*.036,.101,.820)],'769083')
        tube("Passenger sleeve",[(side*.169,-.037,.923),(side*.216,.011,.808),(side*.226,.083,.704),(side*.146,.185,.692)],[.073,.072,.066,.057],'58786F',12,True)
        ball("Linen glove",(side*.119,.219,.687),(.068,.063,.030),'B4986F',True)
    ring("Market basket",0,.185,[(.52,.127,.075),(.544,.150,.089),(.648,.163,.103),(.668,.17,.109)],'AE8050',16,True)
    for i in range(4):
        z=.545+i*.032
        rx=.149+i*.004; rd=.09+i*.004
        ring("Basket weave",0,.185,[(z,rx,rd),(z+.005,rx+.002,rd+.002)],'D0A673',20)
    tube("Wicker handle",[(-.141,.18,.653),(-.128,.187,.716),(-.082,.195,.775),(0,.202,.787),(.083,.191,.772),(.129,.182,.712),(.145,.182,.654)],.010,'91663F',8)
    for i in range(4):
        x=(i-1.5)*.058
        ball("Basket fruit",(x,.186+(.015 if i%2 else 0),.66),(.043,.038,.035),['A54C40','CB714B','B35C48','AC955F'][i],True)
    # High cheekbones, square lenses, a crooked nose and a patterned tied scarf.
    face=[(.988,.051,.053),(1.007,.074,.071),(1.036,.088,.082),(1.075,.102,.091),
          (1.118,.113,.098),(1.161,.111,.103),(1.192,.112,.097),(1.219,.097,.087),(1.24,.058,.050)]
    ring("Mera's face",0,-.030,face,'AB7D61',20,True)
    ring("Scarf cap",0,-.058,[(1.157,.113,.092),(1.181,.123,.103),(1.214,.125,.107),(1.241,.109,.102),(1.260,.083,.070),(1.268,.052,.05)],'975959',20,True)
    for side in (-1,1):
        tube("Wrapped scarf",[(side*.115,-.031,1.193),(side*.105,-.005,1.132),(side*.102,-.005,1.079),(side*.072,.011,1.021),(side*.020,.057,1.004)],[.018,.025,.027,.021,.012],'A6675E',9,True)
        tube("Scarf border",[(side*.12,-.019,1.192),(side*.107,.015,1.133),(side*.106,.014,1.08),(side*.076,.026,1.029)],.004,'DCBF8F',6)
        for i in range(3):
            ball("Block print spot",(side*(.110-i*.005),.013,1.158-i*.034),(.005,.004,.006),'DBB38A',False,8,4)
        ex=side*.047
        ball("Passenger eye",(ex,.063,1.123),(.029,.007,.008),'E5D3AC')
        ball("Brown iris",(ex-.003,.070,1.124),(.008,.004,.007),'4E4C3F')
        tube("Thin grey eyebrow",[(side*.02,.068,1.147),(side*.045,.066,1.151),(side*.072,.052,1.145)],[.004,.005,.0025],'75695D')
        rim=[]
        for i in range(17):
            ang=TAU*i/16
            rim.append((ex+.039*math.cos(ang),.079-.010*abs(math.cos(ang)),1.121+.024*math.sin(ang)))
        tube("Round reading spectacles",rim,.0038,BRASS,6)
        tube("Spectacle ear stem",[(side*.086,.068,1.126),(side*.105,.003,1.138),(side*.107,-.049,1.131)],.0028,BRASS,5)
    tube("Spectacle bridge",[(-.010,.077,1.124),(0,.09,1.135),(.010,.077,1.124)],.0034,BRASS)
    ring("Nose",0,.062,[(1.072,.016,.012),(1.084,.026,.020,0,.017),(1.096,.021,.022,0,.018),(1.128,.012,.012),(1.144,.011,.008)],'BC8B6B',12,True)
    tube("Closed mouth",[(-.031,.051,1.052),(-.01,.058,1.053),(.011,.059,1.050),(.033,.048,1.052)],[.0015,.0025,.0025,.0015],'8F6052')
    tube("Scarf knot",[(-.025,.035,1.013),(.016,.06,.999),(.075,.097,.94)],[.018,.022,.012],'A6675E',8)
    for side, label in [(-1,'LeftLeg'),(1,'RightLeg')]:
        # Local pivot: knee at x=+/-10.5 cm, depth 28 cm, height 45.5 cm.
        before=set(active.objects)
        x=side*.105
        ring("Knitted stocking",x,.269,[(.072,.040,.044),(.121,.050,.054),(.25,.056,.067),(.365,.055,.062),(.45,.059,.065)],'61645C',12,True)
        for i in range(3):
            ring("Stocking rib",x,.269,[(.355+i*.015,.057,.065),(.36+i*.015,.057,.065)],'8D8773',12)
        ring("Passenger shoe",x,.298,[(.023,.069,.111),(.035,.073,.118),(.052,.071,.12),(.075,.071,.113),(.101,.059,.086,0,-.014),(.13,.047,.054,0,-.03)],'56443C',14,True)
        ring("Shoe welt",x,.298,[(.022,.070,.114),(.031,.074,.120),(.039,.073,.117)],'3A3933',14)
        block("Shoe buckle",(x,.353,.088),(.036,.015,.013),BRASS,.002)
        passenger_leg_parts[label]=set(active.objects)-before

sculpt_passenger()

def export_model(filename, parts):
    """Join each moving rigid group at its authored pivot. All vertices use one paint layer."""
    packed=[]
    for name,objects,pivot in parts:
        duplicates=[]
        for original in sorted(objects,key=lambda obj:obj.name):
            if len(parts) > 1:
                original["arrival_part"] = name
            clone=original.copy(); clone.data=original.data.copy()
            scene.collection.objects.link(clone); duplicates.append(clone)
        bpy.ops.object.select_all(action='DESELECT')
        for obj in duplicates: obj.select_set(True)
        bpy.context.view_layer.objects.active=duplicates[0]
        bpy.ops.object.join()
        combined=bpy.context.object; combined.name=name
        bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
        centre=pt(*pivot)
        for vert in combined.data.vertices: vert.co-=centre
        combined.location=centre
        combined.data.name=name
        combined.data.calc_loop_triangles()
        print("CAST_EXPORT",filename,name,len(combined.data.vertices),"vertices",len(combined.data.loop_triangles),"triangles",tuple(round(v,3) for v in combined.dimensions),flush=True)
        combined.data.materials.clear()
        packed.append(combined)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in packed: obj.select_set(True)
    bpy.context.view_layer.objects.active=packed[0]
    bpy.ops.export_scene.fbx(filepath=str(EXPORT/(filename+".fbx")),use_selection=True,
        object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',
        colors_type='SRGB',add_leaf_bones=False,bake_anim=False,use_custom_props=False)
    for obj in packed: bpy.data.objects.remove(obj,do_unlink=True)

SOURCE.mkdir(parents=True,exist_ok=True)
EXPORT.mkdir(parents=True,exist_ok=True)
export_model("Porter",[("Porter",porter.objects,(0,0,0))])
export_model("BirthdayCake",[("Trolley",trolley_parts,(0,0,0)),
                             ("Carrier",set(cake.objects)-trolley_parts,(0,0,.845))])
export_model("Case",[("Case",case.objects,(0,0,0))])
legs=set.union(*passenger_leg_parts.values())
export_model("Passenger",[("SeatedPassenger",set(passenger.objects)-legs,(0,0,0)),
                          ("LeftLeg",passenger_leg_parts["LeftLeg"],(-.105,.28,.455)),
                          ("RightLeg",passenger_leg_parts["RightLeg"],(.105,.28,.455))])

# A simple daylight workbench composition opens directly in the authoring file.
for group,offset in [(cake,(.84,0,0)),(case,(-.68,-.58,0)),(passenger,(-1.11,.14,0))]:
    for obj in group.objects: obj.location+=Vector(offset)
bpy.ops.object.camera_add(location=(2.00,-5.8,2.35))
camera=bpy.context.object
camera.name="Cast • three-quarter inspection"
focus=Vector((-.11,0,.83))
camera.rotation_euler=(focus-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.type='ORTHO'; camera.data.ortho_scale=3.08; scene.camera=camera
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.light='STUDIO'
scene.display.shading.color_type='VERTEX'
scene.display.shading.show_shadows=True
scene.display.shading.show_cavity=True
scene.display.shading.cavity_type='WORLD'
scene.display.shading.background_type='WORLD'
scene.display.shading.show_specular_highlight=False
scene.world=bpy.data.worlds.new("Blue-grey paper")
scene.world.color=(.19,.23,.24)
scene.view_settings.view_transform='Standard'
scene.render.resolution_x=1050;scene.render.resolution_y=850;scene.render.resolution_percentage=100
bpy.ops.object.select_all(action='DESELECT')
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.color_type='VERTEX'
            area.spaces.active.region_3d.view_perspective='CAMERA'
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"Cast.blend"),compress=True)
