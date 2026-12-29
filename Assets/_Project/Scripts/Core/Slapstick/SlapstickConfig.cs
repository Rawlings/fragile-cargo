using UnityEngine;

namespace FragileCargo.Core.Slapstick
{
    /// <summary>Tunables for the multiplayer slapstick kit (bounce tarp, plank flinger, winch drawbridge, millstone trap, big jump). One asset: ScriptableObjects/Level/SlapstickConfig.asset.</summary>
    [CreateAssetMenu(menuName = "Fragile Cargo/Slapstick Config", fileName = "SlapstickConfig")]
    public sealed class SlapstickConfig : ScriptableObject
    {
        [Header("Bounce tarp")]
        [Tooltip("Upward launch speed (m/s) for anything that lands on the tarp, before the landing-speed bonus.")] public float TarpKick = 9.5f;
        [Tooltip("Share of the landing speed added to the kick.")] public float TarpRestitution = 0.55f;
        public float TarpMaxUp = 15f;
        [Tooltip("Seconds before the same body can be flung again.")] public float TarpCooldown = 0.8f;
        [Tooltip("Lightest thing the tarp reacts to (kg): keeps sand-grain props from pinging.")] public float TarpMinMass = 8f;

        [Header("Plank flinger (seesaw catapult)")]
        public float FlingerSlamMass = 90f;
        public float FlingerSlamSpeed = 1.6f;
        [Tooltip("Launch speed per unit of (slam momentum / payload mass), m/s.")] public float FlingerGain = 1.1f;
        [Tooltip("Narrow on purpose: the wall-top plate is a fixed distance away (SlapGateGeometry), so every real slam must land the rider on it.")] public float FlingerMinLaunch = 12.5f, FlingerMaxLaunch = 13f;
        [Tooltip("Launch elevation from horizontal, degrees (toward the flinger's forward).")] public float FlingerAngle = 62f;
        public float FlingerCooldown = 2.2f;
        public float FlingerMaxTilt = 24f, FlingerTiltSpeed = 40f;

        [Header("Winch drawbridge")]
        [Tooltip("Progress per second while a rider cranks.")] public float WinchCrankRate = 0.14f;
        [Tooltip("Progress per second the counterweight hauls the deck back up while nobody cranks and nothing stands on it.")] public float WinchUnwindRate = 0.07f;
        [Tooltip("Progress at which the pawl clicks and holds the deck down.")] public float WinchLockAt = 0.97f;
        [Tooltip("Seconds the pawl holds before the counterweight slips: the driver must be across by then.")] public float WinchLockSeconds = 24f;
        [Tooltip("Progress per second the deck swings back up when the pawl slips (the funny one).")] public float WinchSnapRate = 0.9f;
        public float WinchReach = 2.6f;
        [Tooltip("Crash-ledger scale for contacts with the drawbridge deck (a kinematic wall while it is raised or rising): nosing into it at walking pace must not cost the crate (no loss at <= 2.5 m/s).")] public float DrawbridgeCrashScale = 0.25f;
        [Tooltip("SOLO FALLBACK: seconds a rig must wait in front of the raised deck before the counterweight lets it down by itself (nobody cranking).")] public float WinchAutoSeconds = 25f;

        [Header("Millstone trap")]
        public float PlateMinMass = 40f;
        public float PlateRearmSeconds = 25f;
        public float StoneMass = 2600f;
        public float StoneRadius = 1.15f;
        public float GateOpenSeconds = 0.6f;

        [Header("See-saw plank bridge (lane SLAP3)")]
        [Tooltip("Plank tilt at full load, degrees (positive = far end down). Rest is the negative: near end down, a ramp up.")] public float SeeSawMaxTilt = 10f;
        [Tooltip("Tilt speed, deg/s: a rig crossing the pivot lurches the plank over in about 0.7 s.")] public float SeeSawRate = 28f;
        [Tooltip("Counterweight torque (kg*m) on the near arm. Level when the load torque equals it: a ~2.2 t rig tips it once its centre is ~1.1 m past the pivot.")] public float SeeSawBias = 2500f;
        [Tooltip("Torque (kg*m) from level to full tilt.")] public float SeeSawStiffness = 2500f;
        [Tooltip("What a rider on foot counts for on the plank (kg): comic, far more than 75 so three riders really are a counterweight.")] public float SeeSawRiderWeight = 350f;
        [Tooltip("Lightest dynamic body that loads the plank (kg).")] public float SeeSawMinMass = 30f;
        [Tooltip("Tilt speed (deg/s) above which a rider on the rising end is bucked off.")] public float SeeSawBuckRate = 14f;

        [Header("Swinging log gate (lane SLAP3)")]
        [Tooltip("Swing angular speed, rad/s (period 2pi/omega).")] public float SwingOmega = 0.95f;
        [Tooltip("Swing amplitude, degrees from hanging straight.")] public float SwingAmp = 60f;
        [Tooltip("Rope length (m) from the beam to the log's centre line.")] public float SwingRope = 9f;
        [Tooltip("Seconds the log stays hoisted out of the way after a rider stamps the pin plate (or the rig timed out).")] public float SwingParkSeconds = 16f;
        [Tooltip("SOLO FALLBACK: seconds a rig waits before the road gang hoists the log by itself. Timing the swing is the fast solo way.")] public float SwingAutoSeconds = 20f;
        [Tooltip("Log speed (m/s) above which it knocks a rider flying.")] public float SwingHitSpeed = 1.5f;
        [Tooltip("Crash-ledger scale for the log's contact impulse: the log is a kinematic wall (infinite mass), so a raw 3.6 m/s clip read 31000 N s = the 30 % per-hit cap. At 0.2 a clip costs ~6 %, a full-speed 9 m/s hit ~25 %.")] public float SwingCrashScale = 0.2f;

        [Header("Solo fallback (a team of one, or whose helper left, is never soft-locked)")]
        [Tooltip("Lightest body (kg) that counts as a rig waiting at a gate or bridge: the car, never a rider or a barrel.")] public float WaitMinMass = 400f;
        [Tooltip("Lightest dynamic body (kg) that holds a gate open while it stands in the gate corridor (a rider on foot always does). Keeps barrels/crates from being crushed, light enough that a jerrycan does not jam the gate.")] public float GateOccupantMinMass = 20f;
        [Tooltip("Seconds a gate stays up after its corridor empties, and after a closing gate catches someone under it, before it comes down again.")] public float GateClearDelay = 1.5f;
        [Tooltip("How long (s) a rig waits in front of the salt-ledge gate before it lifts on its own.")] public float SaltAutoSeconds = 20f;
        [Tooltip("Same for the plank-flinger wall gate.")] public float FlingerAutoSeconds = 20f;
        [Tooltip("Same for the millstone road gate (the stone stays put).")] public float MillAutoSeconds = 20f;
        [Tooltip("Big Jump solo fallback: seconds a rig waits at the lip before a viaduct girder section slides across the 6 m gap (the jump itself is the fast way).")] public float BigJumpAutoSeconds = 45f;
        [Tooltip("Portcullis rise speed (open fraction per second) of the salt-ledge gate: ~2.7 s from shut to fully open, so a rig that was waiting does not nose into a half-risen gate.")] public float GateRiseSpeed = 2f;
        [Tooltip("Portcullis fall speed (open fraction per second) once the corridor is clear.")] public float GateFallSpeed = 0.5f;
        [Tooltip("How far (m) a waiting gate creeps up and rattles at the end of its countdown: the in-world cue.")] public float AutoCreep = 0.9f;
        [Header("Runaway wheel (lane AVENUE)")]
        [Tooltip("Wheel radius (m).")] public float WheelRadius = WheelChaseRules.Tune.Default.Radius;
        [Tooltip("Wheel width (m).")] public float WheelWidth = WheelChaseRules.Tune.Default.Width;
        [Tooltip("Cruise speed (m/s) down the avenue. Faster than a hesitant solo rig, slower than a driver who simply keeps going.")] public float WheelSpeed = WheelChaseRules.Tune.Default.Speed;
        [Tooltip("Acceleration (m/s^2) from the alcove.")] public float WheelAccel = WheelChaseRules.Tune.Default.Accel;
        [Tooltip("Length (m) of the run from the alcove (s = 0) to where the wheel crumbles into rubble.")] public float WheelLength = WheelChaseRules.Tune.Default.Length;
        [Tooltip("Metres over which the wheel rolls out of its alcove onto the road.")] public float WheelEntryRun = WheelChaseRules.Tune.Default.EntryRun;
        [Tooltip("Lateral position (m, negative = left of the road) of the alcove the wheel sleeps in.")] public float WheelAlcoveLat = WheelChaseRules.Tune.Default.AlcoveLat;
        [Tooltip("Sideways wobble (m) of the wheel while it rolls, so a straight line is not enough.")] public float WheelWeave = WheelChaseRules.Tune.Default.Weave;
        [Tooltip("Wobble wavenumber (rad per m).")] public float WheelWeaveK = WheelChaseRules.Tune.Default.WeaveK;
        [Tooltip("Route position (m) where the LEFT points lever takes effect; its plate latches from WheelLeverReach m before this.")] public float WheelSwitchS = WheelChaseRules.Tune.Default.SwitchS;
        [Tooltip("Route position (m) where the RIGHT points lever takes effect (second chance).")] public float WheelSwitchS2 = WheelChaseRules.Tune.Default.SwitchS2;
        [Tooltip("How many metres before a switch point a rider stamping its plate still throws the points.")] public float WheelLeverReach = WheelChaseRules.Tune.Default.LeverReach;
        [Tooltip("Lateral position (m) of the side channels the diverted wheel rolls into.")] public float WheelChannelLat = WheelChaseRules.Tune.Default.ChannelLat;
        [Tooltip("Metres over which a diverted wheel leaves the road.")] public float WheelDivertRun = WheelChaseRules.Tune.Default.DivertRun;
        [Tooltip("Deceleration (m/s^2) of a diverted wheel in its channel.")] public float WheelBrake = WheelChaseRules.Tune.Default.Brake;
        [Tooltip("Seconds the wheel takes to crumble.")] public float WheelCrumbleSeconds = WheelChaseRules.Tune.Default.CrumbleSeconds;
        [Tooltip("Seconds before the wheel is craned back into its alcove (and only when the trigger zone is empty).")] public float WheelRearmSeconds = WheelChaseRules.Tune.Default.RearmSeconds;
        [Tooltip("Forward speed (m/s) a rig is bowled with at most.")] public float WheelBowlRig = WheelChaseRules.Tune.Default.BowlRig;
        [Tooltip("Upward speed (m/s) a bowled rig gets.")] public float WheelBowlUp = WheelChaseRules.Tune.Default.BowlUp;
        [Tooltip("Lightest body (kg) the wheel bowls: the car and trailer, never a prop.")] public float WheelBowlMinMass = WheelChaseRules.Tune.Default.BowlMinMass;
        [Header("Salt gusts (lane BEAT2)")]
        [Tooltip("Length (m) of the gust zone along the route.")] public float GustLength = GustRules.Tune.Default.Length;
        [Tooltip("Seconds per gust cycle (calm + dust curtain + gust + lull).")] public float GustPeriod = GustRules.Tune.Default.Period;
        [Tooltip("Calm seconds at the start of each cycle.")] public float GustCalm = GustRules.Tune.Default.Calm;
        [Tooltip("Seconds the dust curtain marches in before a gust (the in-world warning).")] public float GustWarn = GustRules.Tune.Default.Warn;
        [Tooltip("Seconds a gust blows.")] public float GustBlow = GustRules.Tune.Default.Blow;
        [Tooltip("Peak sideways acceleration (m/s^2) on a rig.")] public float GustAccel = GustRules.Tune.Default.Accel;
        [Tooltip("Sideways speed (m/s) a gust can give a rig at most.")] public float GustLatCap = GustRules.Tune.Default.LatCap;
        [Tooltip("The wind stops pushing a body once it is this far (m) left of the road centre line.")] public float GustMaxLee = GustRules.Tune.Default.MaxLee;
        [Tooltip("Metres over which the push eases out before that limit.")] public float GustLeeFade = GustRules.Tune.Default.LeeFade;
        [Tooltip("Metres over which the gust fades in/out at both ends of the zone.")] public float GustEdgeFade = GustRules.Tune.Default.EdgeFade;
        [Tooltip("Route positions (m from the site origin) of the three sails.")] public float GustPanel0 = GustRules.Tune.Default.Panel0, GustPanel1 = GustRules.Tune.Default.Panel1, GustPanel2 = GustRules.Tune.Default.Panel2;
        [Tooltip("Half-length (m) of full shelter behind a taut sail, and the metres over which it fades.")] public float GustShadowCore = GustRules.Tune.Default.ShadowCore, GustShadowFade = GustRules.Tune.Default.ShadowFade;
        [Tooltip("Wind left (0..1) behind a taut sail.")] public float GustShelterFloor = GustRules.Tune.Default.ShelterFloor;
        [Tooltip("Lateral position (m, + right) of the sail lashing plates on the windward verge.")] public float GustPlateLat = GustRules.Tune.Default.PlateLat;
        [Tooltip("Seconds a sail stays taut after its hand steps off the plate.")] public float GustLinger = GustRules.Tune.Default.Linger;
        [Tooltip("Sail raise / lower rates (fraction per second).")] public float GustRaise = GustRules.Tune.Default.Raise, GustLower = GustRules.Tune.Default.Lower;
        [Tooltip("Wind (0..1) above which an unlashed rider on foot is knocked off their feet.")] public float GustRiderMin = GustRules.Tune.Default.RiderMin;
        [Tooltip("Sideways / upward speed (m/s) a blown rider gets.")] public float GustRiderDv = GustRules.Tune.Default.RiderDv, GustRiderUp = GustRules.Tune.Default.RiderUp;

        // ---- Crumbling causeway (lane BEAT3, D-beat3; rules in CausewayRules)
        [Tooltip("Causeway zone length (m) along the route and the start (m) of the three slabs, their length and half width.")] public float CwLength = CausewayRules.Tune.Default.Length, CwSlab0 = CausewayRules.Tune.Default.Slab0, CwSlab1 = CausewayRules.Tune.Default.Slab1, CwSlab2 = CausewayRules.Tune.Default.Slab2, CwSlabLen = CausewayRules.Tune.Default.SlabLen, CwSlabHalf = CausewayRules.Tune.Default.SlabHalf;
        [Tooltip("Visual roll (degrees) of a fully sagged slab.")] public float CwMaxTiltDeg = CausewayRules.Tune.Default.MaxTiltDeg;
        [Tooltip("Sag / right-itself rates (fraction per second).")] public float CwSagRate = CausewayRules.Tune.Default.SagRate, CwLevelRate = CausewayRules.Tune.Default.LevelRate;
        [Tooltip("Mass (kg) on a ballast plate that levels its slab completely (one rider is 75).")] public float CwBallastFull = CausewayRules.Tune.Default.BallastFull;
        [Tooltip("Level credit (0..1) a rig gets for hugging the slab's high edge, and the distance (m) from the road centre that earns all of it.")] public float CwRigLeanMax = CausewayRules.Tune.Default.RigLeanMax, CwRigLeanRef = CausewayRules.Tune.Default.RigLeanRef;
        [Tooltip("Peak slide acceleration (m/s^2) and the sideways speed cap (m/s) on a fully sagged slab.")] public float CwAccel = CausewayRules.Tune.Default.Accel, CwLatCap = CausewayRules.Tune.Default.LatCap;
        [Tooltip("The slide stops once a body is this far (m) from the road centre line toward the low edge, easing out over CwLowFade.")] public float CwMaxLow = CausewayRules.Tune.Default.MaxLow, CwLowFade = CausewayRules.Tune.Default.LowFade;
        [Tooltip("Metres over which the slide fades in/out at the ends of a slab.")] public float CwEdgeFade = CausewayRules.Tune.Default.EdgeFade;
        [Tooltip("Lateral position (m from the road centre toward the high side) of the ballast plates.")] public float CwPlateLat = CausewayRules.Tune.Default.PlateLat;
        [Tooltip("Sag (0..1) above which a rider on foot on the slab slips; sideways / upward speed (m/s) of the slip and the seconds before the same rider can slip again.")] public float CwRiderMin = CausewayRules.Tune.Default.RiderMin, CwRiderDv = CausewayRules.Tune.Default.RiderDv, CwRiderUp = CausewayRules.Tune.Default.RiderUp, CwSlipCooldown = CausewayRules.Tune.Default.SlipCooldown;
    
        [Header("Road jobs (Amazon: fallen branches)")]
        [Tooltip("Seconds one rider on foot needs to clear a fallen-branch pile; more hands are faster (BranchCrewBonus).")] public float BranchClearSeconds = 3.5f;
        [Tooltip("Each extra rider adds this share of one rider's speed.")] public float BranchCrewBonus = 0.7f;
        [Tooltip("How close (m) to the pile's work point a rider must stand.")] public float BranchReach = 2.8f;
}
}
