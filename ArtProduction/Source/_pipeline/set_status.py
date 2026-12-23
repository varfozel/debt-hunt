# blender -b --factory-startup --python set_status.py -- ASSET_ID VARIANT STATUS [note]
#   or  -- --correction ASSET_ID "text" STATUS
import sys, os, json, datetime
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dh_pipe as PP
a = sys.argv[sys.argv.index('--') + 1:]
if a[0] == '--correction':
  with PP._Lock():
    st = PP.load_status()
    c = st.setdefault('corrections', {})
    c[a[1]] = {'description': a[2], 'status': a[3], 'updated': datetime.datetime.now().isoformat(timespec='seconds')}
    json.dump(st, open(PP.STATUS, 'w', encoding='utf-8'), indent=1)
else:
    kw = {'status': a[2]}
    if len(a) > 3:
        kw['notes'] = [a[3]]
    PP.update_status(a[0], a[1], **kw)
print('status set', a)
