using System.Collections.Generic;
using Controllers;
using Kitchen;
using KitchenData;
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
        // Windows' default keyboard repeat: 500 ms delay, ~30 repeats per second.
        private const float RepeatDelay = 0.5f;
        private const float RepeatInterval = 1f / 30f;
        // Snapshots render a prefab with a camera; spread the first ones over a few frames.
        private const int IconsPerFrame = 2;

        // Appliance ID -> its picture, or null when there is none; those are tried again the next time the
        // menu opens. The game caches the textures too.
        private static readonly Dictionary<int, Texture2D> Icons = new Dictionary<int, Texture2D>();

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
        private int _playerId;
        private InputLock.Lock _lock;
        private int _cursor;
        private int _top;
        private KeyRepeat _up;
        private KeyRepeat _down;

        private void Update()
        {
            switch (PickerFlow.Menu(_active, PickerBridge.IsOpen, PickerBridge.CloseRequested, PickerBridge.Entries != null, OwnerPresent(),
                InputSourceIdentifier.DefaultInputSource != null))
            {
                case MenuStep.Free:
                    PickerBridge.MarkClosed();
                    break;
                case MenuStep.Activate:
                    Activate();
                    break;
                case MenuStep.Close:
                    Close();
                    break;
            }
            if (_active)
                LoadVisibleIcons();
        }

        private bool OwnerPresent()
        {
            var source = InputSourceIdentifier.DefaultInputSource;
            // IsPlayerDisconnected is false for a player it doesn't know, so both checks are needed.
            return source != null && source.GetCurrentInputData(_playerId, out _) && !source.IsPlayerDisconnected(_playerId);
        }

        private void LoadVisibleIcons()
        {
            var entries = PickerBridge.Entries;
            int loaded = 0;
            int end = Mathf.Min(entries.Count, _top + VisibleRows);
            for (int i = _top; i < end && loaded < IconsPerFrame; i++)
            {
                int id = entries[i].Appliance;
                if (Icons.ContainsKey(id))
                    continue;
                Icons[id] = Snapshot(id);
                loaded++;
            }
        }

        /// <summary>A picture that failed to load, or whose texture the game destroyed, gets another try.</summary>
        private static void ForgetMissingIcons()
        {
            var missing = new List<int>();
            foreach (var icon in Icons)
                if (icon.Value == null) // also true for a destroyed texture
                    missing.Add(icon.Key);
            foreach (int id in missing)
                Icons.Remove(id);
        }

        private static Texture2D Snapshot(int applianceId)
        {
            try
            {
                var prefab = GameData.Main.GetPrefab(applianceId);
                return prefab != null ? PrefabSnapshot.GetSnapshot(prefab) : null;
            }
            catch (System.Exception e)
            {
                Mod.Log($"No picture for appliance {applianceId}: {e.Message}");
                return null;
            }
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
            ForgetMissingIcons();
            _up = new KeyRepeat(RepeatDelay, RepeatInterval);
            _down = new KeyRepeat(RepeatDelay, RepeatInterval);
            LocalInputSourceConsumers.Register(this);
            _lock = InputSourceIdentifier.DefaultInputSource.SetInputLock(_playerId, PlayerLockState.NonPause);
            _active = true;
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
            float dt = Time.unscaledDeltaTime;
            int up = _up.Update(IsDown(state.MenuUp), dt);
            int down = _down.Update(IsDown(state.MenuDown), dt);
            // A single press wraps around the list; auto-repeat stops at its ends.
            if (up > 0)
                _cursor = state.MenuUp == ButtonState.Pressed ? MenuCursor.Move(_cursor, -1, count) : MenuCursor.Clamp(_cursor, -up, count);
            else if (down > 0)
                _cursor = state.MenuDown == ButtonState.Pressed ? MenuCursor.Move(_cursor, 1, count) : MenuCursor.Clamp(_cursor, down, count);
            _top = MenuCursor.ScrollTop(_cursor, _top, VisibleRows);
            return InputConsumerState.Consumed;
        }

        private static bool IsDown(ButtonState b) => b == ButtonState.Pressed || b == ButtonState.Held;

        private static Texture2D _background;

        private static Texture2D Solid(Color color)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, color);
            t.Apply();
            return t;
        }

        private GUIStyle _label, _right, _box;
        private int _styledFor;

        private void EnsureStyles(int fontSize)
        {
            if (_styledFor == fontSize)
                return;
            _styledFor = fontSize;
            _label = new GUIStyle(GUI.skin.label) { fontSize = fontSize, alignment = TextAnchor.MiddleLeft };
            _right = new GUIStyle(_label) { alignment = TextAnchor.MiddleRight };
            _box = new GUIStyle(GUI.skin.box) { fontSize = fontSize };
        }

        private void OnGUI()
        {
            if (!_active || PickerBridge.Entries == null)
                return;

            var entries = PickerBridge.Entries;
            int fontSize = Mathf.Max(14, Screen.height / 40);
            float rowHeight = Mathf.Max(fontSize * 1.5f, 36f);
            float iconSize = rowHeight - 4f;
            float width = fontSize * 22f;
            float height = rowHeight * (VisibleRows + 3);
            var area = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);

            EnsureStyles(fontSize);

            if (_background == null)
                _background = Solid(new Color(0.08f, 0.08f, 0.1f, 1f));
            GUI.DrawTexture(area, _background);
            GUI.Box(area, "Pick a blueprint", _box);
            float x = area.x + fontSize, y = area.y + rowHeight, w = area.width - 2 * fontSize;

            if (entries.Count == 0)
            {
                GUI.Label(new Rect(x, y, w, rowHeight), "No blueprints available", _label);
            }
            else
            {
                int end = Mathf.Min(entries.Count, _top + VisibleRows);
                for (int i = _top; i < end; i++)
                {
                    var e = entries[i];
                    string marker = i == _cursor ? "> " : "   ";
                    string current = e.Appliance == PickerBridge.CurrentAppliance ? " (current)" : "";
                    float rowY = y + (i - _top) * rowHeight;
                    float markerWidth = fontSize * 1.2f;
                    GUI.Label(new Rect(x, rowY, markerWidth, rowHeight), marker, _label);
                    if (Icons.TryGetValue(e.Appliance, out var icon) && icon != null)
                        GUI.DrawTexture(new Rect(x + markerWidth, rowY + 2f, iconSize, iconSize), icon, ScaleMode.ScaleToFit);
                    float textX = x + markerWidth + iconSize + fontSize * 0.5f;
                    var row = new Rect(textX, rowY, x + w - textX, rowHeight);
                    GUI.Label(row, e.Name + current, _label);
                    GUI.Label(row, "$" + e.Price, _right);
                }
            }

            GUI.Label(new Rect(x, area.yMax - rowHeight * 1.2f, w, rowHeight), "[Confirm] pick   [Back] cancel", _label);
        }
    }
}
