using System.Collections.Generic;
using FragileCargo.Core.Build;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Visuals for player-built pieces (Docs/design/ART_BASELINE.md: real wood textures, weathered, chunky). Built at runtime from the same
    /// <see cref="BuildLayout"/> parts the host builds colliders from, merged into one mesh per material; visual only (no colliders).
    /// Materials: <c>Resources/Build/Build_Planks|Build_Logs</c> (Poly Haven bridge wood, made by AmazonBuildSetup) when present, otherwise baked
    /// procedural textures. Registers itself with <see cref="BuildVisuals.Create"/>; Networking never references this assembly.
    /// </summary>
    public static class BuildPiecesArt
    {
        private const float Tile = 1.1f;
        private static readonly Material[] Materials = new Material[7];
        private static Material _ghostGood, _ghostBad;
        private static readonly Dictionary<string, Mesh> DebrisMeshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material[]> DebrisMaterials = new Dictionary<string, Material[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            BuildVisuals.Create = Create;
            for (int i = 0; i < Materials.Length; i++) Materials[i] = null;
            _ghostGood = _ghostBad = null;
            DebrisMeshes.Clear();
            DebrisMaterials.Clear();
        }

        public static Material MaterialFor(BuildPart.MaterialKind kind)
        {
            Material cached = Materials[(int)kind];
            if (cached != null) return cached;
            Material m = null;
            switch (kind)
            {
                case BuildPart.MaterialKind.Plank:
                    m = Resources.Load<Material>("Build/Build_Planks") ?? ArtMaterials.Textured(ArtTextures.Planks(true), new Color(1.05f, 0.92f, 0.78f), 0.12f);
                    break;
                case BuildPart.MaterialKind.Log:
                    m = Resources.Load<Material>("Build/Build_Logs") ?? ArtMaterials.Textured(ArtTextures.Plywood(), new Color(0.62f, 0.50f, 0.38f), 0.1f);
                    break;
                case BuildPart.MaterialKind.Rope:
                    m = ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.95f, 0.8f, 0.52f), 0.05f);
                    break;
                case BuildPart.MaterialKind.Rubber:
                    m = ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.2f, 0.2f, 0.21f), 0.3f, 0f);
                    break;
                case BuildPart.MaterialKind.Metal:
                    m = ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.9f, 0.9f, 0.95f), 0.35f, 0.5f);
                    break;
                case BuildPart.MaterialKind.Barrel:
                    m = ArtMaterials.Textured(ArtTextures.Steel(), new Color(0.95f, 0.4f, 0.17f), 0.22f, 0.15f);
                    break;
                case BuildPart.MaterialKind.Tarp:
                    m = ArtMaterials.Textured(ArtTextures.Canvas(), new Color(0.32f, 0.62f, 0.78f), 0.08f);
                    break;
            }

            Materials[(int)kind] = m;
            return m;
        }

        private static IBuildVisual Create(BuildKind kind, IReadOnlyList<BuildPart> parts, float length, Transform parent) => new PieceVisual(kind, parts, length, parent);

        // ---- ghost ---------------------------------------------------------------------------------------------------------

        /// <summary>A see-through copy of a piece for the placement preview (all parts, one translucent material). Destroy the returned object when done.</summary>
        public static GameObject BuildGhost(IReadOnlyList<BuildPart> parts, Transform parent, out Renderer[] renderers)
        {
            var root = new GameObject("BuildGhost");
            if (parent != null) root.transform.SetParent(parent, false);
            var list = new List<Renderer>();
            for (int group = 0; group <= 1; group++)
            {
                Transform holder = root.transform;
                if (group == 1)
                {
                    holder = new GameObject("GhostTilt").transform;
                    holder.SetParent(root.transform, false);
                    holder.localPosition = BuildLayout.SeesawPivot;
                    holder.localRotation = Quaternion.Euler(-BuildLayout.SeesawMaxTilt, 0f, 0f);
                }

                Mesh mesh = BuildMesh(parts, group, true, false, out _);
                if (mesh == null) continue;
                var go = new GameObject("Mesh" + group);
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = GhostMaterial(true);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                list.Add(renderer);
            }

            AddOutline(parts, root.transform);
            renderers = list.ToArray(); // the outline stays white: the fill says green or red, the edges say exactly where
            return root;
        }

        private static Material _ghostEdge;

        /// <summary>White edges around every solid part of the preview, so its size and tilt read against any background.</summary>
        private static void AddOutline(IReadOnlyList<BuildPart> parts, Transform root)
        {
            var v = new List<Vector3>();
            var lines = new List<int>();
            foreach (BuildPart p in parts)
            {
                if (!p.Collide) continue;
                Vector3 h = p.Size * 0.5f + Vector3.one * 0.015f;
                int at = v.Count;
                for (int k = 0; k < 8; k++) v.Add(p.Center + p.Rotation * new Vector3((k & 1) == 0 ? -h.x : h.x, (k & 2) == 0 ? -h.y : h.y, (k & 4) == 0 ? -h.z : h.z));
                foreach (int e in OutlineEdges) lines.Add(at + e);
            }

            if (v.Count == 0) return;
            var mesh = new Mesh { name = "GhostOutline", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v);
            mesh.SetIndices(lines, MeshTopology.Lines, 0);
            if (_ghostEdge == null)
            {
                _ghostEdge = new Material(ArtMaterials.Tint(Color.white)) { name = "Build ghost edge", hideFlags = HideFlags.HideAndDontSave };
                _ghostEdge.EnableKeyword("_EMISSION");
                _ghostEdge.SetColor("_EmissionColor", Color.white * 1.6f);
            }

            var go = new GameObject("Outline");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _ghostEdge;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static readonly int[] OutlineEdges = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };

        public static Material GhostMaterial(bool good)
        {
            if (good && _ghostGood != null) return _ghostGood;
            if (!good && _ghostBad != null) return _ghostBad;
            Color c = good ? new Color(0.15f, 1f, 0.55f, 0.42f) : new Color(1f, 0.16f, 0.14f, 0.46f);
            Material baseMat = ArtMaterials.Tint(c);
            var m = new Material(baseMat) { name = good ? "Build ghost good" : "Build ghost bad", hideFlags = HideFlags.HideAndDontSave };
            ArtMaterials.MakeTransparent(m, c);
            m.SetFloat("_Smoothness", 0.1f);
            m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.3f); // bright enough to read at dusk
            if (good) _ghostGood = m;
            else _ghostBad = m;
            return m;
        }

        // ---- the built piece -----------------------------------------------------------------------------------------------

        private sealed class PieceVisual : IBuildVisual
        {
            private readonly BuildKind _kind;
            private readonly List<BuildPart> _parts;
            private readonly float _length;
            private readonly GameObject _root;
            private Transform _tilt;
            private Mesh _staticMesh, _tiltMesh;
            private Vector3[] _base, _work;
            private float _tiltDegrees;

            public PieceVisual(BuildKind kind, IReadOnlyList<BuildPart> parts, float length, Transform parent)
            {
                _kind = kind;
                _length = length;
                _parts = new List<BuildPart>(parts);
                _root = new GameObject("Graphics");
                _root.transform.SetParent(parent, false);
                bool bridge = BuildConfig.IsBridge(kind);
                _staticMesh = BuildMesh(_parts, 0, false, bridge, out Material[] mats0);
                if (_staticMesh != null) Attach(_root.transform, "Body", _staticMesh, mats0, true);
                if (bridge && _staticMesh != null)
                {
                    _base = _staticMesh.vertices;
                    _work = new Vector3[_base.Length];
                }

                _tiltMesh = BuildMesh(_parts, 1, false, false, out Material[] mats1);
                if (_tiltMesh != null)
                {
                    _tilt = new GameObject("Tilt").transform;
                    _tilt.SetParent(_root.transform, false);
                    _tilt.localPosition = BuildLayout.SeesawPivot;
                    Attach(_tilt, "Board", _tiltMesh, mats1, true);
                }
            }

            private static void Attach(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            public void SetSag(float metres)
            {
                if (_base == null || _staticMesh == null) return;
                float half = _length * 0.5f;
                for (int i = 0; i < _base.Length; i++)
                {
                    Vector3 v = _base[i];
                    float t = Mathf.Clamp01((v.z + half) / _length);
                    v.y -= metres * 4f * t * (1f - t);
                    _work[i] = v;
                }

                _staticMesh.SetVertices(_work);
                _staticMesh.RecalculateBounds();
            }

            public void SetTilt(float degrees)
            {
                _tiltDegrees = degrees;
                if (_tilt != null) _tilt.localRotation = Quaternion.Euler(degrees, 0f, 0f);
            }

            public void Collapse(Transform pieceRoot, float seconds, int seed)
            {
                var rng = new System.Random(seed);
                Vector3 centre = pieceRoot.position;
                int boards = 0;
                foreach (BuildPart p in _parts) if (p.Render && p.Material == BuildPart.MaterialKind.Plank && p.Shape == BuildPart.ShapeKind.Box) boards++;
                int spawned = 0, boardIndex = 0;
                BuildCollapseFx fx = BuildCollapseFx.Begin(centre);
                foreach (BuildPart part in _parts)
                {
                    if (!part.Render || part.Material == BuildPart.MaterialKind.Rope || spawned >= 40) continue;
                    if (part.Material == BuildPart.MaterialKind.Plank && part.Shape == BuildPart.ShapeKind.Box)
                    {
                        boardIndex++;
                        if (boards > 14 && boardIndex % 2 == 0) continue; // the rest just disappear in the dust
                    }

                    Vector3 local = part.Center;
                    Quaternion localRot = part.Rotation;
                    if (part.Group == 1)
                    {
                        Quaternion tilt = Quaternion.Euler(_tiltDegrees, 0f, 0f);
                        local = BuildLayout.SeesawPivot + tilt * part.Center;
                        localRot = tilt * part.Rotation;
                    }

                    Vector3 pos = pieceRoot.TransformPoint(local);
                    Quaternion rot = pieceRoot.rotation * localRot;
                    SpawnDebris(part, pos, rot, centre, seconds, rng);
                    fx.Puff(pos, rng);
                    spawned++;
                }

                fx.Preview();
                Destroy();
            }

            public void Destroy()
            {
                if (_root != null) Object.Destroy(_root);
                if (_staticMesh != null) Object.Destroy(_staticMesh);
                if (_tiltMesh != null) Object.Destroy(_tiltMesh);
                _staticMesh = _tiltMesh = null;
            }
        }

        private static void SpawnDebris(BuildPart part, Vector3 pos, Quaternion rot, Vector3 centre, float seconds, System.Random rng)
        {
            var go = new GameObject("BuildDebris");
            go.transform.SetPositionAndRotation(pos, rot);
            string key = part.Shape + "|" + part.Material + "|" + part.Size.x.ToString("0.00") + "|" + part.Size.y.ToString("0.00") + "|" + part.Size.z.ToString("0.00");
            if (!DebrisMeshes.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                var single = new BuildPart { Shape = part.Shape, Material = part.Material, Size = part.Size, Rotation = Quaternion.identity, Render = true, Group = 0 };
                mesh = BuildMesh(new[] { single }, 0, false, false, out Material[] mats);
                DebrisMeshes[key] = mesh;
                DebrisMaterials[key] = mats;
            }

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = DebrisMaterials[key];
            var box = go.AddComponent<BoxCollider>();
            box.size = part.Size;
            var ignore = BuildVisuals.DebrisIgnore;
            if (ignore != null) for (int i = 0; i < ignore.Count; i++) if (ignore[i] != null) Physics.IgnoreCollision(box, ignore[i]); // planks fall past the rig: nothing here may hurt the crate
            var body = go.AddComponent<Rigidbody>();
            float volume = Mathf.Max(0.02f, part.Size.x * part.Size.y * part.Size.z);
            body.mass = Mathf.Clamp(volume * 380f, 2f, 40f);
            body.linearDamping = 0.05f;
            body.angularDamping = 0.1f;
            Vector3 outward = pos - centre;
            outward.y = 0f;
            Vector3 kick = outward.normalized * (0.6f + (float)rng.NextDouble() * 1.8f) + Vector3.up * (0.5f + (float)rng.NextDouble() * 2.5f);
            body.linearVelocity = kick;
            body.angularVelocity = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 6f;
            BuildCollapseFx.WatchForSplash(go);
            Object.Destroy(go, seconds + (float)rng.NextDouble() * 2f);
        }

        // ---- mesh building -------------------------------------------------------------------------------------------------

        private sealed class Acc
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        /// <summary>Merges every rendered part of <paramref name="group"/> into one mesh with a submesh per material (or a single submesh for the ghost).</summary>
        private static Mesh BuildMesh(IReadOnlyList<BuildPart> parts, int group, bool single, bool dynamic, out Material[] materials)
        {
            var accs = new Acc[7];
            for (int i = 0; i < parts.Count; i++)
            {
                BuildPart p = parts[i];
                if (!p.Render || p.Group != group) continue;
                int slot = single ? 0 : (int)p.Material;
                Acc acc = accs[slot] ?? (accs[slot] = new Acc());
                Acc Slot(BuildPart.MaterialKind k) => accs[(int)k] ?? (accs[(int)k] = new Acc());
                switch (p.Shape)
                {
                    case BuildPart.ShapeKind.Box:
                        if (p.Material == BuildPart.MaterialKind.Tarp && !single) AddTarp(acc, Slot(BuildPart.MaterialKind.Metal), p);
                        else if (p.Material == BuildPart.MaterialKind.Plank && !single && AddBoard(acc, p)) AddNails(Slot(BuildPart.MaterialKind.Metal), p);
                        else AddBox(acc, p);
                        break;
                    case BuildPart.ShapeKind.Cylinder:
                        if (p.Material == BuildPart.MaterialKind.Barrel) AddBarrel(single ? acc : Slot(BuildPart.MaterialKind.Metal), acc, p);
                        else if (p.Material == BuildPart.MaterialKind.Log && p.Size.z > 0.5f) AddLog(acc, single ? acc : Slot(BuildPart.MaterialKind.Plank), single ? acc : Slot(BuildPart.MaterialKind.Rope), p);
                        else AddCylinder(acc, p.Center, p.Size.x * 0.5f, p.Size.z, p.Rotation, p.Material == BuildPart.MaterialKind.Rope ? 5 : p.Material == BuildPart.MaterialKind.Log ? 9 : 12, p.Material != BuildPart.MaterialKind.Rope);
                        break;
                    case BuildPart.ShapeKind.Torus:
                        if (p.Material == BuildPart.MaterialKind.Metal && !single) AddHelix(acc, p);
                        else AddTorus(acc, p);
                        break;
                    case BuildPart.ShapeKind.Wedge: AddWedge(acc, single ? acc : Slot(BuildPart.MaterialKind.Log), p); break;
                }
            }

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var mats = new List<Material>();
            var tris = new List<int[]>();
            for (int s = 0; s < accs.Length; s++)
            {
                if (accs[s] == null || accs[s].V.Count == 0) continue;
                int offset = verts.Count;
                verts.AddRange(accs[s].V);
                normals.AddRange(accs[s].N);
                uvs.AddRange(accs[s].UV);
                int[] t = accs[s].T.ToArray();
                for (int i = 0; i < t.Length; i++) t[i] += offset;
                tris.Add(t);
                mats.Add(single ? null : MaterialFor((BuildPart.MaterialKind)s));
            }

            materials = mats.ToArray();
            if (verts.Count == 0) return null;
            var mesh = new Mesh { name = "BuildPiece", indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            if (dynamic) mesh.MarkDynamic();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        private static float Comp(Vector3 v, int i) => i == 0 ? v.x : i == 1 ? v.y : v.z;

        private static void AddBox(Acc acc, BuildPart p, bool skipTop = false)
        {
            Vector3 size = p.Size, half = size * 0.5f;
            int grain = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (skipTop && axis == 1 && sign > 0) continue;
                    int a = (axis + 1) % 3, b = (axis + 2) % 3;
                    Vector3 nn = Axis(axis) * sign, ea = Axis(a) * Comp(half, a), eb = Axis(b) * Comp(half, b), centre = nn * Comp(half, axis);
                    int vAxis = grain == axis ? a : grain, uAxis = vAxis == a ? b : a;
                    int i0 = acc.V.Count;
                    Vector3[] corners = { centre - ea - eb, centre + ea - eb, centre + ea + eb, centre - ea + eb };
                    for (int k = 0; k < 4; k++)
                    {
                        acc.V.Add(p.Center + p.Rotation * corners[k]);
                        acc.N.Add(p.Rotation * nn);
                        acc.UV.Add(new Vector2(Comp(corners[k], uAxis) / Tile, Comp(corners[k], vAxis) / Tile));
                    }

                    if (sign < 0) { acc.T.Add(i0); acc.T.Add(i0 + 2); acc.T.Add(i0 + 1); acc.T.Add(i0); acc.T.Add(i0 + 3); acc.T.Add(i0 + 2); }
                    else { acc.T.Add(i0); acc.T.Add(i0 + 1); acc.T.Add(i0 + 2); acc.T.Add(i0); acc.T.Add(i0 + 2); acc.T.Add(i0 + 3); }
                }
            }
        }

        private static float Hash(int a, int b) { unchecked { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16; return (h & 0xFFFF) / 65535f; } }

        /// <summary>Adds a convex polygon (local corners, any order of winding); the triangles are flipped to face <paramref name="n"/>. uv = (dot(u axis), dot(v axis)) / Tile.</summary>
        private static void AddPoly(Acc acc, BuildPart p, Vector3[] v, Vector3 n, Vector3 uAxis, Vector3 vAxis)
        {
            int i0 = acc.V.Count;
            Vector3 wn = p.Rotation * n;
            for (int k = 0; k < v.Length; k++)
            {
                acc.V.Add(p.Center + p.Rotation * v[k]); acc.N.Add(wn);
                acc.UV.Add(new Vector2(Vector3.Dot(v[k], uAxis) / Tile, Vector3.Dot(v[k], vAxis) / Tile));
            }

            bool flip = Vector3.Dot(Vector3.Cross(v[1] - v[0], v[2] - v[0]), n) < 0f; // Unity front face: cross(v1-v0, v2-v0) points out
            for (int k = 1; k < v.Length - 1; k++)
            {
                if (flip) { acc.T.Add(i0); acc.T.Add(i0 + k + 1); acc.T.Add(i0 + k); }
                else { acc.T.Add(i0); acc.T.Add(i0 + k); acc.T.Add(i0 + k + 1); }
            }
        }

        /// <summary>A board with its top edges chamfered at both ends (6-sided profile along the length). False when the box is not board-shaped (caller draws a plain box).</summary>
        private static bool AddBoard(Acc acc, BuildPart p)
        {
            Vector3 size = p.Size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            int lng = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            if (thin == lng) return false;
            int wid = 3 - thin - lng;
            float L = Comp(size, lng) * 0.5f, W = Comp(size, wid) * 0.5f, T = Comp(size, thin) * 0.5f;
            if (L < 0.35f || T < 0.02f || T > 0.2f || W < 2f * T) return false;
            float c = Mathf.Min(0.03f, T * 0.6f, L * 0.25f);
            Vector3 aL = Axis(lng), aW = Axis(wid), aT = Axis(thin);
            Vector3 V(float l, float w, float t) => aL * l + aW * w + aT * t;
            // profile in (l, t): bottom edge, up the end, chamfer, top, chamfer, down the other end
            float[,] prof = { { -L, -T }, { L, -T }, { L, T - c }, { L - c, T }, { -L + c, T }, { -L, T - c } };
            for (int side = -1; side <= 1; side += 2)
            {
                var poly = new Vector3[6];
                for (int k = 0; k < 6; k++) poly[k] = V(prof[k, 0], side * W, prof[k, 1]);
                AddPoly(acc, p, poly, aW * side, aT, aL);
            }

            for (int k = 0; k < 6; k++)
            {
                int k2 = (k + 1) % 6;
                Vector3 edge = V(prof[k2, 0] - prof[k, 0], 0f, prof[k2, 1] - prof[k, 1]);
                Vector3 n = Vector3.Cross(edge, aW).normalized;
                Vector3 mid = V((prof[k, 0] + prof[k2, 0]) * 0.5f, 0f, (prof[k, 1] + prof[k2, 1]) * 0.5f);
                if (Vector3.Dot(n, mid) < 0f) n = -n;
                var quad = new[] { V(prof[k, 0], -W, prof[k, 1]), V(prof[k, 0], W, prof[k, 1]), V(prof[k2, 0], W, prof[k2, 1]), V(prof[k2, 0], -W, prof[k2, 1]) };
                bool endFace = Mathf.Abs(Vector3.Dot(n, aL)) > 0.99f;
                AddPoly(acc, p, quad, n, endFace ? aW : aW, endFace ? aT : aL);
            }

            return true;
        }

        /// <summary>A log: lumpy bark body (radius only ever dips inside the collider), pale cut ends with a darker heartwood ring.</summary>
        private static void AddLog(Acc bark, Acc endGrain, Acc heart, BuildPart p)
        {
            float radius = p.Size.x * 0.5f, length = p.Size.z, half = length * 0.5f;
            const int sides = 14;
            int rows = Mathf.Clamp(Mathf.RoundToInt(length / 0.5f), 2, 14);
            int seed = Mathf.RoundToInt(p.Center.x * 13f + p.Center.z * 7f) & 255;
            int i0 = bark.V.Count;
            for (int row = 0; row <= rows; row++)
            {
                float z = Mathf.Lerp(-half, half, row / (float)rows);
                for (int s = 0; s <= sides; s++)
                {
                    int sm = s % sides;
                    float ridge = (sm & 1) == 0 ? 1f : 0.93f; // alternating bark ridges
                    float r = radius * ridge * (1f - 0.05f * Hash(sm + seed, row)) * (row == 0 || row == rows ? 0.97f : 1f);
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    bark.V.Add(p.Center + p.Rotation * (n * r + new Vector3(0f, 0f, z)));
                    bark.N.Add(p.Rotation * n);
                    bark.UV.Add(new Vector2(s / (float)sides * (Mathf.PI * 2f * radius) / Tile * 1.5f, (z + half) / Tile));
                }
            }

            for (int row = 0; row < rows; row++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = i0 + row * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    bark.T.Add(a); bark.T.Add(b); bark.T.Add(c); bark.T.Add(b); bark.T.Add(d); bark.T.Add(c);
                }
            }

            for (int end = -1; end <= 1; end += 2)
            {
                AddDisc(endGrain, p.Center + p.Rotation * new Vector3(0f, 0f, end * (half + 0.001f)), radius * 0.94f, p.Rotation, end, 0.5f);
                AddDisc(heart, p.Center + p.Rotation * new Vector3(0f, 0f, end * (half + 0.003f)), radius * 0.62f, p.Rotation, end, 0.3f);
                AddDisc(endGrain, p.Center + p.Rotation * new Vector3(0f, 0f, end * (half + 0.005f)), radius * 0.38f, p.Rotation, end, 0.5f);
                AddDisc(heart, p.Center + p.Rotation * new Vector3(0f, 0f, end * (half + 0.007f)), radius * 0.1f, p.Rotation, end, 0.3f);
            }
        }

        private static void AddDisc(Acc acc, Vector3 centre, float radius, Quaternion rot, int end, float uvScale)
        {
            const int sides = 14;
            int c0 = acc.V.Count;
            Vector3 nrm = rot * new Vector3(0f, 0f, end);
            acc.V.Add(centre); acc.N.Add(nrm); acc.UV.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s <= sides; s++)
            {
                float ang = s / (float)sides * Mathf.PI * 2f;
                Vector3 rim = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                acc.V.Add(centre + rot * (rim * radius)); acc.N.Add(nrm); acc.UV.Add(new Vector2(0.5f + rim.x * uvScale, 0.5f + rim.y * uvScale));
            }

            for (int s = 0; s < sides; s++)
            {
                if (end > 0) { acc.T.Add(c0); acc.T.Add(c0 + 1 + s); acc.T.Add(c0 + 2 + s); }
                else { acc.T.Add(c0); acc.T.Add(c0 + 2 + s); acc.T.Add(c0 + 1 + s); }
            }
        }

        /// <summary>One turn of a coil spring (the layout lists one ring per turn): a wire tube rising by the ring's pitch around the part's axis.</summary>
        private static void AddHelix(Acc acc, BuildPart p)
        {
            float pitch = p.Size.z / 0.9f, wire = Mathf.Min(0.045f, pitch * 0.3f), R = p.Size.x * 0.5f * 1.4f - wire; // the coil fills most of the plates (the plates are ~1.8x the ring size)
            const int steps = 20, around = 6;
            int i0 = acc.V.Count;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, ang = t * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                Vector3 centre = radial * R + new Vector3(0f, 0f, (t - 0.5f) * pitch);
                for (int j = 0; j <= around; j++)
                {
                    float phi = j / (float)around * Mathf.PI * 2f;
                    Vector3 n = radial * Mathf.Cos(phi) + new Vector3(0f, 0f, Mathf.Sin(phi));
                    acc.V.Add(p.Center + p.Rotation * (centre + n * wire)); acc.N.Add(p.Rotation * n);
                    acc.UV.Add(new Vector2(t * 4f, j / (float)around));
                }
            }

            for (int i = 0; i < steps; i++)
            {
                for (int j = 0; j < around; j++)
                {
                    int a = i0 + i * (around + 1) + j, b = a + 1, c = a + around + 1, d = c + 1;
                    acc.T.Add(a); acc.T.Add(b); acc.T.Add(c); acc.T.Add(b); acc.T.Add(d); acc.T.Add(c);
                }
            }
        }

        /// <summary>A tarp: a thin slab whose top face is a rippled grid (folds only ever dip below the collider's top), with metal grommets along the hem.</summary>
        private static void AddTarp(Acc acc, Acc metal, BuildPart p)
        {
            Vector3 h = p.Size * 0.5f;
            int thin = h.x <= h.y && h.x <= h.z ? 0 : h.y <= h.z ? 1 : 2;
            if (thin != 1) { AddBox(acc, p); return; }
            const int nx = 14, nz = 18;
            float depth = Mathf.Min(0.012f, p.Size.y * 0.4f);
            int i0 = acc.V.Count;
            for (int iz = 0; iz <= nz; iz++)
            {
                for (int ix = 0; ix <= nx; ix++)
                {
                    float u = ix / (float)nx, v = iz / (float)nz;
                    float fold = 0.5f + 0.5f * Mathf.Sin(u * 9.4f + Mathf.Sin(v * 5f) * 1.3f) * Mathf.Cos(v * 6.3f + u * 2f);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * 8f;
                    float y = h.y - depth * fold * Mathf.Clamp01(edge);
                    acc.V.Add(p.Center + p.Rotation * new Vector3(Mathf.Lerp(-h.x, h.x, u), y, Mathf.Lerp(-h.z, h.z, v)));
                    acc.N.Add(p.Rotation * Vector3.up);
                    acc.UV.Add(new Vector2(u * p.Size.x / Tile * 2.5f, v * p.Size.z / Tile * 2.5f));
                }
            }

            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int a = i0 + iz * (nx + 1) + ix, b = a + 1, c = a + nx + 1, d = c + 1;
                    acc.T.Add(a); acc.T.Add(c); acc.T.Add(b); acc.T.Add(b); acc.T.Add(c); acc.T.Add(d);
                }
            }

            // the other five faces (the flat top is replaced by the rippled grid)
            AddBox(acc, p, true);
            // grommets: a dark ring every ~0.6 m along each edge, just inside the hem
            float inset = 0.09f;
            for (int ex = -1; ex <= 1; ex += 2)
            {
                int ng = Mathf.Max(2, Mathf.RoundToInt(p.Size.z / 0.6f));
                for (int k = 0; k <= ng; k++) AddCylinder(metal, p.Center + p.Rotation * new Vector3(ex * (h.x - inset), h.y - depth - 0.001f, Mathf.Lerp(-h.z + inset, h.z - inset, k / (float)ng)), 0.028f, 0.006f, p.Rotation * Quaternion.Euler(90f, 0f, 0f), 8, true);
            }

            for (int ez = -1; ez <= 1; ez += 2)
            {
                int ng = Mathf.Max(2, Mathf.RoundToInt(p.Size.x / 0.6f));
                for (int k = 1; k < ng; k++) AddCylinder(metal, p.Center + p.Rotation * new Vector3(Mathf.Lerp(-h.x + inset, h.x - inset, k / (float)ng), h.y - depth - 0.001f, ez * (h.z - inset)), 0.028f, 0.006f, p.Rotation * Quaternion.Euler(90f, 0f, 0f), 8, true);
            }
        }

        /// <summary>Nail heads (visual only) on the top face of a plank: a pair near each end, sitting on the surface.</summary>
        private static void AddNails(Acc acc, BuildPart p)
        {
            Vector3 size = p.Size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2; // the board's thickness axis (nails go in here)
            int lng = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            if (thin == lng || Comp(size, lng) < 0.7f) return;
            int wid = 3 - thin - lng;
            float w = Comp(size, wid), t = Comp(size, thin), l = Comp(size, lng);
            if (w < 0.12f) return;
            Quaternion capRot = p.Rotation * Quaternion.FromToRotation(Vector3.forward, Axis(thin));
            float inset = Mathf.Min(0.16f, l * 0.2f);
            for (int end = -1; end <= 1; end += 2)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 local = Axis(lng) * (end * (l * 0.5f - inset)) + Axis(wid) * (k * w * 0.27f) + Axis(thin) * (t * 0.5f + 0.004f);
                    AddCylinder(acc, p.Center + p.Rotation * local, Mathf.Min(0.022f, w * 0.12f), 0.008f, capRot, 6, true);
                }
            }
        }

        /// <summary>Cylinder along local Z of the given rotation, centred at <paramref name="centre"/>.</summary>
        private static void AddCylinder(Acc acc, Vector3 centre, float radius, float length, Quaternion rot, int sides, bool caps)
        {
            int i0 = acc.V.Count;
            float half = length * 0.5f;
            for (int s = 0; s <= sides; s++)
            {
                float ang = s / (float)sides * Mathf.PI * 2f;
                Vector3 n = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                float u = s / (float)sides * (Mathf.PI * 2f * radius) / Tile * 1.5f;
                acc.V.Add(centre + rot * (n * radius + new Vector3(0f, 0f, -half))); acc.N.Add(rot * n); acc.UV.Add(new Vector2(u, 0f));
                acc.V.Add(centre + rot * (n * radius + new Vector3(0f, 0f, half))); acc.N.Add(rot * n); acc.UV.Add(new Vector2(u, length / Tile));
            }

            for (int s = 0; s < sides; s++)
            {
                int a = i0 + s * 2, b = a + 1, c = a + 2, d = a + 3;
                acc.T.Add(a); acc.T.Add(c); acc.T.Add(b); acc.T.Add(b); acc.T.Add(c); acc.T.Add(d);
            }

            if (!caps) return;
            for (int end = -1; end <= 1; end += 2)
            {
                int centreIndex = acc.V.Count;
                Vector3 nrm = rot * new Vector3(0f, 0f, end);
                acc.V.Add(centre + rot * new Vector3(0f, 0f, end * half)); acc.N.Add(nrm); acc.UV.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    Vector3 rim = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    acc.V.Add(centre + rot * (rim * radius + new Vector3(0f, 0f, end * half))); acc.N.Add(nrm); acc.UV.Add(new Vector2(0.5f + rim.x * 0.45f, 0.5f + rim.y * 0.45f));
                }

                for (int s = 0; s < sides; s++)
                {
                    if (end > 0) { acc.T.Add(centreIndex); acc.T.Add(centreIndex + 1 + s); acc.T.Add(centreIndex + 2 + s); }
                    else { acc.T.Add(centreIndex); acc.T.Add(centreIndex + 2 + s); acc.T.Add(centreIndex + 1 + s); }
                }
            }
        }

        /// <summary>An oil drum: a bulged body (lathe) with two hoops of darker steel. Axis along local Z.</summary>
        private static void AddBarrel(Acc hoops, Acc body, BuildPart p)
        {
            float radius = p.Size.x * 0.5f, length = p.Size.z, half = length * 0.5f;
            const int sides = 14;
            float[] zs = { -0.5f, -0.32f, 0f, 0.32f, 0.5f };
            float[] rs = { 0.93f, 1.0f, 1.05f, 1.0f, 0.93f };
            int i0 = body.V.Count;
            for (int row = 0; row < zs.Length; row++)
            {
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    body.V.Add(p.Center + p.Rotation * (n * radius * rs[row] + new Vector3(0f, 0f, zs[row] * length)));
                    body.N.Add(p.Rotation * n);
                    body.UV.Add(new Vector2(s / (float)sides * 2f, row / (float)(zs.Length - 1) * 1.1f));
                }
            }

            for (int row = 0; row < zs.Length - 1; row++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = i0 + row * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    body.T.Add(a); body.T.Add(c); body.T.Add(b); body.T.Add(b); body.T.Add(c); body.T.Add(d);
                }
            }

            for (int end = -1; end <= 1; end += 2)
            {
                int centreIndex = body.V.Count;
                Vector3 nrm = p.Rotation * new Vector3(0f, 0f, end);
                body.V.Add(p.Center + p.Rotation * new Vector3(0f, 0f, end * half)); body.N.Add(nrm); body.UV.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2f;
                    Vector3 rim = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    body.V.Add(p.Center + p.Rotation * (rim * radius * 0.93f + new Vector3(0f, 0f, end * half))); body.N.Add(nrm); body.UV.Add(new Vector2(0.5f + rim.x * 0.45f, 0.5f + rim.y * 0.45f));
                }

                for (int s = 0; s < sides; s++)
                {
                    if (end > 0) { body.T.Add(centreIndex); body.T.Add(centreIndex + 1 + s); body.T.Add(centreIndex + 2 + s); }
                    else { body.T.Add(centreIndex); body.T.Add(centreIndex + 2 + s); body.T.Add(centreIndex + 1 + s); }
                }
            }

            foreach (float z in new[] { -0.3f, 0.3f })
                AddCylinder(hoops, p.Center + p.Rotation * new Vector3(0f, 0f, z * length), radius * 1.03f, 0.06f, p.Rotation, sides, false);
        }

        /// <summary>A ramp: a triangular prism (width x, height y, length z) rising toward +Z; the high end is a vertical face. The slope is laid as
        /// separate boards (gaps show dark timber beneath), the cheeks are dark side beams; every surface stays inside the collider's wedge.</summary>
        private static void AddWedge(Acc acc, Acc timber, BuildPart p)
        {
            Vector3 h = p.Size * 0.5f;
            Vector3 a = new Vector3(-h.x, -h.y, -h.z), b = new Vector3(h.x, -h.y, -h.z), c = new Vector3(-h.x, -h.y, h.z), d = new Vector3(h.x, -h.y, h.z), e = new Vector3(-h.x, h.y, h.z), f = new Vector3(h.x, h.y, h.z);
            Vector3 slopeN = Vector3.Cross(e - a, b - a).normalized; // faces up-and-back
            if (slopeN.y < 0f) slopeN = -slopeN;
            int boards = Mathf.Max(2, Mathf.RoundToInt(p.Size.x / 0.24f));
            float gap = 0.012f;
            Quad(timber, p, a, b, f, e); // dark deck under the boards (the gaps between them read as shadow lines)
            for (int i = 0; i < boards; i++)
            {
                float t0 = i / (float)boards, t1 = (i + 1) / (float)boards;
                float x0 = Mathf.Lerp(-h.x, h.x, t0) + gap, x1 = Mathf.Lerp(-h.x, h.x, t1) - gap;
                Vector3 lift = slopeN * 0.004f;
                Quad(acc, p, new Vector3(x0, -h.y, -h.z) + lift, new Vector3(x1, -h.y, -h.z) + lift, new Vector3(x1, h.y, h.z) + lift, new Vector3(x0, h.y, h.z) + lift);
            }

            Quad(acc, p, d, c, e, f); // high end
            Quad(timber, p, c, d, b, a); // underside
            Tri(timber, p, a, e, c);     // left cheek: dark side beam
            Tri(timber, p, b, d, f);     // right cheek
        }

        private static void Quad(Acc acc, BuildPart p, Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            Vector3 n = -Vector3.Cross(v1 - v0, v2 - v0).normalized; // corners are listed clockwise seen from outside (Unity's front face)
            int i0 = acc.V.Count;
            Vector3[] vs = { v0, v1, v2, v3 };
            for (int k = 0; k < 4; k++)
            {
                acc.V.Add(p.Center + p.Rotation * vs[k]);
                acc.N.Add(p.Rotation * n);
                acc.UV.Add(new Vector2(Vector3.Dot(vs[k], v1 - v0) / Tile, Vector3.Dot(vs[k], v3 - v0) / Tile));
            }

            acc.T.Add(i0); acc.T.Add(i0 + 2); acc.T.Add(i0 + 1); acc.T.Add(i0); acc.T.Add(i0 + 3); acc.T.Add(i0 + 2); // the ramp used to be inside-out (you saw its inner faces): corners are clockwise from outside
        }

        private static void Tri(Acc acc, BuildPart p, Vector3 v0, Vector3 v1, Vector3 v2)
        {
            Vector3 n = -Vector3.Cross(v1 - v0, v2 - v0).normalized; // corners are listed clockwise seen from outside (Unity's front face)
            int i0 = acc.V.Count;
            foreach (Vector3 v in new[] { v0, v1, v2 })
            {
                acc.V.Add(p.Center + p.Rotation * v);
                acc.N.Add(p.Rotation * n);
                acc.UV.Add(new Vector2(v.z / Tile, v.y / Tile));
            }

            acc.T.Add(i0); acc.T.Add(i0 + 2); acc.T.Add(i0 + 1);
        }

        /// <summary>A tyre: a fat torus whose axis is local Z (Size = outer diameter, outer diameter, width).</summary>
        private static void AddTorus(Acc acc, BuildPart p)
        {
            float tube = p.Size.z * 0.5f, rt = tube * 0.62f, major = p.Size.x * 0.5f - rt; // squarish profile: flat tread and sidewalls, a real hole
            const int around = 36, ring = 16;
            int i0 = acc.V.Count;
            for (int i = 0; i <= around; i++)
            {
                float theta = i / (float)around * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0f);
                for (int j = 0; j <= ring; j++)
                {
                    float phi = j / (float)ring * Mathf.PI * 2f;
                    float cs = Mathf.Cos(phi), sn = Mathf.Sin(phi);
                    Vector3 n = radial * cs + new Vector3(0f, 0f, sn);
                    float lug = Mathf.Cos(phi) > 0.35f && (i & 1) == 0 ? 1f : (Mathf.Cos(phi) > 0.35f ? 0.93f : 1f); // tread blocks on the outer face, grooves dip inside the collider
                    float sq = 2.4f, ex = Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 2f / sq), ez = Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2f / sq);
                    Vector3 pos = radial * (major + rt * ex * lug) + new Vector3(0f, 0f, tube * ez);
                    acc.V.Add(p.Center + p.Rotation * pos);
                    acc.N.Add(p.Rotation * n);
                    acc.UV.Add(new Vector2(i / (float)around * 9f, j / (float)ring * 1f));
                }
            }

            for (int i = 0; i < around; i++)
            {
                for (int j = 0; j < ring; j++)
                {
                    int a = i0 + i * (ring + 1) + j, b = a + 1, c = a + ring + 1, d = c + 1;
                    acc.T.Add(a); acc.T.Add(b); acc.T.Add(c); acc.T.Add(b); acc.T.Add(d); acc.T.Add(c);
                }
            }
        }
    }
}
