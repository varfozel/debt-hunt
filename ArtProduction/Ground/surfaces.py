"""The surfaces of the ground and the relief of the big boulders, out of CC0 photographs.

Every surface becomes three pictures:
  <Name>_Albedo.jpg   2048, colour
  <Name>_Normal.jpg   2048, relief, green points up (OpenGL)
  <Name>_Mask.png     1024, G occlusion, B height (the higher surface lies on top where two meet), A smoothness
"""
import subprocess
import sys
import numpy as np
from PIL import Image
from kit import HERE, OUT, bright, bytes_of, find, linear, read, soften, srgb, stretch

# source: the name of the surface at Poly Haven or ambientCG.
# colour: the mean colour in the game, linear. saturation, contrast: 1 leaves the photograph as it is.
# from_height: the source has no occlusion and roughness, both are calculated out of its height.
SURFACES = {
    'ForestFloor': dict(source='forest_leaves_04', colour=(.105, .074, .044), saturation=.62, contrast=1.05),
    'Meadow':      dict(source='sparse_grass',     colour=(.105, .092, .040), saturation=.75, contrast=.95),
    'Moss':        dict(source='Ground068',        colour=(.062, .071, .026), saturation=.85),
    'SwampMud':    dict(source='brown_mud_03',     colour=(.060, .047, .034), saturation=1.1, from_height=True),
    'MossyStone':  dict(source='Ground086',        colour=(.092, .083, .050), saturation=.72),
}
TRAIL = dict(colour=(.082, .060, .041), saturation=.8)
BOULDER = 'rock_boulder_dry'


def even(c, strength):
    """Takes out large bright and dark spots. They would show how often the tile repeats."""
    low = soften(bright(c), 170)
    return c * (low.mean() / np.maximum(low, 1e-3)) ** strength


def save(name, albedo, normal, mask):
    Image.fromarray(bytes_of(srgb(albedo))).save(OUT / f'{name}_Albedo.jpg', quality=91, subsampling=1)
    normal.save(OUT / f'{name}_Normal.jpg', quality=92, subsampling=0)
    Image.fromarray(bytes_of(mask)).save(OUT / f'{name}_Mask.png', optimize=True)
    return [f'{name}_Albedo.jpg', f'{name}_Normal.jpg', f'{name}_Mask.png']


def gloss_from_height(path):
    h = stretch(read(path)[..., 0])
    dents = lambda r: np.maximum(0, soften(h[..., None], r)[..., 0] - h)
    occlusion = np.clip(1 - 2.2 * dents(14) - 1.2 * dents(50), .25, 1)
    roughness = np.clip(.35 + .55 * h, 0, 1)
    return [read(Image.fromarray((a * 255).astype(np.uint8)), 1024)[..., 0] for a in (occlusion, roughness)]


def surface(name, source, colour, saturation=1., contrast=1., from_height=False):
    files = find(source)
    c = even(linear(read(files['colour'])), .65)
    light = bright(c)
    c = light + (c - light) * saturation
    c = np.maximum(c * (np.maximum(light, 1e-4) / light.mean()) ** (contrast - 1), 0)
    c = np.clip(c * (np.array(colour) / c.mean((0, 1))), 0, 1)

    if from_height or not (files['packed'] or files['occlusion'] and files['roughness']):
        occlusion, roughness = gloss_from_height(files['height'])
    elif files['packed']:
        packed = read(files['packed'], 1024)
        occlusion, roughness = packed[..., 0], packed[..., 1]
    else:
        occlusion, roughness = read(files['occlusion'], 1024)[..., 0], read(files['roughness'], 1024)[..., 0]
    h = stretch(read(files['height'], 1024)[..., 0])
    wide = soften(h[..., None], 90)[..., 0]
    h = (h - (wide - wide.mean()) * .6).clip(0, 1)
    mask = np.stack([np.zeros_like(h), np.clip(occlusion, 0, 1), h, (1 - roughness).clip(0, 1)], -1)
    return save(name, c, Image.fromarray(bytes_of(read(files['normal']))), mask)


def trail():
    """The road. trail.py calculates the earth with its stones, leaves and needles out of noise, this gives it the colour of the game."""
    raw = OUT / 'trail'
    if not (raw / 'WetTrail_Mask.png').exists():
        raw.mkdir(parents=True, exist_ok=True)
        print('trail.py runs first, that takes about two minutes')
        subprocess.run([sys.executable, str(HERE / 'trail.py'), str(raw)], check=True)
    c = even(linear(read(raw / 'WetTrail_BaseColor.png')), .5)
    light = bright(c)
    c = np.clip(light + (c - light) * TRAIL['saturation'], 0, 1)
    c = np.clip(c * np.array(TRAIL['colour']) / c.mean((0, 1)), 0, 1)
    mask = read(raw / 'WetTrail_Mask.png', 1024, 'RGBA').copy()
    mask[..., 2] = stretch(mask[..., 2])
    mask[..., 3] = mask[..., 3] * .75 + .03
    mask[..., 0] = 0
    return save('TrailDirt', c, Image.open(raw / 'WetTrail_Normal.png').convert('RGB'), mask)


def boulder():
    """Fine relief that Unity multiplies over the smooth picture of the boulders (material DH_OUTCROP_V03, detail maps)."""
    from scipy.ndimage import gaussian_filter
    files = find(BOULDER, ('colour', 'normal'))
    small = lambda k: Image.open(files[k]).convert('RGB').resize((1024, 1024), Image.LANCZOS)
    c = linear(np.asarray(small('colour'), np.float32) / 255)
    light = c @ np.array((.2126, .7152, .0722))
    wide = gaussian_filter(light, 90, mode='wrap')[..., None]
    own = c / wide * light.mean() / light.mean()
    own = light[..., None] / wide * .45 + own / own.reshape(-1, 3).mean(0) * .55      # half of its own colour is left
    own = np.clip(.5 * (1 + (own / own.reshape(-1, 3).mean(0) - 1) * .95), .06, 1)    # one half means no change
    Image.fromarray((srgb(own) * 255 + .5).astype(np.uint8)).save(OUT / 'StoneDetail.png')
    small('normal').save(OUT / 'StoneDetail_Normal.png')
    return ['StoneDetail.png', 'StoneDetail_Normal.png']


def make(name):
    if name == 'TrailDirt':
        return trail()
    if name == 'StoneDetail':
        return boulder()
    return surface(name, **SURFACES[name])
