"""Hand-authored LOD chain for our own Blender vegetation (replaces Unity's MeshSimplify for these models).
Reads Assets/_Project/Art/Own/<Family>/<Name>.fbx, writes <Name>_LOD1.fbx / _LOD2.fbx / _LOD3.fbx next to it (same axes/scale/slot order/UV/materials/vertex colours,
so Unity's per-role materials and the object-space fit are identical to LOD0).
  LOD1 (~40 %): bark decimated (collapse, keeps trunk + limb structure); leaf sprigs: ~50 % kept, each scaled about its twig junction so the cluster's leaf AREA is conserved
  LOD2 (~15 %): bark ~20 %; ~45 % of the sprigs as single 2-tri cards (area conserved)
  LOD3 (far impostor, ~3-4 %): trunk + primary limbs only; ~9 % of the sprigs as big 2-tri cards (area conserved, outer-biased so the crown outline holds)
Sprigs are picked by spatial clustering (k-means on card centres) and the representative is the OUTERMOST member (keeps the silhouette).
Non-card foliage (big blobs, e.g. bushes) is decimated instead.
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/lod_chain.py -- Trees/Own_Env_BrMid_01 [Family/Name ...]   (FC_PREVIEW=1 -> Logs/blender/Lod/<Name>.png sheet)"""
import sys, os, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import common as C
import bpy, bmesh
import numpy as np
from mathutils import Vector

LEAFISH = ("leaf", "foliage", "frond", "grass", "flower")   # card foliage; moss/bark/rock/clay/wood are solid meshes -> decimated
# (bark keep, card keep fraction, card -> 2-tri quad?, max linear scale)
LEVELS = {1: (0.34, 0.50, False, 2.0), 2: (0.17, 0.45, True, 2.8), 3: (0.04, 0.16, True, 3.0)}
# small assets (rocks, logs, bushes, ferns, grass: LOD0 < 1500 tris, or FC_LOD_SMALL=1) cannot lose 96 % of a few hundred triangles: gentler keeps, never below MIN_TRIS per material part
LEVELS_SMALL = {1: (0.62, 0.65, False, 1.3), 2: (0.34, 0.42, True, 1.8), 3: (0.15, 0.22, True, 2.2)}
MIN_TRIS = 12
MIN_CARDS = 3
# fraction of the merged sprigs' summed area kept by a LOD2/3 card: 1.0 = exact conservation, lower = less puffy (FC_LOD_AREA overrides; first agent used 0.8 for trees)
AREA = float(os.environ.get("FC_LOD_AREA", "0.7"))


def components(bm, faces):
    """Connected face groups (a sprig card = one group)."""
    seen = set(); groups = []
    for f in faces:
        if f.index in seen: continue
        stack = [f]; g = []; seen.add(f.index)
        while stack:
            cur = stack.pop(); g.append(cur)
            for e in cur.edges:
                for n in e.link_faces:
                    if n.index not in seen and n in fset: seen.add(n.index); stack.append(n)
        groups.append(g)
    return groups


def kmeans(P, K, it=6):
    n = len(P); K = max(1, min(K, n)); idx = np.linspace(0, n - 1, K).astype(int); order = np.lexsort((P[:, 1], P[:, 0], P[:, 2])); C0 = P[order[idx]].copy()
    for _ in range(it):
        d = ((P[:, None, :] - C0[None, :, :]) ** 2).sum(-1); lab = d.argmin(1)
        for k in range(K):
            m = lab == k
            if m.any(): C0[k] = P[m].mean(0)
    d = ((P[:, None, :] - C0[None, :, :]) ** 2).sum(-1); return d.argmin(1), K


def _bbox(obj, evaluated=False):
    if evaluated:
        dg = bpy.context.evaluated_depsgraph_get(); me = obj.evaluated_get(dg).to_mesh(); P = np.array([v.co[:] for v in me.vertices]); obj.evaluated_get(dg).to_mesh_clear()
    else: P = np.array([v.co[:] for v in obj.data.vertices])
    return P.min(0), P.max(0)


def decimate(obj, ratio, keep_extent=0.93):
    """Collapse-decimate to `ratio` of the triangles, but never at the price of the part's silhouette: thin trunks/stems vanish first under collapse (a floating crown), so the ratio is raised until
    the part still spans `keep_extent` of its original bounding box in every axis."""
    bpy.context.view_layer.objects.active = obj; obj.select_set(True)
    lo0, hi0 = _bbox(obj); ext0 = np.maximum(hi0 - lo0, 1e-6)
    md = obj.modifiers.new("d", 'DECIMATE'); md.decimate_type = 'COLLAPSE'; md.use_collapse_triangulate = True
    r = max(0.01, min(1.0, ratio))
    while True:
        md.ratio = r
        lo, hi = _bbox(obj, True)
        if r >= 0.999 or np.all((hi - lo) >= ext0 * keep_extent): break
        r = min(1.0, r * 1.25 + 0.01)
    bpy.ops.object.modifier_apply(modifier=md.name)


def tris(me): return sum(len(p.vertices) - 2 for p in me.polygons)


def few_big_leaves(obj):
    bm = bmesh.new(); bm.from_mesh(obj.data); seen = set(); sizes = []
    for f in bm.faces:
        if f.index in seen: continue
        st = [f]; seen.add(f.index); n = 0
        while st:
            c = st.pop(); n += 1
            for e in c.edges:
                for q in e.link_faces:
                    if q.index not in seen: seen.add(q.index); st.append(q)
        sizes.append(n)
    bm.free()
    return len(sizes) <= 24 and sum(sizes) / max(1, len(sizes)) > 8


def lod_leaf(obj, keep, quad, smax, centre, lo, hi, level):
    """Merge the sprig cards of the leaf-material faces into fewer, larger ones (area conserved) - done in place on `obj`'s mesh (leaf faces only)."""
    global fset
    me = obj.data; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    uv = bm.loops.layers.uv.active
    faces = list(bm.faces); fset = set(faces)
    groups = components(bm, faces)
    N = len(groups)
    if N == 0: bm.to_mesh(me); bm.free(); return N, 0
    cen = np.array([np.mean([v.co[:] for f in g for v in f.verts], axis=0) for g in groups]); area = np.array([sum(f.calc_area() for f in g) for g in groups])
    big = np.array([len(g) > 6 for g in groups])   # a sprig card is 4 quads; larger pieces are blobs, handled by the caller
    K = max(min(N, MIN_CARDS), int(round(N * keep)))
    lab, K = kmeans(cen, K)
    rel = cen - centre
    keepers = []; scale = {}
    for k in range(K):
        m = np.where(lab == k)[0]
        if len(m) == 0: continue
        rep = m[np.argmax((rel[m] ** 2).sum(1) + rel[m, 2] * 0.0)]   # outermost member: preserves the crown outline
        keepers.append(rep); scale[rep] = min(smax, (1.0 if level < 2 else AREA) * math.sqrt(area[m].sum() / max(area[rep], 1e-9)))   # far levels: sprigs overlap in LOD0, so conserve ~80 % of the area
    keep_set = set(keepers); kill = []
    for gi, g in enumerate(groups):
        if gi in keep_set:
            # pivot = the twig junction = the vertex shared by all 4 quads (valence 4); else the centroid
            vs = {v for f in g for v in f.verts}
            piv = None
            for v in vs:
                if len(v.link_faces) == 4 and all(f in g for f in v.link_faces): piv = v.co.copy(); break
            if piv is None: piv = Vector(cen[gi])
            if level >= 2: piv = Vector(cen[gi])   # far levels: scale about the card centre (no outward growth of the crown)
            s = scale[gi]
            for v in vs: v.co = piv + (v.co - piv) * s
            # keep the card inside the LOD0 crown box: translate (never distort) it back in
            clo = Vector((min(v.co[i] for v in vs) for i in range(3))); chi = Vector((max(v.co[i] for v in vs) for i in range(3))); sh = Vector((0, 0, 0))
            for i in range(3):
                if chi[i] > hi[i]: sh[i] = hi[i] - chi[i]
                elif clo[i] < lo[i]: sh[i] = lo[i] - clo[i]
                if chi[i] - clo[i] > hi[i] - lo[i]: sh[i] = 0
            for v in vs: v.co += sh
            if quad and len(g) <= 8:
                bv = [v for v in vs if any(len(e.link_faces) == 1 or any(n not in g for n in e.link_faces) for e in v.link_edges)]   # card boundary
                corners = []; nrm = Vector((0, 0, 0))
                for f in g: nrm += f.normal
                nrm.normalize()
                if len(g) == 4 and sum(1 for v in vs if len(v.link_faces) == 1) == 4:   # the tree sprig: its 4 outer corners, ordered around the centre (unchanged from the first Br* pass)
                    corners = [v for v in vs if len(v.link_faces) == 1]
                    c0 = sum((v.co for v in corners), Vector()) / 4; ref = (corners[0].co - c0).normalized(); ax2 = nrm.cross(ref)
                    corners.sort(key=lambda v: math.atan2((v.co - c0).dot(ax2), (v.co - c0).dot(ref)))
                elif len(bv) >= 4:
                    P = np.array([v.co[:] for v in bv]); c0n = P.mean(0); U, S, Vt = np.linalg.svd(P - c0n); ax = Vt[0]; ay = Vt[1]
                    uu = (P - c0n) @ ax; vv = (P - c0n) @ ay
                    for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1)):
                        sc_ = sx * uu / (np.abs(uu).max() + 1e-9) + sy * vv / (np.abs(vv).max() + 1e-9); corners.append(bv[int(sc_.argmax())])
                if len(set(corners)) == 4:
                    lcols = {}; luv = {}
                    for f in g:
                        for l in f.loops:
                            if l.vert in corners: luv[l.vert] = l[uv].uv.copy()
                    colay = bm.loops.layers.color.active; cc = {}
                    if colay:
                        for f in g:
                            for l in f.loops:
                                if l.vert in corners: cc[l.vert] = tuple(l[colay])
                    flip = nrm.dot((corners[1].co - corners[0].co).cross(corners[2].co - corners[1].co)) < 0
                    cs = corners[::-1] if flip else corners
                    nf = bm.faces.new(cs); nf.smooth = True; nf.material_index = g[0].material_index
                    for l in nf.loops:
                        l[uv].uv = luv[l.vert]
                        if colay: l[colay] = cc[l.vert]
                    kill.extend(g)
        else:
            kill.extend(g)
    bmesh.ops.delete(bm, geom=list(set(kill)), context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(me); bm.free(); me.update()
    return N, len(keepers)


def components_all(bm):
    """Connected face groups of the whole mesh (index-safe)."""
    bm.faces.index_update(); seen = set(); groups = []
    for f in bm.faces:
        if f.index in seen: continue
        stack = [f]; g = []; seen.add(f.index)
        while stack:
            cur = stack.pop(); g.append(cur)
            for e in cur.edges:
                for n in e.link_faces:
                    if n.index not in seen: seen.add(n.index); stack.append(n)
        groups.append(g)
    return groups


def thin_spines(o, level):
    """Spine tufts are disjoint 9-12 tri cones: edge collapse cannot reduce them. Keep every k-th tuft (k = 2 / 4 / 12 at LOD1/2/3, at least 3 left) so far cacti lose the spine fuzz."""
    me = o.data; bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    groups = components_all(bm); k = {1: 2, 2: 4, 3: 12}.get(level, 1)
    kill = []
    for i, g in enumerate(groups):
        if i % k != 0 and len(groups) // k >= 3: kill.extend(g)
    bmesh.ops.delete(bm, geom=list(set(kill)), context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(me); bm.free(); me.update()


def build_lod(src_path, level, out_path):
    C.reset(); bpy.ops.import_scene.fbx(filepath=src_path)
    bpy.context.tool_settings.mesh_select_mode = (False, False, True)   # face select: in vertex mode the slot-split also grabbed faces of other slots that share vertices (Desert_Mesa_01 exported a leftover mixed part)
    obj = [o for o in bpy.data.objects if o.type == 'MESH'][0]
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = obj; obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)   # importer's Y-up -> Z-up rotation baked into the mesh: same space as the authoring scripts, so export_fbx matches LOD0
    mats = [m.name.split(".")[0] for m in obj.data.materials]
    t0 = tris(obj.data)
    bark_keep, card_keep, quad, smax = (LEVELS_SMALL if (t0 < 1500 or os.environ.get("FC_LOD_SMALL") == "1") else LEVELS)[level]
    # split by material slot so each part is processed on its own, then re-join in the original slot order
    bpy.context.view_layer.objects.active = obj; bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='DESELECT'); bpy.ops.object.mode_set(mode='OBJECT')
    parts = []
    for si, mn in enumerate(mats):
        if len(mats) == 1 or not any(q.material_index == si for q in obj.data.polygons): continue   # nothing to separate / unused slot
        if len({q.material_index for q in obj.data.polygons}) == 1: break
        bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = obj; obj.select_set(True)
        for p in obj.data.polygons: p.select = (p.material_index == si)
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    byslot = {}
    for o in objs:
        if len(o.data.polygons): byslot[o.data.polygons[0].material_index] = o
    allc = np.array([v.co[:] for o in objs for v in o.data.vertices]); centre = Vector(((allc[:, 0].min() + allc[:, 0].max()) / 2, (allc[:, 1].min() + allc[:, 1].max()) / 2, allc[:, 2].min() + (allc[:, 2].max() - allc[:, 2].min()) * 0.5))
    lo = Vector(allc.min(0)) ; hi = Vector(allc.max(0))
    info = {}
    for si, mn in enumerate(mats):
        o = byslot.get(si)
        if o is None: continue
        leafish = any(k in mn.lower() for k in LEAFISH)
        if leafish:
            nbefore = tris(o.data)
            if few_big_leaves(o):   # palm fronds / heliconia blades / fern fronds: few, distinctive, individually visible -> keep every one, decimate (extent-preserving), do not merge into fat cards
                decimate(o, max(card_keep, MIN_TRIS * 8 / max(1, nbefore)), 0.72); info[mn] = ("keep-all", 0); continue
            n, k = lod_leaf(o, card_keep, quad, smax, centre, lo, hi, level)
            info[mn] = (n, k)
            if tris(o.data) > nbefore * (card_keep * 1.6 if not quad else 1) and level > 0 and n > 0 and k == 0: decimate(o, card_keep)
        elif mn == "Spine" and level >= 1 and tris(o.data) > 60:
            thin_spines(o, level)
        else:
            decimate(o, max(bark_keep, min(1.0, MIN_TRIS / max(1, tris(o.data)))))
    for o in list(bpy.data.objects):   # the emptied original must not be exported
        if o.type == 'MESH' and len(o.data.polygons) == 0: bpy.data.objects.remove(o, do_unlink=True)
    # re-join in slot order (slot 0 first) so submesh order == LOD0
    bpy.ops.object.select_all(action='DESELECT')
    order = [byslot[i] for i in sorted(byslot)]
    for o in order: o.select_set(True)
    bpy.context.view_layer.objects.active = order[0]; bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active; j.name = os.path.basename(out_path)[:-4]
    # join appends parts in object-list order, not slot order: Unity builds submeshes in face-appearance order, so sort faces by material slot or the roles swap (desert barrel cactus rendered rock-brown)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.sort_elements(type='MATERIAL', elements={'FACE'}); bpy.ops.object.mode_set(mode='OBJECT')
    t1 = tris(j.data)
    b1 = np.array([v.co[:] for v in j.data.vertices]); d0 = np.linalg.norm(allc.max(0) - allc.min(0)); d1 = np.linalg.norm(b1.max(0) - b1.min(0)); cd = np.linalg.norm((b1.max(0) + b1.min(0)) / 2 - (allc.max(0) + allc.min(0)) / 2)
    print("BBOX", os.path.basename(out_path), "size x%.2f" % (d1 / d0), "centre shift %.2f of size" % (cd / d0), "" if (0.8 <= d1 / d0 <= 1.2 and cd / d0 <= 0.12) else "  <-- Unity would reject (falls back to MeshSimplify)")
    if os.path.exists(out_path): os.chmod(out_path, 0o644)
    C.export_fbx(out_path)
    return j, t0, t1


def alpha_mat(T3):
    m = T3.leaf_material(); nt = m.node_tree; b = nt.nodes["Principled BSDF"]; out = nt.nodes["Material Output"]
    tr = nt.nodes.new("ShaderNodeBsdfTransparent"); mx = nt.nodes.new("ShaderNodeMixShader"); img = [n for n in nt.nodes if n.type == 'TEX_IMAGE'][0]
    nt.links.new(img.outputs["Alpha"], mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(b.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs["Surface"])
    try: m.surface_render_method = 'DITHERED'
    except Exception: pass
    return m


def sheet(nm, out, res=520):
    """LOD0..3 side by side (same camera, leaf alpha texture on) -> one PNG."""
    import props_trees3 as T3
    C.reset(); T3.make_leaf_png(); base = f"{C.root()}/Assets/_Project/Art/Own"; objs = []
    for i, suf in enumerate(("", "_LOD1", "_LOD2", "_LOD3")):
        before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=f"{base}/{nm}{suf}.fbx")
        for o in set(bpy.data.objects) - before:
            if o.type != 'MESH': continue
            o.location.x = i * 1.0; objs.append(o)
            o.data.materials.clear(); o.data.materials.append(C.mat("Bark")); o.data.materials.append(alpha_mat(T3))
    bb = [(o.matrix_world @ Vector(c))[:] for o in objs for c in o.bound_box]; H = max(b[2] for b in bb); W = max(b[0] for b in bb[:8]) - min(b[0] for b in bb[:8])
    gap = W * 1.15
    for i, o in enumerate(objs): o.location.x = (i - 1.5) * gap
    sc = bpy.context.scene
    try: sc.render.engine = 'BLENDER_EEVEE'
    except Exception: sc.render.engine = 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x = res * 2; sc.render.resolution_y = res // 2 * 1; sc.render.film_transparent = False
    for m in bpy.data.materials:
        if m.name.startswith("Leaf"):
            try: m.surface_render_method = 'DITHERED'
            except Exception: pass
    w = bpy.data.worlds.new("w2"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .7, .9, 1); sc.world = w
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sun.data.energy = 4; sun.rotation_euler = (math.radians(50), 0, math.radians(30)); bpy.context.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
    cam.data.ortho_scale = gap * 4.3; sc.view_settings.view_transform = 'Standard'; cam.location = (0, -60, H * 0.5); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.render.resolution_x = 1600; sc.render.resolution_y = int(1600 * (H * 1.1) / cam.data.ortho_scale)
    sc.render.filepath = out; os.makedirs(os.path.dirname(out), exist_ok=True); bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:]
    base = f"{C.root()}/Assets/_Project/Art/Own"; man = {}
    for nm in names:
        src = f"{base}/{nm}.fbx"; row = {}
        for lv in (1, 2, 3):
            out = f"{base}/{nm}_LOD{lv}.fbx"
            j, t0, t1 = build_lod(src, lv, out); row[f"LOD{lv}"] = t1; row["LOD0"] = t0
        print("LODTRIS", nm, json.dumps(row)); man[nm] = row
        if os.environ.get("FC_PREVIEW"): sheet(nm, f"{C.root()}/Logs/blender/Lod/{os.path.basename(nm)}.png")
    mp = f"{C.root()}/Logs/blender/lod_manifest.json"; os.makedirs(os.path.dirname(mp), exist_ok=True)
    old = json.load(open(mp)) if os.path.exists(mp) else {}; old.update(man); json.dump(old, open(mp, "w"), indent=1)
