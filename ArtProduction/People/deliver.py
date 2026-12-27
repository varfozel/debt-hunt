"""deliver.py d1 [d2 ... d1_arms ...]: FBX and textures with the names the importer wants -> work/people/Assets/Art/Production/People/Source.
Last of all steps: the shade of the clothes needs the movements (clips/data), the models should have been through repairs.py"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil,subprocess,json
OUT=(DH_WORK + '/work/people/Assets/Art/Production/People/Source'); os.makedirs(OUT,exist_ok=True); T=(DH_WORK + '/people/tex/'); NAME=dict(d1='Debtor_1',d2='Debtor_2',d3='Debtor_3',d4='Debtor_4',col='Collector')
for q in sys.argv[1:]:
    arms=q.endswith('_arms'); c=q.replace('_arms',''); n=NAME[c].replace('Debtor','Arms') if arms else NAME[c]
    r=subprocess.run(['C:/Program Files/Git/usr/bin/bash.exe',(DH_WORK + '/people/one.sh'),os.environ.get('BLENDER','blender'),'-b','--factory-startup','--python',(DH_WORK + '/people/fbx.py'),'--',c]+(['arms'] if arms else [])+[OUT],capture_output=True,text=True); print('\n'.join(l for l in (r.stdout+r.stderr).splitlines() if l.startswith(('MESH','FBX')) or 'Error' in l or 'Traceback' in l))
    for sh in (['arms'] if arms else ['body','head']):
        for k in ('albedo','normal','mask'):
            a=f'{T}{c}_{sh}_{k}.png'; b=f'{OUT}/{n}{"" if arms else "_"+sh.capitalize()}_{k.capitalize()}.png'; shutil.copyfile(a,b); print('  ',os.path.basename(b),os.path.getsize(b)//1024,'KB')
    if not arms and c!='col': subprocess.run([sys.executable,(DH_WORK + '/people/occl.py'),c],check=True)      # shade of the clothes over the movements, matt armpits: writes the body sheets mask and albedo once more
C=(DH_WORK + '/deliver/people/clips/')
if os.path.exists(C+'clips.json'):
    J=json.load(open(C+'clips.json',encoding='utf-8-sig')); shutil.copyfile(C+'clips.json',OUT+'/clips.json')
    for who,v in J.items():
        if isinstance(v,dict) and 'file' in v and os.path.exists(C+v['file']): shutil.copyfile(C+v['file'],f"{OUT}/{v['file']}"); print('  ',v['file'],len(v['clips']),'clips')
