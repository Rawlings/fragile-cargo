using UnityEngine;

namespace FragileCargo.Core.Level
{
    /// <summary>Big Jump set piece numbers shared by the scene builder (DesertSlapstick.BigJump) and BigJumpGeometryTests, so the solo girder cannot drift from the kicker and the far deck.
    /// s = metres along the road from the site datum; heights are metres above the site datum.</summary>
    public static class BigJumpGeometry
    {
        // BIGJUMP2 (2026-12-18): the render-mesh kicker (MeshCollider) is replaced by a straight deck ramp built from ONE tilted box collider (Own_Desert_Slap_JumpDeck_01); the old kicker's curved lip and
        // body-part snags soft-locked seg 100. The deck cantilevers over the pit: the pit starts PitNearS (5 m behind the lip) so the pit floor under it is wide enough to turn a rig round and drive out.
        public const float DeckToeS = -9.5f;         // the deck's toe, flush with the road
        public const float DeckLength = 9.5f;        // horizontal run toe -> lip
        public const float DeckWidth = 5.2f;         // collider width (the rig is ~2.4 m wide)
        public const float DeckMaxGrade = 0.2f;      // tan(11.3 deg): the steepest the measured toe may make it
        public const float PitNearS = -5.0f;         // near edge of the pit: where the abutment face stands (the deck's last 5 m hang over the pit)
        public const float KickerEndS = 0f;          // the lip
        public const float KickerLipTop = 1.5f;      // top of the deck at its lip above the site datum (the builder pitches the deck so the lip meets exactly this and the toe meets the real ground)     // top of the kicker at its lip: MEASURED on the built scene (desert walk seg 100 bjprobe: 49.25 over a 47.42 datum); the nominal 2.0 left the girder 0.2 m proud of the lip and stalled the rig. The scene builder re-measures the mesh and sizes the girder from that
        public const float FarDeckNearS = 3.0f;      // far deck (Causeway_01, 7 m long) near edge; D-bigjump-3: was 6.0 (a 6 m gap, the Junker bridges < ~4.5 m, so a straight-at-it human crashed)
        public const float FarDeckLength = 7f;
        public const float FarDeckTop = 1.4f;        // 0.1 m below the lip: a flat landing, no drop
        public const float MaxGap = 4.4f;            // the Junker's belly bridges < ~4.5 m; the ravine must stay below this
        public static float Gap => FarDeckNearS - KickerEndS;
        public static float FarDeckCentreS => FarDeckNearS + 0.5f * FarDeckLength;
        public static float FarDeckFarS => FarDeckNearS + FarDeckLength;
        public static float FarDeckOriginY => FarDeckTop - 2.4f - 7f;   // Causeway_01 origin height (top 2.4 m above the origin, skirt 7 m)
        public const float GirderMaxStep = 0.15f;    // the largest step a belly may meet

        public static float GirderRun => FarDeckNearS - KickerEndS;
        public static float GirderRise => KickerLipTop - FarDeckTop;
        public static float GirderSlope => GirderRise / GirderRun;                       // metres down per metre forward
        public static float GirderLength => Mathf.Sqrt(GirderRun * GirderRun + GirderRise * GirderRise);
        public static float GirderMidS => 0.5f * (KickerEndS + FarDeckNearS);
        public static float GirderMidTop => 0.5f * (KickerLipTop + FarDeckTop);
        /// <summary>The kicker's REAL lip height depends on the terrain it was grounded on (desert walk seg 100: measured 1.83 against the nominal 2.0, so the girder stood 0.2 m proud of the lip and the rig stalled on that step).
        /// The scene builder measures the kicker mesh at its end and sizes the girder from the measurement with these overloads.</summary>
        public static float GirderRiseFor(float lipTop) => lipTop - FarDeckTop;
        public static float GirderSlopeFor(float lipTop) => GirderRiseFor(lipTop) / GirderRun;
        public static float GirderLengthFor(float lipTop) => Mathf.Sqrt(GirderRun * GirderRun + GirderRiseFor(lipTop) * GirderRiseFor(lipTop));
        public static float GirderMidTopFor(float lipTop) => 0.5f * (lipTop + FarDeckTop);
        public static float GirderTopAtFor(float lipTop, float s) => lipTop - GirderSlopeFor(lipTop) * (s - KickerEndS);

        /// <summary>Deck slope (rise over run) for a measured toe height (m above the datum) and the lip height; the nominal toe is 0.</summary>
        public static float DeckGrade(float toeY, float lipTop) => (lipTop - toeY) / DeckLength;
        /// <summary>Deck top plane height above the datum at s (toe..lip), for a measured toe height.</summary>
        public static float DeckTopAt(float toeY, float lipTop, float s) => toeY + DeckGrade(toeY, lipTop) * (s - DeckToeS);
        /// <summary>True when the measured terrain lets the deck stay a walk-pace ramp.</summary>
        public static bool DeckFits(float toeY, float lipTop) => DeckGrade(toeY, lipTop) > 0.05f && DeckGrade(toeY, lipTop) <= DeckMaxGrade;

        /// <summary>Height of the girder's top plane at s (valid between the kicker end and the far deck edge).</summary>
        public static float GirderTopAt(float s) => KickerLipTop - GirderSlope * (s - KickerEndS);
    }
}
