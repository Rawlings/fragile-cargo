using FragileCargo.Core;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Camera jolt scaled to how much integrity the crate just lost (<see cref="CargoEvents.LocalCrateIntegrity"/>). Self-installing; runs after the camera rigs like <see cref="RagdollCameraShake"/>.</summary>
    [DefaultExecutionOrder(501)]
    public sealed class CargoHitCameraShake : MonoBehaviour
    {
        private float _amount, _seed;
        private Camera _camera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Application.isBatchMode && !Application.isPlaying) return;
            var go = new GameObject("CargoHitCameraShake");
            DontDestroyOnLoad(go);
            go.AddComponent<CargoHitCameraShake>();
        }

        private void OnEnable() { CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity); PyramidEvents.LocalLanding.Subscribe(OnLanding); }
        private void OnDisable() { CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity); PyramidEvents.LocalLanding.Unsubscribe(OnLanding); }

        private void OnLanding(float strength) => _amount = Mathf.Max(_amount, Mathf.Lerp(0.3f, 0.75f, strength)); // small jolt

        private void OnIntegrity(CargoIntegrity v)
        {
            if (v.Damage <= 0f) return;
            DamageFeedbackConfig c = DamageFeedbackConfig.Active;
            _amount = Mathf.Max(_amount, Mathf.Lerp(c.MinShake, 1f, Mathf.Clamp01(v.Damage / c.DamageForMaxEffect)));
        }

        private void LateUpdate()
        {
            if (_amount < 0.005f) { _amount = 0f; return; }
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;
            DamageFeedbackConfig c = DamageFeedbackConfig.Active;
            _seed += Time.unscaledDeltaTime * 50f;
            float a = _amount * _amount;
            Vector3 jolt = new Vector3(Mathf.PerlinNoise(_seed, 1.3f) - 0.5f, Mathf.PerlinNoise(2.7f, _seed) - 0.5f, 0f) * (2f * c.ShakeMaxOffset * a);
            float roll = (Mathf.PerlinNoise(_seed, 8.1f) - 0.5f) * 2f * c.ShakeMaxRollDegrees * a;
            Transform t = _camera.transform;
            t.position += t.TransformDirection(jolt);
            t.rotation *= Quaternion.Euler(0f, 0f, roll);
            _amount *= Mathf.Exp(-c.ShakeDecayPerSecond * Time.unscaledDeltaTime);
        }
    }
}
