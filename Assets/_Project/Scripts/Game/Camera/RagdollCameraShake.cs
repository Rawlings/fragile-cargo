using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// The "boing": a short, cheap camera jolt when a player nearby goes limp (<see cref="RagdollEvents.Boing"/>). Self-installing; runs after the camera rigs
    /// (which set the camera pose absolutely each frame) and nudges the pose a little, decaying fast. Strength falls off with distance to the camera.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class RagdollCameraShake : MonoBehaviour
    {
        private const float Decay = 5f, MaxOffset = 0.18f, MaxRoll = 2.5f;
        private float _amount;
        private float _seed;
        private Camera _camera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Application.isBatchMode && !Application.isPlaying) return;
            var go = new GameObject("RagdollCameraShake");
            DontDestroyOnLoad(go);
            go.AddComponent<RagdollCameraShake>();
        }

        private void OnEnable() => RagdollEvents.Boing.Subscribe(OnBoing);
        private void OnDisable() => RagdollEvents.Boing.Unsubscribe(OnBoing);

        private void OnBoing(RagdollBoing boing)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            float d = Vector3.Distance(_camera.transform.position, boing.Position);
            _amount = Mathf.Min(1f, _amount + boing.Strength / (1f + d / 8f));
        }

        private void LateUpdate()
        {
            if (_amount < 0.005f) { _amount = 0f; return; }
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            _seed += Time.unscaledDeltaTime * 45f;
            float a = _amount * _amount;
            Vector3 jolt = new Vector3(Mathf.PerlinNoise(_seed, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, _seed) - 0.5f, 0f) * (2f * MaxOffset * a);
            float roll = (Mathf.PerlinNoise(_seed, 5.1f) - 0.5f) * 2f * MaxRoll * a;
            Transform t = _camera.transform;
            t.position += t.TransformDirection(jolt);
            t.rotation *= Quaternion.Euler(0f, 0f, roll);
            _amount *= Mathf.Exp(-Decay * Time.unscaledDeltaTime);
        }
    }
}
