using UnityEngine;

namespace FragileCargo.Core
{
    /// <summary>Engine-free maths for the shove verb: one pusher's intent, and how many add up to a force on the bus.</summary>
    public struct Pusher
    {
        public Vector3 Direction;   // unit horizontal walking direction
        public float DistanceToHull; // metres from the pusher to the nearest hull point
        public Vector3 ToHull;       // unit horizontal direction from the pusher to that hull point
        public Pusher(Vector3 direction, float distanceToHull, Vector3 toHull) { Direction = direction; DistanceToHull = distanceToHull; ToHull = toHull; }
    }

    /// <summary>What a shove does to the bus for one physics step. The host replicates force and crew size; every machine feeds the same value to the vehicle.</summary>
    public struct PushAssist
    {
        public Vector3 Force;      // horizontal sum of the pushers, newtons
        public float Lift;         // upward newtons (a crew heaves as well as shoves: kerbs, ditches)
        public float TargetSpeed;  // m/s the crew can walk the bus at; the force fades out as it gets there
        public float SandRelief;   // 0..1 share of soft-sand drag the crew digs out while shoving (a bogged bus is the job)
        public float LateralGrip;  // share of tyre side grip left while shoved (parked tyres would otherwise hold any side push)
        public bool Active => Force.x * Force.x + Force.z * Force.z > 1f;
    }

    public static class PushRules
    {
        /// <summary>True when this pusher is close enough and walking at the bus.</summary>
        public static bool Counts(in Pusher p, float reach, float minFacing)
        {
            if (p.DistanceToHull > reach || p.Direction.sqrMagnitude < 0.01f) return false;
            return Vector3.Dot(p.Direction.normalized, p.ToHull.normalized) >= minFacing;
        }

        /// <summary>Walking speed the crew can give the bus: one barely shifts it, two and three clearly get it going.</summary>
        public static float TargetSpeed(int pushers, float one, float two, float three) => pushers <= 0 ? 0f : pushers == 1 ? one : pushers == 2 ? two : three;

        /// <summary>1 while well below the target speed, fading to 0 at it (no force once the bus already moves that fast along the push).</summary>
        public static float Taper(float speedAlongPush, float target) => target <= 0f ? 0f : Mathf.Clamp01((target - speedAlongPush) / (0.4f * target));

        /// <summary>Share of soft-sand softness the crew removes: each pusher digs/heaves, capped so the sand still matters.</summary>
        public static float SandRelief(int pushers, float perPusher, float max) => Mathf.Clamp(pushers * perPusher, 0f, Mathf.Clamp01(max));

        /// <summary>
        /// Bog timer: grows while the bus sits in deep sand (softness at least <paramref name="minSoft"/>) at crawl speed with the driver asking for power;
        /// drains twice as fast otherwise. Returns the new held seconds; the bus counts as bogged once it reaches the hold time.
        /// </summary>
        public static float BogTimer(float held, float softness, float speed, float throttle, float dt, float minSoft, float maxSpeed)
        {
            bool stuck = softness >= minSoft && speed <= maxSpeed && throttle > 0.3f;
            return stuck ? held + dt : Mathf.Max(0f, held - 2f * dt);
        }

        public static int Count(Pusher[] pushers, int count, float reach, float minFacing)
        {
            int n = 0;
            for (int i = 0; i < count; i++) if (Counts(pushers[i], reach, minFacing)) n++;
            return n;
        }

        /// <summary>Horizontal force on the bus: each counting pusher shoves along its walking direction; the sum is capped.</summary>
        public static Vector3 Sum(Pusher[] pushers, int count, float forcePerPusher, float maxTotal, float reach, float minFacing)
        {
            Vector3 total = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                if (Counts(pushers[i], reach, minFacing)) total += pushers[i].Direction.normalized * forcePerPusher;
            }
            total.y = 0f;
            return total.magnitude > maxTotal ? total.normalized * maxTotal : total;
        }
    }
}
