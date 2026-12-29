using System;
using System.Collections.Generic;
using UnityEngine;

namespace FragileCargo.Core.Build
{
    /// <summary>Tuning of one buildable. Units: metres, newtons, seconds. Hit points are abstract "damage units" (see <see cref="BuildMath"/>).</summary>
    [Serializable]
    public sealed class BuildPieceDef
    {
        public BuildKind Kind;
        public string Name;
        [TextArea] public string Blurb;
        public BuildCost[] Cost;

        [Header("Strength")]
        [Min(1f)] public float Hp = 100f;
        [Tooltip("Weight (N) the deck carries before it starts taking damage. A 1200 kg car is ~11.8 kN at rest.")]
        [Min(100f)] public float LoadLimit = 30000f;
        [Tooltip("Damage per second while overloaded, as a multiple of Hp per second at twice the limit.")]
        [Min(0f)] public float OverloadDamagePerSecond = 40f;
        [Tooltip("Damage per newton-second of impact impulse above the free threshold (a bump, a crash, a falling crate).")]
        [Min(0f)] public float ImpactDamagePerNs = 0.004f;
        [Min(0f)] public float ImpactFreeNs = 6000f;

        [Header("Shape")]
        [Tooltip("Bridges: the widest gap (m) it spans, bank edge to bank edge. Others: the piece length (m).")]
        [Min(1f)] public float MaxSpan = 8f;
        [Min(0f)] public float MinSpan = 1.5f;
        [Tooltip("Bridges: how far each end rests on the bank (m).")]
        [Min(0.2f)] public float Bearing = 1.0f;
        [Min(0.5f)] public float Width = 2.8f;
        [Tooltip("Ramps: ramp angles (deg) the V key cycles through.")]
        public float[] VariantAngles = new float[0];
        [Tooltip("Cost multiplier applies to bridges: counts are for a bridge this long (m) and scale with the real length.")]
        [Min(1f)] public float CostReferenceLength = 6f;

        [Tooltip("Hand-placed pieces: board thickness (m).")] public float FreeThickness = 0.07f;

        public int VariantCount => VariantAngles != null && VariantAngles.Length > 0 ? VariantAngles.Length : 1;
    }

    /// <summary>All build tunables (ScriptableObjects/Build/BuildConfig.asset, created by AmazonBuildSetup). <see cref="Defaults"/> is the same data for tests.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Build Config", fileName = "BuildConfig")]
    public sealed class BuildConfig : ScriptableObject
    {
        /// <summary>Bump when <see cref="Defaults"/> changes so the setup refreshes an existing asset.</summary>
        public const int DataVersion = 6;   // 6: Plank Bridge Width 2.4 -> 2.8 (bus 2.2 m + 0.4 margin, BuildFitsBusTests)
        public int Version;
        public BuildPieceDef[] Pieces = Array.Empty<BuildPieceDef>();
        [Tooltip("The level's own suspension bridge at the gorge (not buildable, not in the menu).")]
        public BuildPieceDef Gorge;

        [Header("Hand placement (planks, logs: carried and put down by the player, no solver)")]
        public FreePieceDef[] FreePieces = FreePieceDef.Defaults();
        [Tooltip("How far (m) from the player the host accepts a put-down.")]
        public float FreeReach = 20f;
        [Tooltip("How far (m) the crosshair ray reaches for the ghost; beyond FreeReach the ghost goes red (\"too far\").")]
        public float FreeAimRange = 30f;
        [Tooltip("Free rotate (hold middle mouse / Alt): degrees per mouse pixel.")]
        public float FreeMouseRotate = 0.35f;
        [Tooltip("Q / E held: seconds before the yaw step repeats, then repeats per second.")]
        public float TurnRepeatDelay = 0.35f;
        public float TurnRepeatRate = 8f;
        public float FreeCarryMin = 1.2f;
        public float FreeCarryMax = 7f;
        [Tooltip("Rotation speed (deg/s) while a rotate key is held.")]
        public float FreeRotateSpeed = 90f;

        [Header("Tow line (applied inside the predicted vehicle step)")]
        [Tooltip("Rope length (m) before the tow line pulls.")]
        public float TowSlack = 2.5f;
        [Tooltip("Pull (N) per metre beyond the slack.")]
        public float TowStiffness = 2200f;
        [Tooltip("Maximum pull (N) a tow line can put on the bus.")]
        public float TowMaxForce = 14000f;

        [Header("Rules")]
        [Tooltip("The player must be this close (m) to the placement point.")]
        public float PlaceReach = 14f;
        [Range(0f, 1f)] public float RefundFraction = 0.5f;
        public float PlaceCooldown = 0.35f;
        public float DeconstructHoldSeconds = 0.8f;
        public float DeconstructReach = 5f;
        [Tooltip("Cap on live player-built pieces (the oldest goes first).")]
        public int MaxPieces = 40;
        [Tooltip("Loose planks of a collapsed build vanish after this long (s).")]
        public float DebrisSeconds = 12f;
        [Tooltip("Largest height difference (m) across a ramp / stairs footprint on the ground.")]
        public float MaxFootprintRelief = 1.2f;

        public BuildPieceDef Get(BuildKind kind)
        {
            if (FreePieceDef.IsFree(kind)) { FreePieceDef f = Free(kind); return f != null ? (_freeDefs ?? (_freeDefs = new Dictionary<BuildKind, BuildPieceDef>())).TryGetValue(kind, out BuildPieceDef d) ? d : (_freeDefs[kind] = f.AsPieceDef()) : null; }
            if (kind == BuildKind.GorgeBridge) return Gorge != null && Gorge.Hp > 0f ? Gorge : GorgeDefault();
            for (int i = 0; i < Pieces.Length; i++) if (Pieces[i].Kind == kind) return Pieces[i];
            return null;
        }

        private Dictionary<BuildKind, BuildPieceDef> _freeDefs;
        private FreePieceDef[] _defaultFrees;

        /// <summary>The hand-placed pieces in hotbar order (asset values win, missing ones come from the code defaults).</summary>
        public IEnumerable<FreePieceDef> HotbarPieces()
        {
            foreach (FreePieceDef d in FreePieceDef.Defaults()) yield return Free(d.Kind);
        }

        public FreePieceDef Free(BuildKind kind)
        {
            FreePieceDef[] all = FreePieces != null && FreePieces.Length > 0 ? FreePieces : (FreePieces = FreePieceDef.Defaults());
            for (int i = 0; i < all.Length; i++) if (all[i].Kind == kind) return all[i];
            _defaultFrees = _defaultFrees ?? FreePieceDef.Defaults(); // an older asset knows fewer pieces: the code defaults fill in
            for (int i = 0; i < _defaultFrees.Length; i++) if (_defaultFrees[i].Kind == kind) return _defaultFrees[i];
            return null;
        }

        public static bool IsBridge(BuildKind kind) => kind == BuildKind.PlankBridge || kind == BuildKind.LogBridge || kind == BuildKind.GorgeBridge;

        /// <summary>What a piece costs. Bridges scale with their length (half to one and a half times the reference cost).</summary>
        public void CostFor(BuildKind kind, float length, List<BuildCost> into)
        {
            into.Clear();
            BuildPieceDef def = Get(kind);
            if (def == null || def.Cost == null) return;
            float scale = IsBridge(kind) ? Mathf.Clamp(length / def.CostReferenceLength, 0.5f, 1.5f) : 1f;
            foreach (BuildCost c in def.Cost) into.Add(new BuildCost(c.ItemId, Mathf.Max(1, Mathf.CeilToInt(c.Count * scale - 0.001f))));
        }

        public static BuildPieceDef[] Defaults() => new[]
        {
            new BuildPieceDef
            {
                Kind = BuildKind.PlankBridge, Name = "Plank Bridge", Blurb = "Boards across a gap, lashed with rope. Wobbles. Do not park a tractor on it.",
                Cost = new[] { new BuildCost(BuildItems.Plank, 8), new BuildCost(BuildItems.Rope, 2), new BuildCost(BuildItems.NailsBolts, 2) },
                Hp = 100f, LoadLimit = 26000f, OverloadDamagePerSecond = 45f, MaxSpan = 8f, MinSpan = 1.5f, Bearing = 1.0f, Width = 2.8f, CostReferenceLength = 8f,
            },
            new BuildPieceDef
            {
                Kind = BuildKind.LogBridge, Name = "Log Bridge", Blurb = "Fat logs lashed together. Spans the gorge (the longer, the weaker). Sways when loaded.",
                Cost = new[] { new BuildCost(BuildItems.Log, 6), new BuildCost(BuildItems.Rope, 3), new BuildCost(BuildItems.NailsBolts, 2) },
                Hp = 200f, LoadLimit = 70000f, OverloadDamagePerSecond = 60f, ImpactDamagePerNs = 0.012f, MaxSpan = 30f, MinSpan = 1.5f, Bearing = 1.2f, Width = 3.2f, CostReferenceLength = 10f, ImpactFreeNs = 12000f,
            },
            new BuildPieceDef
            {
                Kind = BuildKind.Ramp, Name = "Jump Ramp", Blurb = "A wooden ramp. V changes the angle. Mind the landing.",
                Cost = new[] { new BuildCost(BuildItems.Plank, 6), new BuildCost(BuildItems.Log, 2), new BuildCost(BuildItems.NailsBolts, 2) },
                Hp = 160f, LoadLimit = 60000f, MaxSpan = 5.5f, Width = 2.8f, VariantAngles = new[] { 12f, 20f, 28f }, ImpactFreeNs = 14000f,
            },
            new BuildPieceDef
            {
                Kind = BuildKind.BigJump, Name = "Big Jump", Blurb = "A long ramp with a tyre-padded crest. Launch it.",
                Cost = new[] { new BuildCost(BuildItems.Plank, 6), new BuildCost(BuildItems.Log, 4), new BuildCost(BuildItems.Tyre, 4), new BuildCost(BuildItems.NailsBolts, 3) },
                Hp = 220f, LoadLimit = 70000f, MaxSpan = 7f, Width = 3.2f, ImpactFreeNs = 16000f,
            },
            new BuildPieceDef
            {
                Kind = BuildKind.Stairs, Name = "Scaffold Stairs", Blurb = "Climb onto the trailer, the roof, or that ledge you should not be on.",
                Cost = new[] { new BuildCost(BuildItems.Plank, 6), new BuildCost(BuildItems.Log, 3), new BuildCost(BuildItems.NailsBolts, 2) },
                Hp = 140f, LoadLimit = 40000f, MaxSpan = 4.2f, Width = 1.6f,
            },
            new BuildPieceDef
            {
                Kind = BuildKind.BarrelStack, Name = "Barrel Stack", Blurb = "A pyramid of barrels. A platform until someone sneezes.",
                Cost = new[] { new BuildCost(BuildItems.Barrel, 6), new BuildCost(BuildItems.Rope, 1) },
                Hp = 60f, LoadLimit = 12000f, OverloadDamagePerSecond = 30f, ImpactDamagePerNs = 0.01f, ImpactFreeNs = 2500f, MaxSpan = 2.2f, Width = 2.2f,
            },
            new BuildPieceDef
            {
                Kind = BuildKind.Seesaw, Name = "Seesaw", Blurb = "A plank on a barrel. Drive on one end and see what happens.",
                Cost = new[] { new BuildCost(BuildItems.LongPlank, 1), new BuildCost(BuildItems.Barrel, 1), new BuildCost(BuildItems.NailsBolts, 1) },
                Hp = 120f, LoadLimit = 40000f, MaxSpan = 5f, Width = 1.8f,
            },
        };

        /// <summary>The intact suspension bridge: narrow and creaky. Sways under the rig, snaps when overloaded or hit hard.</summary>
        public static BuildPieceDef GorgeDefault() => new BuildPieceDef
        {
            Kind = BuildKind.GorgeBridge, Name = "Old Suspension Bridge", Blurb = "Rope and rot. Creaks. Do not stop in the middle.",
            Hp = 150f, LoadLimit = 34000f, OverloadDamagePerSecond = 70f, ImpactDamagePerNs = 0.006f, ImpactFreeNs = 14000f,
            MaxSpan = 32f, MinSpan = 1.5f, Bearing = 1f, Width = 5.5f, CostReferenceLength = 32f,
        };

        public static BuildConfig CreateDefault()
        {
            var config = CreateInstance<BuildConfig>();
            config.Pieces = Defaults();
            config.Gorge = GorgeDefault();
            config.Version = DataVersion;
            return config;
        }
    }
}
