# DH_SIDE_BAY | SideBay (Long boarded return with framed light, worn paint under drip). Unity 5.6 x 3.4 x 0.407. Shared generator: cabin_bay.py
import cabin_bay as B
from cabin_bay import SLOTS, FINISH_TO_SLOT, SHEETS, materials

ASSET_ID = 'DH_SIDE_BAY'
NAME = 'SideBay'
SEED = 83
MODE = 'trim'
SPLASH = True
CAPS = {'LOD0': 1850, 'LOD1': 560, 'LOD2': 110}
SPEC_DIMS_UNITY = [5.6, 3.4, 0.407]
ORIGINAL_GLB = 'Assets/Art/ProceduralProps/SideBay.glb'
COLLIDERS = [{'type': 'BoxCollider', 'size': [5.6, 3.4, 0.407], 'center': [0, 1.7, 0]}]
ANCHORS = {'GlassCentre': ((0, 0.0, 1.85), 'glazing centre 1.021 x 1.023'), 'Sill': ((0, 0.0, 1.3395), 'broad sill top')}
NOTES = ['Exterior clapboard on Unity +Z (cabin exterior, per manifest), interior boarding on -Z. Glazing slot uses the amber glazing sheet with a small emission mask.',
         'All original cutouts kept: opening, sills at Y 1.298 / 2.402, glass rectangle unchanged.']
INTEGRATION = ['Base_0 copied renderer: remap slots Heartwood, Oak, Glazing; keep BoxCollider.',
               'Codex: verify exterior face direction (+Z local) after the existing 180 degree parent turn.']
VARIANT_NOTES = {'V02': ['B: patched sill, shortened clapboard ends on one side, different board warp seed.']}
VAR = 'V01'


def set_variant(v):
    global VAR
    VAR = v


def build(lod):
    B.build_bay(lod, 5.6, VAR)
