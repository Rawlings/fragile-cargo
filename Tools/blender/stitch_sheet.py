"""Stitch Logs/blender/anims/<Clip>_<i>.png into one contact sheet. Blender -b -P stitch_sheet.py -- DIR OUT.png"""
import bpy, sys, os, numpy as np
d, out = sys.argv[sys.argv.index("--") + 1:][:2]
names = ["JumpUp", "Fall", "Land", "CarryIdle", "CarryWalk", "Push", "Pickup", "Stumble"]
rows = []
for n in names:
    ims = []
    for i in range(3):
        im = bpy.data.images.load(os.path.join(d, f"{n}_{i}.png")); w, h = im.size
        ims.append(np.array(im.pixels[:]).reshape(h, w, 4))
    rows.append(np.concatenate(ims, 1))
half = len(rows) // 2
sheet = np.concatenate([np.concatenate(rows[:half], 0), np.concatenate(rows[half:], 0)], 1)
img = bpy.data.images.new("s", sheet.shape[1], sheet.shape[0]); img.pixels = sheet.ravel(); img.filepath_raw = out; img.file_format = 'PNG'; img.save()
