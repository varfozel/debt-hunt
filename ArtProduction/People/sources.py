"""<work>/deliver/people/SOURCES.txt: what the people are made from, plain facts; the list of fabrics comes from what the painting really read"""
import os as _os; DH_WORK = _os.environ.get("DH_WORK", "D:/dh"); DH_LIBRARY = _os.environ.get("DH_LIBRARY", "D:/library")  # folders: change here or in the environment
import json,glob,os
NAME=dict(d1='Debtor_1',d2='Debtor_2',d3='Debtor_3',d4='Debtor_4',col='Collector'); used={}; idx={}
for f in glob.glob((DH_WORK + '/people/data/*_used.json')):
    w=os.path.basename(f).split('_')
    for i in json.load(open(f)): used.setdefault(i,set()).add(NAME[w[0]] if w[1]=='body' else NAME[w[0]].replace('Debtor','Arms'))
for lib in ('polyhaven','ambientcg'):
    for l in open(f'{DH_LIBRARY}/{lib}/index.jsonl',encoding='utf-8'):
        try: d=json.loads(l)
        except ValueError: continue
        idx.setdefault(str(d.get('id')),d)
r=[]
for i in sorted(used):
    d=idx[i]; r.append(f"- {d['name']} ({dict(polyhaven='Poly Haven',ambientcg='ambientCG')[d['src']]}), {d.get('page')}, {d['license']}. Used for: {', '.join(sorted(used[i]))}")
bad=[i for i in used if idx[i]['license']!='CC0']
missing=[n for k,n in NAME.items() if not os.path.exists(f'{DH_WORK}/people/data/{k}_body_used.json')]
t=f'''DEBT HUNT, THE PEOPLE: WHAT THEY ARE MADE FROM
Debtor_1 to Debtor_4, Arms_1 to Arms_4, Collector and their movements. The raven, the werewolf and everything else in the game are not covered here.

Bought: nothing. Downloaded for this: nothing, all of it was in {DH_LIBRARY} already. Everything from other people is CC0 1.0{': ALL EXCEPT '+', '.join(bad) if bad else ', without exception'}. Everything else is own work, calculated by the scripts in {DH_WORK}/people.

BODIES, HEADS, HANDS
- Shape of the body, head and hands, the skin weights and the joints: MakeHuman base mesh, its shape targets and its default rig, taken from the add-on MPFB 2.0.18.
  Authors: the MakeHuman team. https://github.com/makehumancommunity/mpfb2 and http://www.makehumancommunity.org
  Licence of these data: CC0 1.0 (LICENSE.ASSETS.md in the add-on). The program code of the add-on is GPLv3; it was only run, none of it is in the game, and the licence says that exported characters are free.
- Changed for every person: height, build, age, the shape of the face, finger spread, thickness of gloves. The skeleton in the game has other bones and names than MakeHuman's (65 bones, own script).
- The way of the closing eyelids (shape Blink) starts from MakeHuman's target "eye closure" (same authors, CC0 1.0) and is then laid on the eyeballs by an own script.
- Eyes, hair, beards, brows: own geometry. Skin, stubble, wrinkles, veins, nails, irises: painted by own scripts, no photographs of people and no scans.
- No face is made after a real person.

CLOTHES, HATS, BAGS, LEDGER
- All own work: own sewing patterns, draped over the body by an own cloth simulation. No garment from a library. No brands, no lettering.

FABRICS (photographed textures, tinted and mixed with own painting; only weave, roughness and brightness are taken from most of them)
{chr(10).join(r)}
- Gloves of Arms_1: the grain and the abrasion of the leather come from the two leather scans above; cut, seams, stitches, folds, strap, buckle, oil and mud are own work. Wool of Arms_2 and Arms_4, skin of Arms_2 and Arms_3: own work, no scan.
- Rubber, buttons, zips, stitches, knitting, dirt and wetness: own scripts.{chr(10)+'- Not painted yet, their fabrics are missing in this list: '+', '.join(missing) if missing else ''}

MOVEMENTS
- Own work (scripts in {DH_WORK}/people/clips): every movement is calculated. No motion capture, no bought or downloaded clips.
  Starting values for the joint angles of walking and running, and the share of each limb in the body weight (after D. A. Winter, Biomechanics and Motor Control of Human Movement), are general textbook knowledge and were typed in by hand. The falls come from an own simulation.
'''
open((DH_WORK + '/deliver/people/SOURCES.txt'),'w',encoding='utf-8',newline='\r\n').write(t); print(t)
