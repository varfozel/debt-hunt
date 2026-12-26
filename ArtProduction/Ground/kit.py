"""Shared by the scripts of this folder: where things lie, colour, loading and saving."""
import os
for _name in ('OMP_NUM_THREADS', 'OPENBLAS_NUM_THREADS', 'MKL_NUM_THREADS'):
    os.environ.setdefault(_name, '4')
from pathlib import Path
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
OUT = HERE / 'out'                          # new pictures wait here until they are installed
ASSETS = HERE.parents[1] / 'Assets'         # this folder is <project>/ArtProduction/Ground
LIBRARY = HERE / 'library'                  # make.py --library can point somewhere else
LUMA = np.array([.2126, .7152, .0722], np.float32)


def linear(c):
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    return np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)


def bright(c):
    """Brightness of a linear picture, with a last axis of one."""
    return (c @ LUMA)[..., None]


def read(source, size=2048, mode='RGB'):
    """A file or a Pillow picture as numbers from 0 to 1, always with a last axis."""
    image = source if isinstance(source, Image.Image) else Image.open(source)
    if image.mode in ('I;16', 'I;16B', 'I'):
        a = np.asarray(image, np.float32)
        a = a / 65535. if a.max() > 255 else a / 255.
        image = Image.fromarray(a)
        if image.size[0] != size:
            image = image.resize((size, size), Image.LANCZOS)
        return np.asarray(image, np.float32)[..., None]
    image = image.convert(mode)
    if image.size[0] != size:
        image = image.resize((size, size), Image.LANCZOS)
    a = np.asarray(image, np.float32) / 255
    return a if a.ndim == 3 else a[..., None]


def bytes_of(a):
    return (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)


def soften(a, sigma):
    """Gaussian blur that wraps around, so that a tile stays a tile."""
    h, w = a.shape[:2]
    fy, fx = np.fft.fftfreq(h)[:, None], np.fft.rfftfreq(w)[None]
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (fx * fx + fy * fy))
    layers = [np.fft.irfft2(np.fft.rfft2(a[..., i]) * g, s=(h, w)) for i in range(a.shape[2])]
    return np.stack(layers, -1).astype(np.float32)


def stretch(h):
    """Full range from 0 to 1, without the outermost hundredth on both sides."""
    low, high = np.percentile(h, [1, 99])
    return ((h - low) / (high - low)).clip(0, 1)


def find(name, needs=('colour', 'normal', 'height')):
    """The pictures of one Poly Haven or ambientCG surface. They may lie directly in its folder or in a folder "textures" inside."""
    places = [LIBRARY / name] + [LIBRARY / p / name for p in ('polyhaven', 'polyhaven/textures', 'ambientcg', 'ambientcg/materials')]
    folder = next((p for p in places if p.is_dir()), None)
    if not folder:
        raise SystemExit(f'"{name}" is missing. Put its folder into {LIBRARY} or give another place with --library. Links are in README.md.')
    files = [p for p in sorted(folder.rglob('*')) if p.suffix.lower() in ('.jpg', '.jpeg', '.png', '.tif')]

    def pick(*words):
        return next((p for w in words for p in files if w in p.name), None)
    found = dict(colour=pick('_diff_', '_Color'), normal=pick('_nor_gl_', '_NormalGL'), height=pick('_disp_', '_Displacement'),
                 packed=pick('_arm_'), occlusion=pick('_ao_', '_AmbientOcclusion'), roughness=pick('_rough_', '_Roughness'))
    for k in needs:
        if not found[k]:
            raise SystemExit(f'{folder} has no {k} picture (JPG or PNG)')
    return found
