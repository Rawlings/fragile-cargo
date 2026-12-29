using FragileCargo.Core.Audio;
using FragileCargo.Core.Items;
using FragileCargo.Core.UI;
using FragileCargo.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FragileCargo.Game
{
    /// <summary>
    /// Composition-root glue for the vehicle inventory: maps I (the shared stash panel, from anywhere) to the panel,
    /// feeds the mouse to the panel while it is open (and frees the cursor), offers the context hints, and shows inventory messages as toasts.
    /// Launch option <c>-showinventory [fromSeconds]</c> opens the panel for screenshots (default 10 s after start).
    /// </summary>
    public sealed class InventoryInput : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (Object.FindFirstObjectByType<FragileCargo.Networking.NetSession>() == null || Object.FindFirstObjectByType<InventoryInput>() != null) return;
            var go = new GameObject("InventoryHud");
            go.AddComponent<InventoryInput>();
            go.AddComponent<InventoryPanel>();
        }

        private bool _open;
        private float _showAt = -1f;
        private CursorLockMode _previousLock = CursorLockMode.Locked;
        private string _kInv;
        private static readonly string VOpen = "Storage";

        private void Awake()
        {
            _kInv = GameInput.Label(GameAction.Inventory);
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].ToLowerInvariant() != "-showinventory") continue;
                float t = 10f;
                if (i + 1 < args.Length) float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t);
                _showAt = Time.realtimeSinceStartup + t;
            }
        }

        private ControlMode _mode = ControlMode.OnFoot;

        private void OnMode(ControlMode m) => _mode = m;

        /// <summary>Metres from the local player to the bus (the storage); -1 when either is unknown.</summary>
        private static float StorageDistance()
        {
            FragileCargo.Networking.LocalPlayerView p = FragileCargo.Networking.PlayerBridge.Local;
            FragileCargo.Networking.LocalVehicle v = _car;
            if (p == null || p.Root == null || v == null || v.Root == null) return -1f;
            if (p.Root.position.y - v.Root.position.y > 1.2f) return -1f; // up on the roof / rack: not at the storage
            return Vector3.Distance(p.Root.position, v.Root.position);
        }

        private static FragileCargo.Networking.LocalVehicle _car;

        private static void OnCar(FragileCargo.Networking.LocalVehicle v) => _car = v;

        private void OnEnable()
        {
            HudEvents.Mode.Subscribe(OnMode);
            FragileCargo.Networking.NetworkEvents.LocalVehicleStarted += OnCar;
            InventoryHub.Message.Subscribe(OnMessage);
        }

        private void OnDisable()
        {
            HudEvents.Mode.Unsubscribe(OnMode);
            FragileCargo.Networking.NetworkEvents.LocalVehicleStarted -= OnCar;
            InventoryHub.Message.Unsubscribe(OnMessage);
            if (_open) SetOpen(false);
        }

        private static void OnMessage(string text) => HudEvents.Toast.Raise(new HudToast(text, ToastTone.Warn));

        private void SetOpen(bool open)
        {
            if (_open == open) return;
            _open = open;
            AudioEvents.UiBlip.Raise(open ? UiBlipKind.Confirm : UiBlipKind.Tick);
            GameInput.UiOpen = open;
            if (open && !Application.isBatchMode)
            {
                _previousLock = Cursor.lockState == CursorLockMode.None ? CursorLockMode.Locked : Cursor.lockState;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (!open && !Application.isBatchMode) Cursor.lockState = _previousLock;
            InventoryHub.PanelRequested.Raise(open);
        }

        private void Update()
        {
            if (_showAt > 0f && Time.realtimeSinceStartup >= _showAt)
            {
                _showAt = -1f;
                SetOpen(true);
            }

            if (_open)
            {
                if (GameInput.Pressed(GameAction.Inventory) || GameInput.Pressed(GameAction.Pause)) SetOpen(false);
                Mouse m = Mouse.current;
                Keyboard k = Keyboard.current;
                if (m != null)
                {
                    InventoryHub.PointerPosition = m.position.ReadValue();
                    InventoryHub.PointerLeftDown |= m.leftButton.wasPressedThisFrame;
                    InventoryHub.PointerRightDown |= m.rightButton.wasPressedThisFrame;
                    if (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame) AudioEvents.UiBlip.Raise(UiBlipKind.Click);
                }

                InventoryHub.ShiftHeld = k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
                return;
            }

            if (PromptRules.StorageHint(_mode, FragileCargo.Networking.PlayerBridge.LocalDriving, StorageDistance(), false)) ContextHints.Offer(_kInv, VOpen);
            if (GameInput.Pressed(GameAction.Inventory)) SetOpen(true);
        }

        private void LateUpdate()
        {
            // Other camera code may relock the cursor on a click; the panel needs it free while open.
            if (_open && !Application.isBatchMode && Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
