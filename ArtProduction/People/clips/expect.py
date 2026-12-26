# expect.py ID|arms1...: where every joint must be in every frame, for verify.py -> data/expect_<who>.npz
import sys
from core import *; import store
q=sys.argv[1]; arms=q.startswith('arms'); w='d'+q[4:] if arms else q; L=json.load(open(os.path.join(HERE,'clips_list.json')))['arms' if arms else 'collector' if w=='col' else 'debtor']; o={}
for c in L:
    if not os.path.exists(os.path.join(HERE,'data',w,c+'.npz')): continue
    tr=store.load(w,c); tr.finish(); a=np.stack([tr.Q[b] for b in NAMES],1); o[c]=np.concatenate([a,a[:1]]) if tr.meta.get('loop') else a
np.savez(os.path.join(HERE,'data','expect_%s.npz'%q),**o); print(q,len(o),'clips')
