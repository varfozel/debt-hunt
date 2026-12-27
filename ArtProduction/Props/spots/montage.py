"""python montage.py FOLDER OUT.jpg WIDTH COLUMNS name name ...      pictures of the lab side by side"""
import sys
from PIL import Image, ImageDraw
folder, out, w, cols, *names = sys.argv[1:]; w, cols = int(w), int(cols); ims = [Image.open(f"{folder}/{n}.png").convert("RGB") for n in names]; h = round(w * ims[0].size[1] / ims[0].size[0]); sheet = Image.new("RGB", (cols * w, -(-len(ims) // cols) * h))
for i, (n, im) in enumerate(zip(names, ims)): x, y = i % cols * w, i // cols * h; sheet.paste(im.resize((w, h), Image.LANCZOS), (x, y)); ImageDraw.Draw(sheet).text((x + 4, y + 3), n, fill=(255, 255, 0))
sheet.save(out, quality=90)
