namespace FragileCargo.Core
{
    /// <summary>
    /// Implemented by scenery that cares how much weight rests on it (planks, bridges). Wheels report the normal force they push into the
    /// surface each physics step; the implementer accumulates it and decides what to do at the end of the step.
    /// </summary>
    public interface ISupportLoad
    {
        void AddSupportLoad(float newtons);
    }
}
