# post.py TAG_SHOT_MODE ...   EXR -> JPG with URP's bloom, neutral tone mapping and vignette (SampleSceneProfile, AtmospherePostProcessController)
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh")  # folders: change here or in the environment
import sys, os
os.environ["OPENCV_IO_ENABLE_OPENEXR"] = "1"
import cv2, numpy as np
W = (DH_WORK + "/work/cabin/look")
def curve(x):   # NeutralTonemap of the core package
    a, b, c, d, e, f = .2, .29, .24, .272, .02, .3
    return (x * (a * x + c * b) + d * e) / (x * (a * x + b) + d * f) - e / f
def neutral(x):
    wl = 5.3; k = 1 / curve(wl); return curve(np.minimum(x * k, 435.18)) * k
def bloom(x, thr=1., inten=.25, scatter=.5):
    br = x.max(2, keepdims=True); knee = thr * .5; s = np.clip(br - thr + knee, 0, 2 * knee); s = s * s / (4 * knee + 1e-4); m = np.maximum(br - thr, s) / np.maximum(br, 1e-4)
    p = [cv2.resize(x * m, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA)]
    while min(p[-1].shape[:2]) > 8: p.append(cv2.resize(cv2.GaussianBlur(p[-1], (9, 9), 0), None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA))
    u = p[-1]
    for q in p[-2::-1]: u = q * (1 - scatter) + cv2.resize(u, (q.shape[1], q.shape[0]), interpolation=cv2.INTER_CUBIC) * scatter
    return x + cv2.resize(u, (x.shape[1], x.shape[0]), interpolation=cv2.INTER_CUBIC) * inten
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import lamps as LP
HOURS, AIR = LP.look()
def develop(x, h=None):
    """the eye of ForestEye.cs: bloom, vignette, exposure, contrast, saturation, neutral curve"""
    h = h or {}; dark = h.get("exposure", 0) > .4; x = np.maximum(x.astype(np.float32), 0); x = bloom(x, AIR["bloomFrom"] ** 2.2, AIR["bloom"], .05 + .9 * AIR["bloomSpread"]); r, w = x.shape[:2]; yy, xx = np.mgrid[0:r, 0:w]; q = (AIR["vignette"] + .05 * dark) * 3; u = abs((xx + .5) / w - .5) * q; v = abs((yy + .5) / r - .5) * q
    f = (np.clip(1 - u * u - v * v, 0, 1) ** (.42 * 5))[..., None]; x = x * (f + (1 - f) * .01) * 2 ** h.get("exposure", 0)
    log = np.where(x > .011361, .244161 * np.log10(5.555556 * np.maximum(x, 1e-6) + .047996) + .386036, 5.301883 * x + .092819); log = (log - .4135884) * (1 + h.get("contrast", 0) / 100) + .4135884; x = np.where(log > .1530537, (10 ** ((log - .386036) / .244161) - .047996) / 5.555556, (log - .092819) / 5.301883); x = np.maximum(x, 0)
    l = x @ np.array([.0721750, .7151522, .2126729], np.float32); x = np.maximum(l[..., None] + (x - l[..., None]) * (1 + h.get("saturation", 0) / 100), 0); x = np.clip(neutral(x), 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * np.maximum(x, 1e-9) ** (1 / 2.4) - .055)
if __name__ == "__main__":
    for n in sys.argv[1:]:
        x = cv2.imread(W + "/exr/" + n + ".exr", cv2.IMREAD_UNCHANGED); m = n.split("_")[-1]; h = dict(HOURS.get(m[3:] if m.startswith("out") else m) or {}); h["exposure"] = h.get("exposure", 0) + (LP.EYE if not m.startswith("out") and h.get("exposure", 0) < .4 else 0); y = develop(x, h); cv2.imwrite(W + "/" + n + ".jpg", (y * 255 + .5).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 88]); print(n, "mean", y.mean((0, 1))[::-1].round(3))
