import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
from PIL import Image
import glob
S=(DH_PROJECT + '/Assets/Art/Production/People/Source/')
import os
for n in os.listdir(S):
    if n.endswith('Albedo.png'):
        i=Image.open(S+n); print(n,i.size,i.mode)
        if '1' in n: i.convert('RGB').resize((1100,int(1100*i.size[1]/i.size[0]))).save((DH_WORK + '/people/sleeve/')+n[:-4]+'.jpg')
