using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Dev-only (<c>-shakeprobe</c>): every second logs what the eye sees of the bus: speed, tilt, the largest frame-to-frame jump of the
    /// visual against its own motion, and the largest one-frame turn. <c>[SHAKE]</c> lines turn "it flickers / flips" into numbers.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class ShakeProbe : MonoBehaviour
    {
        private Vector3 _pos, _vel;
        private Quaternion _rot;
        private int _frames;
        private string _detail = "";
        private float _sum, _lag, _camJump;
        private int _camSnaps;
        private Vector3 _cam;

        // Quaternion.Angle reads 0 below about 0.16 degrees
        private static float Angle(Quaternion a, Quaternion b)
        {
            Quaternion d = Quaternion.Inverse(a) * b;
            return 2f * Mathf.Rad2Deg * Mathf.Atan2(Mathf.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z), Mathf.Abs(d.w));
        }
        private float _next, _jump, _spin, _minUp = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-shakeprobe") < 0) return;
            Application.targetFrameRate = 60;
            var go = new GameObject("ShakeProbe");
            DontDestroyOnLoad(go);
            go.AddComponent<ShakeProbe>();
        }

        private void LateUpdate()
        {
            Transform car = PlayerBridge.Local != null ? PlayerBridge.Local.CarGraphics : null;
            float dt = Time.deltaTime;
            if (car == null || dt <= 0f) return;
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 rel = car.InverseTransformPoint(cam.transform.position); // the eye as seen from the bus
                float c = (rel - _cam).magnitude;
                if (_frames > 2) { _camJump = Mathf.Max(_camJump, c); if (c > 0.15f) _camSnaps++; }
                _cam = rel;
            }
            Vector3 v = (car.position - _pos) / dt;
            if (_frames > 2)
            {
                _jump = Mathf.Max(_jump, ((v - _vel) * dt).magnitude); // metres the picture moved differently from the previous frame
                float turn = Angle(_rot, car.rotation); // degrees in this one frame
                _sum += turn;
                _lag = Mathf.Max(_lag, Angle(car.rotation, car.parent.rotation));
                if (turn > _spin)
                {
                    _spin = turn;
                    Vector3 d = (Quaternion.Inverse(_rot) * car.rotation).eulerAngles;
                    _detail = " pyr=(" + Mathf.DeltaAngle(0f, d.x).ToString("F2") + "," + Mathf.DeltaAngle(0f, d.y).ToString("F2") + "," + Mathf.DeltaAngle(0f, d.z).ToString("F2") + ") dt=" + (dt * 1000f).ToString("F1");
                }
            }
            _minUp = Mathf.Min(_minUp, car.up.y);
            _vel = v; _pos = car.position; _rot = car.rotation; _frames++;
            if (Time.time < _next) return;
            _next = Time.time + 1f;
            Debug.Log("[SHAKE] t=" + Time.time.ToString("F0") + " pos=" + car.position.ToString("F1") + " speed=" + v.magnitude.ToString("F1") + " jump=" + _jump.ToString("F3")
                + " turnDeg=" + _spin.ToString("F2") + " total=" + _sum.ToString("F1") + " vsBody=" + _lag.ToString("F2") + _detail + " minUp=" + _minUp.ToString("F2") + " camStep=" + _camJump.ToString("F2") + " camSnaps=" + _camSnaps + " seated=" + PlayerBridge.LocalDriving);
            _camJump = 0f; _camSnaps = 0; _detail = ""; _jump = _spin = _sum = _lag = 0f; _minUp = 1f;
        }
    }
}
