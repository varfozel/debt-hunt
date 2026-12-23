# Shared settings for rigid pickups (Visual meshes): centred pivot at the collider centre, envelope = collider max.
PIVOT = 'centre'
FIT_MAX = 0.2
DIM_WITHIN = True
INTEGRATION = ['Replace the Visual child mesh only (MeshFilter/MeshRenderer); keep collider, identity, scripts and BorealCoop GUID.',
               'Codex: check import axes against the current Visual child and reproduce its seat; test both bounds-scaled copies '
               '(PrototypeHands .12 / remote .17) and the ground pose.']
