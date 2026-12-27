# KIT_Shared/Brass: only the straps, the latch and the handle of the cabin door use it. New brass looked like gold; this is old bronze, brown in the pores, rubbed bright in places.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from tex_lib import *
from PIL import Image
from old import before
KIT = "Assets/Art/Production/Textures/KIT_Shared/"; W = (DH_WORK + "/work/cabin/") + KIT; os.makedirs(W, exist_ok=True)
a = Image.open(before(KIT + "Brass_BaseColor.png")); m = Image.open(before(KIT + "Brass_MetallicSmoothness.png")); w, h = a.size; print(a.size, a.mode, m.size, m.mode, "old mask", np.asarray(m).reshape(-1, len(m.getbands())).mean(0).round())
n1, n2, n3 = noise(h, w, 420, 1, 6), noise(h, w, 44, 2, 5), noise(h, w, 9, 3, 3); old = level(.60 * n1 + .28 * n2 + .12 * n3, .22, .74); rub = smooth(level(n1, .58, .85)) * level(n2, .3, .8); L_ = lambda r, g, b: s2l(np.array([r, g, b], np.float32) / 255)
c = lerp(np.broadcast_to(L_(112, 90, 62), (h, w, 3)).copy(), np.broadcast_to(L_(68, 57, 46), (h, w, 3)), old); c = lerp(c, np.broadcast_to(L_(138, 114, 78), (h, w, 3)), rub * .55) * (.88 + .24 * n3)[..., None]; metal = np.clip(.95 - .45 * old, 0, 1); smo = np.clip(.44 - .20 * old + .12 * rub + .05 * (n3 - .5), .1, .7)
rgb = (np.clip(l2s(np.clip(c, 0, 1)), 0, 1) * 255 + .5).astype(np.uint8); Image.fromarray(rgb if a.mode == "RGB" else np.dstack([rgb, np.full((h, w), 255, np.uint8)])).save(W + "Brass_BaseColor.png", optimize=True)
if m.size != (w, h): metal, smo, old = (cv2.resize(x, m.size, interpolation=cv2.INTER_AREA) for x in (metal, smo, old))
o = np.asarray(m).copy(); o[..., 0] = (metal * 255).astype(np.uint8); o[..., 1] = ((1 - .25 * old) * 255).astype(np.uint8); o[..., 3] = (smo * 255).astype(np.uint8); Image.fromarray(o).save(W + "Brass_MetallicSmoothness.png", optimize=True); print("new", rgb.reshape(-1, 3).mean(0).round(), "metal %.2f smooth %.2f" % (metal.mean(), smo.mean()))
Image.fromarray(rgb).resize((384, 384)).save((DH_WORK + "/work/cabin/look/t_brass.jpg"), quality=90)
