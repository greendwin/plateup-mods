using Controllers;
using UnityEngine;

namespace PlateUpBlueShop
{
    /// <summary>
    /// The picker: an IMGUI panel driven by the pinging player's controller or keyboard.
    ///
    /// While open it locks that player (PlayerLockState.NonPause, like the HQ dish selector) and is
    /// registered as an input consumer, so the player's buttons drive the list instead of the character.
    /// Other players are not affected. Closing always releases the lock and unregisters.
    /// </summary>
    public class PickerMenu : MonoBehaviour, IInputConsumer
    {
        private const int VisibleRows = 12;

        private static PickerMenu _instance;

        /// <summary>
        /// Creates the menu object if it doesn't exist. Called from ECS every frame: an object made when
        /// the mod loads doesn't survive the game's own loading, so it is made (and re-made) on demand.
        /// </summary>
        public static void EnsureExists()
        {
            if (_instance != null)
                return;
            var go = new GameObject("PlateUpBlueShop.PickerMenu");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<PickerMenu>();
        }

        private bool _active;
        private bool _skipFirstInput;
        private int _playerId;
        private InputLock.Lock _lock;
        private int _cursor;
        private int _top;

        private float _diagNext; // DIAG

        private void Update()
        {
            if (PickerBridge.IsOpen && Time.unscaledTime > _diagNext)
            {
                _diagNext = Time.unscaledTime + 1f;
                Mod.Log($"DIAG menu Update active={_active} entries={PickerBridge.Entries?.Count} closeReq={PickerBridge.CloseRequested} enabled={enabled} go={gameObject.activeInHierarchy}");
            }
            // The card went away before the menu showed: nothing to close, just free the picker.
            if (!_active && PickerBridge.IsOpen && PickerBridge.CloseRequested)
            {
                PickerBridge.MarkClosed();
                return;
            }
            if (!_active && PickerBridge.IsOpen && PickerBridge.Entries != null)
                Activate();
            else if (_active && (PickerBridge.CloseRequested || !PickerBridge.IsOpen))
                Close();
        }

        private void OnDisable()
        {
            if (_active)
                Close();
        }

        private void Activate()
        {
            _playerId = PickerBridge.PlayerId;
            _cursor = PickerBridge.Entries.FindIndex(e => e.Appliance == PickerBridge.CurrentAppliance);
            if (_cursor < 0)
                _cursor = 0;
            _top = MenuCursor.ScrollTop(_cursor, 0, VisibleRows);
            _skipFirstInput = true;
            LocalInputSourceConsumers.Register(this);
            _lock = InputSourceIdentifier.DefaultInputSource.SetInputLock(_playerId, PlayerLockState.NonPause);
            _active = true;
            Mod.Log($"DIAG menu active, {PickerBridge.Entries.Count} entries");
        }

        /// <summary>
        /// Releases the lock and unregisters. Safe inside TakeInput: the game iterates a copy of the
        /// consumer list. (Returning Terminated only swallows the current press; it does not unregister.)
        /// </summary>
        private void Close()
        {
            _active = false;
            InputSourceIdentifier.DefaultInputSource?.ReleaseLock(_playerId, _lock);
            _lock = default;
            LocalInputSourceConsumers.Remove(this);
            PickerBridge.MarkClosed();
        }

        public InputConsumerState TakeInput(int player_id, InputState state)
        {
            if (!_active)
                return InputConsumerState.NotConsumed;
            if (player_id != _playerId)
                return InputConsumerState.NotConsumed;
            // The press that opened the menu must not also act in it.
            if (_skipFirstInput)
            {
                _skipFirstInput = false;
                return InputConsumerState.Consumed;
            }

            var entries = PickerBridge.Entries;
            int count = entries?.Count ?? 0;

            if (state.IsCancellingMenu || state.MenuTrigger == ButtonState.Pressed)
            {
                Close();
                return InputConsumerState.Terminated;
            }
            if (count > 0 && (state.IsAdvancingMenu || state.InteractAction == ButtonState.Pressed))
            {
                PickerBridge.Picked = entries[_cursor];
                Close();
                return InputConsumerState.Terminated;
            }
            if (state.MenuUp == ButtonState.Pressed)
                _cursor = MenuCursor.Move(_cursor, -1, count);
            else if (state.MenuDown == ButtonState.Pressed)
                _cursor = MenuCursor.Move(_cursor, 1, count);
            _top = MenuCursor.ScrollTop(_cursor, _top, VisibleRows);
            return InputConsumerState.Consumed;
        }

        private static Texture2D _background;

        private static Texture2D Solid(Color color)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, color);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (!_active || PickerBridge.Entries == null)
                return;

            var entries = PickerBridge.Entries;
            int fontSize = Mathf.Max(14, Screen.height / 40);
            float rowHeight = fontSize * 1.5f;
            float width = fontSize * 22f;
            float height = rowHeight * (VisibleRows + 3);
            var area = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);

            var label = new GUIStyle(GUI.skin.label) { fontSize = fontSize };
            var right = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            var box = new GUIStyle(GUI.skin.box) { fontSize = fontSize };

            if (_background == null)
                _background = Solid(new Color(0.08f, 0.08f, 0.1f, 1f));
            GUI.DrawTexture(area, _background);
            GUI.Box(area, "Pick a blueprint", box);
            float x = area.x + fontSize, y = area.y + rowHeight, w = area.width - 2 * fontSize;

            if (entries.Count == 0)
            {
                GUI.Label(new Rect(x, y, w, rowHeight), "No blueprints available", label);
            }
            else
            {
                int end = Mathf.Min(entries.Count, _top + VisibleRows);
                for (int i = _top; i < end; i++)
                {
                    var e = entries[i];
                    string marker = i == _cursor ? "> " : "   ";
                    string current = e.Appliance == PickerBridge.CurrentAppliance ? " (current)" : "";
                    var row = new Rect(x, y + (i - _top) * rowHeight, w, rowHeight);
                    GUI.Label(row, marker + e.Name + current, label);
                    GUI.Label(row, "$" + e.Price, right);
                }
            }

            GUI.Label(new Rect(x, area.yMax - rowHeight * 1.2f, w, rowHeight), "[Confirm] pick   [Back] cancel", label);
        }
    }
}
