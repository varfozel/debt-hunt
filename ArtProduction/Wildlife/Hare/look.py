# look.py -- out.jpg W H env mesh.npz [mesh2.npz@x,y,z] ... view=az,el,cx,cy,cz,dist[,lens]    textured pictures of posed meshes (Blender, EEVEE)
import bpy,sys,os,math,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; out=os.path.abspath(a[0]); W,H=int(a[1]),int(a[2]); env=a[3]; views=[list(map(float,x[5:].split(','))) for x in a[4:] if x.startswith('view=')]; opt=dict(x.split('=') for x in a[4:] if '=' in x and not x.startswith('view=')); meshes=[x for x in a[4:] if '.npz' in x and '=' not in x]
sc=bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o,do_unlink=True)
# The graphics card belongs to whoever plays or builds: it is used only when GPU_FREE=1 is set. Otherwise Cycles on four threads of the processor.
CPU=os.environ.get('GPU_FREE')!='1'
if CPU:
    sc.render.engine='CYCLES'; cy=sc.cycles; cy.device='CPU'; cy.samples=int(opt.get('s',24)); cy.use_adaptive_sampling=False; cy.use_denoising=opt.get('dn','1')=='1'; cy.denoiser='OPENIMAGEDENOISE'; cy.denoising_use_gpu=False; cy.max_bounces=3; cy.transparent_max_bounces=128; sc.render.threads_mode='FIXED'; sc.render.threads=4
else: sc.render.engine='BLENDER_EEVEE'; sc.eevee.taa_render_samples=int(opt.get('s',24)); sc.eevee.use_raytracing=False
sc.view_settings.view_transform='AgX'; sc.view_settings.look='AgX - Medium High Contrast'; sc.view_settings.exposure=float(opt.get('ex',0))
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; nt=w.node_tree; bg=nt.nodes['Background']
E={'forest':('misty_pines',1.0),'dark':('dark_autumn_forest',1.0),'sky':('kloofendal_overcast_puresky',1.0),'over':('farmland_overcast',1.0),'mud':('muddy_autumn_forest',1.0),'road':('mud_road',1.0)}
SKY=os.path.join(os.path.dirname(os.path.abspath(__file__)),'env',E[env][0]+'.hdr') if env in E else ''      # panoramas to light a picture with, any .hdr of these names; without one the sky is plain grey
if os.path.exists(SKY):
    im=bpy.data.images.load(SKY); t=nt.nodes.new('ShaderNodeTexEnvironment'); t.image=im; mp=nt.nodes.new('ShaderNodeMapping'); tc=nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(tc.outputs['Generated'],mp.inputs[0]); mp.inputs['Rotation'].default_value[2]=math.radians(float(opt.get('rot',0))); nt.links.new(mp.outputs[0],t.inputs[0]); bg.inputs[1].default_value=float(opt.get('es',E[env][1]))
    if 'bgc' in opt:      # light from the picture, plain background for the camera
        lp=nt.nodes.new('ShaderNodeLightPath'); mx=nt.nodes.new('ShaderNodeMix'); mx.data_type='RGBA'; c=list(map(float,opt['bgc'].split(','))); mx.inputs[7].default_value=(*c,1); nt.links.new(lp.outputs['Is Camera Ray'],mx.inputs[0]); nt.links.new(t.outputs[0],mx.inputs[6]); nt.links.new(mx.outputs[2],bg.inputs[0])
    else: nt.links.new(t.outputs[0],bg.inputs[0])
else: bg.inputs[0].default_value=(.30,.33,.38,1); bg.inputs[1].default_value=float(opt.get('es',.6))
T=opt.get('tex','tex')
def img(n,cs): i=bpy.data.images.load(os.path.abspath(f'{T}/{n}')); i.colorspace_settings.name=cs; i.alpha_mode='CHANNEL_PACKED'; return i
def material(cull=True):
    m=bpy.data.materials.new('Hare'); m.use_nodes=True; n=m.node_tree; b=n.nodes['Principled BSDF']; L=n.links.new
    def tex(f,cs): x=n.nodes.new('ShaderNodeTexImage'); x.image=img(f,cs); return x
    c,nm,mk=tex('Hare_BaseColor.png','sRGB'),tex('Hare_Normal.png','Non-Color'),tex('Hare_Mask.png','Non-Color'); sp=n.nodes.new('ShaderNodeSeparateColor'); L(mk.outputs[0],sp.inputs[0]); ao=n.nodes.new('ShaderNodeMix'); ao.data_type='RGBA'; ao.blend_type='MULTIPLY'; ao.inputs[0].default_value=.8; L(c.outputs[0],ao.inputs[6]); cc=n.nodes.new('ShaderNodeCombineColor'); [L(sp.outputs[1],cc.inputs[i]) for i in range(3)]; L(cc.outputs[0],ao.inputs[7]); L(ao.outputs[2],b.inputs['Base Color']); L(sp.outputs[0],b.inputs['Metallic'])
    iv=n.nodes.new('ShaderNodeMath'); iv.operation='SUBTRACT'; iv.inputs[0].default_value=1; L(mk.outputs[1],iv.inputs[1]); L(iv.outputs[0],b.inputs['Roughness']); no=n.nodes.new('ShaderNodeNormalMap'); no.inputs[0].default_value=float(opt.get('ns',1)); L(nm.outputs[0],no.inputs['Color']); L(no.outputs[0],b.inputs['Normal']); g=n.nodes.new('ShaderNodeMath'); g.operation='GREATER_THAN'; g.inputs[1].default_value=.45; L(c.outputs[1],g.inputs[0]); ge=n.nodes.new('ShaderNodeNewGeometry'); fr=n.nodes.new('ShaderNodeMath'); fr.operation='SUBTRACT'; fr.inputs[0].default_value=1; L(ge.outputs['Backfacing'],fr.inputs[1]); al=n.nodes.new('ShaderNodeMath'); al.operation='MULTIPLY'; L(g.outputs[0],al.inputs[0]); L(fr.outputs[0],al.inputs[1]); L((al if CPU else g).outputs[0],b.inputs['Alpha']); m.use_backface_culling=cull; m.use_backface_culling_shadow=False; m.surface_render_method='DITHERED'
    if opt.get('mode')=='part':
        for i in ('Base Color','Metallic','Roughness'): [n.links.remove(l) for l in b.inputs[i].links]
        vc=n.nodes.new('ShaderNodeVertexColor'); vc.layer_name='C'; L(vc.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.6; b.inputs['Metallic'].default_value=0
    if opt.get('mode')=='clay':
        for i in ('Base Color','Metallic','Roughness'): [n.links.remove(l) for l in b.inputs[i].links]
        b.inputs['Base Color'].default_value=(.25,.25,.25,1); b.inputs['Roughness'].default_value=.55; b.inputs['Metallic'].default_value=0
    return m
mt=material()
for f in meshes:
    f,_,at=f.partition('@'); z=np.load(f); V,N,F,UV=z['V'],z['N'],z['T'],z['UV']; V=np.stack([V[:,0],-V[:,1],V[:,2]],1)*.01; N=np.stack([N[:,0],-N[:,1],N[:,2]],1); F=F.copy(); g=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); s=(g*N[F].mean(1)).sum(1)<0; F=F.copy(); F[s]=F[s][:,::-1]; V=V+(N*5e-5 if CPU else 0); me=bpy.data.meshes.new('m'); me.from_pydata(V.tolist(),[],F.tolist()); me.polygons.foreach_set('use_smooth',np.ones(len(F),bool)); u=me.uv_layers.new(name='UVMap'); li=np.empty(len(me.loops),np.int32); me.loops.foreach_get('vertex_index',li); u.data.foreach_set('uv',UV[li].astype(np.float32).ravel()); me.normals_split_custom_set_from_vertices((N/np.linalg.norm(N,axis=1,keepdims=True)).tolist()); me.materials.append(mt); o=bpy.data.objects.new('o',me)
    if 'C' in z: ca=me.color_attributes.new('C','FLOAT_COLOR','POINT'); ca.data.foreach_set('color',np.c_[z['C'],np.ones(len(V))].astype(np.float32).ravel())
    sc.collection.objects.link(o)
    if at: o.location=Vector(list(map(float,at.split(','))))
def lamp(az,el,d,e,size,col,to):
    l=bpy.data.lights.new('l','AREA'); l.energy=e; l.size=size; l.color=col; o=bpy.data.objects.new('l',l); x,y=math.radians(az),math.radians(el); o.location=Vector(to)+Vector((math.sin(x)*math.cos(y),-math.cos(x)*math.cos(y),math.sin(y)))*d; o.rotation_euler=(Vector(to)-o.location).to_track_quat('-Z','Y').to_euler(); sc.collection.objects.link(o); return o
if opt.get('ground')=='1':
    me=bpy.data.meshes.new('g'); me.from_pydata([(-3,-3,0),(3,-3,0),(3,3,0),(-3,3,0)],[],[(0,1,2,3)]); gm=bpy.data.materials.new('g'); gm.use_nodes=True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.10,.09,.07,1); gm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.95; me.materials.append(gm); sc.collection.objects.link(bpy.data.objects.new('g',me))
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.clip_start=.01; sc.render.resolution_x=W; sc.render.resolution_y=H; sc.render.image_settings.file_format='PNG'; key=float(opt.get('key',14))
for i,v in enumerate(views):
    az,el,cx,cy,cz,d=v[:6]; cam.data.lens=v[6] if len(v)>6 else 85; c=Vector((cx,cy,cz)); A,B=math.radians(az),math.radians(el); cam.location=c+Vector((math.sin(A)*math.cos(B),-math.cos(A)*math.cos(B),math.sin(B)))*d; cam.rotation_euler=(c-cam.location).to_track_quat('-Z','Y').to_euler(); L=[lamp(az+float(opt.get('kaz',-55)),float(opt.get('kel',45)),1.8,key,.45,(1,.95,.88),c)] if key else []
    if float(opt.get('rim',6)): L.append(lamp(az+150,35,1.8,float(opt.get('rim',6)),.6,(.75,.85,1),c))
    sc.render.filepath=out[:-4]+f'_{i}.png'; bpy.ops.render.render(write_still=True)
    for l in L: bpy.data.objects.remove(l,do_unlink=True)
print('LOOK done')
