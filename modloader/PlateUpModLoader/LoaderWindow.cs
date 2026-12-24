using System;
using System.Collections.Generic;
using Controllers;
using PlateUpModLoader.Core;
using UnityEngine;

namespace PlateUpModLoader
{
    /// <summary>
    /// The mod manager: an IMGUI panel over the game. The mouse always works. Opened for a player, it also locks
    /// that player and consumes their input (like Blue Shop's picker); closing always releases both.
    /// </summary>
    public class LoaderWindow : MonoBehaviour, IInputConsumer
    {
        private const int MaxVisibleRows = 8;
        private const float RepeatDelay = 0.5f;
        private const float RepeatInterval = 0.1f;

        private static LoaderWindow _instance;

        public static bool IsOpen => _instance != null && _instance._open;

        /// <summary>Controller mode: this player drives the window instead of their character.</summary>
        public static void Open(int playerId)
        {
            if (_instance == null || _instance._open) return;
            _instance.Show();
            _instance.TakeControl(playerId);
        }

        /// <summary>Mouse mode: no player is locked.</summary>
        public static void OpenMouse()
        {
            if (_instance != null && !_instance._open) _instance.Show();
        }

        public static void Close()
        {
            if (IsOpen) _instance.Hide();
        }

        private Updater _updater;
        private bool _open;
        private bool _hasPlayer;
        private bool _skipFirstInput;
        private int _playerId;
        private InputLock.Lock _lock;
        private int _row; // the last one, after the mods, is the "Check now" button
        private int _action;
        private int _top;
        private int _visible = MaxVisibleRows;
        private KeyRepeat _up, _down;
        private bool _cursorWasVisible;
        private CursorLockMode _cursorWasLocked;

        internal void Init(Updater updater)
        {
            _updater = updater;
            _instance = this;
        }

        private void Show()
        {
            _open = true;
            _row = _action = _top = 0;
            _cursorWasVisible = Cursor.visible;
            _cursorWasLocked = Cursor.lockState;
        }

        private void TakeControl(int playerId)
        {
            var source = InputSourceIdentifier.DefaultInputSource;
            if (source == null) return;
            _playerId = playerId;
            _skipFirstInput = true;
            _up = new KeyRepeat(RepeatDelay, RepeatInterval);
            _down = new KeyRepeat(RepeatDelay, RepeatInterval);
            LocalInputSourceConsumers.Register(this);
            _lock = source.SetInputLock(playerId, PlayerLockState.NonPause);
            _hasPlayer = true;
        }

        private void Hide()
        {
            _open = false;
            Cursor.visible = _cursorWasVisible;
            Cursor.lockState = _cursorWasLocked;
            if (!_hasPlayer) return;
            _hasPlayer = false;
            InputSourceIdentifier.DefaultInputSource?.ReleaseLock(_playerId, _lock);
            _lock = default;
            LocalInputSourceConsumers.Remove(this);
        }

        private void OnDisable()
        {
            if (_open) Hide();
        }

        private void LateUpdate()
        {
            if (!_open) return;
            // The player left (e.g. a platform sign-out): nobody could press Back.
            if (_hasPlayer && !(InputSourceIdentifier.DefaultInputSource?.GetCurrentInputData(_playerId, out _) ?? false))
            {
                Hide();
                return;
            }
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        // ---- controller -----------------------------------------------------------------

        public InputConsumerState TakeInput(int player_id, InputState state)
        {
            if (!_open || !_hasPlayer || player_id != _playerId)
                return InputConsumerState.NotConsumed;
            // The press that opened the window must not also act in it.
            if (_skipFirstInput)
            {
                _skipFirstInput = false;
                return InputConsumerState.Consumed;
            }
            if (state.IsCancellingMenu)
            {
                Hide();
                return InputConsumerState.Terminated;
            }

            int count = _updater.Rows.Count + 1;
            ClampSelection();
            float dt = Time.unscaledDeltaTime;
            int up = _up.Update(IsDown(state.MenuUp), dt);
            int down = _down.Update(IsDown(state.MenuDown), dt);
            int before = _row;
            // A single press wraps around the list; auto-repeat stops at its ends.
            if (up > 0)
                _row = state.MenuUp == ButtonState.Pressed ? MenuCursor.Move(_row, -1, count) : MenuCursor.Clamp(_row, -up, count);
            else if (down > 0)
                _row = state.MenuDown == ButtonState.Pressed ? MenuCursor.Move(_row, 1, count) : MenuCursor.Clamp(_row, down, count);
            if (_row != before) _action = 0;
            if (_row < count - 1) _top = MenuCursor.ScrollTop(_row, _top, _visible);

            var commands = SelectedCommands();
            if (state.MenuLeft == ButtonState.Pressed) _action = MenuCursor.Clamp(_action, -1, commands.Count);
            else if (state.MenuRight == ButtonState.Pressed) _action = MenuCursor.Clamp(_action, 1, commands.Count);

            if (state.IsAdvancingMenu || state.InteractAction == ButtonState.Pressed)
            {
                if (_row == count - 1) _updater.CheckNow();
                else if (commands.Count > 0) _updater.Run(_updater.Rows[_row].Id, commands[_action]);
            }
            return InputConsumerState.Consumed;
        }

        private static bool IsDown(ButtonState b) => b == ButtonState.Pressed || b == ButtonState.Held;

        private static readonly List<ModCommand> NoCommands = new List<ModCommand>();

        private List<ModCommand> SelectedCommands() =>
            _row < _updater.Rows.Count ? _updater.Rows[_row].Commands : NoCommands;

        /// <summary>The rows and their commands change while the window is open.</summary>
        private void ClampSelection()
        {
            _row = MenuCursor.Clamp(_row, 0, _updater.Rows.Count + 1);
            _action = RowCursor.ClampAction(_action, SelectedCommands().Count);
        }

        // ---- drawing --------------------------------------------------------------------

        private static Texture2D _background, _selection;

        private static Texture2D Solid(Color color)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, color);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (!_open) return;
            if (_background == null) _background = Solid(new Color(0.08f, 0.08f, 0.1f, 1f));
            if (_selection == null) _selection = Solid(new Color(0.2f, 0.24f, 0.34f, 1f));
            ClampSelection();

            var rows = _updater.Rows;
            int font = Mathf.Max(14, Screen.height / 40);
            int smallFont = Mathf.Max(11, font * 7 / 10);
            float line = font * 1.5f;
            float rowHeight = line + smallFont * 1.6f + font * 0.3f;
            float chrome = line * 3.4f; // the header, the footer and the margins
            _visible = Mathf.Clamp(Mathf.FloorToInt((Screen.height * 0.94f - chrome) / rowHeight), 1, MaxVisibleRows);
            _top = Mathf.Clamp(_top, 0, Mathf.Max(0, rows.Count - _visible));
            float width = Mathf.Min(font * 44f, Screen.width * 0.96f);
            float height = chrome + rowHeight * Mathf.Min(_visible, Mathf.Max(1, rows.Count));
            var area = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);

            var name = new GUIStyle(GUI.skin.label) { fontSize = font, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            var small = new GUIStyle(name) { fontSize = smallFont };
            small.normal.textColor = new Color(0.75f, 0.75f, 0.78f);
            var error = new GUIStyle(small);
            error.normal.textColor = new Color(1f, 0.42f, 0.38f);
            var button = new GUIStyle(GUI.skin.button) { fontSize = smallFont };

            // Clicks run after drawing, because a command replaces the rows.
            Action click = null;

            GUI.DrawTexture(area, _background);
            GUI.Box(area, GUIContent.none);
            float x = area.x + font, w = area.width - 2f * font;

            string title = $"{Mod.Name} {Mod.Version}";
            if (_updater.BadgeText != Badge.Label(0, false)) title += "   " + _updater.BadgeText;
            float closeWidth = font * 4f;
            GUI.Label(new Rect(x, area.y + line * 0.2f, w - closeWidth, line), title, name);
            if (GUI.Button(new Rect(x + w - closeWidth, area.y + line * 0.25f, closeWidth, line * 0.9f), "Close", button)) click = Hide;

            float y = area.y + line * 1.4f;
            if (Event.current.type == EventType.ScrollWheel && area.Contains(Event.current.mousePosition))
            {
                _top = Mathf.Clamp(_top + (Event.current.delta.y > 0 ? 1 : -1), 0, Mathf.Max(0, rows.Count - _visible));
                Event.current.Use();
            }

            int end = Mathf.Min(rows.Count, _top + _visible);
            for (int i = _top; i < end; i++)
            {
                var row = rows[i];
                var rect = new Rect(x, y + (i - _top) * rowHeight, w, rowHeight);
                bool selected = _hasPlayer && i == _row;
                if (selected) GUI.DrawTexture(rect, _selection);

                // Buttons, right to left.
                float buttonWidth = smallFont * 6f, gap = smallFont * 0.4f, right = rect.xMax - gap;
                for (int c = row.Commands.Count - 1; c >= 0; c--)
                {
                    var command = row.Commands[c];
                    right -= buttonWidth;
                    if (DrawButton(new Rect(right, rect.y + (rowHeight - line) / 2f, buttonWidth, line), Text(command), button,
                        !row.Busy, selected && c == _action))
                        click = () => _updater.Run(row.Id, command);
                    right -= gap;
                }

                float textX = rect.x + gap, textWidth = right - textX, nameWidth = textWidth * 0.5f;
                GUI.Label(new Rect(textX, rect.y, nameWidth, line), row.Name, name);
                GUI.Label(new Rect(textX + nameWidth, rect.y, textWidth - nameWidth, line), Versions(row) + "   " + (row.Busy ? "Working..." : Text(row.Status)), small);
                GUI.Label(new Rect(textX, rect.y + line, textWidth, smallFont * 1.6f), row.Error ?? row.Description ?? "", row.Error != null ? error : small);
            }
            if (rows.Count > _visible)
                GUI.Label(new Rect(x, area.yMax - line * 1.9f, w, smallFont * 1.6f), $"{_top + 1}-{end} of {rows.Count}", small);

            float footer = area.yMax - line * 1.2f, checkWidth = smallFont * 8f;
            bool canCheck = !_updater.IsChecking && !Updater.DayInProgress;
            if (DrawButton(new Rect(x + w - checkWidth, footer, checkWidth, line), _updater.IsChecking ? "Checking..." : "Check now", button,
                canCheck, _hasPlayer && _row == rows.Count))
                click = _updater.CheckNow;
            string checkedAt = _updater.LastCheckUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "never";
            string status = "Last check: " + checkedAt + (_updater.LastError == null ? "" : " | " + _updater.LastError);
            GUI.Label(new Rect(x, footer, w - checkWidth - font, line), status, _updater.LastError == null ? small : error);

            click?.Invoke();
        }

        private static bool DrawButton(Rect rect, string text, GUIStyle style, bool enabled, bool highlighted)
        {
            var enabledBefore = GUI.enabled;
            var colorBefore = GUI.backgroundColor;
            GUI.enabled = enabled;
            if (highlighted) GUI.backgroundColor = new Color(1f, 0.75f, 0.2f);
            bool clicked = GUI.Button(rect, text, style);
            GUI.backgroundColor = colorBefore;
            GUI.enabled = enabledBefore;
            return clicked;
        }

        private static string Versions(ModRow row)
        {
            if (row.InstalledVersion == null) return row.AvailableVersion;
            return row.AvailableVersion == null ? row.InstalledVersion : row.InstalledVersion + " → " + row.AvailableVersion;
        }

        private static string Text(ModStatus status)
        {
            switch (status)
            {
                case ModStatus.RestartToApply: return "Restart to apply";
                case ModStatus.Failed: return "Failed to load";
                case ModStatus.NotManaged: return "Not managed";
                default: return status.ToString();
            }
        }

        private static string Text(ModCommand command) => command == ModCommand.RollBack ? "Roll back" : command.ToString();
    }
}
