"""clips.json out of the parts that export.py wrote: join.py OUTDIR"""
import json,sys,os
H=os.path.dirname(os.path.abspath(__file__)); o={}
for n in('Debtor_1','Debtor_2','Debtor_3','Debtor_4','Collector','Arms_1','Arms_2','Arms_3','Arms_4'):
    p=os.path.join(H,'data',n+'.json')
    if os.path.exists(p) and os.path.exists(os.path.join(sys.argv[1],n+'_clips.fbx')): o[n]=json.load(open(p))
s='{\n'+',\n'.join(' %s:{"file":%s,"clips":[\n%s]}'%(json.dumps(n),json.dumps(v['file']),',\n'.join('  '+json.dumps(c) for c in v['clips'])) for n,v in o.items())+'\n}\n'; json.loads(s); open(os.path.join(sys.argv[1],'clips.json'),'w',newline='\n').write(s); print({n:len(v['clips']) for n,v in o.items()})
