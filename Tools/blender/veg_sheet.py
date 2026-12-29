"""Stack contact-sheet PNGs vertically into one proof image: Blender -b -P veg_sheet.py -- OUT.png IN1.png IN2.png ... (rows padded to the widest; keeps shots/ small)."""
import bpy, sys, numpy as np
out, *ins = sys.argv[sys.argv.index("--") + 1:]
rows = []
for f in ins:
    im = bpy.data.images.load(f); w, h = im.size; rows.append(np.array(im.pixels[:]).reshape(h, w, 4))
W = max(r.shape[1] for r in rows)
pad = lambda r: np.concatenate([r, np.tile(np.array([0.67, 0.70, 0.73, 1.0]), (r.shape[0], W - r.shape[1], 1))], 1) if r.shape[1] < W else r
sheet = np.concatenate([pad(r) for r in rows[::-1]], 0)    # image rows are bottom-up: reverse so the first input ends on top
img = bpy.data.images.new("s", W, sheet.shape[0]); img.pixels = sheet.ravel(); img.filepath_raw = out; img.file_format = 'PNG'; img.save()
