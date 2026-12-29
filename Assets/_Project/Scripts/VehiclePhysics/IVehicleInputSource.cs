namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// Anything that can produce driver input for one simulation step (keyboard, gamepad, bot, replay).
    /// Lets the networking layer pull input at tick time without knowing about Unity's Input System.
    /// </summary>
    public interface IVehicleInputSource
    {
        /// <param name="forwardSpeed">Current signed forward speed, used for brake-vs-reverse mapping.</param>
        /// <param name="deltaTime">Seconds this sample represents (the tick delta).</param>
        VehicleInput Sample(float forwardSpeed, float deltaTime);
    }
}
