# Writes the default values of the shaders into finished Unity material files, without an editor: matset.py MATERIALS_DIR [SHADER_DIR]
# Only numbers and colours change, textures, keywords and ids stay. A value the file does not know yet is added in the alphabetical place where Unity keeps it.
import os,re,sys
def defaults(f):
    s=open(f,encoding='utf-8').read(); o={}
    for n,v in re.findall(r'(_\w+) \("[^"]*", (?:Range\([^)]*\)|Float)\) = ([-\d.e]+)',s): o[n]=float(v)
    for n,v in re.findall(r'(_\w+) \("[^"]*", (?:Color|Vector)\) = \(([^)]*)\)',s): o[n]=[float(x) for x in v.split(',')]
    return o
num=lambda x:('%.8g'%x)
def put(path,d):
    t=open(path,encoding='utf-8',newline='').read(); nl='\r\n' if '\r\n' in t else '\n'; t=t.replace('\r\n','\n'); a,b=t.index('    m_Floats:'),t.index('    m_Colors:'); e=t.index('  m_BuildTextureStacks',b); F=dict(re.findall(r'^    - (_\w+): ([^\n]+)$',t[a:b],re.M)); C=dict(re.findall(r'^    - (_\w+): (\{[^\n]+\})$',t[b:e],re.M)); old=dict(F),dict(C)
    for k,v in d.items():
        if k in('_Locks','_Cull'): continue          # differs from material to material on purpose
        if isinstance(v,list): C[k]='{r: %s, g: %s, b: %s, a: %s}'%tuple(num(x) for x in v)
        else: F[k]=num(v)
    t=t[:a]+'    m_Floats:\n'+''.join('    - %s: %s\n'%(k,F[k]) for k in sorted(F))+'    m_Colors:\n'+''.join('    - %s: %s\n'%(k,C[k]) for k in sorted(C))+t[e:]; open(path,'w',encoding='utf-8',newline='').write(t.replace('\n',nl))
    near=lambda x,y:x is not None and [round(float(q),4) for q in re.findall(r'-?[\d.]+(?:e-?\d+)?',x)]==[round(float(q),4) for q in re.findall(r'-?[\d.]+(?:e-?\d+)?',y)]
    return ['%s %s -> %s'%(k,o.get(k,'new'),n[k]) for o,n in((old[0],F),(old[1],C)) for k in n if not near(o.get(k),n[k])]
def texture(path,name,guid):          # hangs a texture into the material, given by the guid of its .meta
    t=open(path,encoding='utf-8',newline='').read(); nl='\r\n' if '\r\n' in t else '\n'; t=t.replace('\r\n','\n'); a,b=t.index('    m_TexEnvs:\n')+len('    m_TexEnvs:\n'),t.index('    m_Ints:') if '    m_Ints:' in t else t.index('    m_Floats:')
    E=dict((re.match(r'    - (_\w+):',x).group(1),x) for x in re.findall(r'    - _\w+:\n(?:        [^\n]*\n)+',t[a:b])); E[name]='    - %s:\n        m_Texture: {fileID: 2800000, guid: %s, type: 3}\n        m_Scale: {x: 1, y: 1}\n        m_Offset: {x: 0, y: 0}\n'%(name,guid)
    open(path,'w',encoding='utf-8',newline='').write((t[:a]+''.join(E[k] for k in sorted(E))+t[b:]).replace('\n',nl))
if __name__=='__main__':
    M=sys.argv[1]; S=sys.argv[2] if len(sys.argv)>2 else M+'/../Shaders'
    for m,s in(('Body','Skin'),('Eye','Eye'),('EyeGlow','EyeGlow'),('FurCore','Fur'),('FurFringe','FurFringe'),('LocksCore','Fur'),('LocksFringe','FurFringe')):
        p=M+'/M_Wolf_%s.mat'%m
        if os.path.exists(p): c=put(p,defaults(S+'/DH_Wolf%s.shader'%s)); print(m,len(c),'changed;','; '.join(c)[:900])
