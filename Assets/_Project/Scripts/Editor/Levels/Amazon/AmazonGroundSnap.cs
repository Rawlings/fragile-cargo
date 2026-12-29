using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FragileCargo.EditorTools
{
    /// <summary>
    /// Final placement pass for hand-placed scenery (tents, huts, piles, barrels, boats, signs): seats every placed object on the terrain it was built on.
    /// Each object is a "unit" (the first node under the folder nodes that owns renderers). Its feet (the renderers whose bottom is within 0.4 m of the unit's
    /// lowest point) are sampled against the terrain heightmap: small objects on a slope are tilted to the ground plane (max 8 degrees), then lowered/raised so
    /// the lowest foot touches the lowest ground under it (no daylight under the downhill side; the uphill side embeds a little, as real objects do).
    /// Objects more than 3 m above the ground (on a deck / platform) are left alone. Gameplay-tuned Challenges and the track ribbon are skipped.
    /// </summary>
    public static class AmazonGroundSnap
    {
        private static readonly HashSet<string> Folders = new HashSet<string> { "Settlements", "BaseCamp", "Village", "Sawmill", "RiverCamp", "DecorCamps", "RiverDock" };
        private static readonly HashSet<string> Skip = new HashSet<string> { "Challenges", "TrackRibbon", "RoadSigns", "DeliveryDeck", "DockFittings", "DecorDeliveryPad", "FirePit" };

        public sealed class Stats { public int Units, Lowered, Raised, Tilted, Left; public float MaxMove; public readonly StringBuilder Log = new StringBuilder(); }

        public static Stats Run(Transform root, Terrain terrain)
        {
            var st = new Stats();
            if (terrain == null) return st;
            Visit(root, terrain, st);
            Physics.SyncTransforms();
            return st;
        }

        private static void Visit(Transform t, Terrain terrain, Stats st)
        {
            if (Skip.Contains(t.name) || t.name.StartsWith("Pad") || t.name.StartsWith("Sign ")) return;
            if (t.GetComponentInChildren<Renderer>() == null) return;
            if (t.Find("Footing") != null) return;   // audit5: hand-footed (stone piers follow the ground per leg); snapping would tilt/bury it
            if (Folders.Contains(t.name)) { foreach (Transform c in new List<Transform>(Children(t))) Visit(c, terrain, st); return; }
            if (!Measure(t, out Bounds b, out _)) return;
            // Spread-out groups (a row of crates, a laundry line) seat each child on its own ground.
            if (Mathf.Max(b.size.x, b.size.z) > 12f && t.childCount > 1)
            {
                bool anyChild = false;
                foreach (Transform c in new List<Transform>(Children(t))) if (c.GetComponentInChildren<Renderer>() != null) { anyChild = true; Visit(c, terrain, st); }
                if (anyChild) return;
            }
            Snap(t, terrain, st);
        }

        private static IEnumerable<Transform> Children(Transform t) { foreach (Transform c in t) yield return c; }

        private static bool Measure(Transform t, out Bounds b, out List<Renderer> rends)
        {
            b = default; rends = new List<Renderer>(); bool init = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
                Bounds rb = r.bounds;
                if (rb.size.sqrMagnitude < 1e-6f || (rb.center - t.position).sqrMagnitude > 90f * 90f) continue;
                rends.Add(r);
                if (!init) { b = rb; init = true; } else b.Encapsulate(rb);
            }
            return init;
        }

        private static float Ground(Terrain terr, float x, float z) => terr.SampleHeight(new Vector3(x, 0f, z)) + terr.transform.position.y;

        /// <summary>Lowest/highest/centre terrain height under the feet footprint (centre + ring + corners).</summary>
        private static void Under(Terrain terr, Bounds feet, out float hmin, out float hmax, out float hc)
        {
            hc = Ground(terr, feet.center.x, feet.center.z); hmin = hc; hmax = hc;
            float ex = Mathf.Min(feet.extents.x, 4.5f) * 0.9f, ez = Mathf.Min(feet.extents.z, 4.5f) * 0.9f;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f, k = (i & 1) == 0 ? 1f : 0.7f;
                float h = Ground(terr, feet.center.x + Mathf.Cos(a) * ex * k, feet.center.z + Mathf.Sin(a) * ez * k);
                hmin = Mathf.Min(hmin, h); hmax = Mathf.Max(hmax, h);
            }
        }

        private static Bounds Feet(Bounds all, List<Renderer> rends)
        {
            Bounds f = default; bool init = false;
            foreach (Renderer r in rends)
            {
                if (r.bounds.min.y > all.min.y + 0.4f) continue;
                if (!init) { f = r.bounds; init = true; } else f.Encapsulate(r.bounds);
            }
            return f;
        }

        private static void Snap(Transform t, Terrain terr, Stats st)
        {
            if (!Measure(t, out Bounds b, out List<Renderer> rends)) return;
            st.Units++;
            Bounds feet = Feet(b, rends);
            Under(terr, feet, out float hmin, out float hmax, out float hc);
            float gap = b.min.y - hmin;
            if (gap > 3f || gap < -3f) { st.Left++; st.Log.AppendLine("LEFT (on deck / far from ground) " + t.name + " gap " + gap.ToString("0.00") + " at " + t.position); return; }

            float relief = hmax - hmin;
            if (relief > 0.45f && Mathf.Max(feet.size.x, feet.size.z) < 14f && b.size.y < 6f)
            {
                // Least-squares plane through the footprint samples -> tilt the object to the slope (limited), turning about the feet centre.
                Vector3 n = GroundNormal(terr, feet);
                float ang = Vector3.Angle(Vector3.up, n);
                if (ang > 1.5f)
                {
                    Vector3 target = Vector3.Slerp(Vector3.up, n, Mathf.Min(1f, 8f / ang));
                    Vector3 pivot = new Vector3(feet.center.x, b.min.y, feet.center.z);
                    t.RotateAround(pivot, Vector3.Cross(Vector3.up, target).normalized, Vector3.Angle(Vector3.up, target));
                    st.Tilted++;
                    Measure(t, out b, out rends);
                    feet = Feet(b, rends);
                    Under(terr, feet, out hmin, out hmax, out hc);
                    gap = b.min.y - hmin;
                }
            }

            relief = hmax - hmin;
            float move = 0f;
            float rest = Mathf.Min(relief * 0.2f, 0.3f);                 // leave a sliver on the downhill side rather than burying the uphill side
            if (gap > rest + 0.05f) move = -(gap - rest);                  // hovering: sit the lowest foot just above the lowest ground
            else if (-gap > relief * 0.5f + 0.35f) move = -gap - 0.05f - relief * 0.25f;   // buried deeper than the slope explains: lift
            if (Mathf.Abs(move) < 0.01f) return;
            move = Mathf.Clamp(move, -1.5f, 1.5f);
            t.position += Vector3.up * move;
            if (move < 0f) st.Lowered++; else st.Raised++;
            st.MaxMove = Mathf.Max(st.MaxMove, Mathf.Abs(move));
            st.Log.AppendLine("snap " + t.name + " by " + move.ToString("0.00") + " (relief " + relief.ToString("0.00") + ") at " + t.position);
        }

        private static Vector3 GroundNormal(Terrain terr, Bounds feet)
        {
            float ex = Mathf.Min(feet.extents.x, 4.5f), ez = Mathf.Min(feet.extents.z, 4.5f);
            float hx = Ground(terr, feet.center.x + ex, feet.center.z) - Ground(terr, feet.center.x - ex, feet.center.z);
            float hz = Ground(terr, feet.center.x, feet.center.z + ez) - Ground(terr, feet.center.x, feet.center.z - ez);
            return new Vector3(-hx / (2f * ex), 1f, -hz / (2f * ez)).normalized;
        }
    }
}
