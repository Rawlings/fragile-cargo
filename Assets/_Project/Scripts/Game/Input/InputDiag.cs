using FragileCargo.Core.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FragileCargo.Game
{
    /// <summary>
    /// Built-player input diagnosis: one line every 3 s with window focus, cursor lock, raw key/mouse arrival, the gated GameInput
    /// values and every menu flag. Survives scene loads (the HUD object does not survive the title -> level handoff).
    /// </summary>
    internal sealed class InputDiag : MonoBehaviour
    {
        private float _next = 3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Application.isBatchMode || !Debug.isDebugBuild || FindFirstObjectByType<InputDiag>() != null) return;
            var go = new GameObject("InputDiag");
            DontDestroyOnLoad(go);
            go.AddComponent<InputDiag>();
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 3f;
            Keyboard kb = Keyboard.current;
            Mouse ms = Mouse.current;
            Camera cam = Camera.main;
            Debug.Log("[INPUTDIAG] focus=" + Application.isFocused + " cursor=" + Cursor.lockState + " kb=" + (kb != null)
                + " rawWASD=" + (kb != null && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed))
                + " rawMouseDelta=" + (ms != null ? ms.delta.ReadValue().ToString() : "none")
                + " move=" + GameInput.Move + " look=" + GameInput.Look
                + " paused=" + GameInput.Paused + " ui=" + GameInput.UiOpen + " map=" + MapEvents.IsOpen
                + " title=" + MenuState.TitleOpen + " results=" + MenuState.ResultsOpen + " gfx=" + MenuState.GraphicsOpen
                + " timeScale=" + Time.timeScale + " cam=" + (cam != null ? cam.transform.position.ToString("F0") : "none")
                + " hud=" + (FindFirstObjectByType<FragileCargo.Game.HudDirector>() != null)
                + " camRig=" + (FindFirstObjectByType<FragileCargo.Game.PlayerCameraRig>() != null));
        }
    }
}
