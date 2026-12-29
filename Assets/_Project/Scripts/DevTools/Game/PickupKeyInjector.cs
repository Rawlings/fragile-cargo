using FragileCargo.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace FragileCargo.Game
{
    /// <summary>Dev-only (<c>-pickuptest</c>): lets the Networking pickup run press the real E key through the Input System, so GameInput's own read is part of what is tested.</summary>
    internal static class PickupKeyInjector
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Install()
        {
            bool on = false;
            foreach (string a in System.Environment.GetCommandLineArgs()) if (a == "-pickuptest") on = true;
            if (!on) return;
            PickupTestHooks.SetKeyE = down =>
            {
                Keyboard kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(kb, down ? new KeyboardState(Key.E) : new KeyboardState());
            };
        }
    }
}
