using System.Collections;
using System.Collections.Generic;
using FragileCargo.Core.Build;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    /// <summary>
    /// Dev-only (<c>-buildkeys</c>, on an on-foot client): drives build mode with real Input System key / mouse events (B, 1-8, [ ], wheel, Shift/Ctrl+wheel, Z X R F, Alt,
    /// LMB, U, Ctrl+Z, RMB, hold E, Esc) and prints <c>[BKEY] name PASS|FAIL detail</c> lines, so GameInput's own reads are part of what is tested.
    /// </summary>
    [DefaultExecutionOrder(-30000)]
    public sealed class BuildKeyTest : MonoBehaviour
    {
        private readonly HashSet<Key> _held = new HashSet<Key>();
        private bool _left, _right, _middle;
        private Vector2 _delta;
        private Vector2 _scroll;
        private int _fails;
        private string _plankId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
                if (a == "-buildkeys" || a == "-buildcombos" || a == "-buildctl") { var go = new GameObject("BuildKeyTest"); DontDestroyOnLoad(go); var t = go.AddComponent<BuildKeyTest>(); t.StartCoroutine(a == "-buildkeys" ? t.Run() : a == "-buildctl" ? t.Ctl() : t.Combos()); }
        }

        private KeyboardState? _pendK;
        private MouseState? _pendM;

        // Queued events are dropped in the batch-mode Editor (no focus), so the state is written straight into the devices first thing in the frame (as KeyTest does).
        private void Update()
        {
            Keyboard kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            Mouse m = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if (_pendK.HasValue) { InputState.Change(kb, _pendK.Value); _pendK = null; }
            if (_pendM.HasValue)
            {
                MouseState ms = _pendM.Value;
                InputState.Change(m, ms);
                if (ms.scroll != Vector2.zero || ms.delta != Vector2.zero) { ms.scroll = Vector2.zero; ms.delta = Vector2.zero; _pendM = ms; } // wheel / motion last one frame
                else _pendM = null;
            }
        }

        private void Push()
        {
            var keys = new Key[_held.Count];
            _held.CopyTo(keys);
            _pendK = new KeyboardState(keys);
            var ms = new MouseState { scroll = _scroll, delta = _delta };
            if (_left) ms = ms.WithButton(MouseButton.Left);
            if (_right) ms = ms.WithButton(MouseButton.Right);
            if (_middle) ms = ms.WithButton(MouseButton.Middle);
            _pendM = ms;
        }

        private IEnumerator Tap(params Key[] keys)
        {
            foreach (Key k in keys) _held.Add(k);
            Push();
            yield return null; yield return null;
            foreach (Key k in keys) _held.Remove(k);
            Push();
            yield return null; yield return null;
        }

        private IEnumerator Hold(float seconds, params Key[] keys)
        {
            foreach (Key k in keys) _held.Add(k);
            Push();
            yield return new WaitForSecondsRealtime(seconds);
            foreach (Key k in keys) _held.Remove(k);
            Push();
            yield return null; yield return null;
        }

        private IEnumerator Wheel(float notches, params Key[] mods)
        {
            foreach (Key k in mods) _held.Add(k);
            _scroll = new Vector2(0f, notches * 120f);
            Push();
            yield return null; yield return null;
            _scroll = Vector2.zero;
            foreach (Key k in mods) _held.Remove(k);
            Push();
            yield return null; yield return null;
        }

        private IEnumerator Click(bool left)
        {
            if (left) _left = true; else _right = true;
            Push();
            yield return null; yield return null;
            _left = _right = false;
            Push();
            yield return null; yield return null;
        }

        private void Check(string name, bool ok, string detail)
        {
            if (!ok) _fails++;
            Debug.Log("[BKEY] " + name + " " + (ok ? "PASS" : "FAIL") + " " + detail);
        }

        private static BuildInput BI => BuildInput.Current;
        private static string Snap => BI != null ? BI.Snapshot() : "no BuildInput";
        private int Have(string id) => BuildBridge.Have(id);
        private static int Pieces() => NetworkedBuildPiece.All.Count;

        private IEnumerator WaitFor(System.Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        private IEnumerator Run()
        {
            float guard = Time.realtimeSinceStartup + 60f;
            while (!(BuildBridge.Ready && PlayerBridge.PlayerMode && !PlayerBridge.LocalDriving && PlayerBridge.Local != null && PlayerBridge.Local.Root != null && BI != null) && Time.realtimeSinceStartup < guard) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            BuildInput.TestCursorLocked = true;
            BuildConfig cfg = BuildBridge.Config;
            var names = new List<FreePieceDef>(cfg.HotbarPieces());
            Debug.Log("[BKEY] start playerMode=" + PlayerBridge.PlayerMode + " driving=" + PlayerBridge.LocalDriving + " camera=" + (Camera.main != null) + " cursor=" + Cursor.lockState + " pieces=" + names.Count);
            for (int i = 0; i < names.Count; i++) Debug.Log("[BKEY] hotbar " + (i + 1) + " " + names[i].Name + " item=" + names[i].ItemId + " x" + names[i].ItemCount + " stock=" + Have(names[i].ItemId) + " scalable=" + names[i].Scalable);

            yield return Tap(Key.B);
            Check("B on", BI.IsActive, Snap);
            BuildInput.TestCursorLocked = true;

            for (int d = 0; d < 8; d++)
            {
                yield return Tap(Key.Digit1 + d);
                Check("digit " + (d + 1), BI.Selected == d, Snap);
            }

            yield return Tap(Key.Digit1);
            yield return Tap(Key.RightBracket);
            Check("] next", BI.Selected == 1, Snap);
            yield return Tap(Key.LeftBracket);
            Check("[ prev", BI.Selected == 0, Snap);
            yield return Tap(Key.LeftBracket);
            Check("[ wraps from 1 to last", BI.Selected >= 6, Snap);
            yield return Tap(Key.Digit1);

            // transforms on the plank
            yield return Wheel(1);
            string s1 = Snap;
            Check("wheel turns +15", s1.Contains("yaw=15"), s1);
            yield return Wheel(-1);
            Check("wheel back to 0", Snap.Contains("yaw=0"), Snap);
            yield return Wheel(1, Key.LeftShift);
            string sl = Snap;
            Check("shift+wheel lengthens", !sl.Contains("len=" + names[0].Length.ToString("F2")), sl + " base=" + names[0].Length);
            yield return Wheel(-1, Key.LeftShift);
            yield return Wheel(1, Key.LeftCtrl);
            Check("ctrl+wheel lifts", Snap.Contains("lift=0.2"), Snap);
            yield return Wheel(-1, Key.LeftCtrl);
            yield return Hold(0.3f, Key.Z);
            Check("hold Z turns", !Snap.Contains("yaw=0 "), Snap);
            yield return Hold(0.3f, Key.X);
            yield return Hold(0.3f, Key.R);
            Check("hold R tilts up", !Snap.Contains("pitch=0 "), Snap);
            yield return Hold(0.3f, Key.F);
            yield return Hold(0.3f, Key.LeftShift, Key.Z);
            Check("shift+Z rolls", !Snap.Contains("roll=0 "), Snap);
            yield return Hold(0.4f, Key.LeftShift, Key.X);

            // stock + place + undo (plank, no scale/turn leftovers matter)
            yield return Tap(Key.Digit1);
            _plankId = names[0].ItemId;
            yield return Hold(0.3f, Key.LeftAlt);
            string valid = Snap;
            Debug.Log("[BKEY] pre-place " + valid + " stock=" + Have(_plankId) + " pieces=" + Pieces());
            int stock0 = Have(_plankId), pieces0 = Pieces();
            yield return Click(true);
            yield return WaitFor(() => Pieces() > pieces0, 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("LMB places plank", Pieces() == pieces0 + 1, "pieces " + pieces0 + "->" + Pieces() + " " + Snap);
            Check("LMB decrements stock", Have(_plankId) == stock0 - 1, "stock " + stock0 + "->" + Have(_plankId));
            yield return Tap(Key.U);
            yield return WaitFor(() => Pieces() == pieces0, 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("U undoes", Pieces() == pieces0, "pieces " + Pieces());
            Check("U refunds", Have(_plankId) == stock0, "stock " + Have(_plankId));
            yield return Click(true);
            yield return WaitFor(() => Pieces() > pieces0, 3f);
            yield return Tap(Key.Z); // plain Z must NOT undo
            yield return Hold(0.1f, Key.LeftCtrl);
            _held.Add(Key.LeftCtrl); Push(); yield return null; yield return null;
            yield return Tap(Key.Z);
            _held.Remove(Key.LeftCtrl); Push(); yield return null; yield return null;
            yield return WaitFor(() => Pieces() == pieces0, 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("Ctrl+Z undoes + refunds", Pieces() == pieces0 && Have(_plankId) == stock0, "pieces " + Pieces() + " stock " + Have(_plankId));

            // RMB pickup of the piece under the crosshair
            yield return Click(true);
            yield return WaitFor(() => Pieces() > pieces0, 3f);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Click(false);
            yield return WaitFor(() => Pieces() == pieces0, 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("RMB picks up (aimed piece)", Pieces() == pieces0 && Have(_plankId) == stock0, "pieces " + Pieces() + " stock " + Have(_plankId) + " " + Snap);

            // hold E pickup
            yield return Click(true);
            yield return WaitFor(() => Pieces() > pieces0, 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            {
                bool n5 = BuildBridge.FindNearestPiece(PlayerBridge.Local.Root.position, 5f, out int nid, out string nname);
                bool n50 = BuildBridge.FindNearestPiece(PlayerBridge.Local.Root.position, 50f, out int nid2, out string nname2);
                Debug.Log("[BKEY] pre-E within5=" + n5 + " (" + nname + ") within50=" + n50 + " (" + nname2 + ") player=" + PlayerBridge.Local.Root.position + " pieces=" + Pieces() + " interactHeldBefore=" + GameInput.Held(GameAction.Interact));
            }
            _held.Add(Key.W); Push();
            yield return WaitFor(() => BuildBridge.FindNearestPiece(PlayerBridge.Local.Root.position, 3.5f, out _, out _), 5f);
            _held.Remove(Key.W); Push();
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[BKEY] walked to " + PlayerBridge.Local.Root.position + " near3.5=" + BuildBridge.FindNearestPiece(PlayerBridge.Local.Root.position, 3.5f, out _, out _));
            yield return Hold(1.2f, Key.E);
            yield return WaitFor(() => Pieces() == pieces0, 3f);
            yield return new WaitForSecondsRealtime(0.5f);
            Check("hold E no longer picks up (E turns now)", Pieces() == pieces0 + 1, "pieces " + Pieces() + " stock " + Have(_plankId));

            // every piece: place, decrement by its cost, undo refund
            for (int d = 0; d < 8; d++)
            {
                FreePieceDef f = names[d];
                yield return Tap(Key.Digit1 + d);
                int st = Have(f.ItemId), pc = Pieces();
                yield return Click(true);
                yield return WaitFor(() => Pieces() > pc, 3f);
                yield return new WaitForSecondsRealtime(0.4f);
                bool placed = Pieces() == pc + 1;
                int st1 = Have(f.ItemId);
                Check("place " + f.Name, placed && st - st1 == f.ItemCount, "item=" + f.ItemId + " stock " + st + "->" + st1 + " expectCost=" + f.ItemCount + " pieces " + pc + "->" + Pieces() + " " + Snap);
                yield return Tap(Key.U);
                yield return WaitFor(() => Pieces() == pc, 3f);
                yield return new WaitForSecondsRealtime(0.4f);
                Check("undo " + f.Name, Pieces() == pc && Have(f.ItemId) == st, "stock " + Have(f.ItemId) + " expect " + st + " pieces " + Pieces());
            }

            // exit
            yield return Tap(Key.B);
            Check("B off", !BI.IsActive, Snap);
            yield return Tap(Key.B);
            Check("B on again", BI.IsActive, Snap);
            yield return Tap(Key.Escape);
            Check("Esc exits build (and opens pause?)", !BI.IsActive, Snap);
            Debug.Log("[BKEY] RESULT " + (_fails == 0 ? "PASS" : "FAIL " + _fails));
        }
    
        private IEnumerator Walk(Key key, float metres)
        {
            Vector3 from = PlayerBridge.Local.Root.position;
            _held.Add(key); Push();
            float end = Time.realtimeSinceStartup + 4f;
            while ((PlayerBridge.Local.Root.position - from).magnitude < metres && Time.realtimeSinceStartup < end) yield return null;
            _held.Remove(key); Push();
            yield return new WaitForSecondsRealtime(0.4f);
        }

        private IEnumerator PlaceAndWait()
        {
            int pc = Pieces();
            yield return Click(true);
            yield return WaitFor(() => Pieces() > pc, 3f);
            yield return new WaitForSecondsRealtime(1.2f);
        }

        /// <summary>-buildcombos: seesaw (plank over a barrel), raft deck (plank over two logs), spring and tarp with real keys; the host log shows the [BUILD] joins.</summary>
        private IEnumerator Combos()
        {
            float guard = Time.realtimeSinceStartup + 60f;
            while (!(BuildBridge.Ready && PlayerBridge.PlayerMode && !PlayerBridge.LocalDriving && PlayerBridge.Local != null && PlayerBridge.Local.Root != null && BI != null) && Time.realtimeSinceStartup < guard) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            BuildInput.TestCursorLocked = true;
            yield return Tap(Key.B);
            Check("combos: B on", BI.IsActive, Snap);
            // seesaw: barrel, then a plank whose pose is dead centre over the barrel's top (what aiming at its top gives), snapping on
            yield return Tap(Key.Digit5);
            yield return new WaitForSecondsRealtime(0.3f);
            Vector3 bp = BI.GhostPos;
            yield return PlaceAndWait();
            yield return Tap(Key.Digit1);
            BuildInput.DebugFreePoseSet = true; BuildInput.DebugFreeSnap = true;
            BuildInput.DebugFreePosition = bp + Vector3.up * (0.45f + 0.04f); BuildInput.DebugFreeEuler = new Vector3(0f, 20f, 0f);
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[BKEY] seesaw plank ghost " + Snap + " barrel=" + bp);
            yield return PlaceAndWait();
            BuildInput.DebugFreePoseSet = false;
            Debug.Log("[BKEY] seesaw step done pieces=" + Pieces());
            yield return new WaitForSecondsRealtime(3f);
            // spring, then a barrel on it
            yield return Walk(Key.D, 4f);
            yield return Tap(Key.Digit7);
            yield return PlaceAndWait();
            yield return Tap(Key.Digit5);
            yield return PlaceAndWait();
            yield return new WaitForSecondsRealtime(3f);
            // tarp
            yield return Walk(Key.D, 3f);
            yield return Tap(Key.Digit8);
            yield return PlaceAndWait();
            Debug.Log("[BKEY] tarp pieces=" + Pieces() + " " + Snap);
            // raft deck: two logs across, one plank over both (poses given directly; snapping stays on)
            Vector3 g = bp + new Vector3(5f, -0.175f, -4f);
            BuildInput.DebugFreePoseSet = true; BuildInput.DebugFreeSnap = true; BuildBridge.DevIgnoreRange = true;
            yield return Tap(Key.Digit3);
            BuildInput.DebugFreePosition = g; BuildInput.DebugFreeEuler = new Vector3(0f, 90f, 0f);
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[BKEY] raft log1 ghost " + Snap);
            yield return PlaceAndWait();
            BuildInput.DebugFreePosition = g + new Vector3(0f, 0f, 1.4f);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return PlaceAndWait();
            yield return Tap(Key.Digit1);
            BuildInput.DebugFreePosition = g + new Vector3(0f, 0.275f + 0.04f, 0.7f); BuildInput.DebugFreeEuler = new Vector3(0f, 0f, 0f);
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log("[BKEY] raft plank ghost " + Snap);
            yield return PlaceAndWait();
            BuildInput.DebugFreePoseSet = false;
            yield return new WaitForSecondsRealtime(3f);
            Debug.Log("[BKEY] COMBOS done pieces=" + Pieces());
        }

        private IEnumerator MouseMove(float dx, float dy, params Key[] mods)
        {
            foreach (Key k in mods) _held.Add(k);
            Push();
            yield return null; yield return null;
            for (int i = 0; i < 6; i++)
            {
                _delta = new Vector2(dx / 6f, dy / 6f);
                Push();
                yield return null; yield return null;
            }

            _delta = Vector2.zero;
            foreach (Key k in mods) _held.Remove(k);
            Push();
            yield return null; yield return null;
        }

        private float GhostDist => PlayerBridge.Local != null ? (BI.GhostPos - PlayerBridge.Local.Root.position).magnitude : -1f;

        /// <summary>-buildctl: the new aim / turn / reach controls with real events, plus hint-bar stills (-shots DIR).</summary>
        private IEnumerator Heartbeat()
        {
            string dir = null;
            string[] a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "-shots") dir = a[i + 1];
            for (int n = 0; dir != null && n < 60; n++) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "bkey_" + n + ".png"), "x"); yield return new WaitForSecondsRealtime(4f); }
        }

        private IEnumerator Ctl()
        {
            StartCoroutine(Heartbeat());
            float guard = Time.realtimeSinceStartup + 45f, stableSince = -1f;
            while (Time.realtimeSinceStartup < guard)
            {
                bool ok = BuildBridge.Ready && PlayerBridge.PlayerMode && !PlayerBridge.LocalDriving && PlayerBridge.Local != null && PlayerBridge.Local.Root != null && BI != null && BuildBridge.Config != null && BI.CanBuildNow;
                if (!ok) stableSince = -1f;
                else if (stableSince < 0f) stableSince = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - stableSince > 4f) break;
                yield return null;
            }

            Debug.Log("[BKEY] ready=" + BuildBridge.Ready + " playerMode=" + PlayerBridge.PlayerMode + " driving=" + PlayerBridge.LocalDriving + " local=" + (PlayerBridge.Local != null) + " bi=" + (BI != null) + " cursor=" + Cursor.lockState + " paused=" + GameInput.Paused + " uiOpen=" + GameInput.UiOpen);
            yield return new WaitForSecondsRealtime(3f);
            BuildInput.TestCursorLocked = true;
            BuildConfig cfg = BuildBridge.Config;
            yield return Tap(Key.F12);
            _held.Add(Key.B); Push(); yield return null; yield return null;
            Debug.Log("[BKEY] B held: isPressed=" + Keyboard.current.bKey.isPressed + " canBuild=" + BI.CanBuildNow + " cfgNull=" + BI.CfgNull + " enabled=" + BI.enabled + " dev=" + (Keyboard.current.device.name));
            _held.Remove(Key.B); Push(); yield return null; yield return null;
            Debug.Log("[BKEY] after B: kb=" + (Keyboard.current != null) + " bPressed=" + (Keyboard.current != null && Keyboard.current.bKey.isPressed) + " paused=" + GameInput.Paused + " uiOpen=" + GameInput.UiOpen + " " + Snap);
            yield return Tap(Key.Digit1);
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenshotRecorder.Shot("bc0_default");
            Debug.Log("[BKEY] start " + Snap + " dist=" + GhostDist.ToString("F1") + " reach=" + cfg.FreeReach);

            // turning: wheel, Q / E, held E repeats, Z/X still work
            yield return Wheel(1);
            Check("wheel +15", Snap.Contains("yaw=15 "), Snap);
            yield return Tap(Key.E);
            Check("E +15", Snap.Contains("yaw=30 "), Snap);
            yield return Tap(Key.Q);
            yield return Tap(Key.Q);
            Check("Q -15 x2", Snap.Contains("yaw=0 "), Snap);
            yield return Hold(1.2f, Key.E);
            Check("held E repeats", !Snap.Contains("yaw=0 ") && !Snap.Contains("yaw=15 "), Snap);
            yield return Wheel(-3);
            yield return Tap(Key.X);
            Check("X still turns", !Snap.Contains("yaw=0 "), Snap);
            yield return Tap(Key.Z);

            // free rotate: hold Alt (or middle mouse) and move the mouse; the camera must not turn
            float camYaw0 = PlayerBridge.Intent.CameraYaw;
            yield return MouseMove(120f, 0f, Key.LeftAlt);
            string afterAlt = Snap;
            Check("Alt+mouse turns freely", !afterAlt.Contains("yaw=0 ") && !afterAlt.Contains("yaw=15 "), afterAlt);
            Check("camera frozen while turning", Mathf.Abs(Mathf.DeltaAngle(camYaw0, PlayerBridge.Intent.CameraYaw)) < 0.5f, camYaw0 + " -> " + PlayerBridge.Intent.CameraYaw);
            ScreenshotRecorder.Shot("bc1_free_turn");
            yield return Wheel(1);
            Check("wheel re-quantises to 15", System.Text.RegularExpressions.Regex.IsMatch(Snap, @"yaw=-?\d*[05]\b "), Snap);
            _middle = true; Push(); yield return null; yield return null;
            yield return MouseMove(0f, -40f);
            _middle = false; Push(); yield return null; yield return null;
            Check("MMB+mouse tilts", !Snap.Contains("pitch=0 "), Snap);

            // reach: bring the ghost onto ground 11 m+ away by looking up (mouse Y), place there, then past the reach
            yield return Tap(Key.Z); yield return Tap(Key.Z);
            float want = 12f;
            float lastD = GhostDist;
            float dir = -1f;
            for (int i = 0; i < 40 && GhostDist < want; i++)
            {
                yield return MouseMove(0f, dir * 25f);
                float d = GhostDist;
                if (i == 1 && d < lastD - 0.01f) dir = -dir; // wrong way
                lastD = d;
            }

            yield return new WaitForSecondsRealtime(0.4f);
            float far = GhostDist;
            Debug.Log("[BKEY] far aim dist=" + far.ToString("F1") + " " + Snap);
            ScreenshotRecorder.Shot("bc2_far_ok");
            int pieces0 = Pieces();
            yield return Click(true);
            yield return WaitFor(() => Pieces() > pieces0, 3f);
            Check("place at >= 10 m", far >= 10f && Pieces() == pieces0 + 1, "dist=" + far.ToString("F1") + " pieces " + pieces0 + "->" + Pieces() + " " + Snap);

            for (int i = 0; i < 40 && GhostDist < cfg.FreeReach + 3f; i++) yield return MouseMove(0f, dir * 25f);
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("[BKEY] beyond reach dist=" + GhostDist.ToString("F1") + " " + Snap);
            ScreenshotRecorder.Shot("bc3_too_far");
            int p1 = Pieces();
            yield return Click(true);
            yield return new WaitForSecondsRealtime(0.8f);
            Check("clamped beyond reach", Snap.Contains("valid=False") && Pieces() == p1, "dist=" + GhostDist.ToString("F1") + " " + Snap);
            Debug.Log("[BKEY] RESULT " + (_fails == 0 ? "PASS" : "FAIL " + _fails));
        }
    }
}
