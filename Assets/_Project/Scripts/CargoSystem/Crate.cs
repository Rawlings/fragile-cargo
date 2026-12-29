using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>One discrete damage tick. Hosts and clients must see the same sequence (Phase 0 criterion 4).</summary>
    public readonly struct CrateDamage
    {
        public readonly float Damage;
        public readonly float Impulse;
        public readonly float IntegrityAfter;

        public CrateDamage(float damage, float impulse, float integrityAfter)
        {
            Damage = damage;
            Impulse = impulse;
            IntegrityAfter = integrityAfter;
        }
    }

    /// <summary>
    /// The fragile cargo. Tracks integrity from collision impulses and announces each damage tick through <see cref="Damaged"/>.
    /// Network-agnostic: the networking layer decides who may call <see cref="ApplyImpact"/> (the host) and replicates the result.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Crate : MonoBehaviour
    {
        [global::UnityEngine.RuntimeInitializeOnLoadMethod(global::UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LogImpacts = true;
            LogImpactMin = 40f;
        }

        public CrateConfig Config { get; private set; }
        public Rigidbody Body { get; private set; }
        public float Integrity { get; private set; }
        public bool IsBroken => Config != null && Integrity <= 0f;
        public int DamageTicks { get; private set; }

        /// <summary>Hidden prediction state of the shifting load. Reconciled by the networking layer.</summary>
        public CargoSlosh Slosh;
        public Vector3 PreviousVelocity;

        /// <summary>When false, collisions are ignored (clients that only mirror the host's integrity).</summary>
        public bool DamageEnabled = true;

        /// <summary>Tuning aid: logs every collision at or above <see cref="LogImpactMin"/> (N*s) with the other collider and position.</summary>
        public static bool LogImpacts = true;
        public static float LogImpactMin = 40f;

        public readonly EventChannel<CrateDamage> Damaged = new EventChannel<CrateDamage>();

        /// <summary>Every collision impulse (N*s) the crate feels while damage is enabled, damaging or not. For tuning thresholds.</summary>
        public readonly EventChannel<float> ImpactSeen = new EventChannel<float>();

        /// <summary>Explicit setup (also what tests call, because Awake does not run for EditMode-created objects).</summary>
        public void Configure(CrateConfig config)
        {
            Config = config;
            Body = GetComponent<Rigidbody>();
            Body.mass = config.Mass;
            Body.centerOfMass = config.CenterOfMassOffset;
            Body.interpolation = RigidbodyInterpolation.None;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.size = config.Size;
                box.sharedMaterial = new PhysicsMaterial("CrateMaterial")
                {
                    dynamicFriction = config.Friction,
                    staticFriction = config.Friction,
                    bounciness = config.Bounciness,
                    frictionCombine = PhysicsMaterialCombine.Maximum,
                    bounceCombine = PhysicsMaterialCombine.Minimum,
                };
            }
            Integrity = config.MaxIntegrity;
            DamageTicks = 0;
            Slosh = default;
            PreviousVelocity = Vector3.zero;
        }

        /// <summary>
        /// Advances the shifting load by one fixed step and applies the resulting weight-shift torque to the Rigidbody. Call once per physics tick,
        /// BEFORE the physics step, from the same place on every machine (the networked replicate method).
        /// </summary>
        public void StepLoad(float dt)
        {
            if (Config == null || Body == null) return;
            Vector3 velocity = Body.linearVelocity;
            Vector3 localAcceleration = Quaternion.Inverse(Body.rotation) * ((velocity - PreviousVelocity) / Mathf.Max(dt, 1e-5f));
            PreviousVelocity = velocity;
            Slosh.Step(new Vector2(localAcceleration.x, localAcceleration.z), dt, Config.SloshStiffness, Config.SloshDamping, Config.SloshGain, Config.SloshMaxOffset);
            ApplyLoadTorque();
        }

        // Moving Rigidbody.centerOfMass every tick makes PhysX shift the actor and the crate crept off the trailer (even for 5 cm offsets),
        // so the shifted load is modelled as a pure gravity couple instead: weight acts at the load's position, the same weight is
        // cancelled at the body's centre, net force 0, torque = offset x weight.
        private void ApplyLoadTorque()
        {
            Vector3 offsetWorld = Body.rotation * new Vector3(Slosh.Offset.x, 0f, Slosh.Offset.y);
            Vector3 weight = Physics.gravity * Body.mass;
            Vector3 centre = Body.worldCenterOfMass;
            Body.AddForceAtPosition(weight, centre + offsetWorld);
            Body.AddForceAtPosition(-weight, centre);
        }

        /// <summary>Restores the hidden load state (reconcile). The torque is re-applied by the next <see cref="StepLoad"/>.</summary>
        public void RestoreLoad(CargoSlosh slosh, Vector3 previousVelocity)
        {
            Slosh = slosh;
            PreviousVelocity = previousVelocity;
        }

        private float _immuneUntil;

        /// <summary>Host only: ignores impacts for a short while (after a teleport, the rig settling and re-seating is not the player's fault). Measured on the physics clock.</summary>
        /// <summary>Host only (campaign load): sets the stored integrity directly, without damage events.</summary>
        public void SetIntegrity(float value)
        {
            if (Config == null) return;
            Integrity = Mathf.Clamp(value, 0f, Config.MaxIntegrity);
            IntegrityReset?.Invoke(Integrity);
        }

        /// <summary>Raised when integrity is set or mirrored WITHOUT a damage event (campaign load, first host snapshot), so the HUD can follow.</summary>
        public event System.Action<float> IntegrityReset;

        public void GrantImmunity(float seconds) => _immuneUntil = Time.fixedTime + Mathf.Max(0f, seconds);

        /// <summary>Dev harness only: drop any spawn/respawn immunity so a scripted warp-and-ram is measured for real.</summary>
        public void ClearImmunity() => _immuneUntil = 0f;

        private float _scaleUntil, _damageScale = 1f;

        /// <summary>Host only: for a short while the crate takes only <paramref name="scale"/> of its collision damage (the bull bar absorbing a slow frontal bump).</summary>
        public void GrantDamageScale(float scale, float seconds)
        {
            _damageScale = Mathf.Clamp01(scale);
            _scaleUntil = Time.fixedTime + Mathf.Max(0f, seconds);
        }

        private float _braceUntil, _braceScale = 1f;

        /// <summary>Raised (host) with the integrity points a brace just saved.</summary>
        public readonly EventChannel<float> BraceSaved = new EventChannel<float>();

        /// <summary>Host only: a crew member holds the cargo; impacts in the next <paramref name="seconds"/> cost only <paramref name="scale"/> (stacks with the bull bar).</summary>
        public void GrantBrace(float scale, float seconds)
        {
            _braceScale = Mathf.Clamp01(scale);
            _braceUntil = Time.fixedTime + Mathf.Max(0f, seconds);
        }

        private float Braced(float damage)
        {
            if (Time.fixedTime >= _braceUntil || !(damage > 0f)) return damage;
            float kept = damage * _braceScale;
            BraceSaved.Raise(damage - kept);
            return kept;
        }

        /// <summary>Applies one impact. Returns the damage dealt (0 if below threshold, disabled, or already broken).</summary>
        public float ApplyImpact(float impulse)
        {
            if (!DamageEnabled || Config == null || IsBroken || Time.fixedTime < _immuneUntil) return 0f;
            float raw = CrateMath.Damage(impulse, Config.ImpulseThreshold, Config.DamagePerImpulse);
            if (Time.fixedTime < _scaleUntil) raw *= _damageScale;
            float damage = Mathf.Min(Integrity, Braced(raw));
            if (damage <= 0f) return 0f;

            Integrity -= damage;
            DamageTicks++;
            Damaged.Raise(new CrateDamage(damage, impulse, Integrity));
            return damage;
        }

        /// <summary>Host only: integrity points from a bus crash (already shaped by Core CrashRules). Honours immunity and the bull-bar scale, bypasses the package impulse threshold.</summary>
        public float ApplyCrashLoss(float loss, float impulse)
        {
            if (!DamageEnabled || Config == null || IsBroken || Time.fixedTime < _immuneUntil || !(loss > 0f)) return 0f;
            if (Time.fixedTime < _scaleUntil) loss *= _damageScale;
            float damage = Mathf.Min(Integrity, Braced(loss));
            if (damage <= 0f) return 0f;
            Integrity -= damage;
            DamageTicks++;
            Damaged.Raise(new CrateDamage(damage, impulse, Integrity));
            return damage;
        }

        /// <summary>A flat integrity penalty that is not a collision (e.g. the cost of a recovery). Same bookkeeping as an impact: one damage tick, one event.</summary>
        public float ApplyFlatDamage(float amount)
        {
            if (!DamageEnabled || Config == null || IsBroken || !(amount > 0f)) return 0f;
            float damage = Mathf.Min(Integrity, amount);
            Integrity -= damage;
            DamageTicks++;
            Damaged.Raise(new CrateDamage(damage, 0f, Integrity));
            return damage;
        }

        /// <summary>
        /// For mirroring clients: adopt the host's integrity and damage-tick count, raising one <see cref="Damaged"/> event per damage tick
        /// the host has had that we have not seen, so event counts match the host exactly even if intermediate states were lost.
        /// </summary>
        public void MirrorState(float integrity, int damageTicks)
        {
            if (Config == null) return;
            integrity = Mathf.Clamp(integrity, 0f, Config.MaxIntegrity);
            int missed = damageTicks - DamageTicks;
            if (missed < 0) return; // a stale (reordered / older-tick) snapshot: never undo damage already seen
            if (missed > 0)
            {
                float each = (Integrity - integrity) / missed;
                for (int i = 1; i <= missed; i++)
                {
                    DamageTicks++;
                    float after = i == missed ? integrity : Integrity - each;
                    Integrity = after;
                    Damaged.Raise(new CrateDamage(each, 0f, after));
                }
            }

            bool silent = missed <= 0 && !Mathf.Approximately(Integrity, integrity);
            Integrity = integrity;
            if (silent) IntegrityReset?.Invoke(integrity);
        }

        private void OnCollisionEnter(Collision collision)
        {
            float impulse = collision.impulse.magnitude;
            if (DamageEnabled) ImpactSeen.Raise(impulse);
            float dealt = ApplyImpact(impulse);
            if (LogImpacts && impulse >= LogImpactMin)
            {
                Collider other = collision.collider;
                Debug.Log(string.Format("[CRATE-HIT] t={0:F2} impulse={1:F0} dmg={2:F2} integrity={3:F1} pos={4} other={5} root={6} relV={7:F1} crateSpeed={8:F1}",
                    Time.fixedTime, impulse, dealt, Integrity, transform.position.ToString("F0"), other != null ? other.name : "?",
                    other != null ? other.transform.root.name : "?", collision.relativeVelocity.magnitude, Body != null ? Body.linearVelocity.magnitude : 0f));
            }
        }
    }
}
