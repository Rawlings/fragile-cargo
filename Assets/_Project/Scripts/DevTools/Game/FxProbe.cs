using System.Collections;
using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    /// <summary>
    /// Dev-only (env <c>FC_FXPROBE</c> = comma list of <c>stash flip slope tele</c> on every process, plus <c>-shots DIR</c> on the player): scripted moments with stills taken in a burst around
    /// them. <c>stash</c> adds then removes planks in the vehicle stash (fly-in / fly-out sparkles); <c>flip</c> flips the car under the seated driver (the "Right the car" prompt);
    /// <c>slope</c> puts the on-foot player on a steep bank facing downhill (camera arm minimum, new vs old); <c>tele</c> watches for teleports of the local player and logs the animator + a burst of stills.
    /// </summary>
    public sealed class FxProbe : MonoBehaviour
    {
        private string _modes;
        private Vector3 _lastPos;
        private bool _haveLast;
        private int _teleFrames;
        private Animator _anim;
        private readonly System.Collections.Generic.HashSet<Key> _held = new System.Collections.Generic.HashSet<Key>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            string env = (System.Environment.GetEnvironmentVariable("FC_FXPROBE") ?? string.Empty).ToLowerInvariant();
            if (env.Length == 0 || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var go = new GameObject("FxProbe");
            DontDestroyOnLoad(go);
            var p = go.AddComponent<FxProbe>();
            p._modes = env;
            p.StartCoroutine(p.Run());
        }

        private IEnumerator WaitPlayer(float extra)
        {
            while (FxProbeHooks.Move == null || PlayerBridge.Local == null || PlayerBridge.Local.Root == null) yield return null;
            yield return new WaitForSecondsRealtime(extra);
        }

        private IEnumerator Run()
        {
            if (_modes.Contains("stash")) yield return Stash();
            if (_modes.Contains("flip")) yield return Flip();
            if (_modes.Contains("slope")) yield return Slope();
        }

        private IEnumerator Stash()
        {
            yield return WaitPlayer(12f);
            while (!PlayerBridge.StashValid) yield return null;
            Debug.Log("[FXPROBE] stash: adding 12 planks");
            FxProbeHooks.Stash(12);
            yield return new WaitForSecondsRealtime(0.25f);
            ScreenshotRecorder.Burst("stashIn", 10, 0.03f);
            yield return new WaitForSecondsRealtime(4f);
            Debug.Log("[FXPROBE] stash: taking 12 planks out");
            FxProbeHooks.Stash(-12);
            yield return new WaitForSecondsRealtime(0.25f);
            ScreenshotRecorder.Burst("stashOut", 10, 0.03f);
        }

        private IEnumerator Flip()
        {
            yield return WaitPlayer(0f);
            while (!PlayerBridge.LocalDriving) yield return null;
            yield return new WaitForSecondsRealtime(6f);
            Debug.Log("[FXPROBE] flip: rolling the car");
            FxProbeHooks.Flip();
            yield return new WaitForSecondsRealtime(3.5f);
            ScreenshotRecorder.Burst("flip", 5, 0.4f);
        }

        private void Push(Vector2 delta)
        {
            Keyboard kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            Mouse m = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            var keys = new Key[_held.Count];
            _held.CopyTo(keys);
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
            InputSystem.QueueStateEvent(m, new MouseState { delta = delta });
        }

        private IEnumerator Slope()
        {
            yield return WaitPlayer(10f);
            Transform me = PlayerBridge.Local.Root;
            Vector3 best = default;
            Vector3 downhill = default;
            float bestScore = 1e9f;
            for (float x = -90f; x <= 90f; x += 3f)
            {
                for (float z = -90f; z <= 90f; z += 3f)
                {
                    Vector3 o = me.position + new Vector3(x, 80f, z);
                    if (!Physics.Raycast(o, Vector3.down, out RaycastHit h, 200f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!(h.collider is TerrainCollider)) continue;
                    float ang = Vector3.Angle(h.normal, Vector3.up);
                    if (ang < 30f || ang > 42f) continue;
                    float score = Mathf.Abs(ang - 38f) * 4f + new Vector2(x, z).magnitude * 0.2f;
                    if (score >= bestScore) continue;
                    bestScore = score; best = h.point; downhill = new Vector3(h.normal.x, 0f, h.normal.z).normalized;
                }
            }

            if (bestScore > 1e8f) { Debug.Log("[FXPROBE] slope: no 30-42 degree terrain within 90 m"); yield break; }
            Debug.Log("[FXPROBE] slope: moving to " + best + " downhill " + downhill);
            FxProbeHooks.Move(best + Vector3.up * 0.4f);
            yield return new WaitForSecondsRealtime(2f);
            float target = Mathf.Atan2(downhill.x, downhill.z) * Mathf.Rad2Deg;
            float sign = 1f, lastErr = 999f;
            for (int i = 0; i < 400; i++)
            {
                Camera cam = Camera.main;
                float yaw = cam.transform.eulerAngles.y;
                float err = Mathf.DeltaAngle(yaw, target);
                if (Mathf.Abs(err) < 4f) break;
                if (i > 3 && Mathf.Abs(err) > Mathf.Abs(lastErr) + 0.5f) sign = -sign;
                lastErr = err;
                Push(new Vector2(Mathf.Clamp(err * 0.6f, -25f, 25f) * sign, 0f));
                yield return null;
            }

            Push(Vector2.zero);
            yield return new WaitForSecondsRealtime(2.5f);
            ScreenshotRecorder.Burst("slopeNew", 3, 0.3f);
            yield return new WaitForSecondsRealtime(1.5f);
            PlayerCameraRig.DebugFootArmMin = 0.4f;
            yield return new WaitForSecondsRealtime(2f);
            ScreenshotRecorder.Burst("slopeOld", 3, 0.3f);
            yield return new WaitForSecondsRealtime(1.5f);
            PlayerCameraRig.DebugFootArmMin = 1.35f;
        }

        private void Update()
        {
            if (!_modes.Contains("tele") || PlayerBridge.Local == null || PlayerBridge.Local.Root == null) return;
            Vector3 p = PlayerBridge.Local.Root.position;
            if (_haveLast && (p - _lastPos).sqrMagnitude > 25f)
            {
                _teleFrames = 30;
                _anim = PlayerBridge.Local.Root.GetComponentInChildren<Animator>();
                Debug.Log("[FXPROBE] teleport " + (p - _lastPos).magnitude.ToString("F0") + " m, driving=" + PlayerBridge.LocalDriving);
                ScreenshotRecorder.Burst("tele", 6, 0f);
            }

            _lastPos = p;
            _haveLast = true;
            if (_teleFrames > 0 && _anim != null)
            {
                _teleFrames--;
                AnimatorStateInfo s = _anim.GetCurrentAnimatorStateInfo(0);
                Transform ua = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm), la = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                float armAngle = ua != null && la != null ? Vector3.Angle(la.position - ua.position, Vector3.down) : -1f;
                Debug.Log("[FXPROBE] tele f" + (30 - _teleFrames) + " frame=" + Time.frameCount + " state=" + s.shortNameHash + " nt=" + s.normalizedTime.ToString("F2") + " trans=" + _anim.IsInTransition(0) + " armAngle=" + armAngle.ToString("F0")
                    + " init=" + _anim.isInitialized + " cull=" + _anim.cullingMode + " enabled=" + _anim.enabled + " active=" + _anim.gameObject.activeInHierarchy);
            }
        }
    }
}
