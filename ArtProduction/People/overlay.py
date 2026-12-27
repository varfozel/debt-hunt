# overlay.py [NAME ..] : the finished files of the people -> <work>/work/people_in/Assets, ready to lay over the project.
# Files that Unity has not seen yet get a full .meta (and a material) after the pattern of the first person who went through the editor, with their own fixed GUIDs.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import os,sys,re,shutil,hashlib
A=(DH_WORK + '/work/people/Assets/'); B=(DH_WORK + '/work/people_in/Assets/'); P='Art/Production/People/'; S=A+P+'Source/'
rd=lambda f: open(f,encoding='utf-8',newline='').read()
def wr(f,s): open(f,'w',encoding='utf-8',newline='').write(s)
guid=lambda f: re.search(r'^guid: ([0-9a-f]{32})',rd(f+'.meta'),re.M)[1]
def dress(who):
    old='Arms_1' if who.startswith('Arms') else 'Debtor_1'; made=[]
    parts=[f for f in sorted(os.listdir(S)) if f.startswith(old) and not f.endswith('.meta') and '_clips' not in f and os.path.exists(S+f+'.meta')]; m={}
    for f in parts:
        g=who+f[len(old):]
        if not f.endswith('.mat') and not os.path.exists(S+g): sys.exit('missing '+g)
        m[guid(S+f)]=guid(S+g) if os.path.exists(S+g+'.meta') else hashlib.md5(('debt hunt people '+g).encode()).hexdigest()
    def turn(s):
        for a,b in m.items(): s=s.replace(a,b)
        return s.replace(old+'_',who+'_').replace('name: '+old,'name: '+who).replace('m_Name: '+old,'m_Name: '+who)
    for f in parts:
        g=who+f[len(old):]
        if f.endswith('.mat') and not os.path.exists(S+g): wr(S+g,turn(rd(S+f))); made.append(g)
        if not os.path.exists(S+g+'.meta'): wr(S+g+'.meta',turn(rd(S+f+'.meta'))); made.append(g+'.meta')
    print(who,'made',len(made),made[:20])
for w in sys.argv[1:]: dress(w)
# files with movements: the options of Debtor_1's, without his list of clips (PeopleImport writes the list from clips.json)
for f in sorted(os.listdir(S)):
    if f.endswith('_clips.fbx') and not os.path.exists(S+f+'.meta'):
        t=rd(S+'Debtor_1_clips.fbx.meta'); t=re.sub(r'(?m)^    clipAnimations:\n(?:    - .*\n|      .*\n)+','    clipAnimations: []\n',t); assert 'clipAnimations: []' in t and t.count('\n')<120
        wr(S+f+'.meta',re.sub(r'(?m)^guid: [0-9a-f]{32}','guid: '+hashlib.md5(('debt hunt people '+f).encode()).hexdigest(),t,count=1)); print('made',f+'.meta')
n=0; size=0
for d,_,fs in os.walk(A):
    for f in fs:
        a=os.path.join(d,f); b=B+os.path.relpath(a,A); os.makedirs(os.path.dirname(b),exist_ok=True)
        if not os.path.exists(b) or os.path.getmtime(a)>os.path.getmtime(b)+1 or os.path.getsize(a)!=os.path.getsize(b): shutil.copy2(a,b); n+=1
        size+=os.path.getsize(b)
lone=[f for d,_,fs in os.walk(B) for f in fs if not f.endswith('.meta') and f+'.meta' not in fs]; g=[guid(os.path.join(d,f)) for d,_,fs in os.walk(B) for f in fs if not f.endswith('.meta') and f+'.meta' in fs]
print('OVERLAY',n,'files new, %.0f MB in all; without .meta: %s; GUIDs %d, twice: %d'%(size/1e6,lone or 'none',len(g),len(g)-len(set(g))))
