using System;

namespace FragileCargo.Networking
{
    public enum LaunchMode
    {
        None,
        Host,
        Server,
        Client,
    }

    /// <summary>Command-line options for headless/dev sessions. Pure parsing so it is unit-testable.</summary>
    public struct LaunchOptions
    {
        public LaunchMode Mode;
        public string Address;
        public ushort Port;
        public string ConditionName;
        public bool AutoDrive;
        /// <summary>Smoke: the scripted player walks into the bus and sits in this seat (0 driver, 1 front passenger, 2 middle, 3 rear). -1 = off (-autodrive alone means seat 0).</summary>
        public int AutoSeat;
        /// <summary>Run for this many seconds after the local car is live, print a report, then quit. 0 = disabled.</summary>
        public float SmokeSeconds;
        /// <summary>Experiment override for FishNet's PredictionManager state interpolation / input redundancy; -1 = scene default.</summary>
        public int StateInterpolation;
        /// <summary>Server only: inject scripted crate impacts so damage-event replication can be checked without relying on collisions.</summary>
        public bool CrateImpacts;
        /// <summary>Experiment: make the crate's load rigid (slosh off) to A/B its effect on prediction.</summary>
        public bool NoSlosh;
        /// <summary>Smoke: the bot drives to the harbor, boards the barge and parks (instead of the standard track lap).</summary>
        public bool AutoBoard;
        /// <summary>The first player drives; everyone after rides as support (default: everyone gets a car).</summary>
        public bool NoRoles;
        /// <summary>Default on: players are humans (one driver, the rest on foot / riders). -noroles = the old one-car-per-client mode.</summary>
        public bool Roles => !NoRoles;
        /// <summary>Smoke: seconds after going live before the owner asks for its plank (default 1).</summary>
        public float PlankDelay;
        /// <summary>Folder to write periodic PNG screenshots into (needs a graphics-enabled player). Null = off.</summary>
        public string ShotsDir;
        /// <summary>Seconds between screenshots.</summary>
        public float ShotInterval;
        /// <summary>Smoke: the owner places one plank ahead of its car shortly after spawning.</summary>
        public bool PlacePlank;
        /// <summary>Smoke: planks carry far less than a car weighs, so driving over one must break it.</summary>
        public bool WeakPlank;
        /// <summary>Use the Steam (FishyFacepunch) transport instead of UDP loopback; <c>-address</c> is then the host's SteamID64. UNVERIFIED: needs a running Steam client.</summary>
        public bool Steam;
        /// <summary>Smoke (host/server): a few seconds after the run ends, ask for a fresh run and check every machine saw the restart with a repaired crate and the car back at the start.</summary>
        public bool RestartTest;
        /// <summary>Smoke (needs -autodrive and a player prefab): the scripted driver leaves the car after this many seconds of driving, then walks a few steps. 0 = off.</summary>
        public float AutoExitSeconds;
        /// <summary>Smoke: the scripted driver holds unstick this many seconds after it first sits down (and once more when on foot after -autoexit). 0 = off.</summary>
        public float AutoUnstickSeconds;
        /// <summary>Debug: draw a faint marker at every invisible checkpoint.</summary>
        public bool ShowCheckpoints;
        /// <summary>Smoke (host): a few seconds in, put the rig at this checkpoint (0..2, within reach of the progress lookahead) so a bot that cannot drive the route still exercises the checkpoint code. -1 = off.</summary>
        public int CheckpointWarp;
        /// <summary>Smoke: teleport the car to this track arc (m), then recover it as flipped. -1 = off.</summary>
        public float FlipAtArc;
        /// <summary>Smoke (a player on foot, not the driver): a few seconds after spawning it is put on the trailer deck, later on the car roof, and must stand and be carried (logs '[PLAYER] standing on ...').</summary>
        public bool AutoClimb;
        /// <summary>Smoke: an on-foot player walks at the bus and shoves it (-autopush).</summary>
        public bool AutoPush;
        /// <summary>Smoke: a seated non-driver braces and shouts on a timer.</summary>
        public bool AutoCrew;
        /// <summary>Smoke: once the raft is under way, a non-driver (or a lone player) stands up, takes a sweep oar and dodges the jams.</summary>
        public bool AutoOar;
        /// <summary>Smoke: an on-foot player hops every ~2 s so jump/fall/land animation shows up in screenshots (-autojump).</summary>
        public bool AutoJump;

        /// <summary>Dev tools (checkpoint warp keys) even in a release build.</summary>
        public bool Dev;

        /// <summary>Smoke (host): this many seconds after the rig is live, warp it once to the next checkpoint (prints warp=ok). 0 = off.</summary>
        public float AutoWarpSeconds;

        /// <summary>Smoke: ragdoll the on-foot player this many seconds after it started walking. 0 = off.</summary>
        public float AutoRagdollSeconds;

        public static LaunchOptions Parse(string[] args)
        {
            var o = new LaunchOptions { Mode = LaunchMode.None, Address = "127.0.0.1", Port = 7770, ConditionName = null, StateInterpolation = -1, AutoSeat = -1, CheckpointWarp = -1, FlipAtArc = -1f, PlankDelay = 1f, ShotInterval = 5f };
            for (int i = 0; args != null && i < args.Length; i++)
            {
                switch (args[i].ToLowerInvariant())
                {
                    case "-host": o.Mode = LaunchMode.Host; break;
                    case "-server": o.Mode = LaunchMode.Server; break;
                    case "-join":
                    case "-client": o.Mode = LaunchMode.Client; break;
                    case "-autodrive": o.AutoDrive = true; break;
                    case "-autoseat": if (i + 1 < args.Length && int.TryParse(args[++i], out int autoSeat)) o.AutoSeat = Math.Max(0, Math.Min(3, autoSeat)); break;
                    case "-address": if (i + 1 < args.Length) o.Address = args[++i]; break;
                    case "-netcond": if (i + 1 < args.Length) o.ConditionName = args[++i]; break;
                    case "-port":
                        if (i + 1 < args.Length && ushort.TryParse(args[++i], out ushort port)) o.Port = port;
                        break;
                    case "-crateimpacts": o.CrateImpacts = true; break;
                    case "-noslosh": o.NoSlosh = true; break;
                    case "-autoboard": o.AutoBoard = true; break;
                    case "-autoclimb": o.AutoClimb = true; break;
                    case "-autopush": o.AutoPush = true; break;
                    case "-autooar": o.AutoOar = true; break;
                    case "-autocrew": o.AutoCrew = true; break;
                    case "-autojump": o.AutoJump = true; break;
                    case "-roles": break; // default now
                    case "-noroles": o.NoRoles = true; break;
                    case "-placeplank": o.PlacePlank = true; break;
                    case "-weakplank": o.WeakPlank = true; break;
                    case "-steam": o.Steam = true; break;
                    case "-restarttest": o.RestartTest = true; break;
                    case "-autoragdoll":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float ragdollAfter)) o.AutoRagdollSeconds = Math.Max(0f, ragdollAfter);
                        break;
                    case "-autoexit":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float exitAfter)) o.AutoExitSeconds = Math.Max(0f, exitAfter);
                        break;
                    case "-dev": o.Dev = true; break;
                    case "-autowarp":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float warpAfter)) o.AutoWarpSeconds = Math.Max(0f, warpAfter);
                        break;
                    case "-showcheckpoints": o.ShowCheckpoints = true; break;
                    case "-cpwarp":
                        if (i + 1 < args.Length && int.TryParse(args[++i], out int warp)) o.CheckpointWarp = Math.Max(0, Math.Min(2, warp));
                        break;
                    case "-flipat":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float flipArc)) o.FlipAtArc = Math.Max(0f, flipArc);
                        break;
                    case "-autounstick":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float unstickAfter)) o.AutoUnstickSeconds = Math.Max(0f, unstickAfter);
                        break;
                    case "-stateinterp":
                        if (i + 1 < args.Length && int.TryParse(args[++i], out int si)) o.StateInterpolation = Math.Max(0, Math.Min(255, si));
                        break;
                    case "-shots":
                        if (i + 1 < args.Length) o.ShotsDir = args[++i];
                        break;
                    case "-shotinterval":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float interval)) o.ShotInterval = Math.Max(0.5f, interval);
                        break;
                    case "-plankdelay":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float delay)) o.PlankDelay = Math.Max(0f, delay);
                        break;
                    case "-smoke":
                        if (i + 1 < args.Length && float.TryParse(args[++i], System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out float seconds)) o.SmokeSeconds = Math.Max(0f, seconds);
                        break;
                }
            }

            return o;
        }
    }
}
