# Creates / extends Reports/ProductionStatus.json from the manifest. Never resets existing entries.
import json, os, datetime
AP = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
man = json.load(open(os.path.join(AP, 'Brief', 'ASSET_MANIFEST.json'), encoding='utf-8'))
path = os.path.join(AP, 'Reports', 'ProductionStatus.json')
st = json.load(open(path, encoding='utf-8')) if os.path.exists(path) else {
    'schema': 'DebtHunt.ArtProduction.Status/1', 'batch_order': ['02', '03', '04', '05', '01', '06'],
    'statuses': ['PENDING', 'IN_PROGRESS', 'COMPLETED', 'NEEDS_REVIEW', 'BLOCKED'], 'assets': {}}
n_a = n_v = 0
for a in man['assets']:
    if not a.get('batch') or a.get('action') == 'KEEP':
        continue
    n_a += 1
    e = st['assets'].setdefault(a['asset_id'], {'name': a['name'], 'batch': a['batch'][:2], 'category': a['category'],
                                               'status': 'PENDING', 'variants': {}})
    for i in range(1, int(a['variants']) + 1):
        n_v += 1
        vid = f'V{i:02d}'
        e['variants'].setdefault(vid, {'variant_id': f"{a['asset_id']}_{vid}", 'status': 'PENDING', 'source': None,
                                       'exports': [], 'textures': [], 'previews': [], 'triangles': {},
                                       'validation': {}, 'notes': []})
st['totals'] = {'assets': n_a, 'variants': n_v}
st['updated'] = datetime.datetime.now().isoformat(timespec='seconds')
json.dump(st, open(path, 'w', encoding='utf-8'), indent=1)
print('status', n_a, n_v)
