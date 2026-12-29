namespace FragileCargo.Core.Build
{
    public enum AtmosphereVerdict { Match, Mismatch, Missing }

    /// <summary>Engine-free decision behind VisualSetup.AtmosphereMatchesLevel: the marker file text says which level last wrote Atmosphere.mat.
    /// Missing (null) = warn and build (fresh clone). Anything that is not the requested level after trim + case-fold, garbage and empty included, is a Mismatch (fail loud: an unreadable marker cannot prove the mat is right).</summary>
    public static class AtmosphereMarker
    {
        public static AtmosphereVerdict Judge(string markerText, string level)
        {
            if (markerText == null) return AtmosphereVerdict.Missing;
            return string.Equals(markerText.Trim(), level == null ? "" : level.Trim(), System.StringComparison.OrdinalIgnoreCase) && level != null && level.Trim().Length > 0
                ? AtmosphereVerdict.Match : AtmosphereVerdict.Mismatch;
        }
    }
}
