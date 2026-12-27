# The light of the cabin, once: patch_code.py writes these numbers into the game, bl_shot.py renders with them.
# Positions in prefab metres, colours sRGB, range and power as Unity takes them.
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_PROJECT = _os.environ.get("DH_PROJECT", DH_WORK + "/debt-hunt")  # folders: change here or in the environment
import re
WICK = (1, .78, .52)
SUPPER = dict(range=3.2, power=.9, up=.25)                    # stands on the table; the light hangs over it, a hand above its cap it burnt the lamp white
BENCH = dict(range=5., power=1.6, up=.18)                     # on the workbench
HANG = dict(range=6.5, power=1.9, up=.16)                     # hangs above the table and lights the room
FIRE = dict(color=(1, .56, .26), range=3.8, power=1.5, angle=150, inner=60, to=(.75, -.25, -.60))      # looks out of the stove into the room
WINDOW = dict(angle=160, inner=60, range=8, gain=13.)           # three windows; colour and strength are those of the sky
WINDOWS = (((-2.8, 1.95, 0), (-1.0, .85, .45), 1.), ((2.8, 1.95, 0), (1.0, .85, .45), 1.), ((2.02, 1.95, -2.2), (1.7, .95, -.4), .8))      # a little way into the room: nearer to the curtains they burn holes into them
SUNBEAM = 1.6                                                 # the sun through the bars, 1.6 gives four fifths of the sun outside
def skylight(sky): k = min(1, .35 + 1.1 * max(sky)); return tuple(c * k for c in sky)      # colour of the window lights out of the colour of the sky; by night they are weaker than the sky says
OUTLOOK = (1.4, 4.)                                           # the forest in the panes: colour of the fog, times the smaller of the first number and its brightest part times the second. Bright by day, all but black at night
def pane(fog): return tuple(c * min(OUTLOOK[0], max(fog) * OUTLOOK[1]) for c in fog)      # linear colours
# Numbers the picture helper changes at the same time (25 December, 23:10): the sky by day, the even share of sky inside, the eye opens indoors by day.
DAYSKY = (.52, .57, .625); INDOOR = .30; EYE = .6
def look(path=(DH_PROJECT + "/Assets/Campaign/Look/CampaignLook.cs")):
    """every hour of CampaignLook.cs as numbers"""
    s = open(path, encoding="utf-8").read(); o = {}
    for name, body in re.findall(r"public Hour (\w+)=new Hour\s*\{(.*?)\n        \};", s, re.S):
        d = {k: tuple(float(x.strip("f ")) for x in v.split(",")) for k, v in re.findall(r"(\w+)=new Color\(([^)]*)\)", body)}; d.update({k: float(v) for k, v in re.findall(r"(\w+)=(-?[\d.]+)f?(?=[,\s}])", body)}); o[name] = d
    g = {k: float(v) for k, v in re.findall(r"public float (\w+)=(-?[\d.]+)f;", s)}; return o, g
