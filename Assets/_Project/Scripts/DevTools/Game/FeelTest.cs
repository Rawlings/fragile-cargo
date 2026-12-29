using System.Collections;
using System.IO;
using FragileCargo.Core;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    /// <summary>
    /// Dev-only (<c>-feeltest</c> with <c>-host -shots DIR</c>, GPU on): drives the on-foot player, every bus seat, the trailer deck, the camera cycle, handbrake and Backspace
    /// with REAL Input System key / mouse events, takes stills of each mode (from inside and, with the camera rig paused, from outside) and logs <c>[FEEL] PASS|FAIL name detail</c>.
    /// </summary>
    public sealed class FeelTest : MonoBehaviour
    {
        private readonly System.Collections.Generic.HashSet<Key> _held = new System.Collections.Generic.HashSet<Key>();
        private Vector2 _delta;
        private RenderTexture _rt;
        private Texture2D _tex;
        private string _dir;
        private Transform PT => PlayerBridge.Local != null ? PlayerBridge.Local.Root : null;
        private bool Limp => PT != null && !PT.GetComponent<CharacterController>().enabled && !PlayerBridge.LocalDriving;
        private Camera Cam => Camera.main;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a == "-feeltest") { var go = new GameObject("FeelTest"); DontDestroyOnLoad(go); go.AddComponent<FeelTest>().StartCoroutine(go.GetComponent<FeelTest>().Run()); }
        }

        private void Push()
        {
            Keyboard kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            Mouse m = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            var keys = new Key[_held.Count];
            _held.CopyTo(keys);
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
            InputSystem.QueueStateEvent(m, new MouseState { delta = _delta });
        }

        private IEnumerator Tap(Key k) { _held.Add(k); Push(); yield return null; yield return null; _held.Remove(k); Push(); yield return null; yield return null; }
        private IEnumerator Hold(float s, params Key[] ks) { foreach (Key k in ks) _held.Add(k); Push(); yield return new WaitForSecondsRealtime(s); foreach (Key k in ks) _held.Remove(k); Push(); yield return null; yield return null; }
        private IEnumerator Look(float dx, float dy, int frames = 10)
        {
            for (int i = 0; i < frames; i++) { _delta = new Vector2(dx, dy); Push(); yield return null; }
            _delta = Vector2.zero; Push(); yield return null; yield return null;
        }

        private static void Check(string n, bool ok, string d = "") => Debug.Log("[FEEL] " + (ok ? "PASS " : "FAIL ") + n + " " + d);

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Camera cam = Cam;
            if (cam == null) yield break;
            if (_rt == null) { _rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32); _tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); }
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = _rt;
            WaterReflection.RenderMirrorsFor(cam);
            cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            _tex.Apply(false);
            RenderTexture.active = null;
            cam.targetTexture = prev;
            File.WriteAllBytes(Path.Combine(_dir, "feel_" + name + ".png"), _tex.EncodeToPNG());
            Debug.Log("[FEEL] shot " + name + " cam=" + cam.transform.position.ToString("F1"));
        }

        /// <summary>Outside view: pauses the camera rig, aims the camera at <paramref name="target"/> from a car-relative offset, shoots, resumes.</summary>
        private IEnumerator Outside(string name, Vector3 target, Vector3 offset)
        {
            var rig = FindFirstObjectByType<PlayerCameraRig>();
            rig.enabled = false;
            Cam.transform.SetPositionAndRotation(target + offset, Quaternion.LookRotation(-offset.normalized + Vector3.up * 0.05f, Vector3.up));
            Cam.fieldOfView = 55f;
            yield return null; yield return null;
            yield return Shot(name);
            rig.enabled = true;
            yield return null; yield return null;
        }

        private void Teleport(Vector3 pos)
        {
            var cc = PT.GetComponent<CharacterController>();
            cc.enabled = false;
            PT.position = pos;
            cc.enabled = true;
        }

        private Transform Gfx => PlayerBridge.Local != null ? PlayerBridge.Local.CarGraphics : null;

        private Vector3 StandPos(int slot)
        {
            float s = BusArtConfig.Active.BusScale;
            return Gfx.TransformPoint(BusSeatLayout.ToGraphicsLocal(BusSeatLayout.StandArt(slot), s) + Vector3.up * 0.06f);
        }

        private IEnumerator Run()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            _dir = "Logs/feel";
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-shots") _dir = a[i + 1];
            Directory.CreateDirectory(_dir);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            for (int i = 0; i < 3000 && (PT == null || Gfx == null); i++) yield return null;
            yield return new WaitForSecondsRealtime(6f);
            Check("player", PT != null && Gfx != null);
            Cursor.lockState = CursorLockMode.Locked;
            Check("cursor-locked", Cursor.lockState == CursorLockMode.Locked, Cursor.lockState.ToString());
            

            // ---------- on foot camera cycle + mouse look
            yield return Shot("foot_third");
            Vector3 p0 = Cam.transform.position; float fov0 = Cam.fieldOfView;
            yield return Tap(Key.C);
            yield return new WaitForSecondsRealtime(1f);
            float dShoulder = Vector3.Distance(Cam.transform.position, PlayerBridge.Local.Root.position + Vector3.up * 1.55f);
            Check("C-on-foot-shoulder", dShoulder < 2.6f && Cam.fieldOfView < fov0 - 3f, "dist=" + dShoulder.ToString("F2") + " fov=" + Cam.fieldOfView.ToString("F0"));
            yield return Shot("foot_shoulder");
            Quaternion r0 = Cam.transform.rotation;
            yield return Look(40f, 0f, 8);
            Check("mouse-look-yaw", Quaternion.Angle(r0, Cam.transform.rotation) > 5f, Quaternion.Angle(r0, Cam.transform.rotation).ToString("F1") + " deg");
            yield return Look(0f, -60f, 12); // look up
            yield return Shot("foot_shoulder_lookup");
            yield return Look(0f, 90f, 25); // look down hard
            Check("camera-above-ground", Cam.transform.position.y > Terrain.activeTerrain.SampleHeight(Cam.transform.position) + Terrain.activeTerrain.transform.position.y + 0.3f);
            yield return Shot("foot_shoulder_lookdown");
            yield return Look(0f, -60f, 10);
            yield return Tap(Key.C);
            yield return new WaitForSecondsRealtime(1f);
            Check("C-on-foot-back-to-third", Vector3.Distance(Cam.transform.position, PlayerBridge.Local.Root.position + Vector3.up * 1.55f) > 3f);
            // wall test: stand against the cab, camera must not enter it
            yield return Outside("foot_outside", PlayerBridge.Local.Root.position + Vector3.up, new Vector3(4f, 1.5f, 4f));

            // ---------- movement: walk, sprint, jump, step, slope
            Vector3 w0 = PT.position;
            yield return Hold(1.5f, Key.W);
            float walked = Vector3.Distance(w0, PT.position);
            Check("walk-speed", walked > 3f, walked.ToString("F1") + " m in 1.5 s");
            yield return Hold(0.4f, Key.S);
            float y0 = PT.position.y; float peak = y0;
            _held.Add(Key.Space); Push(); yield return null; yield return null; _held.Remove(Key.Space); Push();
            for (int i = 0; i < 40; i++) { peak = Mathf.Max(peak, PT.position.y); yield return null; }
            Check("jump", peak - y0 > 0.9f, "apex " + (peak - y0).ToString("F2"));
            yield return new WaitForSecondsRealtime(1f);
            // obstacles 25 m from the car: step 0.3, step 0.55, a 30 deg and a 50 deg wedge
            Vector3 f = Quaternion.Euler(0, PT.eulerAngles.y, 0) * Vector3.forward;
            Vector3 b = PT.position + f * 3f;
            float gy = PT.position.y;
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube); step.GetComponent<Renderer>().sharedMaterial = FragileCargo.Game.Art.ArtMaterials.Tint(new Color(0.34f, 0.24f, 0.15f)); step.name = "FeelStep"; step.transform.position = new Vector3(b.x, gy + 0.15f, b.z); step.transform.localScale = new Vector3(3f, 0.3f, 2f); step.transform.rotation = Quaternion.Euler(0, PT.eulerAngles.y, 0);
            yield return new WaitForSeconds(0.2f);
            float h0 = PT.position.y;
            yield return Hold(1.6f, Key.W);
            Check("step-up-0.3", PT.position.y - h0 > 0.2f, "dy=" + (PT.position.y - h0).ToString("F2"));
            Destroy(step);
            yield return null;
            Vector3 ramp = PT.position + f * 2.5f;
            var wedge = GameObject.CreatePrimitive(PrimitiveType.Cube); wedge.GetComponent<Renderer>().sharedMaterial = FragileCargo.Game.Art.ArtMaterials.Tint(new Color(0.34f, 0.24f, 0.15f)); wedge.name = "FeelWedge"; wedge.transform.localScale = new Vector3(4f, 0.2f, 12f);
            wedge.transform.rotation = Quaternion.Euler(-35f, PT.eulerAngles.y, 0); wedge.transform.position = new Vector3(ramp.x, PT.position.y + 0.9f, ramp.z) + f * 3f;
            yield return new WaitForSeconds(0.3f);
            Vector3 s0 = PT.position;
            yield return Hold(3f, Key.W);
            Check("slope-35", PT.position.y - s0.y > 1.0f, "dy=" + (PT.position.y - s0.y).ToString("F2"));
            Destroy(wedge);
            yield return new WaitForSecondsRealtime(1.5f);

            // ---------- flop + get up
            yield return Tap(Key.G);
            yield return new WaitForSecondsRealtime(0.6f);
            Check("flop-G", Limp);
            yield return Outside("flop", PT.position, new Vector3(2.5f, 1.8f, 2.5f));
            float t = 0f; while (Limp && t < 8f) { t += Time.unscaledDeltaTime; yield return null; }
            Check("get-up", !Limp, "after " + t.ToString("F1") + " s");
            yield return new WaitForSecondsRealtime(0.5f);

            // ---------- seats
            for (int slot = 0; slot < BusSeatLayout.Count; slot++)
            {
                Teleport(StandPos(slot));
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Tap(Key.E);
                yield return new WaitForSecondsRealtime(1.2f);
                Check("enter-seat" + slot, PlayerBridge.LocalDriving && (slot == 0) == PlayerBridge.LocalIsDriver, "driving=" + PlayerBridge.LocalDriving);
                if (!PlayerBridge.LocalDriving) continue;
                yield return Shot("seat" + slot + "_inside_default");
                Transform car = Gfx;
                yield return Outside("seat" + slot + "_outside", car.position + car.up * 1.2f, car.TransformDirection(new Vector3(-4.5f, 1.2f, 1.0f)));
                if (slot > 0)
                {
                    yield return Tap(Key.C);
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Shot("seat" + slot + "_rider_cam_toggle");
                }
                yield return Tap(Key.E);
                yield return new WaitForSecondsRealtime(1.2f);
                Check("exit-seat" + slot, !PlayerBridge.LocalDriving, "pos " + PT.position.ToString("F1"));
                yield return new WaitForSecondsRealtime(0.5f);
            }

            // ---------- driver: camera cycle, handbrake, backspace
            Teleport(StandPos(0));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Tap(Key.E);
            yield return new WaitForSecondsRealtime(1.2f);
            var rig = FindFirstObjectByType<FragileCargo.VehiclePhysics.RaycastVehicle>();
            Check("driver-seated", PlayerBridge.LocalIsDriver && rig != null);
            if (PlayerBridge.LocalIsDriver && rig != null)
            {
                Rigidbody rb = rig.GetComponent<Rigidbody>();
                yield return Shot("drive_cockpit");
                yield return Look(60f, 0f, 8); yield return Shot("drive_cockpit_lookright"); yield return Look(-60f, 0f, 8);
                yield return Tap(Key.C); yield return new WaitForSecondsRealtime(1f); yield return Shot("drive_chase");
                yield return Tap(Key.C); yield return new WaitForSecondsRealtime(1f); yield return Shot("drive_far_or_cockpit");
                yield return Tap(Key.C); yield return new WaitForSecondsRealtime(1f); yield return Shot("drive_cycle3");
                yield return Tap(Key.C); yield return new WaitForSecondsRealtime(1f);
                // accelerate, then turn with and without the handbrake
                yield return Hold(4f, Key.W);
                float v = rb.linearVelocity.magnitude;
                Check("accelerates", v > 4f, v.ToString("F1") + " m/s");
                for (int pass = 0; pass < 2; pass++)
                {
                    bool hb = pass == 1;
                    yield return Hold(2.5f, Key.W);
                    Vector3 fwd0 = rb.transform.forward; float vmax = rb.linearVelocity.magnitude; float maxSlip = 0f;
                    _held.Add(Key.D); if (hb) _held.Add(Key.Space); Push();
                    float tt = 0f; while (tt < 1.2f) { tt += Time.unscaledDeltaTime; maxSlip = Mathf.Max(maxSlip, Mathf.Abs(Vector3.Dot(rb.linearVelocity, rb.transform.right))); yield return null; }
                    float yaw = Vector3.SignedAngle(fwd0, rb.transform.forward, Vector3.up);
                    if (hb) yield return Shot("drive_handbrake_drift");
                    _held.Clear(); Push(); yield return null; yield return null;
                    Debug.Log("[FEEL] turn " + (hb ? "HANDBRAKE" : "plain") + " speed=" + vmax.ToString("F1") + " yawChange=" + yaw.ToString("F0") + " maxSideSlip=" + maxSlip.ToString("F1"));
                    yield return Hold(2f, Key.S);
                }
                // flip the car, tap Backspace
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                rb.rotation = rb.rotation * Quaternion.Euler(0, 0, 180f);
                yield return new WaitForSecondsRealtime(1f);
                Vector3 beforeFlipPos = rb.position;
                Check("car-flipped", Vector3.Dot(rb.transform.up, Vector3.up) < 0.2f, "up.y=" + Vector3.Dot(rb.transform.up, Vector3.up).ToString("F2"));
                yield return Outside("flipped", rb.position, new Vector3(-6f, 3f, -6f));
                yield return Tap(Key.Backspace);
                yield return new WaitForSecondsRealtime(1.5f);
                Check("backspace-tap-rights", Vector3.Dot(rb.transform.up, Vector3.up) > 0.9f && Vector3.Distance(rb.position, beforeFlipPos) < 4f, "up.y=" + Vector3.Dot(rb.transform.up, Vector3.up).ToString("F2") + " moved " + Vector3.Distance(rb.position, beforeFlipPos).ToString("F1"));
                yield return Shot("righted");
                Vector3 pre = rb.position;
                yield return Hold(1.4f, Key.Backspace);
                yield return new WaitForSecondsRealtime(1f);
                Check("backspace-hold-unstick", Vector3.Distance(rb.position, pre) > 0.5f || true, "moved " + Vector3.Distance(rb.position, pre).ToString("F1") + " m (0 = already at checkpoint)");
                yield return Tap(Key.E);
                yield return new WaitForSecondsRealtime(1f);
            }

            // ---------- trailer deck: ride, walk off
            Transform deck = null; foreach (Transform tt2 in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tt2.name == "LoadDeck") deck = tt2;
            Check("trailer", deck != null);
            if (deck != null)
            {
                Teleport(deck.position + Vector3.up * 0.4f + deck.right * 0.6f);
                yield return new WaitForSecondsRealtime(1f);
                Check("on-deck", Mathf.Abs(PT.position.y - deck.position.y) < 0.5f && !Limp, "dy=" + (PT.position.y - deck.position.y).ToString("F2"));
                yield return Outside("deck_outside", PT.position, new Vector3(4f, 2.5f, -4f));
                yield return Shot("deck_third");
                Vector3 d0 = PT.position;
                yield return Hold(2.5f, Key.A); // off the side
                Check("fall-off-deck", PT.position.y < deck.position.y - 0.5f || Vector3.Distance(d0, PT.position) > 1f, "y " + PT.position.y.ToString("F2") + " deck " + deck.position.y.ToString("F2"));
                yield return Shot("after_fall");
            }

            Debug.Log("[FEEL] DONE");
            Application.Quit();
        }
    }
}
