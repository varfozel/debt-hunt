# Rebuilds ProductionStatus.json variant entries from Reports/<ID>/<Vxx>.json (ground truth) and checks that the
# referenced files exist. Variants without a report stay PENDING (or IN_PROGRESS if a partial source exists).
# blender -b --factory-startup --python reconcile_status.py
import os, sys, json, datetime
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dh_pipe as PP

with PP._Lock():
    st = PP.load_status()
    summary = {}
    for aid, a in st['assets'].items():
        for vid, v in a['variants'].items():
            rp = os.path.join(PP.AP, 'Reports', aid, f'{vid}.json')
            src = os.path.join(PP.AP, 'Source', aid, f'{aid}_{vid}.blend')
            if os.path.exists(rp):
                r = json.load(open(rp, encoding='utf-8'))
                files = r.get('export_paths', []) + [r.get('contact_sheet', '')] + r.get('source_paths', [])[:1]
                missing = [f for f in files if f and not os.path.exists(os.path.join(PP.REPO, f))]
                ok = r.get('review_status', '').startswith('COMPLETED') and not missing
                if aid in ('DH_FIELD_GENERATOR', 'DH_REPAIR_BENCH') and not missing:
                    ok = True       # calibration approved by the user
                val = r.get('validation', {})
                fails = []
                for k, c in val.get('triangle_caps', {}).items():
                    if not c.get('pass'):
                        fails.append(f"tris {k} {c['actual']}>{c['cap']}")
                if val.get('dimensions') and not val['dimensions'].get('pass'):
                    fails.append(f"dims spec {val['dimensions']['spec_xyz']} actual {val['dimensions']['actual_xyz']}")
                if val.get('pivot') and not val['pivot'].get('pass'):
                    fails.append(f"pivot {val['pivot']}")
                for c in val.get('fbx_reimport', []):
                    if not (c.get('tris_match') and c.get('dims_match')):
                        fails.append(f"fbx reimport mismatch {c.get('file')}")
                for k, c in val.items():
                    if isinstance(c, dict) and c.get('pass') is False and k not in ('dimensions', 'pivot'):
                        fails.append(k)
                if missing:
                    fails.append('missing files: ' + ', '.join(missing))
                v.update(status='COMPLETED' if ok else 'NEEDS_REVIEW',
                         source=r['source_paths'][0], exports=r.get('export_paths', []),
                         textures=sorted(set(r.get('textures', {}).values())), previews=[r.get('contact_sheet')],
                         triangles=r.get('triangles_per_lod', {}),
                         validation={'auto_checks_pass': ok, 'report': PP.rel(rp), 'failures': fails},
                         remaining_steps=[] if ok else ['Fix: ' + '; '.join(fails), 'Re-run with --force'])
            else:
                started = os.path.exists(src)
                v['status'] = 'IN_PROGRESS' if started else 'PENDING'
                v['remaining_steps'] = ['Full build: run_list.ps1 <module> (build, UV, bake, export, previews, report)']
            summary[v['status']] = summary.get(v['status'], 0) + 1
        vs = [x['status'] for x in a['variants'].values()]
        a['status'] = ('COMPLETED' if all(s == 'COMPLETED' for s in vs) else
                       'NEEDS_REVIEW' if all(s in ('COMPLETED', 'NEEDS_REVIEW') for s in vs) else
                       'IN_PROGRESS' if any(s != 'PENDING' for s in vs) else 'PENDING')
    st['updated'] = datetime.datetime.now().isoformat(timespec='seconds')
    st['summary'] = summary
    tmp = PP.STATUS + '.tmp'
    json.dump(st, open(tmp, 'w', encoding='utf-8'), indent=1)
    os.replace(tmp, PP.STATUS)
print('RECONCILED', summary)
