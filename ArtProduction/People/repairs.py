"""repairs.py [d2 d3 d4 col]: the last touch on single models, with the numbers the game was made with. Runs after make.py and the movements (the poses come from them), before deliver.py.
d2: the collar of the sweater and the hair came through the hood behind the neck (neck.py), a spot of the sweater at its sides (hide.py)
d3: the collar of the coat came through the brim of the hat when she crouched or climbed, the rims of the ears through the hair (hat3.py), the collar of the sweater through the hair at the nape (hide.py),
    the shoulder strap through the collar of the jacket (strapin.py)
d4: corners of the sweater stood in the gaps of the scarf behind the neck (hide.py)
col: scraps of the strap in the collar of the coat (strapin.py)
Debtor_1 needs nothing. Points stay the same ones, so the eyelids (blink.py) still fit.
The model as make.py wrote it stays as data/<id>_game_raw.npz, and every run starts there: it may be stopped and started as often as you like. A model without the key `repaired` is a new one from make.py."""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys,os,shutil,subprocess
import numpy as np
D=(DH_WORK + '/people/data/'); HERE=(DH_WORK + '/people/')
STEPS=dict(d2=['neck.py do','hide.py d2 sweater cover=jacket low=1.45 push'],d3=['hat3.py do rim=.62 col=.2 low=.008','hide.py d3 sweater cover=hair,jacket low=1.2 behind rounds=4','strapin.py d3'],d4=['hide.py d4 sweater cover=scarf,jacket low=1.3 behind'],col=['strapin.py col'])
if __name__=='__main__':
    for i in sys.argv[1:] or list(STEPS):
        if i not in STEPS: print(i,'needs no repairs'); continue
        f,raw=f'{D}{i}_game.npz',f'{D}{i}_game_raw.npz'; z=np.load(f); new='repaired' not in z.files; z.close()
        if new: shutil.copyfile(f,raw)
        elif not os.path.exists(raw): sys.exit(f'{raw} is missing: run make.py {i} first')
        z=dict(np.load(raw)); z['repaired']=np.array(1); np.savez(f,**z)      # the key is there from the first step on, so a run that was stopped is not taken for a new model
        for c in ('_game_under0.npz','_game_hide0.npz','_game_strap0.npz'):
            if os.path.exists(D+i+c): os.remove(D+i+c)
        for s in STEPS[i]:
            if subprocess.run([sys.executable,*s.split()],cwd=HERE).returncode: sys.exit(f'stopped at: {s}')
        print(i,'repaired')
