using FragileCargo.Core.Audio;
using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.Core.Level;
using FragileCargo.Game.Art;
using FragileCargo.Networking;
using FragileCargo.VehiclePhysics;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// The runtime audio hub, added by <see cref="SfxPlayer"/>: plays impacts / UI blips / footsteps raised on <see cref="AudioEvents"/>, and drives the tyre layer
    /// (skid + roll by surface and slip, suspension thump on hard landings) and the jungle ambience bed (wind, insects, birds, river by distance to water).
    /// Everything is procedural; tunables are <see cref="AudioConfig"/>. Music is a stub: off unless <see cref="AudioConfig.MusicEnabled"/>, and no track ships.
    /// </summary>
    public sealed class AudioRig : MonoBehaviour
    {
        private const int Voices = 6;
        private static readonly int ImpactKinds = System.Enum.GetValues(typeof(ImpactKind)).Length;
        private AudioSource[] _voices;
        private int _next;
        private AudioClip[] _impact, _blip, _step;
        private ProceduralLayer _tyres, _ambience;
        private AudioSource _bed, _music;
        internal static readonly bool Log = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-audiodebug") >= 0;
        private static AudioClip Load(string name, AudioClip fallback) { var c = Resources.Load<AudioClip>("Audio/" + name); if (c == null) Debug.LogWarning("[Audio] missing clip " + name + ", using synth fallback"); return c != null ? c : fallback; }
        private RaycastVehicle _vehicle;
        private Renderer[] _water = new Renderer[0];
        private AudioSource _rapids;
        private readonly float[] _lastPlayed = new float[ImpactKinds];
        private float _nextWinch, _nextWoodCreak, _nextJolt, _joltSpeed, _nextCreak, _nextState;
        private bool _crateBroken;
        private Camera _cam;
        private SurfaceKind _surface;
        private float _nextSurface, _nextStep, _prevNormal, _lastThump;
        private readonly System.Random _rand = new System.Random(4242);

        private void Awake()
        {
            var cfg = AudioConfig.Active;
            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var go = new GameObject("Voice" + i); go.transform.SetParent(transform, false);
                _voices[i] = go.AddComponent<AudioSource>(); _voices[i].playOnAwake = false; _voices[i].spatialBlend = 0f;
            }
            _impact = new AudioClip[ImpactKinds]; for (int i = 0; i < ImpactKinds; i++) _impact[i] = Load("imp_" + (ImpactKind)i, SynthClips.Impact((ImpactKind)i));
            int blips = System.Enum.GetValues(typeof(UiBlipKind)).Length; _blip = new AudioClip[blips]; for (int i = 0; i < blips; i++) _blip[i] = Load("blip_" + (UiBlipKind)i, SynthClips.Blip((UiBlipKind)i));
            _step = new AudioClip[6]; for (int i = 0; i < 6; i++) _step[i] = Load("step_" + (SurfaceKind)i, SynthClips.Footstep((SurfaceKind)i));
            _tyres = Layer("TyreLayer", ProceduralLayer.LayerMode.Tyres);
            _ambience = Layer("AmbienceLayer", ProceduralLayer.LayerMode.Ambience);
            _ambience.Gain = cfg.Ambience; _tyres.Gain = cfg.Tyres;
            _bed = Loop("JungleBed", Load("amb_jungle", null)); _music = Loop("Music", Load("music_loop", null));
            for (int i = 0; i < ImpactKinds; i++) _lastPlayed[i] = -10f;
            _rapids = WorldLoop("RapidsLoop", Load("loop_rapids", null), cfg.RapidsRange);
            AudioVolumes.Changed += ApplyBuses; ApplyBuses();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-audioproof") >= 0) gameObject.AddComponent<AudioProof>();
        }

        // Scene-built sounds sources (campfires) and water surfaces: looked up once, after the level has loaded.
        private void Start()
        {
            var cfg = AudioConfig.Active;
            var waters = FindObjectsByType<WaterReflection>(FindObjectsSortMode.None);
            _water = new Renderer[waters.Length];
            for (int i = 0; i < waters.Length; i++) _water[i] = waters[i].GetComponent<Renderer>();
            AudioClip fire = Load("loop_campfire", null);
            FireFlicker[] fires = FindObjectsByType<FireFlicker>(FindObjectsSortMode.None);
            for (int i = 0; i < fires.Length; i++)
            {
                AudioSource s = WorldLoop("FireLoop", fire, cfg.FireRange);
                s.transform.position = fires[i].transform.position;
                s.volume = cfg.FireVolume * AudioVolumes.Sfx;
            }

            gameObject.AddComponent<DesertAudio>();   // no-ops (disables itself) unless desert slapstick devices exist
            if (Log) Debug.Log($"[Audio] world loops: {fires.Length} campfires, {waters.Length} water surfaces, rapids {(_rapids.clip != null ? "on" : "no clip")}");
        }

        // A positional loop: not parented to the rig (which rides the camera).
        private AudioSource WorldLoop(string name, AudioClip clip, float range)
        {
            var s = new GameObject(name).AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.spatialBlend = 1f; s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 3f; s.maxDistance = range;
            if (clip != null) { s.time = (float)_rand.NextDouble() * clip.length * 0.9f; s.Play(); if (Log) Debug.Log("[Audio] loop started: " + clip.name); }
            return s;
        }

        private void OnStrain(float strain)
        {
            var c = AudioConfig.Active;
            if (strain < c.CreakStrain || Time.unscaledTime < _nextCreak) return;
            _nextCreak = Time.unscaledTime + 1.2f - 0.7f * strain;
            OnImpact(new ImpactEvent(ImpactKind.CrateCreak, c.FullImpact * strain));
            if (strain >= c.RattleStrain) OnImpact(new ImpactEvent(ImpactKind.CrateRattle, c.FullImpact * strain * 0.6f));
        }

        private void OnIntegrity(CargoIntegrity v)
        {
            bool broken = v.Max > 0f && v.Integrity <= 0f;
            if (broken && !_crateBroken) OnImpact(new ImpactEvent(ImpactKind.CrateBreak, AudioConfig.Active.FullImpact));
            _crateBroken = broken;
        }

        private AudioSource Loop(string name, AudioClip clip)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false;
            if (clip != null) { s.Play(); if (Log) Debug.Log("[Audio] loop started: " + clip.name); }
            return s;
        }

        private void ApplyBuses()
        {
            var c = AudioConfig.Active;
            if (_bed != null) _bed.volume = c.Ambience * AudioVolumes.Sfx * 0.6f;
            if (_rapids != null) _rapids.volume = c.RapidsVolume * AudioVolumes.Sfx;
            if (_music != null) _music.volume = c.Music * AudioVolumes.Music * 0.5f;
        }

        private void OnDestroy() { AudioVolumes.Changed -= ApplyBuses; }

        private ProceduralLayer Layer(string name, ProceduralLayer.LayerMode mode)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            go.AddComponent<AudioSource>();
            var l = go.AddComponent<ProceduralLayer>(); l.Mode = mode; return l;
        }

        private void OnEnable()
        {
            CargoEvents.CargoStrain.Subscribe(OnStrain); CargoEvents.LocalCrateIntegrity.Subscribe(OnIntegrity);
            AudioEvents.Impact.Subscribe(OnImpact); AudioEvents.UiBlip.Subscribe(OnBlip); AudioEvents.Foot.Subscribe(OnFoot); PackageEvents.Carrying.Subscribe(OnCarrying);
            NetworkEvents.LocalVehicleStarted += Bind; BuildBridge.PiecesChanged += OnPieces; CheckpointEvents.Reached.Subscribe(OnCheckpoint); RiverEvents.RaftBumped.Subscribe(OnRaft);
            PackageEvents.DeliveryBlocked.Subscribe(OnBlocked); HudEvents.MenuInput.Subscribe(OnMenuNav); HudEvents.PauseChosen.Subscribe(OnPause); HudEvents.TitleChosen.Subscribe(OnTitle); HudEvents.ResultsChosen.Subscribe(OnResults);
        }

        private void OnDisable()
        {
            CargoEvents.CargoStrain.Unsubscribe(OnStrain); CargoEvents.LocalCrateIntegrity.Unsubscribe(OnIntegrity);
            AudioEvents.Impact.Unsubscribe(OnImpact); AudioEvents.UiBlip.Unsubscribe(OnBlip); AudioEvents.Foot.Unsubscribe(OnFoot); PackageEvents.Carrying.Unsubscribe(OnCarrying);
            NetworkEvents.LocalVehicleStarted -= Bind; BuildBridge.PiecesChanged -= OnPieces; CheckpointEvents.Reached.Unsubscribe(OnCheckpoint); RiverEvents.RaftBumped.Unsubscribe(OnRaft);
            PackageEvents.DeliveryBlocked.Unsubscribe(OnBlocked); HudEvents.MenuInput.Unsubscribe(OnMenuNav); HudEvents.PauseChosen.Unsubscribe(OnPause); HudEvents.TitleChosen.Unsubscribe(OnTitle); HudEvents.ResultsChosen.Unsubscribe(OnResults);
        }

        private void Bind(LocalVehicle v) => _vehicle = v.Vehicle;

        private void Play(AudioClip clip, float volume, float pitch)
        {
            var s = _voices[_next]; _next = (_next + 1) % Voices;
            volume *= AudioVolumes.Sfx; s.pitch = pitch; s.PlayOneShot(clip, Mathf.Clamp01(volume));
            if (Log) Debug.Log($"[Audio] play {clip.name} vol {volume:0.00} pitch {pitch:0.00}");
        }

        private void OnImpact(ImpactEvent e)
        {
            var c = AudioConfig.Active;
            // A bridge coming apart raises one event per part: one sound per moment is enough.
            float gap = e.Kind == ImpactKind.Collapse ? 0.8f : 0.08f;
            if (Time.unscaledTime - _lastPlayed[(int)e.Kind] < gap) return;
            _lastPlayed[(int)e.Kind] = Time.unscaledTime;
            Play(_impact[(int)e.Kind], c.Impacts * AudioMath.ImpactGain(e.Strength, c.FullImpact), 0.9f + 0.2f * (float)_rand.NextDouble());
        }

        // Build pieces: the HUD-facing facade only says "something changed", so the sign of the count change picks place vs remove/collapse.
        private int _pieces;
        private void OnPieces()
        {
            int n = NetworkedBuildPieceCount();
            if (n != _pieces) OnImpact(new ImpactEvent(n > _pieces ? ImpactKind.BuildPlace : ImpactKind.BuildRemove, 10f));
            _pieces = n;
        }

        private static int NetworkedBuildPieceCount() => NetworkedBuildPiece.All.Count;
        private void OnCheckpoint(CheckpointInfo c) => OnImpact(new ImpactEvent(ImpactKind.Checkpoint, 12f));
        private void OnRaft(RaftBump b) => OnImpact(new ImpactEvent(ImpactKind.RaftBump, b.Speed * 3f));
        private void OnBlocked(int _) => OnBlip(UiBlipKind.Deny);
        private void OnMenuNav(MenuNav n) => OnBlip(n == MenuNav.Confirm ? UiBlipKind.Confirm : n == MenuNav.Back ? UiBlipKind.Tick : UiBlipKind.Hover);
        private void OnPause(PauseChoice _) => OnBlip(UiBlipKind.Confirm);
        private void OnTitle(TitleRequest _) => OnBlip(UiBlipKind.Confirm);
        private void OnResults(ResultsChoice _) => OnBlip(UiBlipKind.Confirm);

        private void OnCarrying(bool carrying) => OnBlip(carrying ? UiBlipKind.Pickup : UiBlipKind.Confirm);

        private void OnBlip(UiBlipKind k) => Play(_blip[(int)k], AudioConfig.Active.Ui, 1f);

        private void OnFoot(FootState f)
        {
            float interval = AudioMath.StepInterval(f.Speed);
            if (!f.Grounded || interval <= 0f || Time.unscaledTime < _nextStep) return;
            _nextStep = Time.unscaledTime + interval;
            Play(_step[(int)f.Surface], AudioConfig.Active.Footsteps * Mathf.Clamp01(0.4f + f.Speed / 8f), 0.9f + 0.2f * (float)_rand.NextDouble());
        }

        private void Update()
        {
            var c = AudioConfig.Active;
            float now = Time.unscaledTime;
            if (_cam == null) _cam = Camera.main;
            // Ambience: river gain by distance from the listener to the nearest water surface.
            float dist = 1e9f;
            if (_cam != null) { Vector3 p = _cam.transform.position; for (int i = 0; i < _water.Length; i++) if (_water[i] != null) dist = Mathf.Min(dist, Mathf.Sqrt(_water[i].bounds.SqrDistance(p))); }
            // Day cycle (10 min loop, wall clock): birds loudest at "morning", insects at "dusk".
            float day = Mathf.Repeat(now / 600f, 1f);
            _ambience.A = 0.5f; _ambience.C = 0.35f + 0.65f * Mathf.Clamp01(0.5f - 0.5f * Mathf.Cos(day * 2f * Mathf.PI)); _ambience.D = 0.25f + 0.75f * Mathf.Clamp01(0.5f + 0.5f * Mathf.Cos(day * 2f * Mathf.PI));
            _ambience.B = AudioMath.RiverGain(dist, c.RiverNear, c.RiverFar);

            // The rapids roar from the closest point of the rough stretch of river.
            if (_cam != null)
            {
                float x = Mathf.Clamp(_cam.transform.position.x, RiverRide.RapidX0, RiverRide.RapidX1);
                _rapids.transform.position = new Vector3(x, AmazonLayout.WaterY, AmazonHeight.RiverCenterAt(x));
            }

            // The winch ratchets for everybody while it reels (retriggered: the clip is half a second).
            if (now >= _nextWinch && DevRig.WinchActive)
            {
                _nextWinch = now + 0.45f;
                OnImpact(new ImpactEvent(ImpactKind.Winch, c.FullImpact));
            }

            if (_vehicle == null) { _tyres.A = _tyres.B = 0f; return; }
            VehicleTelemetry t = _vehicle.Telemetry;
            if (now >= _nextSurface)
            {
                _nextSurface = now + 0.25f;
                for (int i = 0; i < _vehicle.WheelCount; i++)
                {
                    WheelState w = _vehicle.GetWheelState(i);
                    if (!w.Grounded) continue;
                    if (Physics.Raycast(w.ContactPoint + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore)) _surface = SurfaceProbe.At(hit);
                    break;
                }
            }

            bool grounded = t.GroundedWheels > 0;
            _tyres.A = grounded ? AudioMath.Skid(t.LateralSpeed, t.ForwardSpeed, c.SlipStart, c.SlipFull) : 0f;
            _tyres.B = grounded ? AudioMath.Roll(t.Speed, c.TopSpeed, AudioMath.SurfaceLoudness(_surface)) : 0f;
            _tyres.C = _surface == SurfaceKind.Gravel || _surface == SurfaceKind.Mud ? 1f : (_surface == SurfaceKind.Grass ? 0.4f : 0.1f);

            // Timber groans under the rolling rig.
            if (grounded && _surface == SurfaceKind.Wood && t.Speed > 0.5f && now >= _nextWoodCreak)
            {
                _nextWoodCreak = now + 0.7f + (float)_rand.NextDouble();
                OnImpact(new ImpactEvent(ImpactKind.PlankCreak, c.FullImpact * 0.4f));
            }

            // Hitch clank: a jolt along the direction of travel (crash, lip, hard stop).
            if (now >= _nextJolt)
            {
                float jolt = Mathf.Abs(t.ForwardSpeed - _joltSpeed);
                _nextJolt = now + 0.1f; _joltSpeed = t.ForwardSpeed;
                if (jolt > c.ClankJolt) OnImpact(new ImpactEvent(ImpactKind.TrailerClank, jolt * 3f));
            }

            if (Log && now >= _nextState) { _nextState = now + 2f; Debug.Log($"[Audio] tyres surface {_surface} skid {_tyres.A:0.00} roll {_tyres.B:0.00} river {_ambience.B:0.00}"); }

            // Suspension thump: a sudden jump in summed spring load.
            float normal = 0f;
            for (int i = 0; i < _vehicle.WheelCount; i++) normal += _vehicle.GetWheelState(i).NormalForce;
            float jump = normal - _prevNormal; _prevNormal = normal;
            if (jump > 4000f && now - _lastThump > 0.25f) { _lastThump = now; AudioEvents.Impact.Raise(new ImpactEvent(ImpactKind.SuspensionThump, jump / 2000f)); if (jump > 9000f) AudioEvents.Impact.Raise(new ImpactEvent(ImpactKind.CrateRattle, jump / 4000f)); }
        }
    }
}
