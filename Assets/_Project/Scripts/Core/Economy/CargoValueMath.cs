using System;

namespace FragileCargo.Core.Economy
{
    /// <summary>Pure cargo value model: value = base value x remaining integrity fraction (optionally curved). A trashed cargo is worth 0 but the run goes on.</summary>
    public static class CargoValueMath
    {
        /// <param name="baseValue">Value of the undamaged cargo.</param>
        /// <param name="exponent">1 = linear; above 1 punishes early damage less and late damage more, below 1 the opposite.</param>
        public static int Value(float baseValue, float integrity, float maxIntegrity, float exponent = 1f)
        {
            if (!(baseValue > 0f) || !(maxIntegrity > 0f) || float.IsNaN(integrity)) return 0;
            float fraction = Math.Max(0f, Math.Min(1f, integrity / maxIntegrity));
            if (exponent <= 0f) exponent = 1f;
            return (int)Math.Round(baseValue * (float)Math.Pow(fraction, exponent));
        }
    
        /// <summary>Dollars one package is worth on the trailer (the first one lifts the cargo from $0 to $100).</summary>
        public const int PerPackage = 100;

        /// <summary>Dollars lost per point of crate integrity damage: a hard crash (25 damage) costs about $4, a scrape (1-2) rounds to nothing.</summary>
        public const float DollarsPerDamage = 0.15f;

        /// <summary>Cargo value on the HUD and in the payout: $100 per package aboard minus a small, capped damage cost. 0 with nothing loaded.</summary>
        public static int Cargo(int packagesAboard, float integrity, float maxIntegrity)
        {
            if (packagesAboard <= 0) return 0;
            float damage = maxIntegrity > 0f && !float.IsNaN(integrity) ? Math.Max(0f, Math.Min(maxIntegrity, maxIntegrity - integrity)) : 0f;
            int lost = (int)Math.Round(damage * DollarsPerDamage);
            return Math.Max(0, packagesAboard * PerPackage - lost);
        }

        /// <summary>"+$100" / "-$4" for the value-change text; empty for 0.</summary>
        public static string FormatChange(int change)
        {
            return change > 0 ? "+$" + change : change < 0 ? "-$" + (-change) : string.Empty;
        }
    }
}
