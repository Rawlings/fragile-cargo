using System;
using System.Collections.Generic;
using FragileCargo.Core.Level;
using UnityEngine;

namespace FragileCargo.FieldBuilding
{
    /// <summary>One parapet block. Kinematic until burst; debris falls under physics for <see cref="ParapetField.DebrisSeconds"/> then is destroyed.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ParapetBlock : MonoBehaviour
    {
        public int Lap;
        private int _index = -1;
        private Rigidbody _rb;
        private bool _burst;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _index = ParapetField.Register(this);
        }

        private void OnDestroy() => ParapetField.Unregister(this);

        private void OnCollisionEnter(Collision c) => Hit(c);

        // A rig grazing along the wall at speed never gets a hard first touch; a sustained contact at burst speed bursts it too, so the wall can never hold a fast rig against it.
        private void OnCollisionStay(Collision c) => Hit(c);

        private void Hit(Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (_burst || !ParapetField.Authoritative) return;
            if (!ParapetField.Bursts(speed)) return;
            Vector3 dir = c.relativeVelocity.sqrMagnitude > 0.01f ? -c.relativeVelocity.normalized : Vector3.forward;
            ParapetField.Request(_index, dir, speed);
        }

        private void DropColliders()
        {
            foreach (Collider col in GetComponentsInChildren<Collider>()) col.enabled = false;
        }

        public void Burst(Vector3 dir, float speed)
        {
            if (_burst) return;
            _burst = true;
            _rb.isKinematic = false;
            _rb.mass = 60f;
            _rb.AddForce((dir.normalized * 0.6f + Vector3.up * 0.4f) * Mathf.Min(speed, 20f) * 0.5f, ForceMode.VelocityChange);
            var rng = new System.Random(_index * 7919 + 13); // deterministic tumble
            _rb.AddTorque(new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 6f, ForceMode.VelocityChange);
            Dust.Puff(transform.position);
            Invoke(nameof(DropColliders), ParapetField.DebrisColliderSeconds); // debris must not trap wheels in the gap
            Destroy(gameObject, ParapetField.DebrisSeconds);
        }
    }

    /// <summary>One small tan dust puff (code-built, no assets).</summary>
}
