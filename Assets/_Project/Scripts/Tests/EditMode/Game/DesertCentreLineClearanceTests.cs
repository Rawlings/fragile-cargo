using System.Collections.Generic;
using FragileCargo.Core.Level;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FragileCargo.Game.Tests
{
    /// <summary>
    /// GATEFIX: the centre line of the drivable desert route is clear. Every 2 m along the route a 5 m wide box (+-2.5 m of the centre), from 0.35 m to 2.6 m above the ground,
    /// must overlap no non-terrain solid collider. Exceptions are named below (devices that are meant to be driven over / pushed through, or are authored build-to-cross beats).
    /// Reads the built Game_Desert scene; ignored when it has not been built.
    /// </summary>
    public class DesertCentreLineClearanceTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Game_Desert.unity";
        private const float HalfWidth = 2.5f, Lo = 0.2f, Hi = 2.6f, Step = 2f;

        /// <summary>Intended exceptions (substring match on the collider's name or any parent's): the build-to-cross beats.</summary>
        private static readonly string[] Allowed = { "Plank", "Anchor", "Bridge", "Ramp", "Barge", "Checkpoint", "Delivery", "Sensor", "Trigger", "Loot", "Stack", "Deck",
            // exceptions that existed before GATEFIX (authored slapstick / challenge / canyon / pyramid pieces on the road); every NEW entry here needs a reason in DECISIONS
            "DesertPyramid", "Ruin_Gate", "SaltGate", "NearCauseway", "Kicker", "Wreck_Bus", "RiverKickerBerm", "PierCollider", "SeeSaw", "SwingPivot", "GapPost", "Slab", "FallenBlock", "ChasmLipRock", "Canyon_Boulder", "Canyon_Arch", "LedgePierRock", "LedgeLipCollider", "PadRock" };

        internal static List<string> Probe()
        {
            var bad = new List<string>();
            Physics.SyncTransforms();
            Terrain t = Terrain.activeTerrain;
            float[] arc = DesertLayout.TrackArc; Vector2[] tr = DesertLayout.Track;
            float next = 0f;
            for (int i = 1; i < arc.Length - 1; i++)
            {
                if (arc[i] < next) continue;
                next = arc[i] + Step;
                Vector2 p = tr[i], d = (tr[i + 1] - tr[i - 1]).normalized;
                float g = t != null ? t.SampleHeight(new Vector3(p.x, 0f, p.y)) + t.transform.position.y : DesertLayout.TrackElev[i];
                Vector3 c = new Vector3(p.x, g + (Lo + Hi) * 0.5f, p.y);
                foreach (Collider col in Physics.OverlapBox(c, new Vector3(HalfWidth, (Hi - Lo) * 0.5f, Step * 0.5f), Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)), ~0, QueryTriggerInteraction.Ignore))
                {
                    if (col is TerrainCollider || col.isTrigger) continue;
                    bool ok = false;
                    for (Transform a = col.transform; a != null && !ok; a = a.parent) foreach (string w in Allowed) if (a.name.Contains(w)) { ok = true; break; }
                    if (!ok) bad.Add("s=" + arc[i].ToString("F0") + " " + col.name + " (" + (col.transform.parent != null ? col.transform.parent.name : "-") + ")" + (col is MeshCollider ? " MESH" : ""));
                }
            }

            return bad;
        }

        [Test]
        public void NoSolidColliderOnTheRouteCentreLine()
        {
            if (!System.IO.File.Exists(ScenePath)) Assert.Ignore("Game_Desert.unity not built");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            List<string> bad = Probe();
            TestContext.WriteLine("centre-line hits: " + bad.Count + "\n" + string.Join("\n", bad));
            Assert.That(bad, Is.Empty, "solid colliders within +-" + HalfWidth + " m of the route centre line (0.35-2.6 m above ground):\n" + string.Join("\n", bad));
        }
    }
}
