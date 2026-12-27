# blender -b --factory-startup -P preview.py -- OUT.jpg [names,...]    every shape near, middle and far on one sheet, by processor
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import bpy,sys,math,os,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; R=(DH_WORK + '/'); F=R+'work/forest_in/Assets/Art/Forest/'; P=(DH_PROJECT + '/Assets/Art/Textures/'); C=(DH_PROJECT + '/Assets/Art/VisualPrototype/Canopy/')
d=np.load(R+'work/forest_lab/raw/show.npz'); names=[]
for k in d.files:
    n=k.split('/')[0]
    if n not in names: names.append(n)
kinds=[]; [kinds.append(n[:-2]) for n in names if n[:-2] not in kinds]
if len(a)>1: kinds=[k for k in kinds if k in a[1].split(',')]
unit={l.split('|')[0]:float(l.split('|')[1]) for l in open(R+'work/forest_lab/raw/kinds.txt') if l[0]!='*'}
s=bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
def mat(name):
    if name in bpy.data.materials: return bpy.data.materials[name]
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; b.inputs['Roughness'].default_value=.85; leaf=name[:3] in('Spr','Pin','Dry'); i=t.nodes.new('ShaderNodeTexImage')
    if leaf: file=C+('PineSpray.png' if name[:3]=='Pin' else 'SpruceSpray.png'); tint={'Dry':(.74,.575,.45)}.get(name,(.64,.74,.65))
    else: file={'Mossbark':F+'MossLog_Albedo.jpg','Heartwood':F+'Deadwood_Albedo.jpg'}.get(name,P+'PH_TreeBark_Albedo.jpg'); tint={'Deadbark':(.56,.55,.53),'Twigs':(.40,.345,.31),'Stem':(.66,.63,.58)}.get(name,(1,1,1))
    i.image=bpy.data.images.load(file,check_existing=True); x=t.nodes.new('ShaderNodeMix'); x.data_type='RGBA'; x.blend_type='MULTIPLY'; x.inputs[0].default_value=1; x.inputs[7].default_value=(*[c**2.2 for c in tint],1); t.links.new(i.outputs[0],x.inputs[6]); t.links.new(x.outputs[2],b.inputs['Base Color'])
    if leaf:
        g=t.nodes.new('ShaderNodeMath'); g.operation='GREATER_THAN'; g.inputs[1].default_value=.46; t.links.new(i.outputs[1],g.inputs[0]); t.links.new(g.outputs[0],b.inputs['Alpha'])
    elif name in('Mossbark','Heartwood','Deadbark'):
        q=t.nodes.new('ShaderNodeTexImage'); q.image=bpy.data.images.load({'Mossbark':F+'MossLog_Normal.jpg','Heartwood':F+'Deadwood_Normal.jpg'}.get(name,P+'PH_TreeBark_Normal.jpg'),check_existing=True); q.image.colorspace_settings.name='Non-Color'; n=t.nodes.new('ShaderNodeNormalMap'); t.links.new(q.outputs[0],n.inputs[1]); t.links.new(n.outputs[0],b.inputs['Normal'])
        m.use_backface_culling=False
    if not leaf:    # what Unity would not draw is shown red here
        geo=t.nodes.new('ShaderNodeNewGeometry'); mx=t.nodes.new('ShaderNodeMixShader'); em=t.nodes.new('ShaderNodeEmission'); em.inputs[0].default_value=(1,0,0,1); outn=t.nodes['Material Output']; t.links.new(geo.outputs['Backfacing'],mx.inputs[0]); t.links.new(b.outputs[0],mx.inputs[1]); t.links.new(em.outputs[0],mx.inputs[2]); t.links.new(mx.outputs[0],outn.inputs[0])
    return m
def add(name,at,turn=0):
    v=d[name+'/data']; k=unit[name[:-2]]; me=bpy.data.meshes.new(name); parts=sorted(x for x in d.files if x.startswith(name+'/i')); F_=[]; M=[]
    for i,x in enumerate(parts): t=d[x].reshape(-1,3); F_.append(t); M+= [i]*len(t); me.materials.append(mat(x.split('_')[-1]))
    f=np.concatenate(F_)[:,::-1]; p=v[:,:3]*k; p=np.stack([p[:,0],p[:,2],p[:,1]],1)      # Unity to Blender changes the hand, so the corners go round the other way
    me.from_pydata(p.tolist(),[],f.tolist()); uv=me.uv_layers.new(); uv.data.foreach_set('uv',v[f.ravel()][:,10:12].ravel()); me.polygons.foreach_set('material_index',M); n=np.stack([v[:,3],v[:,5],v[:,4]],1); me.polygons.foreach_set('use_smooth',[True]*len(f)); me.normals_split_custom_set_from_vertices(n.tolist()); o=bpy.data.objects.new(name,me); s.collection.objects.link(o); o.location=at; o.rotation_euler=(0,0,turn); return o
cols=int(a[2]) if len(a)>2 else 6; W,H=float(a[3]) if len(a)>3 else 9.2,7.0
for i,k in enumerate(kinds):
    c,r=i%cols,i//cols; x=c*W; y=-r*H*1.0; z=0
    small=max(1.,float(np.abs(d[k+'_0/data'][:,0]).max()*unit[k])/1.4)
    add(k+'_0',(x,y,0),.35); (k+'_1/data' in d.files) and add(k+'_1',(x-.5*small-1.0,y+3.0,0),.35) ; (k+'_2/data' in d.files) and add(k+'_2',(x+.5*small+1.0,y+3.0,0),.35)
rows=(len(kinds)+cols-1)//cols
bpy.ops.mesh.primitive_plane_add(size=200); g=bpy.context.object; m=bpy.data.materials.new('g'); m.use_nodes=True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.09,.085,.06,1); g.data.materials.append(m)
w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.62,.68,.75,1); w.node_tree.nodes['Background'].inputs[1].default_value=.75
l=bpy.data.lights.new('sun','SUN'); l.energy=2.6; l.angle=.03; lo=bpy.data.objects.new('sun',l); s.collection.objects.link(lo); lo.rotation_euler=(math.radians(48),0,math.radians(35))
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; co=bpy.data.objects.new('c',cam); s.collection.objects.link(co); s.camera=co; aim=Vector(((min(cols,len(kinds))-1)*W/2,-(rows-1)*H/2+1.2,.7)); tilt=math.radians(24); way=Vector((0,-math.cos(tilt),math.sin(tilt))); co.location=aim+way*60; co.rotation_euler=(math.radians(90)-tilt,0,0); cam.ortho_scale=max(min(cols,len(kinds))*W,1); s.render.resolution_x=2400; s.render.resolution_y=int(2400*((rows*H*math.sin(tilt)+3.4)/cam.ortho_scale))
s.render.engine='CYCLES'; s.cycles.device='CPU'; s.cycles.samples=24; s.cycles.use_denoising=True; s.cycles.max_bounces=3; s.cycles.transparent_max_bounces=24; s.render.threads_mode='FIXED'; s.render.threads=4; s.view_settings.view_transform='AgX'; s.render.image_settings.file_format='JPEG'; s.render.image_settings.quality=90; s.render.filepath=out; bpy.ops.render.render(write_still=True)
