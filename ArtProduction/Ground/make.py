"""Makes the pictures of ground and needles.

  python make.py --list                  what there is
  python make.py Meadow                  one of them, into out/
  python make.py Meadow --install        and copies it into the project
  python make.py --all
  python make.py Meadow --library D:/cc0
"""
import argparse
import shutil
import sys
import time
from pathlib import Path
import kit
import needles
import small
import surfaces

GROUND, CANOPY, LOOK = 'Art/VisualPrototype/Canopy/Ground', 'Art/VisualPrototype/Canopy', 'Campaign/Look'
# name: module that makes it, folder in Assets, what it is
PICTURES = {
    'ForestFloor': (surfaces, GROUND, 'ground under trees'),
    'Meadow': (surfaces, GROUND, 'ground of clearings'),
    'Moss': (surfaces, GROUND, 'moss between them'),
    'SwampMud': (surfaces, GROUND, 'swamp'),
    'MossyStone': (surfaces, GROUND, 'slopes and rock'),
    'TrailDirt': (surfaces, GROUND, 'roads and worn earth around houses'),
    'Breakup': (small, GROUND, 'noise against the repeat of the tiles'),
    'SpruceSpray': (needles, CANOPY, 'needles of spruces'),
    'PineSpray': (needles, CANOPY, 'needles of pines'),
    'Splash': (small, LOOK, 'crown of a rain drop'),
    'StoneDetail': (surfaces, LOOK + '/Stone', 'fine relief of the big boulders'),
}


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('names', nargs='*')
    p.add_argument('--list', action='store_true')
    p.add_argument('--all', action='store_true')
    p.add_argument('--install', action='store_true')
    p.add_argument('--library', type=Path, default=kit.LIBRARY)
    a = p.parse_args()
    if a.list or not (a.names or a.all):
        for name, (module, folder, what) in PICTURES.items():
            print(f'{name:12} {what:40} {module.__name__}.py  Assets/{folder}')
        return
    unknown = [n for n in a.names if n not in PICTURES]
    if unknown:
        sys.exit(f'unknown: {", ".join(unknown)}. python make.py --list shows the names.')
    kit.LIBRARY = a.library
    kit.OUT.mkdir(exist_ok=True)
    for name in PICTURES if a.all else a.names:
        module, folder, _ = PICTURES[name]
        start = time.time()
        files = module.make(name)
        print(f'{name}: {", ".join(files)}, {time.time() - start:.0f} s')
        if a.install:
            target = kit.ASSETS / folder
            if not target.is_dir():
                sys.exit(f'{target} does not exist. This folder has to lie in ArtProduction/Ground of the project.')
            for f in files:
                shutil.copyfile(kit.OUT / f, target / f)
            print(f'  copied to Assets/{folder}')


if __name__ == '__main__':
    main()
