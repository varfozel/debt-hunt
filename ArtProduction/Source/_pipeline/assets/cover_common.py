# Ground-cover patches for DebtHunt/Forest litter (opaque, two-sided shader): single-sided geometry, one 'Meadow' slot,
# linear RGB pigment + AO in vertex colour, alpha 0 at roots / rigid litter ramping to 1 on flexible tips.
import math, random
from mathutils import Matrix, Vector
import dh_geo as G
import dh_materials as DM
import veg_common as V

GREEN = (0.088, 0.148, 0.052)
DRY = (0.32, 0.22, 0.095)
SOIL = (0.084, 0.048, 0.021)
SLOTS = ['Meadow']
MODE = 'bake'
TEX_SIZE = 1024
FIT_MAX = 0.25
PIVOT = 'free'
PIVOT_NOTE = 'Original terrain origin [0,0,0] kept; roots embedded below Y 0 as in the source mesh.'
INTEGRATION = ['Replace the Cover mesh asset (same Cover index); keep Meadow material + DebtHunt/Forest litter shader.',
               'Vertex colour is linear RGB pigment/AO with wind alpha; UV0 bake is optional for this shader.']


def lerp3(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def cover_post_bake(objs, rgb_fn, alpha_fn, rigid_names=()):
    for lod, o in objs.items():
        V.set_wind_colors(o, alpha_fn, rgb_fn)


def height_alpha(z0, z1, power=1.5):
    def f(co, mn):
        t = (co.z - z0) / max(1e-6, (z1 - z0))
        return max(0.0, min(1.0, t)) ** power
    return f
DIM_WITHIN = True
