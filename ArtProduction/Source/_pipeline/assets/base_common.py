# Shared settings for Base_0 primitive replacements (cabin parts): centred pivot, unit adapters, trim sheets.
MODE = 'trim'
PIVOT = 'centre'
ADAPTER = True
SPLASH = True
FORWARD = 'Local axes of the original primitive preserved (+Y up). Exterior face noted per asset.'
INTEGRATION = ['Base_0 copied renderer: replace the primitive mesh with *_UnitAdapter.fbx to keep the existing scaled Transform '
               '(no double scale), or use the full-size mesh with a unit-scale Transform. Parent .92 scale unchanged.',
               'Remap material slots in the listed order.']
ORIGINAL_NOTE = 'Base_0 unit primitive (box) x local scale; overlay is the source box.'
FIT_MAX = 0.15
