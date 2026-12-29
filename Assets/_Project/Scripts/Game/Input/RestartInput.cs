using FragileCargo.Core.Events;
using FragileCargo.Core.UI;
using FragileCargo.Networking;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>Press Enter once the run is over to ask the host for a fresh one (the host decides; a client's request is just that, a request).</summary>
    public sealed class RestartInput : MonoBehaviour
    {
        private bool _finished;

        private void OnEnable()
        {
            RunEvents.Finished.Subscribe(OnFinished);
            RunEvents.Restarted.Subscribe(OnRestarted);
        }

        private void OnDisable()
        {
            RunEvents.Finished.Unsubscribe(OnFinished);
            RunEvents.Restarted.Unsubscribe(OnRestarted);
        }

        private void OnFinished(RunResult result) => _finished = true;

        private void OnRestarted(int runNumber) => _finished = false;

        private void Update()
        {
            if (_finished && !MenuState.ResultsOpen && GameInput.Pressed(GameAction.Restart)) NetworkEvents.RestartRequester?.Invoke();
        }
    }
}
