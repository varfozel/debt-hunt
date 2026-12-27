"""packcheck.py [DIR]: does the packed folder hold every script that its own scripts import or start? DIR: default <work>/deliver/people_src/ArtProduction/People"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import ast,os,re,sys
R=(DH_WORK + '/people/'); O=(sys.argv[1] if len(sys.argv)>1 else (DH_WORK + '/deliver/people_src/ArtProduction/People')).rstrip('/')+'/'
SUB=('','lib/','rig/','clips/','glab/'); have={d+f for d in SUB for f in (os.listdir(O+d) if os.path.isdir(O+d) else [])}; src={d+f for d in SUB for f in (os.listdir(R+d) if os.path.isdir(R+d) else [])}; miss={}
def need(name,by):
    c=[d+name for d in SUB if d+name in src]
    if c and not any(x in have for x in c): miss.setdefault(c[0],set()).add(by)
for f in sorted(have):
    t=open(O+f,encoding='utf-8',errors='replace').read() if f.endswith(('.py','.sh','.bat','.cpp')) else ''
    if f.endswith('.py'):
        for n in ast.walk(ast.parse(t)):
            for m in ([a.name for a in n.names] if isinstance(n,ast.Import) else [n.module] if isinstance(n,ast.ImportFrom) and n.module else []): need(m.split('.')[0]+'.py',f)
    for m in re.findall(r"[\w./]+\.(?:py|sh|bat|cpp|json)\b",t): need(m.split('/')[-1],f)
print(len(have),'files packed;','missing:' if miss else 'nothing is missing'); [print('  ',k,'wanted by',', '.join(sorted(v))) for k,v in sorted(miss.items())]
