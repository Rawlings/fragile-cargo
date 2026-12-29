using System.Collections.Generic;
using System.IO;
using FragileCargo.Core;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace FragileCargo.Game
{
    /// <summary>
    /// Test aid: with <c>-shots &lt;dir&gt;</c> the player writes a PNG of the main camera every <c>-shotinterval</c> seconds (default 5) and
    /// one more shortly after the run ends (so the results screen is in the picture), so a headless smoke run can be looked at afterwards.
    /// Needs a graphics-enabled player (batchmode without -nographics is fine). Overlay canvases are drawn by temporarily
    /// pointing them at the capture camera, because a windowless player has no back buffer to screen-grab.
    /// </summary>
    /// <summary>-uitour stand-in for a car door: shows the floating "[E] Enter car" prompt at a fixed point.</summary>
    public sealed class UiTourPrompt : MonoBehaviour, FragileCargo.Core.UI.IInteractionPrompt
    {
        public Vector3 Position;
        public string Key = "E";
        private void OnEnable() => FragileCargo.Core.UI.InteractionPrompts.Register(this);
        private void OnDisable() => FragileCargo.Core.UI.InteractionPrompts.Unregister(this);
        public bool PromptActive => true;
        public Vector3 PromptPosition => Position;
        public string PromptKey => Key;
        public string PromptVerb => "Enter car";
        public string PromptTarget => "Station wagon";
    }

    public sealed partial class ScreenshotRecorder : MonoBehaviour
    {
        private Light _tourLamp;
        private int Width = 960, Height = 540; // -shotsize WxH overrides (HUD DPI stills at 1080p/1440p/4K)

        private string _dir;
        private float _interval;
        private float _next;
        private float _startedAt;
        private float _finishShotAt = -1f;
        private int _count;
        private RenderTexture _target;
        private Texture2D _readback;
        private readonly List<Canvas> _overlays = new List<Canvas>();

        // -tour FILE: fly the camera through poses (name x y z yaw pitch per line), shoot each with all runtime visuals, then quit. No driving, ~20 s.
        private string _tourFile;
        private const float TourTimeScale = 6f;
        private readonly List<System.Threading.Tasks.Task> _encodes = new List<System.Threading.Tasks.Task>();
        private void WaitEncodes() { System.Threading.Tasks.Task.WaitAll(_encodes.ToArray()); _encodes.Clear(); }
        private bool _perfProbe;
        private RenderTexture _probeTarget;

        // -perfprobe (with -tour): at every pose render 1920x1080 frames by hand (mirrors + camera, GPU-synced with a 1-pixel readback) and log avg/p95/p99 ms.
        // -perfablate adds one run per cost centre switched off, to show what each is worth. A batch-mode player draws no frames of its own, so this is the
        // closest repeatable proxy for a real frame.
        private bool _perfAblate;

        private System.Collections.IEnumerator PerfProbe(string pose, Camera cam)
        {
            if (cam == null) yield break;
            FragileCargo.Game.Art.RigReflectionProbe.Suspended = true; // its 6-face capture every 3 s would land inside counter frames and double them
            if (_probeTarget == null) _probeTarget = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var px = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var rp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
            var veg = FindFirstObjectByType<VegInstancer>();
            float shadowDist = rp.shadowDistance; int msaa = rp.msaaSampleCount; float scale = rp.renderScale;
            var variants = new List<(string name, bool mirrors, System.Action on, System.Action off)>
            {
                ("full", true, null, null),
                ("cam-only", false, null, null),
            };
            if (_perfAblate)
            {
                var camData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                int softQ = -1; int casc = rp.shadowCascadeCount;
                string o1 = null, o2 = null, o3 = null;
                variants.Add(("ssao-depth", false, () => o1 = GraphicsTuning.SetSsaoField("Source", "Depth"), () => GraphicsTuning.SetSsaoField("Source", o1 ?? "DepthNormals")));
                variants.Add(("ssao-lowq", false, () => { o2 = GraphicsTuning.SetSsaoField("Samples", "Low"); o3 = GraphicsTuning.SetSsaoField("BlurQuality", "Low"); }, () => { GraphicsTuning.SetSsaoField("Samples", o2 ?? "Medium"); GraphicsTuning.SetSsaoField("BlurQuality", o3 ?? "High"); }));
                string o4 = null;
                variants.Add(("ssao-after", false, () => o4 = GraphicsTuning.SetSsaoField("AfterOpaque", "True"), () => GraphicsTuning.SetSsaoField("AfterOpaque", o4 ?? "False")));
                float mfar = WaterReflection.MirrorFarClip; int mh = WaterReflection.PictureHeight;
                variants.Add(("mirror-far150", true, () => WaterReflection.MirrorFarClip = 150f, () => WaterReflection.MirrorFarClip = mfar));
                variants.Add(("mirror-h180", true, () => WaterReflection.PictureHeight = 180, () => WaterReflection.PictureHeight = mh));
                variants.Add(("mirror-vegdist0.1", true, () => VegInstancer.MirrorDistanceScale = 0.1f, () => VegInstancer.MirrorDistanceScale = 0.12f));
                variants.Add(("terrain-err4", false, () => SetTerrainError(4f), () => SetTerrainError(1f)));
                variants.Add(("no-post", false, () => { if (camData != null) camData.renderPostProcessing = false; }, () => { if (camData != null) camData.renderPostProcessing = true; }));
                float sd0 = rp.shadowDistance;
                variants.Add(("shadow-off", false, () => rp.shadowDistance = 0.1f, () => rp.shadowDistance = sd0));
                variants.Add(("shadow-60m", false, () => rp.shadowDistance = Mathf.Min(sd0, 60f), () => rp.shadowDistance = sd0));
                float lb0 = QualitySettings.lodBias;
                variants.Add(("lodbias-half", false, () => QualitySettings.lodBias = lb0 * 0.5f, () => QualitySettings.lodBias = lb0));
                variants.Add(("msaa2", false, () => rp.msaaSampleCount = 2, () => rp.msaaSampleCount = msaa));
                variants.Add(("msaa1", false, () => rp.msaaSampleCount = 1, () => rp.msaaSampleCount = msaa));
                variants.Add(("casc3-100m", false, () => { rp.shadowCascadeCount = 3; rp.shadowDistance = 100f; }, () => { rp.shadowCascadeCount = casc; rp.shadowDistance = shadowDist; }));
                int smr = rp.mainLightShadowmapResolution;
                variants.Add(("shadowres2048", false, () => rp.mainLightShadowmapResolution = 2048, () => rp.mainLightShadowmapResolution = smr));
                variants.Add(("no-water-sheet", false, () => { foreach (var w in FindObjectsByType<WaterReflection>(FindObjectsSortMode.None)) foreach (var r in w.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true; }, () => { foreach (var w in FindObjectsByType<WaterReflection>(FindObjectsSortMode.None)) foreach (var r in w.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = false; }));
                variants.Add(("no-veg", false, () => veg.enabled = false, () => veg.enabled = true));
                variants.Add(("veg-density0.5", false, () => VegInstancer.Density = 0.5f, () => VegInstancer.Density = 1f));
                float sc0 = VegInstancer.ShadowCap, fd0 = VegInstancer.FarDensity, ds0 = VegInstancer.DistanceScale;
                variants.Add(("veg-shadowcap40", false, () => VegInstancer.ShadowCap = 40f, () => VegInstancer.ShadowCap = sc0));
                variants.Add(("veg-fardens0.1", false, () => VegInstancer.FarDensity = 0.1f, () => VegInstancer.FarDensity = fd0));
                variants.Add(("veg-dist0.8", false, () => VegInstancer.DistanceScale = 0.8f, () => VegInstancer.DistanceScale = ds0));
                variants.Add(("half-res", false, () => rp.renderScale = 0.5f, () => rp.renderScale = scale));
            }

            const int N = 24;
            var times = new float[N];
            var sw = new System.Diagnostics.Stopwatch();
            foreach (var v in variants)
            {
                v.on?.Invoke();
                float cpu = 0f;
                RenderTexture prev = cam.targetTexture;
                cam.targetTexture = _probeTarget;
                for (int i = -4; i < N; i++)
                {
                    sw.Restart();
                    if (v.mirrors) WaterReflection.RenderMirrorsFor(cam);
                    cam.Render();
                    double submit = sw.Elapsed.TotalMilliseconds;
                    RenderTexture.active = _probeTarget;
                    px.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                    sw.Stop();
                    if (i >= 0) { times[i] = (float)sw.Elapsed.TotalMilliseconds; cpu += (float)submit; }
                }

                cam.targetTexture = prev;
                v.off?.Invoke();
                var sorted = (float[])times.Clone();
                System.Array.Sort(sorted);
                float sum = 0f;
                foreach (float x in times) sum += x;
                Debug.Log(string.Format("[PERF] {0} {1} avg={2:F1} p95={3:F1} p99={4:F1} min={5:F1} cpuSubmit={6:F1} ms", pose, v.name, sum / N, sorted[(int)(N * 0.95f)], sorted[N - 1], sorted[0], cpu / N));
                if (v.name == "cam-only") yield return PerfCounters(pose, cam);
                if (v.name == "cam-only") yield return PerfBreakdown(pose, cam);
                if (v.name == "cam-only") Debug.Log(string.Format("[PERF] {0} veg: instances={1} tris={2} draws={3}", pose, VegInstancer.LastInstances, VegInstancer.LastTriangles, VegInstancer.LastDraws) + (FindFirstObjectByType<VegInstancer>() is VegInstancer vi0 ? vi0.TopProtos() : "")); // desert has no VegInstancer
                yield return null;
            }

            Destroy(px);
        }

        // Engine frame counters (development players only): triangles, draw calls, SetPass calls in ONE manual mirrors+camera render.
        // The counters are PER FRAME, so any other render in that frame is added to them. The RigReflectionProbe (6 cube faces from the rig, every 3 s) did exactly that:
        // 4.16 M extra tris in whichever frame it landed in (c02 read 7.8 M, the true single-render value is 3.7 M). It is suspended while probing, and as a second guard
        // the value is only accepted when two consecutive single-render frames agree within 1 % (the lower of the pair; up to 10 frames, else the lowest sample is used and
        // the line says unstable=1). Each sample is one render in its own frame, never the 24-render timing loop.
        private System.Collections.IEnumerator PerfCounters(string pose, Camera cam)
        {
            var cat = Unity.Profiling.ProfilerCategory.Render;
            using (var tri = Unity.Profiling.ProfilerRecorder.StartNew(cat, "Triangles Count"))
            using (var draw = Unity.Profiling.ProfilerRecorder.StartNew(cat, "Draw Calls Count"))
            using (var setp = Unity.Profiling.ProfilerRecorder.StartNew(cat, "SetPass Calls Count"))
            using (var batch = Unity.Profiling.ProfilerRecorder.StartNew(cat, "Batches Count"))
            {
                RenderTexture prev = cam.targetTexture;
                long bt = -1, bd = 0, bb = 0, bs = 0, lastT = -1; int taken = 0; bool stable = false;
                for (int i = 0; i < 10 && !stable; i++)
                {
                    cam.targetTexture = _probeTarget;
                    yield return null;                      // fresh frame: this frame renders once, below
                    WaterReflection.RenderMirrorsFor(cam);
                    cam.Render();
                    cam.targetTexture = prev;
                    yield return null;                      // the recorder now holds the frame that contained the single render
                    long t = tri.LastValue; taken++;
                    if (bt < 0 || t < bt) { bt = t; bd = draw.LastValue; bb = batch.LastValue; bs = setp.LastValue; }
                    if (lastT > 0 && Mathf.Abs(t - lastT) <= 0.01f * Mathf.Min(t, lastT)) stable = true;
                    lastT = t;
                }
                Debug.Log(string.Format("[PERF] {0} counters: tris={1} draws={2} batches={3} setPass={4} samples={5} unstable={6}", pose, bt, bd, bb, bs, taken, stable ? 0 : 1));
            }
        }

        // Triangles per pass: water-mirror picture alone, camera without shadows, camera with shadows (shadow cost = difference).
        private System.Collections.IEnumerator PerfBreakdown(string pose, Camera cam)
        {
            var cat = Unity.Profiling.ProfilerCategory.Render;
            var rp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset;
            float sd = rp.shadowDistance;
            using (var tri = Unity.Profiling.ProfilerRecorder.StartNew(cat, "Triangles Count"))
            {
                RenderTexture prev = cam.targetTexture;
                cam.targetTexture = _probeTarget;
                yield return null;
                WaterReflection.RenderMirrorsFor(cam); yield return null;
                long mt = tri.LastValue;
                rp.shadowDistance = 0.1f; cam.Render(); yield return null;
                long nt = tri.LastValue;
                rp.shadowDistance = sd; cam.Render(); yield return null;
                long ft = tri.LastValue;
                cam.targetTexture = prev;
                Debug.Log(string.Format("[PERF] {0} breakdown: mirror tris={1} | main-noshadow tris={2} | main+shadow tris={3} (shadows={4})", pose, mt, nt, ft, ft - nt));
            }
        }

        private static void SetTerrainError(float e)
        {
            foreach (Terrain t in Terrain.activeTerrains) t.heightmapPixelError = e;
        }

        private static Vector2 TrackAtArc(float arc, out float elev)
        {
            float[] a = FragileCargo.Core.Level.AmazonLayout.TrackArc;
            Vector2[] tr = FragileCargo.Core.Level.AmazonLayout.Track;
            float[] te = FragileCargo.Core.Level.AmazonLayout.TrackElev;
            int i = 0;
            while (i < a.Length - 2 && a[i + 1] < arc) i++;
            float u = Mathf.Clamp01((arc - a[i]) / Mathf.Max(0.001f, a[i + 1] - a[i]));
            elev = Mathf.Lerp(te[i], te[i + 1], u);
            return Vector2.Lerp(tr[i], tr[i + 1], u);
        }

        private System.Collections.IEnumerator TourRoutine()
        {
            Debug.Log($"[TOURT] routine start t={Time.realtimeSinceStartup:F2} frame={Time.frameCount}");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tourslow") >= 0) yield return new WaitForSecondsRealtime(6f);
            else
            {
                // Ready = the local player's camera rig and the car art exist (host spawned the rig); then a few frames for HUD/exposure/mirrors to settle.
                for (int i = 0; i < 1500 && (FindFirstObjectByType<PlayerCameraRig>() == null || FindFirstObjectByType<FragileCargo.Game.Art.CarBodyArt>() == null); i++) yield return null;
                Debug.Log($"[TOURT] rig ready t={Time.realtimeSinceStartup:F2} frame={Time.frameCount}");
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-introseq") >= 0)
                {
                    // Opening camera sweep: one still every 0.8 s from the first frame the player sees (needs -introseq so batch mode runs the intro).
                    for (int i = 0; i < 7; i++) { yield return new WaitForSecondsRealtime(0.8f); Capture("intro_" + i); }
                }
                for (int i = 0; i < 30; i++) yield return null;
                var toasts = FindFirstObjectByType<FragileCargo.UI.HudToasts>();
                if (toasts != null) { toasts.Dismiss(); yield return null; yield return null; }
            }
            yield return null;
            Debug.Log($"[TOURT] warmup done t={Time.realtimeSinceStartup:F2} frame={Time.frameCount}");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tourseat") >= 0)
            {
                // Dev stills: -autodrive walks the player to the door and seats him; give it time.
                for (int i = 0; i < 7; i++) { yield return new WaitForSecondsRealtime(1f); Capture("walk_" + i); } // the autodrive walk to the door: the E prompt and the seat-entry blend
            }
            for (int di = 0; di + 1 < System.Environment.GetCommandLineArgs().Length; di++) if (System.Environment.GetCommandLineArgs()[di] == "-tourday") { FragileCargo.Game.DayCycle.SetDebugArc(float.Parse(System.Environment.GetCommandLineArgs()[di + 1], System.Globalization.CultureInfo.InvariantCulture) * Mathf.Max(1f, FragileCargo.Core.Level.LevelContext.Current.TrackLength)); yield return new WaitForSecondsRealtime(1f); } // -tourday F (0..1): pin the real DayCycle to that fraction of the track (0 morning, .62 golden, .82 dusk, 1 night)
            Capture("t00_spawn_view"); // the real first frame the player sees (player camera still active)
            var rig = FindFirstObjectByType<PlayerCameraRig>();
            if (rig != null) rig.enabled = false;
            var chase = FindFirstObjectByType<ChaseCamera>();
            if (chase != null) chase.enabled = false;
            bool seatTour = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tourseat") >= 0;
            foreach (string raw in File.ReadAllLines(_tourFile))
            {
                if (seatTour)
                {
                    // the cockpit view hides the player's body; stills show the seated driver
                    var pcc = FindFirstObjectByType<CharacterController>();
                    Transform pg = pcc != null ? pcc.transform.Find("Graphics") : null;
                    bool cockpitPose = raw.TrimStart().StartsWith("cockpit"); // the real cockpit camera hides the player's own body
                    if (pg != null) foreach (Renderer r in pg.GetComponentsInChildren<Renderer>(false)) r.enabled = !cockpitPose;
                }
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] t = line.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                if (t.Length < 6) continue;
                var c = System.Globalization.CultureInfo.InvariantCulture;
                Camera cam = Camera.main;
                if (cam == null) continue;
                if (t[1].StartsWith("arc"))
                {
                    // name arcS back up side pitch: stand `back` m before track arc S, `up` m above the track, `side` m to the right, looking along the track.
                    float arcS = float.Parse(t[1].Substring(3), c), back = float.Parse(t[2], c);
                    Vector2 here = TrackAtArc(arcS - back, out float ey), ahead = TrackAtArc(arcS - back + 4f, out _);
                    Vector2 dir = (ahead - here).normalized, rightA = new Vector2(dir.y, -dir.x);
                    Vector2 q = here + rightA * float.Parse(t[4], c);
                    float gy = ey;
                    if (Physics.Raycast(new Vector3(q.x, ey + 60f, q.y), Vector3.down, out RaycastHit gh, 120f)) gy = gh.point.y;
                    cam.transform.SetPositionAndRotation(new Vector3(q.x, gy + float.Parse(t[3], c), q.y), Quaternion.Euler(float.Parse(t[5], c), Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0f));
                }
                else if (t[1].StartsWith("crossing"))
                {
                    // name crossingN back up side pitch: stand on the track `back` m before creek crossing N's centre, `up` m above the deck, `side` m to the right, looking along the track.
                    var cr = FragileCargo.Core.Level.AmazonLayout.Crossings[int.Parse(t[1].Substring(8), c)];
                    var right = new Vector2(cr.Dir.y, -cr.Dir.x);
                    Vector2 xz = cr.Center - cr.Dir * float.Parse(t[2], c) + right * float.Parse(t[4], c);
                    cam.transform.SetPositionAndRotation(new Vector3(xz.x, cr.DeckY + float.Parse(t[3], c), xz.y), Quaternion.Euler(float.Parse(t[5], c), Mathf.Atan2(cr.Dir.x, cr.Dir.y) * Mathf.Rad2Deg + (t.Length > 6 ? float.Parse(t[6], c) : 0f), 0f)); // optional 7th token: extra yaw (deg) so the bridge can be seen from the side / from under
                }
                else if (t[1].StartsWith("raft"))
                {
                    // name raftX dx dy dz yaw pitch: the raft is cast off at river-ride x (rig on the deck when the name has _rig), then the camera sits dx/dy/dz (world) from it.
                    DevRig.WarpToRide(float.Parse(t[1].Substring(4).Split('_')[0], c), t[1].Contains("_rig"));
                    yield return new WaitForSeconds(t[1].Contains("_late") ? 6f : 2.5f);
                    Transform raft = DevRig.Raft;
                    if (raft == null) continue;
                    cam.transform.SetPositionAndRotation(raft.position + new Vector3(float.Parse(t[2], c), float.Parse(t[3], c), float.Parse(t[4], c)), Quaternion.Euler(float.Parse(t[6], c), float.Parse(t[5], c), 0f));
                }
                else if (t[1] == "carat" && t.Length >= 8)
                {
                    // name carat ARC right up fwd yawRel pitch: warp the rig to track arc ARC (host), pin the day-cycle light there, then frame as "car".
                    float warpArc = float.Parse(t[2], c);
                    DevRig.WarpToArc(warpArc);
                    FragileCargo.Game.DayCycle.SetDebugArc(warpArc);
                    yield return new WaitForSecondsRealtime(3.5f);
                    var nv2 = FindFirstObjectByType<FragileCargo.Game.Art.CarBodyArt>();
                    if (nv2 == null) continue;
                    Transform ct2 = nv2.transform.parent;
                    Vector3 lp2 = new Vector3(float.Parse(t[3], c), float.Parse(t[4], c) - FragileCargo.VehiclePhysics.Greybox.GreyboxVehicleBuilder.BusGround, float.Parse(t[5], c));
                    cam.transform.SetPositionAndRotation(ct2.TransformPoint(lp2), ct2.rotation * Quaternion.Euler(float.Parse(t[7], c), float.Parse(t[6], c), 0f));
                }
                else if (t[1] == "car")
                {
                    // name car right up fwd yawRel pitch: camera in the minibus's frame (metres from the ground point under the car's origin; yawRel 0 = looking forward, 90 = to the right), follows the car.
                    var nv = FindFirstObjectByType<FragileCargo.Game.Art.CarBodyArt>();
                    if (nv == null) continue;
                    Transform ct = nv.transform.parent;
                    Vector3 lp = new Vector3(float.Parse(t[2], c), float.Parse(t[3], c) - FragileCargo.VehiclePhysics.Greybox.GreyboxVehicleBuilder.BusGround, float.Parse(t[4], c));
                    cam.transform.SetPositionAndRotation(ct.TransformPoint(lp), ct.rotation * Quaternion.Euler(float.Parse(t[6], c), float.Parse(t[5], c), 0f));
                }
                else
                {
                    // audit3: absolute poses are kept at least 1.8 m above the real terrain, so a shot is never inside a hill or under the water plane
                    var wp = new Vector3(float.Parse(t[1], c), float.Parse(t[2], c), float.Parse(t[3], c));
                    Terrain terr = Terrain.activeTerrain;
                    if (terr != null) wp.y = Mathf.Max(wp.y, terr.SampleHeight(wp) + terr.transform.position.y + 1.8f);
                    cam.transform.SetPositionAndRotation(wp, Quaternion.Euler(float.Parse(t[5], c), float.Parse(t[4], c), 0f));
                }
                // Night / lantern check (dev): a pose named *_lamp gets one warm point light (like a camp lantern / dock lamp) 3 m in front of the camera; use with -tourday 1 (night).
                if (t[0].Contains("_lamp"))
                {
                    if (_tourLamp == null)
                    {
                        _tourLamp = new GameObject("TourLamp").AddComponent<Light>();
                        _tourLamp.type = LightType.Point; _tourLamp.color = new Color(1f, 0.7f, 0.38f); _tourLamp.range = 13f; _tourLamp.intensity = 6f; _tourLamp.shadows = LightShadows.None;
                    }
                    _tourLamp.enabled = true;
                    var lm = System.Text.RegularExpressions.Regex.Match(t[0], @"_lamp(\d+)"); float lampD = lm.Success ? float.Parse(lm.Groups[1].Value) : 3.5f;   // _lamp7 = 7 m ahead
                    _tourLamp.transform.position = cam.transform.position + cam.transform.forward * lampD + Vector3.up * 0.4f;
                    yield return null;
                }
                else if (_tourLamp != null) _tourLamp.enabled = false;
                // Forced feedback for stills: a pose named *_hit / *_warn raises the same Core events a real hit / tilt would.
                if (t[0].Contains("_hit") || t[0].Contains("_warn"))
                {
                    FragileCargo.Core.Events.CargoEvents.LocalCrateIntegrity.Raise(new FragileCargo.Core.Events.CargoIntegrity(100f, 100f, 0f, 1000, 1000));
                    yield return null;
                    if (t[0].Contains("_hit")) FragileCargo.Core.Events.CargoEvents.LocalCrateIntegrity.Raise(new FragileCargo.Core.Events.CargoIntegrity(85f, 100f, 15f, 850, 1000, 150));
                    else FragileCargo.Core.Events.CargoEvents.CargoStrain.Raise(0.9f);
                    for (int i = 0; i < 2; i++) yield return null;
                    Capture(t[0]);
                    FragileCargo.Core.Events.CargoEvents.CargoStrain.Raise(0f);
                    continue;
                }
                if (t[0].StartsWith("bld_")) { yield return StartCoroutine(BuildStill(t[0], cam)); continue; }
                if (t[0].Contains("_hold") || t[0].Contains("_laid"))
                {
                    // Free placement stills (dev): _hold = carrying a long plank at the view (no auto-fit), _laid = the plank put down level 0.6 m above the gorge gap and left to physics.
                    Time.timeScale = TourTimeScale; // game-time waits below run 6x faster in wall time
                    BuildInput.DebugActive = true;
                    BuildInput.DebugPiece = 1;
                    FragileCargo.Networking.BuildBridge.DevIgnoreRange = true;
                    FragileCargo.Networking.BuildBridge.Have = _ => 99;
                    yield return new WaitForSeconds(1f);
                    if (t[0].Contains("_laid"))
                    {
                        var cr = FragileCargo.Core.Level.AmazonLayout.Crossings[0];
                        BuildInput.DebugFreePosition = new Vector3(cr.Center.x, cr.DeckY + 0.6f, cr.Center.y);
                        BuildInput.DebugFreeEuler = new Vector3(0f, Mathf.Atan2(cr.Dir.x, cr.Dir.y) * Mathf.Rad2Deg, 0f);
                        BuildInput.DebugFreePoseSet = true;
                        yield return new WaitForSeconds(0.5f);
                        BuildInput.DebugPlaceNow = true;
                        yield return new WaitForSeconds(0.3f);
                        BuildInput.DebugFreePoseSet = false;
                        BuildInput.DebugActive = false;
                        yield return new WaitForSeconds(4f);
                    }
                    Time.timeScale = 1f;
                    var tt = FindFirstObjectByType<FragileCargo.UI.HudToasts>();
                    if (tt != null) tt.Dismiss(); // toasts run on real time; the shortened waits would leave one on screen
                    for (int i = 0; i < 4; i++) yield return null;
                    Capture(t[0]);
                    BuildInput.DebugActive = false;
                    continue;
                }
                for (int i = 0; i < 4; i++) yield return null;
                float tc0 = Time.realtimeSinceStartup;
                Capture(t[0]);
                Debug.Log($"[TOURT] {t[0]} t={tc0:F2} capture={(Time.realtimeSinceStartup - tc0) * 1000f:F0}ms");
                if (_perfProbe) yield return PerfProbe(t[0], Camera.main);
            }
            WaitEncodes();
            Debug.Log($"[TOURT] done t={Time.realtimeSinceStartup:F2}");
            Application.Quit();
        }


        // -gorgeseq (with -host -autodrive): the core verb on real frames through the player's own camera. Warp 90 m before the broken gorge, take a 0.3 m kerb at speed
        // (the crate takes honest damage), stop short of the gap, put a long plank across it through the real build-mode path (BuildInput free pose + place), drive over.
        // Writes seq_1_approach / seq_2_placed / seq_3_midspan / seq_4_farside .png; log lines start [GORGESEQ].
        // -raftride (with -host): D-raft-2, the real raft ride. Rig on the quay, scripted driver boards the moored raft, the deck load casts it off, the current carries it down the river
        // (time scale 2 so the ~75 s ride fits one minute), it docks at the pier and the driver drives off to the pad. Log lines [RAFTRIDE]; stills rr_NN_*.png.
        private System.Collections.IEnumerator RaftRideRoutine()
        {
            { float w0 = Time.realtimeSinceStartup; int n = 0; while (Time.realtimeSinceStartup - w0 < 7f) { if (DevRig.Raft != null && n < 40) { n++; var rb0 = DevRig.Raft.GetComponent<Rigidbody>(); Debug.Log("[RAFTRIDE] early " + DevRig.Raft.position.ToString("F2") + " rot " + DevRig.Raft.eulerAngles.ToString("F1") + " v " + rb0.linearVelocity.ToString("F2") + " kin " + rb0.isKinematic + " sleep " + rb0.IsSleeping()); } yield return new WaitForSecondsRealtime(0.1f); } }
            for (int i = 0; i < 400 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[RAFTRIDE] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            { float ws = Time.realtimeSinceStartup; while (!FragileCargo.Networking.PlayerBridge.LocalIsDriver && Time.realtimeSinceStartup - ws < 60f) yield return null; Debug.Log("[RAFTRIDE] driver seated=" + FragileCargo.Networking.PlayerBridge.LocalIsDriver); } // the scripted player must sit before the rig is warped, else nobody drives
            float quay = FragileCargo.Core.Level.AmazonLayout.HarborDockZ;
            DevRig.WarpToQuayAt(0f, quay + 24f);
            yield return new WaitForSecondsRealtime(1f);
            DevRig.LoadAllPackages();
            bool finished = false; float tFinish = -1f; bool oarPrompt = false; int jamShots = 0; var cam = Camera.main;
            System.Action<RunResult> onFinish = r => { finished = true; Debug.Log("[RAFTRIDE] RESULTS delivered=" + r.Delivered + " integrity=" + r.Integrity.ToString("F1") + "/" + r.MaxIntegrity + " payout=" + r.Payout + " seconds=" + r.Seconds.ToString("F0")); };
            RunEvents.Finished.Subscribe(onFinish);
            yield return new WaitForSecondsRealtime(2f);
            car.Body.gameObject.AddComponent<RouteHitLog>();
            if (DevRig.Raft != null) DevRig.Raft.gameObject.AddComponent<RouteHitLog>();
            { var sb = new System.Text.StringBuilder(); for (float pz = -44f; pz >= -62f; pz -= 1f) { sb.Append(pz.ToString("F0") + ":"); foreach (RaycastHit ph in Physics.RaycastAll(new Vector3(0f, 8f, pz), Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore)) sb.Append(ph.collider.name + "@" + ph.point.y.ToString("F2") + " "); sb.Append(" | "); } Debug.Log("[RAFTRIDE] probe " + sb); if (DevRig.Raft != null) { var rbc = DevRig.Raft.GetComponent<BoxCollider>(); Debug.Log("[RAFTRIDE] raftbox " + rbc.bounds.ToString("F2") + " size " + rbc.size + " pos " + DevRig.Raft.position.ToString("F2") + " rot " + DevRig.Raft.eulerAngles.ToString("F1")); foreach (Collider oc in Physics.OverlapBox(rbc.bounds.center, rbc.bounds.extents, DevRig.Raft.rotation, ~0, QueryTriggerInteraction.Ignore)) Debug.Log("[RAFTRIDE] overlap " + oc.name + " " + oc.GetType().Name + " " + oc.bounds.ToString("F1")); } }
            var rig = FindFirstObjectByType<PlayerCameraRig>(); if (rig != null) rig.enabled = false;
            var chase = FindFirstObjectByType<ChaseCamera>(); if (chase != null) chase.enabled = false;
            PlayerVehicleInput.ScriptedCruise = 3.5f;
            PlayerVehicleInput.ScriptedRoute = new[] { new Vector3(0f, 0f, quay + 8f), new Vector3(0f, 0f, quay - 12f), new Vector3(0f, 0f, quay - 19f) };
            float t0 = Time.realtimeSinceStartup, nextShot = 0f, nextLog = 0f; int shot = 0; bool leftDock = false, docked = false, offloaded = false, stallLogged = false, driveOff = false;
            Transform raft = DevRig.Raft;
            float tDock = -1f;
            while (Time.realtimeSinceStartup - t0 < 160f && !(offloaded && finished))
            {
                float t = Time.realtimeSinceStartup - t0;
                raft = DevRig.Raft;
                Vector3 cp = car.transform.position;
                if (finished && tFinish < 0f) tFinish = t;
                if (raft != null && !leftDock && raft.position.x > 6f) { leftDock = true; Debug.Log("[RAFTRIDE] under way t=" + t.ToString("F0")); }
                if (!docked && DevRig.RaftDocked)
                {
                    docked = true; tDock = t;
                    Debug.Log("[RAFTRIDE] docked t=" + t.ToString("F0"));
                }

                if (docked && !driveOff && t > tDock + 6f)
                {
                    driveOff = true;
                    var pad = FragileCargo.Core.Level.RiverRide.PadCentre; float dx = FragileCargo.Core.Level.RiverRide.DockX;
                    PlayerVehicleInput.ScriptedCruise = 3.5f;
                    PlayerVehicleInput.ScriptedRoute = new[] { new Vector3(dx, 0f, raft.position.z - 6f), new Vector3(dx, 0f, FragileCargo.Core.Level.RiverRide.PierNoseZ - 3f), new Vector3(pad.x, 0f, pad.z) };
                    Debug.Log("[RAFTRIDE] drive off t=" + t.ToString("F0"));
                }

                if (docked && Vector2.Distance(new Vector2(cp.x, cp.z), new Vector2(FragileCargo.Core.Level.RiverRide.PadCentre.x, FragileCargo.Core.Level.RiverRide.PadCentre.z)) < 8f) offloaded = true;
                if (raft != null && leftDock && t > 62f && !stallLogged && raft.GetComponent<Rigidbody>().linearVelocity.magnitude < 0.05f)
                {
                    stallLogged = true; { var sbt = new System.Text.StringBuilder(); for (float dz = -18f; dz <= 18f; dz += 3f) { float zz = FragileCargo.Core.Level.AmazonHeight.RiverCenterAt(raft.position.x) + dz; if (Physics.Raycast(new Vector3(raft.position.x, 10f, zz), Vector3.down, out RaycastHit th, 20f, ~0, QueryTriggerInteraction.Ignore)) sbt.Append(dz.ToString("F0") + ":" + th.point.y.ToString("F1") + "(" + th.collider.name + ") "); } Debug.Log("[RAFTRIDE] STALL bed " + sbt); } var sbx = raft.GetComponent<BoxCollider>();
                    foreach (Collider oc in Physics.OverlapBox(sbx.bounds.center, sbx.bounds.extents + Vector3.one * 0.6f, raft.rotation, ~0, QueryTriggerInteraction.Ignore))
                        if (oc.transform.root != raft.root && oc.transform.root != car.transform.root) Debug.Log("[RAFTRIDE] STALL near " + oc.name + " " + oc.GetType().Name + " " + oc.bounds.ToString("F1"));
                }

                if (t > nextLog)
                {
                    nextLog = t + 1f;
                    DevRig.RigParts(out Transform tr, out Transform cr);
                    string rs = raft != null ? string.Format("raft=({0:F1},{1:F2},{2:F1}) tiltUp={3:F3} yaw={4:F0} vel={5:F1}", raft.position.x, raft.position.y, raft.position.z, raft.up.y, raft.eulerAngles.y, raft.GetComponent<Rigidbody>().linearVelocity.magnitude) : "raft=none";
                    if (DevRig.CrateIntegrity(out float hp, out float hpMax)) rs += string.Format(" crateHP={0:F0}/{1:F0} packages={2} moored={3}", hp, hpMax, DevRig.PackagesAboard, DevRig.RaftMoored);
                    Debug.Log(string.Format("[RAFTRIDE] t={0:F0} {1} car=({2:F1},{3:F2},{4:F1}) trailerUp={5:F2} crateY={6:F1} speed={7:F1}", t, rs, cp.x, cp.y, cp.z, tr != null ? tr.up.y : -1f, cr != null ? cr.position.y : 0f, car.Body.linearVelocity.magnitude));
                }

                // D-raft-7 stills: the take-the-oar prompt, and each driftwood jam as the raft closes on it
                if (!oarPrompt && rig != null && !DevRig.RaftMoored && !DevRig.LocalSeated && FragileCargo.Core.Events.RiverEvents.OarsManned == 0)
                {
                    oarPrompt = true;
                    rig.enabled = true;
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return new WaitForEndOfFrame();
                    Capture("oar_prompt");
                    rig.enabled = false;
                }

                for (int j = 0; raft != null && cam != null && j < FragileCargo.Core.Level.RaftHazards.Count; j++)
                {
                    Vector3 jam = FragileCargo.Core.Level.RaftHazards.Position(j);
                    if ((jamShots & (1 << j)) != 0 || raft.position.x < jam.x - 13f) continue;
                    jamShots |= 1 << j;
                    Vector3 eye = new Vector3(jam.x - 13f, 8f, jam.z + (jam.z > raft.position.z ? -10f : 10f));
                    cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(jam - eye));
                    cam.fieldOfView = 55f;
                    yield return new WaitForEndOfFrame();
                    Capture("jam_" + j);
                }

                if (t > nextShot || offloaded)
                {
                    nextShot = t + (leftDock ? 6f : 3f);
                    if (cam != null && raft != null)
                    {
                        Vector3 c = (leftDock || docked) ? raft.position : cp;
                        Vector3 pos = c + new Vector3(-9f, 9f, (shot % 2 == 0) ? 20f : 6f);
                        if (docked || shot % 3 == 2) pos = c + new Vector3(14f, 8f, 18f);
                        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(c + Vector3.up * 1.2f - pos));
                        cam.fieldOfView = 62f;
                        yield return new WaitForEndOfFrame();
                        Capture("rr_" + (shot++).ToString("D2") + "_t" + Mathf.RoundToInt(t) + (finished ? "_results" : docked ? "_docked" : ""));
                        if (leftDock && !docked && rig != null)
                        {
                            // D-raft-7: the oar crew close up, then the player's own camera (prompt and hints)
                            int st = 0;
                            while (st < 3 && (FragileCargo.Core.Events.RiverEvents.OarsManned & (1 << st)) == 0) st++;
                            Vector2 sp = FragileCargo.Core.Level.RaftHazards.Station(st);
                            Vector3 oar = raft.TransformPoint(new Vector3(sp.x * 1.2f, 1.2f, sp.y));
                            Vector3 eye = raft.TransformPoint(new Vector3(-sp.x, 4.5f, sp.y * 1.6f));
                            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(oar - eye));
                            cam.fieldOfView = 55f;
                            yield return new WaitForEndOfFrame();
                            Capture("oar_" + shot.ToString("D2") + "_t" + Mathf.RoundToInt(t));
                            rig.enabled = true;
                            yield return new WaitForSecondsRealtime(0.4f);
                            yield return new WaitForEndOfFrame();
                            Capture("play_" + shot.ToString("D2") + "_t" + Mathf.RoundToInt(t));
                            rig.enabled = false;
                            Debug.Log("[RAFTRIDE] oars=" + FragileCargo.Core.Events.RiverEvents.OarsManned + " steer=" + FragileCargo.Core.Events.RiverEvents.OarSteer.ToString("F2") + " t=" + Mathf.RoundToInt(t));
                        }
                    }
                }

                yield return null;
            }

            if (finished) { if (rig != null) rig.enabled = true; yield return new WaitForSecondsRealtime(3f); yield return new WaitForEndOfFrame(); Capture("rr_99_results"); WaitEncodes(); }
            RunEvents.Finished.Unsubscribe(onFinish);
            DevRig.RigParts(out Transform t2, out Transform c2);
            Debug.Log("[RAFTRIDE] END car=" + car.transform.position.ToString("F1") + " docked=" + docked + " dockT=" + tDock.ToString("F0") + " offloaded=" + offloaded + " finished=" + finished + " packages=" + DevRig.PackagesAboard + " trailerUp=" + (t2 != null ? t2.up.y : -1f) + " crateY=" + (c2 != null ? c2.position.y : 0f));
            Application.Quit();
        }

        private System.Collections.IEnumerator GorgeSeqRoutine()
        {
            yield return new WaitForSecondsRealtime(7f);
            for (int i = 0; i < 300 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[GORGESEQ] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            for (float w = Time.realtimeSinceStartup; !DevRig.LocalSeated && Time.realtimeSinceStartup - w < 15f;) yield return null;   // warping mid-walk strands the scripted driver
            car.Body.gameObject.AddComponent<RouteHitLog>();
            var cr = FragileCargo.Core.Level.AmazonLayout.Crossings[0];
            var dir = new Vector3(cr.Dir.x, 0f, cr.Dir.y).normalized;
            var centre = new Vector3(cr.Center.x, cr.DeckY, cr.Center.y);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float lip = FragileCargo.Core.Level.AmazonHeight.CrossingLipHalf(0);
            int value = -1, baseValue = -1, lost = 0; float maxLat = 0f; bool kerbLive = false, dmgDone = false; float dmgAt = -1f;
            System.Action<CargoIntegrity> onHit = v => { value = v.Value; baseValue = v.BaseValue; if (v.Damage > 0f) { lost += v.ValueLost; Debug.Log("[GORGESEQ] DAMAGE " + v.Damage.ToString("F1") + " lost=$" + v.ValueLost + " value=$" + v.Value); if (kerbLive && dmgAt < 0f) dmgAt = Time.realtimeSinceStartup; } };
            CargoEvents.LocalCrateIntegrity.Subscribe(onHit);
            float total = FragileCargo.Core.Level.AmazonLayout.TrackArc[FragileCargo.Core.Level.AmazonLayout.TrackArc.Length - 1];
            float gorgeArc = 0f, best = 1e9f;
            for (float a = 0f; a < total; a += 1f) { Vector2 q = TrackAtArc(a, out _); float d = (q - cr.Center).sqrMagnitude; if (d < best) { best = d; gorgeArc = a; } }
                        float Lat() { Vector3 d3 = car.transform.position - centre; return Vector3.Dot(d3, Quaternion.Euler(0f, yaw, 0f) * Vector3.right); }
            PlayerCameraRig camRig = null; ChaseCamera camChase = null;
            // Gap-showing shot: camera behind-left of the bus, raised, looking at the bridge centre so bus, stub and gap are all in frame.
            void GapShot(string nm, float back, float side, float up = 4.2f, float lookDown = 0f)
            {
                camRig = FindFirstObjectByType<PlayerCameraRig>(); camChase = FindFirstObjectByType<ChaseCamera>();
                if (camRig != null) camRig.enabled = false; if (camChase != null) camChase.enabled = false;
                Camera cm = Camera.main; if (cm == null) { Capture(nm); return; }
                Vector3 f = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized, rt = Vector3.Cross(Vector3.up, f);
                Vector3 cp = car.transform.position - f * back - rt * side + Vector3.up * up;
                Vector3 look = (car.transform.position + centre) * 0.5f; look.y = centre.y - lookDown;
                cm.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(look - cp)); cm.fieldOfView = 60f; Debug.Log("[GORGESEQ] gapshot " + nm + " rig=" + (camRig != null) + " chase=" + (camChase != null) + " cam=" + cm.name + " at " + cp.ToString("F1"));
                Capture(nm);
                if (camRig != null) camRig.enabled = true; if (camChase != null) camChase.enabled = true;
            }
            System.Collections.IEnumerator DmgCheck() { if (!dmgDone && dmgAt > 0f && Time.realtimeSinceStartup - dmgAt > 0.25f) { dmgDone = true; yield return new WaitForEndOfFrame(); Capture("seq_damage"); } }
            float Progress()
            {
                Vector2 pp = new Vector2(car.transform.position.x, car.transform.position.z);
                float bd = 1e9f, ba = gorgeArc;
                for (float a = gorgeArc - 160f; a < gorgeArc + 60f; a += 1f) { float d = (TrackAtArc(a, out _) - pp).sqrMagnitude; if (d < bd) { bd = d; ba = a; } }
                return ba - gorgeArc;
            }
            Vector3 GroundAt(float along)
            {
                Vector2 q = TrackAtArc(gorgeArc + along, out float ey);
                var p = new Vector3(q.x, ey, q.y);
                if (Physics.Raycast(p + Vector3.up * 40f, Vector3.down, out RaycastHit h, 120f, ~0, QueryTriggerInteraction.Ignore)) p.y = h.point.y;
                return p;
            }

            Debug.Log("[GORGESEQ] gorgeArc=" + gorgeArc.ToString("F0") + " offTrackCentre=" + Mathf.Sqrt(best).ToString("F1") + " m");
            float startAlong = -(lip + 78f);
            Vector3 sd = GroundAt(startAlong + 3f) - GroundAt(startAlong);
            FragileCargo.Networking.BuildBridge.DebugGorge(0, GroundAt(startAlong) + Vector3.up * 1.2f, Mathf.Atan2(sd.x, sd.z) * Mathf.Rad2Deg);
            PlayerVehicleInput.ScriptedCruise = 3f;
            PlayerVehicleInput.ScriptedRoute = new[] { GroundAt(startAlong + 20f) };
            yield return new WaitForSecondsRealtime(3f);
            { float edge = -1f; for (float k = 0f; k < 8f; k += 0.05f) if (Physics.Raycast(centre - dir * k + Vector3.up * 1f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)) { edge = k; break; } Debug.Log("[GORGESEQ] near deck edge at " + edge.ToString("F2") + " m from centre (layout gap half " + cr.GapHalf.ToString("F2") + ")"); }
            GapShot("seq_1_approach", 10f, 4f);
            Debug.Log("[GORGESEQ] approach progress=" + Progress().ToString("F1") + " lip=" + lip.ToString("F1") + " value=$" + value + "/" + baseValue);

            // The kerb: a 0.3 m step across the road 44 m before the lip.
            Vector3 kerbAt = GroundAt(-(lip + 44f));
            Vector3 kd = (GroundAt(-(lip + 43f)) - kerbAt).normalized; kd.y = 0f;
            var kerb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kerb.name = "SeqKerb"; kerbLive = true; PaintDebugBlock(kerb);
            kerb.transform.SetPositionAndRotation(kerbAt + Vector3.up * 0.175f, Quaternion.LookRotation(kd));
            kerb.transform.localScale = new Vector3(9f, 0.35f, 1.2f);
            var stopPoint = GroundAt(-(lip + 6f));
            PlayerVehicleInput.ScriptedCruise = 12f;
            PlayerVehicleInput.ScriptedRoute = new[] { GroundAt(-(lip + 60f)), GroundAt(-(lip + 36f)), GroundAt(-(lip + 12f)), stopPoint };
            float tEnd = Time.realtimeSinceStartup + 14f;
            float nextLog = 0f;
            while (Time.realtimeSinceStartup < tEnd && Progress() < -(lip + 14f))
            {
                if (Time.realtimeSinceStartup > nextLog) { nextLog = Time.realtimeSinceStartup + 1f; Debug.Log("[GORGESEQ] run progress=" + Progress().ToString("F1") + " speed=" + car.Body.linearVelocity.magnitude.ToString("F1") + " up=" + car.transform.up.y.ToString("F2")); }
                yield return StartCoroutine(DmgCheck());
                yield return null;
            }
            PlayerVehicleInput.ScriptedCruise = 3f;
            PlayerVehicleInput.ScriptedRoute = new[] { stopPoint };
            yield return new WaitForSecondsRealtime(3.5f);
            Destroy(kerb);
            yield return StartCoroutine(DmgCheck());
            Debug.Log("[GORGESEQ] stopped progress=" + Progress().ToString("F1") + " speed=" + car.Body.linearVelocity.magnitude.ToString("F1") + " value=$" + value + "/" + baseValue + " lost=$" + lost);

            GapShot("seq_gorge_down", -17f, 0f, 9f, 9f);
            // Build mode, long plank, placed across the gap at deck level + 0.6 m (same path as pressing B, 2, aiming, LMB; the pose is forced because the bot has no mouse).
            BuildInput.DebugActive = true;
            BuildInput.DebugOriginSet = true;
            BuildInput.DebugOrigin = car.transform.position;
            BuildInput.DebugYaw = yaw;
            BuildInput.DebugPiece = 1;
            FragileCargo.Networking.BuildBridge.DevIgnoreRange = true;
            FragileCargo.Networking.BuildBridge.Have = _ => 99;
            yield return new WaitForSecondsRealtime(1f);
            // Two long planks side by side, one per wheel track (a single 0.6 m plank cannot carry a car).
            Vector3 lateral = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            foreach (float off in new[] { -0.9f, 0.9f })
            {
                BuildInput.DebugFreePosition = centre + lateral * off + Vector3.up * 0.2f;
                BuildInput.DebugFreeEuler = new Vector3(0f, yaw, 0f);
                BuildInput.DebugFreePoseSet = true;
                yield return new WaitForSecondsRealtime(0.5f);
                BuildInput.DebugPlaceNow = true;
                yield return new WaitForSecondsRealtime(0.6f);
            }
            BuildInput.DebugFreePoseSet = false;
            BuildInput.DebugActive = false;
            BuildInput.DebugOriginSet = false;
            yield return new WaitForSecondsRealtime(3f);
            Capture("seq_2_placed");
            Debug.Log("[GORGESEQ] lat at placed=" + Lat().ToString("F2"));

            PlayerVehicleInput.ScriptedCruise = 4f;
            var xr = new System.Collections.Generic.List<Vector3>();
            for (float k = -lip - 6f; k <= lip + 25f; k += 3f) xr.Add(Mathf.Abs(k) < lip ? centre + dir * k : GroundAt(k)); // on the bridge axis: the road meets it ~2.5 m off-centre and the stub rails would catch the bumper // deck-level points over the span (the ground under it is the ravine floor)
            PlayerVehicleInput.ScriptedRoute = xr.ToArray();
            tEnd = Time.realtimeSinceStartup + 14f;
            float nextXLog = 0f;
            while (Time.realtimeSinceStartup < tEnd && Progress() < -1f)
            {
                if (Time.realtimeSinceStartup > nextXLog) { nextXLog = Time.realtimeSinceStartup + 0.4f; Debug.Log("[GORGESEQ] cross fwdv=" + Vector3.Dot(car.Body.linearVelocity, car.transform.forward).ToString("F1") + " progress=" + Progress().ToString("F1") + " speed=" + car.Body.linearVelocity.magnitude.ToString("F1") + " y=" + car.transform.position.y.ToString("F1") + " up=" + car.transform.up.y.ToString("F2") + " fwdDotDir=" + Vector3.Dot(car.transform.forward, dir).ToString("F2")); }
                if (car.Body.linearVelocity.magnitude < 0.3f && Progress() > -22f && Time.realtimeSinceStartup > nextXLog - 0.9f)
                {
                    for (float k = 0f; k <= 8f; k += 1f)
                        if (Physics.Raycast(car.transform.position + car.transform.forward * k + Vector3.up * 3f, Vector3.down, out RaycastHit dh, 10f, ~0, QueryTriggerInteraction.Ignore))
                            Debug.Log("[GORGESEQ] down k=" + k + " -> " + dh.collider.name + "/" + dh.collider.transform.root.name + " y=" + dh.point.y.ToString("F2") + " carY=" + car.transform.position.y.ToString("F2"));
                    foreach (float hy in new[] { 0.2f, 0.5f, 0.9f })
                        foreach (RaycastHit fh in Physics.RaycastAll(car.transform.position + Vector3.up * hy, car.transform.forward, 12f, ~0, QueryTriggerInteraction.Ignore))
                            if (fh.collider.transform.root != car.transform.root && fh.collider.GetComponentInParent<RaycastVehicle>() == null)
                                Debug.Log("[GORGESEQ] ray h=" + hy + " -> " + fh.collider.name + "/" + fh.collider.transform.root.name + " dist=" + fh.distance.ToString("F1") + " y=" + fh.point.y.ToString("F2") + " carY=" + car.transform.position.y.ToString("F2"));
                }
                if (Time.realtimeSinceStartup > nextXLog - 0.2f && Time.realtimeSinceStartup < nextXLog + 0.01f) foreach (var pc in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (pc.name.Contains("Plank") || pc.name.Contains("Piece")) Debug.Log("[GORGESEQ] piece " + pc.name + " pos=" + pc.position.ToString("F2") + " rot=" + pc.rotation.eulerAngles.ToString("F0") + " carPos=" + car.transform.position.ToString("F2"));
                if (Mathf.Abs(Progress()) < lip + 8f) maxLat = Mathf.Max(maxLat, Mathf.Abs(Lat()));
                yield return null;
            }
            GapShot("seq_3_midspan", 1f, 12f, 4.5f);
            Debug.Log("[GORGESEQ] midspan progress=" + Progress().ToString("F1") + " y=" + car.transform.position.y.ToString("F1") + " deck=" + cr.DeckY.ToString("F1"));
            while (Time.realtimeSinceStartup < tEnd && Progress() < lip + 4f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
            GapShot("seq_4_farside", 12f, 5f);
            GapShot("seq_gap_side", -2f, 13f, 3.5f, 1f);
            Debug.Log("[GORGESEQ] maxLateralOffsetNearBridge=" + maxLat.ToString("F2") + " m (limit 0.5)");
            Debug.Log("[GORGESEQ] farside progress=" + Progress().ToString("F1") + " y=" + car.transform.position.y.ToString("F1") + " deck=" + cr.DeckY.ToString("F1") + " value=$" + value + "/" + baseValue + " lost=$" + lost);
            CargoEvents.LocalCrateIntegrity.Unsubscribe(onHit);
            Application.Quit();
        }

        // -drivetour (with -host -autodrive): real driving stills. The bus climbs the ridge grade, crosses a 30 cm lip and is flipped to show the auto-right,
        // shot from two chase angles (side-low, rear three-quarter) with all runtime visuals. Writes drive_*.png, ~45 s.
        private System.Collections.IEnumerator DriveTourRoutine()
        {
            yield return new WaitForSecondsRealtime(7f);
            bool realCam = System.Environment.GetEnvironmentVariable("FC_DRIVETOUR_REAL") == "1"; // keep the player's own camera rig: what the player sees
            var rig = FindFirstObjectByType<PlayerCameraRig>();
            if (rig != null && !realCam) rig.enabled = false;
            var chase = FindFirstObjectByType<ChaseCamera>();
            if (chase != null && !realCam) chase.enabled = false;
            for (int i = 0; i < 300 && DevRig.Car == null; i++) yield return null;
            if (DevRig.Car == null) { Debug.Log("[DRIVETOUR] no vehicle"); Application.Quit(); yield break; }
            RaycastVehicle car = DevRig.Car;
            Camera cam = Camera.main;
            var lipObjects = new List<GameObject>();

            void Aim(int view)
            {
                if (realCam) return;
                Transform ct = car.transform;
                Vector3 centre = ct.position + ct.up * 1.2f;
                Vector3 flat = Vector3.ProjectOnPlane(ct.forward, Vector3.up).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, flat);
                Vector3 pos = view == 0 ? centre + side * 7.5f - Vector3.up * 0.2f + flat * 1.0f : centre - flat * 9f + side * 3.5f + Vector3.up * 1.8f;
                Vector3 look = centre;
                if (view == 0)
                {
                    // LOW camera on the downhill side, at wheel-centre height, so the tyre/road contact is seen side-on.
                    float hl = Physics.Raycast(ct.position + side * 5f + Vector3.up * 20f, Vector3.down, out RaycastHit a, 60f) ? a.point.y : 0f;
                    float hr = Physics.Raycast(ct.position - side * 5f + Vector3.up * 20f, Vector3.down, out RaycastHit b, 60f) ? b.point.y : 0f;
                    Vector3 dir = hl < hr ? side : -side;
                    if (System.Environment.GetEnvironmentVariable("FC_DRIVETOUR_DRIVERSIDE") == "1") // camera on the driver's (left) side, avatar shown (the staged rig leaves the cockpit-hidden state on)
                    {
                        dir = -side;
                        foreach (var an in FindObjectsByType<Animator>(FindObjectsSortMode.None)) if (an.runtimeAnimatorController != null && an.runtimeAnimatorController.name == "PlayerAnimator") foreach (var rr in an.GetComponentsInChildren<Renderer>(true)) rr.enabled = true;
                    }
                    Vector3 wp = (car.GetWheelVisual(0).position + car.GetWheelVisual(car.WheelCount - 1).position) * 0.5f;
                    Vector3 front = car.GetWheelVisual(0).position;
                    look = (front + wp) * 0.5f;
                    pos = look + dir * 5.5f; pos.y = look.y - 0.1f;
                    if (System.Environment.GetEnvironmentVariable("FC_DRIVETOUR_DRIVERSIDE") == "1") { look.y += 2.6f; look.z += 0f; pos = look + dir * 9f + Vector3.up * 1.2f - (car.transform.forward * -3.0f); } // driver view: camera ahead-left and high so the seated driver shows through the left door glass/windscreen
                    if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out RaycastHit g, 60f)) pos.y = Mathf.Max(pos.y, g.point.y + 0.35f);
                }
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            }

            void Shoot(string tag)
            {
                if (realCam) { Capture("real_" + tag); return; }
                for (int v = 0; v < 2; v++) { Aim(v); Capture("drive_" + tag + (v == 0 ? "_side" : "_rear")); }
            }

            StartCoroutine(GapLogRoutine(car, () => _gapPhase));
            _gapPhase = "flat";
            DevRig.WarpToArc(40f);
            yield return new WaitForSecondsRealtime(3f);
            Aim(0); Capture("drive_0flat_side");
            yield return new WaitForSecondsRealtime(1.5f);
            _gapPhase = "climb";

            // 1) ridge climb: warp to the foot of the 66 -> 80 m climb, follow the track
            DevRig.WarpToArc(560f);
            yield return new WaitForSecondsRealtime(2.5f);
            var route = new List<Vector3>();
            for (float a = 580f; a <= 900f; a += 10f)
            {
                Vector2 q = TrackAtArc(a, out float ey);
                route.Add(new Vector3(q.x, ey, q.y));
            }

            PlayerVehicleInput.ScriptedRoute = route.ToArray();
            PlayerVehicleInput.ScriptedCruise = 12f;
            for (int k = 0; k < 6; k++)
            {
                yield return new WaitForSecondsRealtime(1.6f);
                Shoot("1climb_" + k);
                Debug.Log("[DRIVETOUR] climb " + k + " speed=" + car.Body.linearVelocity.magnitude.ToString("F1") + " up=" + car.transform.up.y.ToString("F2") + " y=" + car.transform.position.y.ToString("F1"));
            }

            _gapPhase = "end";
            yield return null; yield return null;

            // 2) a 30 cm lip across the road 14 m ahead, taken at walking-plus speed
            Vector3 flatF = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
            Vector3 lipAt = car.transform.position + flatF * 15f;
            if (Physics.Raycast(lipAt + Vector3.up * 30f, Vector3.down, out RaycastHit lh, 80f)) lipAt = lh.point;
            var lip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lip.name = "TourLip";
            PaintDebugBlock(lip);
            lip.transform.SetPositionAndRotation(lipAt + Vector3.up * 0.15f, Quaternion.LookRotation(flatF));
            lip.transform.localScale = new Vector3(9f, 0.35f, 1.2f);
            lipObjects.Add(lip);
            PlayerVehicleInput.ScriptedRoute = new[] { lipAt + flatF * 60f };
            PlayerVehicleInput.ScriptedCruise = 4f;
            for (int k = 0; k < 7; k++)
            {
                yield return new WaitForSecondsRealtime(0.7f);
                Shoot("2lip_" + k);
                Debug.Log("[DRIVETOUR] lip " + k + " speed=" + car.Body.linearVelocity.magnitude.ToString("F1") + " dist=" + Vector3.Dot(car.transform.position - lipAt, flatF).ToString("F1"));
            }

            // 2b) damage moment (real camera only): a 40 cm kerb across the road taken fast; shoot densely so the shake/vignette/"-$N" frames are caught
            if (realCam)
            {
                PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position + flatF * 200f };
                PlayerVehicleInput.ScriptedCruise = 22f;
                Vector3 f2 = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
                Vector3 kerbAt = car.transform.position + f2 * 45f;
                if (Physics.Raycast(kerbAt + Vector3.up * 30f, Vector3.down, out RaycastHit kh, 80f)) kerbAt = kh.point;
                var kerb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                kerb.name = "TourKerb";
                PaintDebugBlock(kerb);
                kerb.transform.SetPositionAndRotation(kerbAt + Vector3.up * 0.3f, Quaternion.LookRotation(f2));
                kerb.transform.localScale = new Vector3(9f, 0.6f, 0.8f);
                float lastDmg = -99f;
                System.Action<CargoIntegrity> onHit = v => { if (v.Damage > 0f) { lastDmg = Time.realtimeSinceStartup; Debug.Log("[DRIVETOUR] DAMAGE " + v.Damage.ToString("F2") + " lost=$" + v.ValueLost); } };
                CargoEvents.LocalCrateIntegrity.Subscribe(onHit);
                float tEnd = Time.realtimeSinceStartup + 11f;
                int n = 0;
                while (Time.realtimeSinceStartup < tEnd && n < 40)
                {
                    yield return new WaitForSecondsRealtime(0.12f);
                    if (n == 0 && Time.realtimeSinceStartup > tEnd - 10f) Debug.Log("[DRIVETOUR] kerb speed=" + car.Body.linearVelocity.magnitude.ToString("F1"));
                    bool recent = Time.realtimeSinceStartup - lastDmg < 1.2f;
                    if (recent) { Capture("real_4dmg_" + n); n++; }
                }
                // 2c) PROOF of the feedback only: when the drive did not hurt the crate (normal driving must not), inject two scripted impacts through the real damage path
                if (n == 0)
                {
                    FragileCargo.CargoSystem.Crate nc = FindFirstObjectByType<FragileCargo.CargoSystem.Crate>();
                    float[] hits = { 650f, 1100f };
                    for (int h = 0; nc != null && h < hits.Length; h++)
                    {
                        PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
                        yield return new WaitForSecondsRealtime(0.8f);
                        Capture("real_3pre_" + h);
                        float dealt = nc.ApplyImpact(hits[h]);
                        Debug.Log("[DRIVETOUR] injected impulse=" + hits[h] + " damage=" + dealt.ToString("F1"));
                        for (int k = 0; k < 6; k++)
                        {
                            yield return new WaitForSecondsRealtime(0.1f);
                            Capture("real_4dmg_" + n); n++;
                        }
                        yield return new WaitForSecondsRealtime(1.5f);
                    }
                }

                CargoEvents.LocalCrateIntegrity.Unsubscribe(onHit);
                Destroy(kerb);
                Debug.Log("[DRIVETOUR] damage shots=" + n);
            }

            // 3) flip: stop, roll the car onto its roof (car only), watch the auto-right
            PlayerVehicleInput.ScriptedRoute = new[] { car.transform.position };
            yield return new WaitForSecondsRealtime(1.5f);
            Destroy(lip);
            Rigidbody rb = car.Body;
            rb.position += Vector3.up * 1.2f;
            rb.rotation = Quaternion.AngleAxis(180f, car.transform.forward) * rb.rotation;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            car.transform.SetPositionAndRotation(rb.position, rb.rotation);
            for (int k = 0; k < 8; k++)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                Shoot("3flip_" + k);
                Debug.Log("[DRIVETOUR] flip " + k + " up=" + car.transform.up.y.ToString("F2") + " y=" + car.transform.position.y.ToString("F1"));
            }

            Application.Quit();
        }

        private string _gapPhase = "";
        private readonly RaycastHit[] _gapHits = new RaycastHit[16];

        // Per-frame ground-contact log (Logs/gap_<phase>.csv rows): wheel visual bottom vs the raycast contact vs the collider under the wheel vs the drawn road (analytic ribbon top) vs the drawn terrain.
        private System.Collections.IEnumerator GapLogRoutine(RaycastVehicle car, System.Func<string> phase)
        {
            var sb = new System.Text.StringBuilder("t,phase,wheel,bottom,contact,collider,roadTop,terrainVis,speed,tiltUp,grounded,gfxLagY,gfxLagH,springLen,avatarY,avatarCollider\n");
            var rends = new Renderer[car.WheelCount][];
            for (int i = 0; i < car.WheelCount; i++) rends[i] = car.GetWheelVisual(i).GetComponentsInChildren<Renderer>();
            Terrain terrain = Terrain.activeTerrain;
            float tyreR = FragileCargo.Game.Art.CarBodyArt.MeasureTyreRadius(car.GetWheelVisual(0).parent);
            Debug.Log("[DRIVETOUR] measured tyre radius " + tyreR + " offsetY " + car.WheelVisualOffset.y);
            for (int i = 0; i < car.WheelCount; i++)
            {
                Bounds bb = default; bool first = true;
                foreach (Renderer r in rends[i]) if (r != null && r.enabled) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
                Transform v = car.GetWheelVisual(i);
                Debug.Log("[DRIVETOUR] wheel " + i + " offset=" + car.WheelVisualOffset + " visLossy=" + v.lossyScale + " boundsSize=" + bb.size + " boundsCentreMinusVisual=" + (bb.center - v.position) + " parent=" + v.parent.name + " mountParent=" + v.parent.name + " scaleBus=" + FragileCargo.Core.BusArtConfig.Active.BusScale);
            }
            var c = System.Globalization.CultureInfo.InvariantCulture;
            for (int f = 0; f < 20000; f++)
            {
                yield return new WaitForEndOfFrame();
                string ph = phase();
                if (ph == "end") break;
                if (ph.Length == 0) continue;
                float av = float.NaN, avc = float.NaN;
                var pl = FragileCargo.Networking.PlayerBridge.Local;
                if (pl != null && pl.Root != null)
                {
                    av = pl.Root.position.y;
                    if (Physics.Raycast(pl.Root.position + Vector3.up * 3f, Vector3.down, out RaycastHit ah, 8f)) avc = ah.point.y;
                }
                if (f % 60 == 0) for (int i = 0; i < car.WheelCount; i++) { Transform mt = car.GetWheelMount(i), vs = car.GetWheelVisual(i); Debug.Log("[DRIVETOUR] dbg w" + i + " ph=" + ph + " mountY=" + mt.position.y.ToString("F3") + " visY=" + vs.position.y.ToString("F3") + " SL=" + car.GetWheelState(i).SpringLength.ToString("F3") + " contactY=" + car.GetWheelState(i).ContactPoint.y.ToString("F3") + " mountParent=" + mt.parent.name + " mountLocal=" + mt.localPosition + " visLocal=" + vs.localPosition + " mountLocRot=" + mt.localEulerAngles + " gfxScale=" + vs.parent.lossyScale + " carUp=" + car.transform.up); }
                for (int i = 0; i < car.WheelCount; i++)
                {
                    float bottom = float.MaxValue; Vector3 ctr = car.GetWheelVisual(i).position;
                    bottom = ctr.y - tyreR; // lowest tread point (round wheel, horizontal axle); Renderer.bounds is inflated by the roll rotation
                    float coll = float.NaN;
                    int nh = Physics.RaycastNonAlloc(new Vector3(ctr.x, ctr.y + 1.5f, ctr.z), Vector3.down, _gapHits, 8f);
                    float best = float.MinValue;
                    for (int q = 0; q < nh; q++) if (_gapHits[q].collider.attachedRigidbody == null && _gapHits[q].point.y > best && _gapHits[q].point.y < ctr.y + 0.2f) best = _gapHits[q].point.y;
                    if (best > float.MinValue) coll = best;
                    float road = FragileCargo.Core.Level.AmazonHeight.Height(ctr.x, ctr.z) + 0.024f;
                    float tv = terrain != null ? terrain.SampleHeight(ctr) + terrain.transform.position.y : float.NaN;
                    sb.Append(Time.realtimeSinceStartup.ToString("F2", c)).Append(',').Append(ph).Append(',').Append(i).Append(',')
                      .Append(bottom.ToString("F3", c)).Append(',').Append(car.GetWheelState(i).ContactPoint.y.ToString("F3", c)).Append(',')
                      .Append(coll.ToString("F3", c)).Append(',').Append(road.ToString("F3", c)).Append(',').Append(tv.ToString("F3", c)).Append(',')
                      .Append(car.Body.linearVelocity.magnitude.ToString("F1", c)).Append(',').Append(car.transform.up.y.ToString("F2", c)).Append(',').Append(car.GetWheelState(i).Grounded ? 1 : 0).Append(',')
                      .Append((car.GetWheelVisual(i).parent.position.y - car.transform.position.y).ToString("F3", c)).Append(',')
                      .Append(Vector3.ProjectOnPlane(car.GetWheelVisual(i).parent.position - car.transform.position, Vector3.up).magnitude.ToString("F3", c)).Append(',')
                      .Append(car.GetWheelState(i).SpringLength.ToString("F3", c)).Append(',')
                      .Append(av.ToString("F3", c)).Append(',').Append(avc.ToString("F3", c)).Append('\n');
                }
            }
            File.WriteAllText(Path.Combine(_dir, "gap.csv"), sb.ToString());
            Debug.Log("[DRIVETOUR] gap.csv written");
        }

        // -menutour (no -host): shoot title, join page, lobby, in-run and results by driving the real menus through their events.
        // -uitour (with -host -shots DIR [-shotsize 1920x1080]): opens every HUD screen in turn through the same events the real keys raise and shoots each
        // (ui01_hud ... ui13_title), then quits. HUD review harness; no driving.
        private System.Collections.IEnumerator UiTourRoutine()
        {
            for (int i = 0; i < 1500 && (FindFirstObjectByType<PlayerCameraRig>() == null || FindFirstObjectByType<FragileCargo.Game.Art.CarBodyArt>() == null); i++) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            var toasts = FindFirstObjectByType<FragileCargo.UI.HudToasts>();
            if (toasts != null) toasts.Dismiss();
            for (int i = 0; i < 10; i++) yield return null;
            Capture("ui01_hud");
            var fake = new GameObject("UiTourPrompt").AddComponent<UiTourPrompt>();
            Transform camT = Camera.main.transform;
            fake.Position = camT.position + camT.forward * 5.5f + Vector3.down * 0.4f;
            fake.Key = GameInput.Label(GameAction.Interact);
            for (int i = 0; i < 8; i++) yield return null;
            Capture("ui01b_prompt");
            Destroy(fake.gameObject);
            yield return null;
            CargoEvents.LocalCrateIntegrity.Raise(new CargoIntegrity(100f, 100f, 0f, 1000, 1000));
            yield return null;
            CargoEvents.LocalCrateIntegrity.Raise(new CargoIntegrity(85f, 100f, 15f, 850, 1000, 150));
            for (int i = 0; i < 3; i++) yield return null;
            Capture("ui02_hit");
            var packageHud = FindFirstObjectByType<FragileCargo.UI.PackageHud>(); // package chip under the cargo card (called directly: the host republishes its own count)
            if (packageHud != null)
            {
                packageHud.OnChanged(new PackageProgress(3, 10, 0b111, PackageProgress.Reset));
                Capture("ui02b_packages");
                packageHud.OnChanged(new PackageProgress(0, 10, 0, PackageProgress.Reset));
            }
            yield return new WaitForSecondsRealtime(2.5f);
            CargoEvents.LocalCrateIntegrity.Raise(new CargoIntegrity(18f, 100f, 67f, 180, 1000, 670));
            yield return new WaitForSecondsRealtime(2.2f);
            if (toasts != null) toasts.Dismiss();
            for (int i = 0; i < 3; i++) yield return null;
            Capture("ui03_warn");
            CargoEvents.CargoStrain.Raise(0f);
            if (toasts != null) toasts.Dismiss();
            FragileCargo.Core.Items.InventoryHub.PanelRequested.Raise(true);
            yield return new WaitForSecondsRealtime(0.6f);
            Capture("ui04_inventory");
            FragileCargo.Core.Items.InventoryHub.PanelRequested.Raise(false);
            FragileCargo.Core.UI.MapEvents.SetOpen(true);
            yield return new WaitForSecondsRealtime(1f);
            Capture("ui05_map");
            FragileCargo.Core.UI.MapEvents.SetOpen(false);
            BuildInput.DebugActive = true;
            BuildInput.DebugPiece = 1;
            FragileCargo.Networking.BuildBridge.DevIgnoreRange = true;
            FragileCargo.Networking.BuildBridge.Have = _ => 99;
            yield return new WaitForSecondsRealtime(1f);
            Capture("ui06_build");
            BuildInput.DebugActive = false;
            yield return new WaitForSecondsRealtime(0.5f);
            FragileCargo.Core.UI.HudEvents.ControlsHeld.Raise(true);
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("ui07_controls");
            FragileCargo.Core.UI.HudEvents.ControlsHeld.Raise(false);
            FragileCargo.Core.UI.HudEvents.Paused.Raise(true);
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("ui08_pause");
            FragileCargo.Core.UI.HudEvents.PauseChosen.Raise(FragileCargo.Core.UI.PauseChoice.Graphics);
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("ui09_graphics");
            var gfx = FindFirstObjectByType<FragileCargo.UI.GraphicsMenu>();
            if (gfx != null)
            {
                Debug.Log("[SETTINGS] loaded master=" + FragileCargo.Core.Settings.AudioSettings.Master + " music=" + FragileCargo.Core.Settings.AudioSettings.Music + " mouse=" + FragileCargo.Core.Settings.ControlSettings.MouseSensitivity);
                if (PlayerPrefs.HasKey("vol_master")) { }
                else { FragileCargo.Core.Settings.AudioSettings.Master = 0.35f; FragileCargo.Core.Settings.ControlSettings.MouseSensitivity = 1.6f; }
                gfx.ShowTab(1); yield return new WaitForSecondsRealtime(0.4f); Capture("ui09b_audio");
                gfx.ShowTab(2); yield return new WaitForSecondsRealtime(0.4f); Capture("ui09c_controls");
                gfx.Close();
            }
            FragileCargo.Core.UI.HudEvents.Paused.Raise(false);
            if (toasts != null) toasts.Dismiss();
            RunEvents.Finished.Raise(new RunResult(true, 72f, 100f, 184f, 640));
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("ui10_results");
            RunEvents.Restarted.Raise(1);
            yield return new WaitForSecondsRealtime(0.15f);
            Capture("ui10b_restart");
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("ui10c_restarted");
            var title = new GameObject("TitleStill").AddComponent<FragileCargo.UI.TitleScreen>();
            title.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("ui11_title");
            title.ShowJoinForTest("192.168.1.20");
            yield return new WaitForSecondsRealtime(0.5f);
            Capture("ui12_join");
            WaitEncodes();
            Application.Quit();
        }

        // -runloop (with -host -dev -looptest -shots DIR): the end of the loop, one still per stage: start, packages carried, harbour hand-over, results, Play again (Enter),
        // gorge bridge back after restart, checkpoint restore before a challenge, F8 warp. Logs [RUNLOOP] lines with the facts behind each still.
        private System.Collections.IEnumerator RunLoopRoutine()
        {
            for (int i = 0; i < 3000 && (FindFirstObjectByType<PlayerCameraRig>() == null || NetworkedVehicle.All.Count == 0); i++) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            Capture("rl1_start");
            float t0 = Time.realtimeSinceStartup;
            while (PickupManager.Instance != null && PickupManager.Instance.Count < 1 && Time.realtimeSinceStartup - t0 < 40f) yield return null;
            yield return new WaitForSecondsRealtime(1.2f);
            Debug.Log("[RUNLOOP] carried: " + (PickupManager.Instance != null ? PickupManager.Instance.Count : -1) + " package(s) on the deck after " + (Time.realtimeSinceStartup - t0).ToString("F1") + "s");
            Capture("rl2_carried");
            var finished = false;
            RunEvents.Finished.Subscribe(_ => finished = true);
            t0 = Time.realtimeSinceStartup;
            while (!finished && Time.realtimeSinceStartup - t0 < 25f)
            {
                if (Time.realtimeSinceStartup - t0 > 3.2f && !_rlHarbourShot)
                {
                    // the hand-over from a fixed vantage on the delivery pad (the follow camera belongs to the camera workstream): player on the deck, camera behind it
                    _rlHarbourShot = true;
                    Vector3 dz = FragileCargo.Core.Level.AmazonLayout.DeliveryZone;
                    DevRig.TeleportPlayer(dz + new Vector3(-5f, 0.6f, 4f));
                    var rig = FindFirstObjectByType<PlayerCameraRig>();
                    if (rig != null) rig.enabled = false;
                    Camera.main.transform.SetPositionAndRotation(dz + new Vector3(5f, 5.5f, 15f), Quaternion.LookRotation((dz + new Vector3(0f, 4.2f, -11f)) - (dz + new Vector3(5f, 5.5f, 15f))));
                    yield return new WaitForSecondsRealtime(0.8f);
                    Capture("rl3_harbour");
                    if (rig != null) rig.enabled = true;
                }

                yield return null;
            }

            Debug.Log("[RUNLOOP] finished=" + finished + " after " + (Time.realtimeSinceStartup - t0).ToString("F1") + "s");
            yield return new WaitForSecondsRealtime(1.8f);
            Capture("rl4_results");
            bool broke = DevRig.CollapseGorge();
            yield return new WaitForSecondsRealtime(3f);
            Debug.Log("[RUNLOOP] gorge broken=" + broke + " before restart: " + DevRig.GorgeReport());
            FragileCargo.Core.UI.HudEvents.MenuInput.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Enter on "Play again"
            yield return new WaitForSecondsRealtime(3.5f);
            Debug.Log("[RUNLOOP] after Play again: " + DevRig.GorgeReport() + " packagesOnDeck=" + (PickupManager.Instance != null ? PickupManager.Instance.Count : -1));
            Capture("rl5_restart");
            ChallengeZone gorge = default;
            foreach (ChallengeZone z in ChallengeZones.All) if (z.Name == "gorge") gorge = z;
            DevRig.WarpToArc((gorge.Start + gorge.End) * 0.5f);
            yield return new WaitForSecondsRealtime(1.5f);
            DevRig.Recover();
            yield return new WaitForSecondsRealtime(1.2f);
            Debug.Log("[RUNLOOP] restore: gorge zone " + gorge.Start.ToString("F0") + ".." + gorge.End.ToString("F0") + ", rig now at " + (DevRig.Car != null ? DevRig.Car.Body.position.ToString() : "?") + " " + DevRig.GorgeReport());
            Capture("rl6_restore");
            DevRig.WarpNext();
            yield return new WaitForSecondsRealtime(1.2f);
            Capture("rl7_f8warp");
            WaitEncodes();
            Application.Quit();
        }

        private bool _rlHarbourShot;

        private System.Collections.IEnumerator MenuTourRoutine()
        {
            yield return new WaitForSecondsRealtime(4f);
            var title = FindFirstObjectByType<FragileCargo.UI.TitleScreen>();
            if (title == null) { Debug.Log("[MENUTOUR] no title screen"); Application.Quit(); yield break; }
            Capture("menu_1_title");
            title.ShowJoinForTest("192.168.1.20");
            yield return null; yield return null;
            Capture("menu_2_join");
            title.Open();
            yield return null;
            FragileCargo.Core.UI.HudEvents.MenuInput.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Host game
            yield return new WaitForSecondsRealtime(5f);
            Capture("menu_3_lobby");
            FragileCargo.Core.UI.HudEvents.MenuInput.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Start
            yield return new WaitForSecondsRealtime(8f);
            Capture("menu_4_run");
            RunEvents.Finished.Raise(new RunResult(true, 72f, 100f, 184f, 640));
            yield return new WaitForSecondsRealtime(1.5f);
            Capture("menu_5_results");
            Application.Quit();
        }

        // -stranger host|join [-saddr A] [-sjoindelay S] [-shostquit S] [-srejoin]: one process of the title -> host -> join -> play -> results -> Play again flow,
        // driven through the same events the real menus raise (no -host/-client flag: the title is the entry). Shots are prefixed sh_ / sc_.
        private static string Arg(string name, string fallback)
        {
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == name) return a[i + 1];
            return fallback;
        }

        private static bool Flag(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        private System.Collections.IEnumerator StrangerRoutine(bool host)
        {
            string p = host ? "sh_" : "sc_";
            var nav = FragileCargo.Core.UI.HudEvents.MenuInput;
            yield return new WaitForSecondsRealtime(5f);
            var title = FindFirstObjectByType<FragileCargo.UI.TitleScreen>();
            var session = FindFirstObjectByType<FragileCargo.Networking.NetSession>();
            for (int i = 0; i < 120 && (title == null || session == null); i++)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                title = FindFirstObjectByType<FragileCargo.UI.TitleScreen>();
                session = FindFirstObjectByType<FragileCargo.Networking.NetSession>();
            }

            if (title == null || session == null) { Debug.Log("[STRANGER] no title/session: title=" + (title != null) + " session=" + (session != null)); Application.Quit(); yield break; }
            Capture(p + "1_title");
            string addr = Arg("-saddr", "127.0.0.1:7892");
            if (host)
            {
                nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Host game
                yield return new WaitForSecondsRealtime(3f);
                Capture(p + "2_lobby_alone");
                for (float t = 0; t < 40f && session.PlayerCount < 2 && !Flag("-sstartalone"); t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                yield return new WaitForSecondsRealtime(1.5f);
                Capture(p + "3_lobby_players" + session.PlayerCount);
                nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Start
                yield return new WaitForSecondsRealtime(9f);
                Capture(p + "4_world");
                float quit = float.Parse(Arg("-shostquit", "0"), System.Globalization.CultureInfo.InvariantCulture);
                if (quit > 0f) { yield return new WaitForSecondsRealtime(quit); Debug.Log("[STRANGER] host quitting"); WaitEncodes(); Application.Quit(); yield break; }
                yield return new WaitForSecondsRealtime(float.Parse(Arg("-sfinish", "6"), System.Globalization.CultureInfo.InvariantCulture));
                FindFirstObjectByType<FragileCargo.Networking.RunDirector>()?.DevForceFinish();
                yield return new WaitForSecondsRealtime(2.5f);
                Capture(p + "5_results");
                nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Play again
                yield return new WaitForSecondsRealtime(4f);
                Capture(p + "6_restarted");
                yield return new WaitForSecondsRealtime(3f);
            }
            else
            {
                float delay = float.Parse(Arg("-sjoindelay", "0"), System.Globalization.CultureInfo.InvariantCulture);
                if (Flag("-sbadfirst"))
                {
                    title.ShowJoinForTest("127.0.0.1:7999"); // nobody listens there
                    yield return null;
                    nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm);
                    yield return new WaitForSecondsRealtime(2f);
                    Capture(p + "1b_connecting");
                    yield return new WaitForSecondsRealtime(10f);
                    Capture(p + "1c_bad_address_error");
                }

                if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
                title.ShowJoinForTest(addr);
                yield return new WaitForSecondsRealtime(0.5f);
                Capture(p + "2_join");
                nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm);
                for (float t = 0; t < 20f && !session.IsClientStarted; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                yield return new WaitForSecondsRealtime(2f);
                Capture(p + "3_lobby");
                nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm); // Start (closes the title)
                yield return new WaitForSecondsRealtime(9f);
                Capture(p + "4_world");
                if (Flag("-srejoin"))
                {
                    FragileCargo.Core.UI.HudEvents.TitleChosen.Raise(new FragileCargo.Core.UI.TitleRequest(FragileCargo.Core.UI.TitleAction.Leave));
                    yield return new WaitForSecondsRealtime(3f);
                    title.ShowJoinForTest(addr);
                    yield return null;
                    nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm);
                    for (float t = 0; t < 20f && !session.IsClientStarted; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                    yield return new WaitForSecondsRealtime(2f);
                    nav.Raise(FragileCargo.Core.UI.MenuNav.Confirm);
                    yield return new WaitForSecondsRealtime(9f);
                    Capture(p + "4b_rejoined_world");
                }

                var results = FindFirstObjectByType<FragileCargo.UI.ResultsScreen>();
                for (float t = 0; t < 90f && (results == null || !results.Visible) && session.IsClientStarted; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                if (!session.IsClientStarted) { Capture(p + "5_disconnected"); yield return new WaitForSecondsRealtime(1f); WaitEncodes(); Application.Quit(); yield break; }
                yield return new WaitForSecondsRealtime(1.5f);
                Capture(p + "5_results");
                for (float t = 0; t < 30f && results.Visible && session.IsClientStarted; t += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                yield return new WaitForSecondsRealtime(3f);
                Capture(p + "6_restarted");
                yield return new WaitForSecondsRealtime(host ? 3f : 3f);
                Capture(p + "7_end_state");
            }

            WaitEncodes();
            Application.Quit();
        }

        /// <summary>Set once the recorder is running (-shots given); lets the probes ask for a burst of stills around an event.</summary>
        public static ScreenshotRecorder Instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>Writes <paramref name="count"/> stills named <c>tag_NN_tXX.X.png</c>, one every <paramref name="gap"/> real seconds (each capture itself costs ~0.1 s).</summary>
        public static void Burst(string tag, int count, float gap)
        {
            if (Instance != null) Instance.StartCoroutine(Instance.BurstRoutine(tag, count, gap));
        }

        private System.Collections.IEnumerator BurstRoutine(string tag, int count, float gap)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
                Capture(tag + "_" + i.ToString("00") + "_t" + (Time.realtimeSinceStartup - _startedAt).ToString("F2"));
                if (gap > 0f) yield return new WaitForSecondsRealtime(gap);
            }
        }

        private void Start()
        {
            LaunchOptions options = LaunchOptions.Parse(System.Environment.GetCommandLineArgs());
            if (string.IsNullOrEmpty(options.ShotsDir)) { enabled = false; return; }
            _dir = options.ShotsDir;
            _interval = options.ShotInterval;
            Instance = this;
            Directory.CreateDirectory(_dir);
            _startedAt = Time.realtimeSinceStartup;
            _next = _startedAt + _interval;
            string[] sizeArgs = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < sizeArgs.Length; i++)
            {
                if (sizeArgs[i] != "-shotsize") continue;
                string[] wh = sizeArgs[i + 1].Split('x');
                if (wh.Length == 2 && int.TryParse(wh[0], out int sw) && int.TryParse(wh[1], out int sh)) { Width = sw; Height = sh; }
            }

            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            _readback = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-tour") _tourFile = args[i + 1];
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-terrdbg") Shader.SetGlobalFloat("_FcDbg", float.Parse(args[i + 1]));   // DUNEMAT experiments
            for (int i = 0; i < args.Length; i++) if (args[i] == "-perfprobe") _perfProbe = true; else if (args[i] == "-perfablate") { _perfProbe = true; _perfAblate = true; }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-menutour") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(MenuTourRoutine()); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-stranger") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(StrangerRoutine(args[i + 1] == "host")); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-camseq") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(CamSeqRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-uitour") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(UiTourRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-runloop") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(RunLoopRoutine()); }
            for (int i = 0; i < args.Length; i++) { if (args[i] == "-raftride") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(RaftRideRoutine()); } }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-gorgeseq") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(GorgeSeqRoutine()); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-routeseg") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(RouteSegRoutine(args[i + 1])); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-desertseg") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(DesertSegRoutine(args[i + 1])); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-desertdrive") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(DesertDriveRoutine(args[i + 1])); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-pyrcrash") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(PyramidCrashRoutine(args[i + 1])); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-beatseq") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(BeatSeqRoutine(args[i + 1])); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-realseg") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(RealSegRoutine(args[i + 1])); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-gorgereset") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(GorgeResetRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-cargoseq") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(CargoSeqRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-pkgshots") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(PkgShotsRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-resultsshot") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(ResultsShotRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-turnshot") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(TurnShotRoutine()); }
            for (int i = 0; i < args.Length; i++) if (args[i] == "-drivetour") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(DriveTourRoutine()); }
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-first2") { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(FirstTwoRoutine(args[i + 1])); }
            if (!string.IsNullOrEmpty(_tourFile)) { _interval = 1e9f; _next = float.MaxValue; StartCoroutine(TourRoutine()); }
        }

        private void OnEnable() => RunEvents.Finished.Subscribe(OnRunFinished);

        private void OnDisable() => RunEvents.Finished.Unsubscribe(OnRunFinished);

        private void OnRunFinished(RunResult result) => _finishShotAt = Time.realtimeSinceStartup + 1.5f;

        private void LateUpdate()
        {
            float now = Time.realtimeSinceStartup;
            bool finishShot = _finishShotAt >= 0f && now >= _finishShotAt;
            if (!finishShot && now < _next) return;
            if (finishShot) _finishShotAt = -1f;
            else _next += _interval;

            Capture(null, finishShot);
        }

        /// <summary>Diagnostics (-identify): logs every renderer within 45 m that is on screen and white/untextured (luminance > 0.7), plus the raycast hit at screen centre-left,
        /// so a stray white slab or quad can be traced to its object, mesh, material and shader.</summary>
        private static void IdentifyWhite(string shot, Camera cam)
        {
            int n = 0;
            if (Physics.Raycast(cam.ViewportPointToRay(new Vector3(0.33f, 0.5f, 0f)), out RaycastHit h, 80f)) Debug.Log("[Identify] " + shot + " ray(0.33,0.5) hit " + h.collider.name + " path=" + PathOf(h.collider.transform));
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Vector3 vp = cam.WorldToViewportPoint(r.bounds.center);
                if (vp.z < 0.3f || vp.z > 45f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                Material m = r.sharedMaterial; if (m == null) continue;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                bool tex = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null || m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null;
                string rp = PathOf(r.transform);
                if (rp.StartsWith("NetworkedGreybox") || rp.Contains("HarbourRocks")) continue;
                bool region = vp.x > 0.2f && vp.x < 0.47f && vp.y > 0.42f && vp.y < 0.68f;   // centre-left band where the stray slab/quad sits
                if (!region && c.grayscale < 0.7f && tex) continue;
                if (n++ > 150) break;
                Mesh mesh = r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
                Debug.Log("[Identify] " + shot + " vp=(" + vp.x.ToString("F2") + "," + vp.y.ToString("F2") + ") d=" + vp.z.ToString("F1") + " " + PathOf(r.transform) + " mat=" + m.name + " shader=" + m.shader.name + " col=" + c + " tex=" + tex + " mesh=" + (mesh != null ? mesh.name : r.GetType().Name));
            }
        }

        private static string PathOf(Transform t) { string s = t.name; for (int i = 0; i < 6 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; } return s; }

        internal static bool DbgNoMirrors, DbgNoComposite, DbgNoLayerIsolation;   // -edgedbg A/B toggles (desert edge-rectangle investigation)
        internal static int EdgeRectFrames;

        // Pixel check: the composite (HUD drawn by the UI camera) must equal the raw world render in the two bottom-side strips where no HUD sits. The brown striped
        // rectangles this guards against covered ~37 % of both strips; any HUD toast that touches the strip stays far below the bar (28 %: wadi water animates between the two renders; 17-23 % measured on clean frames).
        private Texture2D _edgeWorld;
        private void EdgeRectCheck(string name)
        {
            int w = _readback.width, h = _readback.height, sw = (int)(w * 0.16f), y0 = (int)(h * 0.1f), sh = (int)(h * 0.45f);   // ReadPixels y is bottom-up: this is the lower-middle band where the rectangles sat
            if (_edgeWorld == null || _edgeWorld.width != sw || _edgeWorld.height != sh) _edgeWorld = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
            RenderTexture prev = RenderTexture.active;
            int bad = 0, n = 0;
            for (int side = 0; side < 2; side++)
            {
                int x0 = side == 0 ? 0 : w - sw;
                RenderTexture.active = _target; _edgeWorld.ReadPixels(new Rect(x0, y0, sw, sh), 0, 0); _edgeWorld.Apply(false);
                Color[] world = _edgeWorld.GetPixels(), shot = _readback.GetPixels(x0, y0, sw, sh);
                for (int i = 0; i < world.Length; i += 7, n++)
                    if (Mathf.Abs(world[i].r - shot[i].r) + Mathf.Abs(world[i].g - shot[i].g) + Mathf.Abs(world[i].b - shot[i].b) > 0.25f) bad++;
            }
            RenderTexture.active = prev;
            if (bad > n * 0.28f) { EdgeRectFrames++; Debug.Log("[EDGE-RECT] " + name + " composite differs from world in " + bad + "/" + n + " edge-strip samples"); }
        }
        private void Capture(string tourName, bool finishShot = false)
        {
            float now = Time.realtimeSinceStartup;
            Camera cam = Camera.main;
            if (cam == null) return;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-identify") >= 0) IdentifyWhite(tourName, cam);
            float q0 = now;

            RenderTexture previousTarget = cam.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            cam.targetTexture = _target;
            float q1 = Time.realtimeSinceStartup;
            if (!DbgNoMirrors) WaterReflection.RenderMirrorsFor(cam);
            float q2 = Time.realtimeSinceStartup;
            cam.Render();
            float q3 = Time.realtimeSinceStartup;
            cam.targetTexture = previousTarget;
            RenderTexture.active = DbgNoComposite ? _target : CompositeOverlays(_target);
            _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            _readback.Apply(false);
            if (tourName != null) EdgeRectCheck(tourName);
            float q4 = Time.realtimeSinceStartup;
            RenderTexture.active = previousActive;

            string name = tourName != null ? tourName + ".png" : string.Format("shot-{0:000}-{1}{2:000}s.png", _count++, finishShot ? "results" : "t", now - _startedAt);
            float q5;
            if (tourName != null)
            {
                // Tour: PNG-encode and write on a worker thread (~28 ms each on the main thread otherwise); WaitEncodes() before quitting.
                byte[] raw = _readback.GetRawTextureData();
                GraphicsFormat gf = _readback.graphicsFormat;
                string path = Path.Combine(_dir, name);
                _encodes.Add(System.Threading.Tasks.Task.Run(() => File.WriteAllBytes(path, ImageConversion.EncodeArrayToPNG(raw, gf, (uint)Width, (uint)Height))));
                q5 = Time.realtimeSinceStartup;
            }
            else
            {
                byte[] png = _readback.EncodeToPNG();
                q5 = Time.realtimeSinceStartup;
                File.WriteAllBytes(Path.Combine(_dir, name), png);
            }
            if (tourName != null) Debug.Log($"[TOURT] cap {tourName}: canvases {(q1 - q0) * 1000f:F0} mirrors {(q2 - q1) * 1000f:F0} render {(q3 - q2) * 1000f:F0} readback {(q4 - q3) * 1000f:F0} png {(q5 - q4) * 1000f:F0} write {(Time.realtimeSinceStartup - q5) * 1000f:F0} ms");
        }

        private RenderTexture _composite;
        private Camera _uiCamera;
        private UnityEngine.UI.RawImage _uiBackdrop;

        // Overlay canvases are not part of a camera render, and drawing them through the game camera would put fog, grade and bloom on top of the panels
        // (the live game draws them after all of that). So: the finished world picture becomes the backdrop of a second camera with no post effects and no
        // renderer features, far below the world, and the overlay canvases are drawn over it.
        private const int UiLayer = 31;
        private static void MoveToUiLayer(Transform root, List<(Transform t, int layer)> moved)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) { moved.Add((t, t.gameObject.layer)); t.gameObject.layer = UiLayer; }
        }

        private RenderTexture CompositeOverlays(RenderTexture world)
        {
            _overlays.Clear();
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay) _overlays.Add(canvas);
            }

            if (_overlays.Count == 0) return world;
            if (_uiCamera == null)
            {
                _composite = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                _uiCamera = new GameObject("ShotUiCamera").AddComponent<Camera>();
                _uiCamera.transform.SetParent(transform, false);
                _uiCamera.enabled = false;
                _uiCamera.orthographic = true;
                _uiCamera.clearFlags = CameraClearFlags.SolidColor;
                _uiCamera.nearClipPlane = 0.1f;
                _uiCamera.farClipPlane = 10f;
                _uiCamera.targetTexture = _composite;
                var back = new GameObject("ShotBackdrop", typeof(Canvas));
                back.transform.SetParent(transform, false);
                var backCanvas = back.GetComponent<Canvas>();
                backCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                backCanvas.worldCamera = _uiCamera;
                backCanvas.planeDistance = 5f;
                backCanvas.sortingOrder = short.MinValue;
                _uiBackdrop = new GameObject("World").AddComponent<UnityEngine.UI.RawImage>();
                RectTransform r = _uiBackdrop.rectTransform;
                r.SetParent(back.transform, false);
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
                back.SetActive(false);
            }

            _uiCamera.transform.position = new Vector3(0f, -5000f, 0f);
            _uiBackdrop.texture = world;
            GameObject backdrop = _uiBackdrop.transform.parent.gameObject;
            backdrop.SetActive(true);
            foreach (Canvas canvas in _overlays)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = _uiCamera;
                canvas.planeDistance = 1f;
            }

            // The UI camera sits 5 km under the world. With the default culling mask it also draws every world thing that is submitted to all cameras and is huge or
            // unbounded (RenderMeshInstanced scatter/vegetation batches, 100 km TyreTrackDecals mesh): in the desert that is a pair of flat brown striped rectangles glued to
            // both screen edges of every still. Not a game bug (the live game has no such camera), but it fooled every desert review. So the UI camera sees ONLY layer 31:
            // the backdrop and the overlay canvases are moved to it for this one render and put back afterwards.
            var moved = new List<(Transform t, int layer)>();
            if (!DbgNoLayerIsolation)
            {
                _uiCamera.cullingMask = 1 << UiLayer;
                MoveToUiLayer(backdrop.transform, moved);
                foreach (Canvas canvas in _overlays) MoveToUiLayer(canvas.transform, moved);
            }
            else _uiCamera.cullingMask = -1;
            List<UnityEngine.Rendering.Universal.ScriptableRendererFeature> off = GraphicsTuning.SuspendRendererFeatures();
            Canvas.ForceUpdateCanvases();
            _uiCamera.Render();
            GraphicsTuning.ResumeRendererFeatures(off);
            foreach (var (t, layer) in moved) if (t != null) t.gameObject.layer = layer;

            foreach (Canvas canvas in _overlays) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            backdrop.SetActive(false);
            return _composite;
        }

        // Test obstacles get a wood-brown material: the primitive's built-in material does not exist in a player and draws magenta.
        private static void PaintDebugBlock(GameObject block) => block.GetComponent<Renderer>().sharedMaterial = FragileCargo.Game.Art.ArtMaterials.Tint(new Color(0.34f, 0.24f, 0.15f));

        private void OnDestroy()
        {
            if (_target != null) _target.Release();
            if (_composite != null) _composite.Release();
        }
    }
}
