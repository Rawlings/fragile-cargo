using System.Collections.Generic;
using FragileCargo.Core.Items;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Renders every inventory item's real 3D model (<see cref="ItemModels"/>) once, shortly after the first scene loads, into a transparent
    /// 128 px sprite and publishes it through <see cref="ItemIconRegistry"/>; the UI then shows these instead of its procedural fallback.
    /// One orthographic camera, a key + fill + rim light and flat ambient, far from the world; all items are framed to the same fraction of the tile.
    /// Skipped on a null graphics device (batch -nographics). Nothing runs per frame afterwards.
    /// </summary>
    public static class ItemIconRenderer
    {
        public const int Size = 128;
        private const float Fill = 0.86f;
        private const int Layer = 31;
        private static readonly Vector3 Stage = new Vector3(0f, 6000f, 0f);
        private static bool _done;
        private static string _dumpDir;   // -icondump DIR writes every icon as a PNG (review harness)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _done = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_done || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var go = new GameObject("ItemIconRenderer") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        private sealed class Runner : MonoBehaviour
        {
            private System.Collections.IEnumerator Start()
            {
                yield return null; yield return null;       // let the scene's own start-up finish first
                if (!_done) { _done = true; RenderAll(); }
                Destroy(gameObject);
            }
        }

        /// <summary>Renders every catalog item. Public so the tooling / tests can force it.</summary>
        public static void RenderAll()
        {
            foreach (GameObject stale in Resources.FindObjectsOfTypeAll<GameObject>())   // leftovers from an aborted earlier run
                if (stale.transform.parent == null && (stale.name.StartsWith("Icon_") || stale.name.StartsWith("IconCam") || stale.name.StartsWith("IconLight_"))) Kill(stale);
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-icondump") _dumpDir = args[i + 1];
            string dev = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/icondump"));   // tooling: an existing Logs/icondump folder also enables the dump
            if (_dumpDir == null && System.IO.Directory.Exists(dev)) _dumpDir = dev;
            if (_dumpDir != null) System.IO.Directory.CreateDirectory(_dumpDir);
            var camGo = new GameObject("IconCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << Layer;
            cam.allowHDR = false; cam.allowMSAA = true;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
            var ud = camGo.AddComponent<UniversalAdditionalCameraData>();
            ud.renderPostProcessing = false; ud.antialiasing = AntialiasingMode.None; ud.renderShadows = false;
            var rt = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "ItemIconRT", hideFlags = HideFlags.HideAndDontSave };
            cam.targetTexture = rt;
            var small = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGB32) { antiAliasing = 1, filterMode = FilterMode.Bilinear, name = "ItemIconSmall", hideFlags = HideFlags.HideAndDontSave };   // 2x supersample, then blit down (the pipeline's MSAA count can't be matched here)

            Light[] others = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var prior = new List<Light>();
            foreach (Light l in others) if (l.enabled && l.type == LightType.Directional) { prior.Add(l); l.enabled = false; }
            AmbientMode am = RenderSettings.ambientMode; Color al = RenderSettings.ambientLight; float ai = RenderSettings.ambientIntensity; bool fog = RenderSettings.fog;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.50f, 0.52f, 0.58f); RenderSettings.ambientIntensity = 1f; RenderSettings.fog = false;
            Light key = MakeLight("Key", new Vector3(0.45f, -0.65f, 0.62f), new Color(1f, 0.95f, 0.86f), 1.5f);
            Light fill = MakeLight("Fill", new Vector3(-0.7f, 0.15f, 0.7f), new Color(0.72f, 0.82f, 1f), 0.45f);
            Light rim = MakeLight("Rim", new Vector3(-0.35f, -0.25f, -0.9f), new Color(1f, 0.97f, 0.92f), 0.9f);

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            RenderTexture prev = RenderTexture.active;
            int made = 0;
            var sheet = new List<Color32[]>();
            try
            {
                IReadOnlyList<ItemDef> items = ItemCatalog.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    ItemId id = items[i].Id;
                    var root = new GameObject("Icon_" + id) { hideFlags = HideFlags.HideAndDontSave };
                    root.transform.position = Stage;
                    bool ok = false;
                    try { ok = ItemModels.Build(id, root.transform); } catch (System.Exception e) { Debug.LogWarning("[ItemIcons] " + id + ": " + e.Message); }
                    if (ok)
                    {
                        SetLayer(root.transform);
                        ItemModels.View view = ItemModels.ViewOf(id);
                        root.transform.rotation = Quaternion.Euler(0f, view.Yaw, 0f);
                        Frame(cam, root.transform, view.Roll);
                        cam.Render();
                        Graphics.Blit(rt, small);
                        RenderTexture.active = small;
                        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                        tex.Apply(false, false);
                        var copy = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "ItemIcon_" + id };
                        Color32[] px = tex.GetPixels32(); copy.SetPixels32(px);
                        copy.Apply(false, true);
                        if (_dumpDir != null) System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dumpDir, (int)id + "_" + id + ".png"), tex.EncodeToPNG());
                        if (_dumpDir != null) { sheet.Add(px); }
                        ItemIconRegistry.Set(id, Sprite.Create(copy, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size));
                        made++;
                    }

                    DestroyTree(root);
                }
            }
            finally
            {
                RenderTexture.active = prev;
                foreach (Light l in prior) if (l != null) l.enabled = true;
                RenderSettings.ambientMode = am; RenderSettings.ambientLight = al; RenderSettings.ambientIntensity = ai; RenderSettings.fog = fog;
                Kill(key.gameObject); Kill(fill.gameObject); Kill(rim.gameObject); cam.targetTexture = null; Kill(camGo);
                rt.Release(); Kill(rt); small.Release(); Kill(small); Kill(tex);
            }

            if (_dumpDir != null && sheet.Count > 0) WriteSheet(sheet);
            Debug.Log("[ItemIcons] rendered " + made + " item icons from 3D models");
        }

        private static void WriteSheet(List<Color32[]> icons)
        {
            const int cols = 8;
            int rows = (icons.Count + cols - 1) / cols;
            var t = new Texture2D(cols * Size, rows * Size, TextureFormat.RGBA32, false);
            var bg = new Color32[t.width * t.height];
            for (int i = 0; i < bg.Length; i++) bg[i] = new Color32(70, 56, 44, 255);
            for (int n = 0; n < icons.Count; n++)
            {
                int ox = (n % cols) * Size, oy = (rows - 1 - n / cols) * Size;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        Color32 c = icons[n][y * Size + x]; Color32 d = bg[(oy + y) * t.width + ox + x]; float a = c.a / 255f;
                        bg[(oy + y) * t.width + ox + x] = new Color32((byte)(c.r * a + d.r * (1 - a)), (byte)(c.g * a + d.g * (1 - a)), (byte)(c.b * a + d.b * (1 - a)), 255);
                    }
            }

            t.SetPixels32(bg);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(_dumpDir, "sheet.png"), t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        private static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        private static Light MakeLight(string name, Vector3 dir, Color c, float intensity)
        {
            var go = new GameObject("IconLight_" + name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional; l.color = c; l.intensity = intensity; l.shadows = LightShadows.None; l.cullingMask = 1 << Layer;
            return l;
        }

        private static void SetLayer(Transform t)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = Layer;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
        }

        private static void DestroyTree(GameObject root)
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Item_")) Kill(mf.sharedMesh);
            root.SetActive(false);   // Destroy is deferred to end of frame: hide now so it never shows in the next icon
            Kill(root);
        }

        /// <summary>Points the orthographic camera at the model (3/4 view from above, optional roll) and sizes it so the model fills <see cref="Fill"/> of the tile.</summary>
        private static void Frame(Camera cam, Transform root, float roll)
        {
            Quaternion rot = Quaternion.Euler(28f, 0f, 0f);
            rot = rot * Quaternion.AngleAxis(roll, Vector3.forward);
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up, fwd = rot * Vector3.forward;
            float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue, minF = float.MaxValue, maxF = float.MinValue;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds lb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = lb.center + Vector3.Scale(lb.extents, new Vector3((k & 1) == 0 ? -1f : 1f, (k & 2) == 0 ? -1f : 1f, (k & 4) == 0 ? -1f : 1f));
                    Vector3 p = r.transform.TransformPoint(corner);
                    float pr = Vector3.Dot(p, right), pu = Vector3.Dot(p, up), pf = Vector3.Dot(p, fwd);
                    minR = Mathf.Min(minR, pr); maxR = Mathf.Max(maxR, pr); minU = Mathf.Min(minU, pu); maxU = Mathf.Max(maxU, pu); minF = Mathf.Min(minF, pf); maxF = Mathf.Max(maxF, pf);
                }
            }

            float half = Mathf.Max(maxR - minR, maxU - minU) * 0.5f / Fill;
            Vector3 mid = right * ((minR + maxR) * 0.5f) + up * ((minU + maxU) * 0.5f) + fwd * ((minF + maxF) * 0.5f);
            cam.transform.rotation = rot;
            cam.transform.position = mid - fwd * 20f;
            cam.orthographicSize = Mathf.Max(half, 0.02f);
        }
    }
}
