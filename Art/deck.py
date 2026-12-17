import bpy as b, math, random, os
from mathutils import Vector, Euler
from math import pi,sin,cos
random.seed(7)
b.ops.wm.read_factory_settings(use_empty=True)
scene=b.context.scene
groups={}
def mat(name,h,metal=.5,rough=.39,power=0):
 m=b.data.materials.new(name); m.use_nodes=True
 c=tuple((i/255)**2.2 for i in bytes.fromhex(h))+(1,)
 m.diffuse_color=c
 bs=m.node_tree.nodes.get('Principled BSDF'); bs.inputs['Base Color'].default_value=c
 bs.inputs['Metallic'].default_value=metal; bs.inputs['Roughness'].default_value=rough
 if power:
  bs.inputs['Emission Color'].default_value=c; bs.inputs['Emission Strength'].default_value=power
 else:
  n=m.node_tree.nodes; l=m.node_tree.links
  noise=n.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value=4; noise.inputs['Detail'].default_value=6
  tex=n.new('ShaderNodeTexCoord'); l.new(tex.outputs['Object'],noise.inputs[0])
  bump=n.new('ShaderNodeBump'); bump.inputs['Strength'].default_value=.18; bump.inputs['Distance'].default_value=.012
  l.new(noise.outputs[0],bump.inputs['Height']); l.new(bump.outputs[0],bs.inputs['Normal'])
  ramp=n.new('ShaderNodeMapRange'); ramp.inputs[3].default_value=rough-.15; ramp.inputs[4].default_value=rough+.16
  l.new(noise.outputs[0],ramp.inputs[0]); l.new(ramp.outputs[0],bs.inputs['Roughness'])
 return m
black=mat('Carbon','131a21'); iron=mat('Gunmetal','384350',.78,.3); pale=mat('Ceramic','a9b4b4',.28)
steel=mat('Titanium','65747f',.74,.32); floor=mat('Deckplate','53616b',.63,.27)
rust=mat('Rescue','ce521a',.34); gold=mat('Safety','f2a438',.23)
white=mat('Frost','ddf8ff',0,.3,9); fire=mat('Heat','ff751f',0,.3,8); blue=mat('Signal','35dfff',0,.3,6)
def mesh(m,verts,faces,edge):
 v,f=groups.setdefault((m,edge),([],[])); base=len(v); v.extend(verts); f.extend([[base+i for i in face] for face in faces])
def box(m,x,y,z,w,d,h,a=0,e=.012):
 r=Euler((0,a,0)).to_matrix(); o=Vector((x,y,z))
 mesh(m,[o+r@Vector((i*w/2,j*d/2,k*h/2)) for k in (-1,1) for j in (-1,1) for i in (-1,1)],[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)],min(e,min(w,d,h)*.25))
def pipe(m,x,y,z,r,length,n=12):
 mesh(m,[(x+r*cos(i*2*pi/n),y+j*length/2,z+r*sin(i*2*pi/n)) for j in (-1,1) for i in range(n)],[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)]+[list(range(n)),list(reversed(range(n,n*2)))],0)
def text(t,x,y,z,size,m,side=0):
 curve=b.data.curves.new('Mark','FONT'); curve.body=t; curve.align_x='CENTER'; curve.align_y='CENTER'; curve.size=size; curve.extrude=.002
 ob=b.data.objects.new('Stencil',curve); scene.collection.objects.link(ob); ob.location=(x,y,z); ob.rotation_euler=(pi/2,0,side); curve.materials.append(m)
def light(x,y,z,col,power,size,target):
 l=b.data.lights.new('Softbox','AREA'); l.energy=power; l.color=col; l.shape='DISK'; l.size=size
 ob=b.data.objects.new('Light',l); scene.collection.objects.link(ob); ob.location=(x,y,z); ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
cold=(.49,.76,1); warm=(1,.23,.055)
box(black,0,4,-.15,9,27,.24)
box(black,0,4,5.6,9,27,.2)
for s in (-1,1):
 box(black,s*4.24,4,2.7,.2,27,5.6)
 for x,z,r in [(2.65,5,.14),(2.92,4.8,.09),(3.15,4.7,.07),(3.69,.48,.1),(3.76,.73,.065),(3.73,3.72,.11)]:
  pipe(steel,s*x,4,z,r,26)
  for y in range(-8,17,2): pipe(black,s*x,y,z,r+.032,.1)
for i in range(-4,9):
 y=i*2
 for x,w in [(0,2.28),(-1.68,1),(1.68,1),(-2.96,1.42),(2.96,1.42)]:
  box(floor if x==0 else iron,x,y,-.05,w,1.976,.1,e=.014)
  for s in (-1,1):
   box(black,x+w*.37*s,y-.87,.002,.115,.045,.008,e=0)
 for s in (-1,1):
  box(gold,s*1.3,y,.004,.044,1.99,.009)
  box(steel,s*2.24,y,0,.06,1.99,.035)
  for j in range(14): box(steel,s*2.54,y-.93+j*.14,.006,.39,.052,.018,e=.003)
  box(black,s*3.15,y,.02,.27,1.8,.075)
  box(fire,s*3.15,y,.063,.058,1.24,.012)
  box(iron,s*3.99,y,2.34,.29,1.96,3.07,e=.06)
  box(pale if i%3 else rust,s*3.79,y,2.32,.16,1.89,2.64,e=.038)
  box(black,s*3.69,y,2.55,.09,1.45,.92,e=.022)
  for j in range(7): box(steel,s*3.63,y,2.23+j*.103,.065,1.31,.042)
  box(iron,s*3.68,y,1.5,.12,1.54,.56)
  box(blue,s*3.606,y-.44,1.56,.023,.35,.035)
  for j in range(3): box(pale,s*3.605,y+.35+j*.12,1.5,.021,.047,.21)
  box(steel,s*1.68,y,5.22,1.23,1.93,.18)
  box(black,s*1.62,y,5.103,.55,1.85,.09)
  box(white,s*1.62,y,5.05,.28,1.68,.026)
  box(iron,s*.6,y,5.34,1.14,1.94,.3)
  for j in range(5): box(black,s*.59,y-.64+j*.31,5.17,.84,.16,.06)
for i in range(-2,5):
 y=4*i-1
 for s in (-1,1):
  for x,z,w,h,a in [(3.52,2.31,.55,2.95,0),(3.01,4.24,.58,1.62,-pi/4),(2.9,.54,.54,1.65,pi/4),(1.27,4.82,2.6,.52,0)]:
   box(black,s*x,y,z,w+.24,.81,h+.13,s*a,e=.05)
   box(steel,s*x,y,z,w+.11,.89,h,s*a,e=.04)
   box(pale,s*x,y-.085,z,w,.83,h-.03,s*a,e=.036)
   if a or x==3.52:
    box(iron,s*x,y-.52,z,.29,.05,h*.8,s*a)
    box(white if a<0 else fire if a>0 else steel,s*x,y-.555,z,.117,.035,h*.65,s*a)
  box(rust,s*3.51,y-.534,1.54,.55,.066,.69)
  text('%02d'%(i+3),s*3.51,y-.573,1.55,.29,pale)
  for j in range(3): box(black,s*3.51,y-.563,3.25+j*.093,.35,.04,.037)
  box(black,s*2.04,y-.52,4.84,.6,.07,.21)
  box(blue,s*2.04,y-.565,4.84,.38,.024,.032)
  light(s*3.1,y-.72,1,warm,62,1.8,(s*2,y,0))
 light(0,y+1,4.48,cold,440,3.5,(0,y,0))
# Recessed pressure doors, threshold and illuminated lintel
box(iron,0,16.5,2.6,8.5,.6,5.4)
for s in (-1,1):
 box(rust,s*2.8,16,2.36,1.56,.33,4.7)
 box(black,s*1.01,15.99,2.02,2,.44,4.04)
 box(steel,s*.95,15.71,1.93,1.84,.21,3.72,e=.05)
 box(iron,s*.89,15.54,2,.98,.18,3.03,e=.04)
 box(fire,s*.22,15.43,2,.042,.05,2.92)
 text('07',s*2.8,15.82,2.62,1,pale)
 text('AIRLOCK',s*2.8,15.82,1.94,.21,pale)
box(white,0,15.54,4.13,3.56,.15,.09)
light(0,14.8,3.5,warm,450,3,(0,16,1))
# Freight cases with inset panels, bands, clasps and serial stencils
for x,y,z in [(-2.45,.6,0),(-2.46,1.86,0),(-2.43,1.87,1.04),(2.36,9.9,0),(-2.43,13,0),(2.45,-5.3,0)]:
 box(black,x,y,z+.51,1.36,1.1,1.02,e=.06)
 box(rust,x,y,z+.51,1.24,1.15,.82,e=.05)
 box(iron,x,y-.59,z+.52,.89,.046,.53)
 for s in (-1,1):
  box(steel,x+s*.52,y,z+.52,.12,1.23,1.04)
  box(pale,x+s*.52,y-.63,z+.73,.095,.05,.17)
  box(black,x,y,z+.52+s*.42,1.41,1.19,.09)
 text('V  /  042',x,y-.62,z+.54,.145,pale)
for (m,e),(v,f) in groups.items():
 data=b.data.meshes.new(m.name); data.from_pydata(v,[],f); data.update()
 ob=b.data.objects.new(m.name,data); scene.collection.objects.link(ob); data.materials.append(m)
 if e:
  mod=ob.modifiers.new('Machined edges','BEVEL'); mod.width=e; mod.segments=2; mod.harden_normals=True
b.ops.object.select_all(action='DESELECT')
for ob in list(scene.objects):
 if ob.type=='FONT': ob.select_set(True)
b.ops.object.convert(target='MESH') if b.context.active_object else None
for ob in list(scene.objects):
 if ob.type=='FONT':
  b.context.view_layer.objects.active=ob; b.ops.object.convert(target='MESH'); break
b.ops.export_scene.fbx(filepath=os.path.abspath('Veyra/Assets/Deck.fbx'),object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',bake_anim=False)
scene.world=b.data.worlds.new('Space'); scene.world.color=(.008,.015,.03)
cam=b.data.cameras.new('Lens'); camera=b.data.objects.new('View',cam); scene.collection.objects.link(camera); scene.camera=camera
camera.location=(.76,-4.8,1.61); camera.rotation_euler=(Vector((-.4,7,2.12))-camera.location).to_track_quat('-Z','Y').to_euler(); cam.lens=23
scene.render.engine='CYCLES'; scene.cycles.samples=8; scene.cycles.max_bounces=4; scene.cycles.use_denoising=True
scene.render.resolution_x=1440; scene.render.resolution_y=810; scene.render.resolution_percentage=100
scene.view_settings.look='AgX - Medium High Contrast'
scene.use_nodes=True; tree=scene.node_tree; tree.nodes.clear()
r=tree.nodes.new('CompositorNodeRLayers'); g=tree.nodes.new('CompositorNodeGlare'); g.glare_type='FOG_GLOW'; g.quality='HIGH'
out=tree.nodes.new('CompositorNodeComposite'); tree.links.new(r.outputs[0],g.inputs[0]); tree.links.new(g.outputs[0],out.inputs[0])
scene.render.filepath=os.path.abspath('Corridor.png')
b.ops.wm.save_as_mainfile(filepath=os.path.abspath('Art/Deck.blend'))
b.ops.render.render(write_still=True)
