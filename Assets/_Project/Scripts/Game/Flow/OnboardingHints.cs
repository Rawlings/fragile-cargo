using FragileCargo.Core.Events;
using FragileCargo.Core.Level;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// First-minute flow at base camp, one contextual hint at a time in the key bar (no markers, no lists). Each step shows once per session
    /// and fades after it is done or timed out. Everyone first: stow the starter package lying beside the trailer. Driver: get in -> drive -> watch the crate bar. Riders: get in -> grab materials for the gorge bridge.
    /// </summary>
    public sealed class OnboardingHints : MonoBehaviour
    {
        private enum Step { Starter, GetIn, Drive, CrateBar, Materials, Done }

        private const float DriveMeters = 12f, CrateBarSeconds = 7f, MaterialsSeconds = 14f, MaxSession = 150f, DoorMeters = 4f, StarterSeconds = 60f, StarterRadius = 40f;

        private bool _starterLoaded, _carrying;
        private string _driveLine; // cached: the hint bar compares strings by reference, a new string every frame never fades in

        private static bool _finished;
        private Step _step = Step.Starter;
        private Transform _car;
        private Vector3 _start, _spawn;
        private float _stepStart, _born, _crateShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _finished = false;

        private void Awake()
        {
            // -tour poses fly a camera and never advance the run (car stays at spawn, crate unloaded): the base-camp starter prompt would show on every mid-route still
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tour") >= 0) _step = Step.Done;
        }

        private void OnEnable()
        {
            NetworkEvents.LocalVehicleStarted += OnCar;
            PackageEvents.Changed.Subscribe(OnPackages);
            PackageEvents.Carrying.Subscribe(OnCarrying);
        }

        private void OnDisable()
        {
            NetworkEvents.LocalVehicleStarted -= OnCar;
            PackageEvents.Changed.Unsubscribe(OnPackages);
            PackageEvents.Carrying.Unsubscribe(OnCarrying);
        }

        private void OnPackages(PackageProgress p) => _starterLoaded = p.Mask != 0; // ANY package on the trailer ends the 'put the package on the trailer' tip (it used to show beside a loaded crate)

        private void OnCarrying(bool carrying) => _carrying = carrying;

        private void OnCar(LocalVehicle v)
        {
            _car = v != null ? v.Root : null;
            if (_car != null) { _born = Time.time; _spawn = _car.position; }
        }

        private void Go(Step s)
        {
            Debug.Log("[ONBOARD] " + _step + " -> " + s + " t=" + (Time.time - _born).ToString("F1") + " loaded=" + _starterLoaded + " moved=" + (_car != null ? Vector3.Distance(_car.position, _spawn) : 0f).ToString("F0") + "m");
            _step = s;
            _stepStart = Time.time;
            if (_car != null) _start = _car.position;
        }

        private bool NearBus()
        {
            var me = PlayerBridge.Local != null ? PlayerBridge.Local.Root : null;
            return me != null && (me.position - _car.position).sqrMagnitude < DoorMeters * DoorMeters;
        }

        private void Update()
        {
            if (_finished || _car == null) return;
            float t = Time.time - _stepStart;
            if (Time.time - _born > MaxSession) { _finished = true; return; }
            bool seated = PlayerBridge.LocalDriving, driver = PlayerBridge.LocalIsDriver;
            switch (_step)
            {
                case Step.Starter:
                    // the rig left base camp (drove or was warped) => the package is long loaded, whatever the event history says (events are not replayed to late subscribers)
                    if (OnboardingRules.StarterStepOver(seated, _starterLoaded, Time.time - _born, StarterSeconds, Vector3.Distance(_car.position, _spawn), StarterRadius)) { Go(Step.GetIn); break; }
                    if (_carrying) break; // the load prompt and carry pill take over
                    if (NearBus()) ContextHints.Offer(PlayerBridge.InteractLabel, "Hop in the bus", PromptPriority.Onboarding, PromptGroup.Onboarding);
                    else ContextHints.Offer("", "First: put the package beside you on the trailer", PromptPriority.Onboarding, PromptGroup.Onboarding);
                    break;
                case Step.GetIn:
                    if (seated) { Go(driver ? Step.Drive : Step.Materials); break; }
                    if (NearBus()) ContextHints.Offer(PlayerBridge.InteractLabel, "Hop in the bus", PromptPriority.Onboarding, PromptGroup.Onboarding);
                    else if (_starterLoaded && !_carrying) ContextHints.Offer("", "Loaded. Now climb into the bus", PromptPriority.Onboarding, PromptGroup.Onboarding);
                    break;
                case Step.Drive:
                    if ((_car.position - _start).sqrMagnitude > DriveMeters * DriveMeters) { Go(Step.CrateBar); break; }
                    ContextHints.Offer(GameInput.MoveKeys, _driveLine ?? (_driveLine = "Drive to the " + LevelContext.Current.CheckpointNames[0] + ", gently"), PromptPriority.Onboarding, PromptGroup.Onboarding);
                    ContextHints.Offer(GameInput.Label(GameAction.Handbrake), "Handbrake", PromptPriority.Onboarding, PromptGroup.Onboarding);
                    break;
                case Step.CrateBar:
                    // hard budget of ON-SCREEN seconds (unscaled), so it can never linger whatever the step clock does
                    _crateShown += Time.unscaledDeltaTime;
                    if (t > CrateBarSeconds || _crateShown > CrateBarSeconds) { Go(Step.Done); break; }
                    ContextHints.Offer("", "Watch the crate bar: bumps crack it", PromptPriority.Tip, PromptGroup.Tip);
                    break;
                case Step.Materials:
                    if (t > MaterialsSeconds) { Go(Step.Done); break; }
                    ContextHints.Offer(PlayerBridge.InteractLabel, "Hop out, grab planks and logs for the gorge", PromptPriority.Onboarding, PromptGroup.Onboarding);
                    break;
                default:
                    _finished = true;
                    break;
            }
        }
    }
}
