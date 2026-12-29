using FragileCargo.CargoSystem;
using FragileCargo.Core;
using FragileCargo.Core.Economy;
using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Bridges the local player's crate (Networking facade) onto the UI's FishNet-free channel, announcing the current value immediately.</summary>
    public sealed class CargoHudBinder : MonoBehaviour
    {
        private Crate _crate;
        private int _lastValue = -1;
        private float _strainSent;

        private int _packages;

        private void OnEnable()
        {
            NetworkEvents.LocalCrateStarted += Bind;
            PackageEvents.Changed.Subscribe(OnPackages);
        }

        private void OnDisable()
        {
            NetworkEvents.LocalCrateStarted -= Bind;
            PackageEvents.Changed.Unsubscribe(OnPackages);
            Unbind();
        }

        // Packages on the trailer come from the host's broadcast (the host is its own client), crate integrity is the host's too (Crate.MirrorState on clients): every peer derives the same value.
        private void OnPackages(PackageProgress progress)
        {
            _packages = progress.Count;
            if (_crate != null) Announce(_crate.Integrity, 0f);
        }

        public void Bind(Crate crate)
        {
            Unbind();
            _crate = crate;
            _lastValue = -1;
            _crate.Damaged.Subscribe(OnDamaged);
            _crate.IntegrityReset += OnReset;
            Announce(_crate.Integrity, 0f);
        }

        private void Unbind()
        {
            if (_crate != null) { _crate.Damaged.Unsubscribe(OnDamaged); _crate.IntegrityReset -= OnReset; }
            _crate = null;
        }

        private void FixedUpdate()
        {
            if (_crate == null || _crate.Body == null) return;
            DamageFeedbackConfig cfg = DamageFeedbackConfig.Active;
            float dt = Time.fixedDeltaTime;
            float vy = _crate.Body.linearVelocity.y;
            float accel = Mathf.Abs(vy - _prevVy) / dt;
            _prevVy = vy;
            float tilt = Vector3.Angle(_crate.transform.up, Vector3.up);
            float strain = DamageFeedbackConfig.Strain(tilt, accel, cfg);
            if (Mathf.Abs(strain - _strainSent) < 0.05f && !(strain == 0f && _strainSent != 0f)) return;
            _strainSent = strain;
            CargoEvents.CargoStrain.Raise(strain);
        }

        private float _prevVy;

        private void OnReset(float integrity) => Announce(integrity, 0f);

        private void OnDamaged(CrateDamage d)
        {
            Announce(d.IntegrityAfter, d.Damage);
        }

        private void Announce(float integrity, float damage)
        {
            CrateConfig c = _crate.Config;
            int value = CargoValueMath.Cargo(_packages, integrity, c.MaxIntegrity);
            int change = _lastValue >= 0 ? value - _lastValue : 0;
            _lastValue = value;
            CargoEvents.LocalCrateIntegrity.Raise(new CargoIntegrity(integrity, c.MaxIntegrity, damage, value, PickupTuning.Total * CargoValueMath.PerPackage, Mathf.Max(0, -change), change));
        }
    }
}
