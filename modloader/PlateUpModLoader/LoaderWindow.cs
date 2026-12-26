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
        private const int FirstMod = 1;
        private const float RepeatDelay = 0.5f;
        private const float RepeatInterval = 0.1f;

        private static LoaderWindow _instance;

        public static bool IsOpen => _instance != null && _instance._open;

        /// <summary>Controller mode: this player drives the window instead of their character.</summary>
        public static void Open(int playerId)
        {
            if (_instance == null) return;
            if (!_instance._open) _instance.Show(); // else F7 opened it, and this player takes it over
            if (!_instance._hasPlayer) _instance.TakeControl(playerId);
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
        private List<ModRow> _rows = new List<ModRow>(); // what the window lists, refreshed before every use
        private bool _open;
        private bool _hasPlayer;
        private bool _skipFirstInput;
        private int _playerId;
        private InputLock.Lock _lock;
        private int _row; // top to bottom: 0 is Close, then the mods from FirstMod, then Check now
        private int _action;
        private int _top;
        private int _visible = MaxVisibleRows;
        private KeyRepeat _up, _down;
        private readonly RemoveGuard _guard = new RemoveGuard();
        private bool _armedByMouse;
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
            _row = FirstMod;
            _action = _top = 0;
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
            _guard.Reset();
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
            // The player signed out or their controller is unplugged: nobody could press Back.
            if (_hasPlayer && !PlayerPresent())
            {
                Hide();
                return;
            }
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        private bool PlayerPresent()
        {
            var source = InputSourceIdentifier.DefaultInputSource;
            // IsPlayerDisconnected is false for a player it doesn't know, so both checks are needed.
            return source != null && source.GetCurrentInputData(_playerId, out _) && !source.IsPlayerDisconnected(_playerId);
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

            RefreshRows();
            int count = CheckNowRow + 1;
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
            if (_row < CheckNowRow) _top = MenuCursor.ScrollTop(Mathf.Max(0, _row - FirstMod), _top, _visible);

            var commands = SelectedCommands();
            if (state.MenuLeft == ButtonState.Pressed) _action = MenuCursor.Clamp(_action, -1, commands.Count);
            else if (state.MenuRight == ButtonState.Pressed) _action = MenuCursor.Clamp(_action, 1, commands.Count);

            if (state.IsAdvancingMenu || state.InteractAction == ButtonState.Pressed)
            {
                if (_row == 0)
                {
                    Hide();
                    return InputConsumerState.Terminated;
                }
                if (_row == CheckNowRow) _updater.CheckNow();
                else if (commands.Count > 0) Press(_rows[_row - FirstMod].Id, commands[_action], false);
            }
            return InputConsumerState.Consumed;
        }

        private static bool IsDown(ButtonState b) => b == ButtonState.Pressed || b == ButtonState.Held;

        private static readonly List<ModCommand> NoCommands = new List<ModCommand>();

        private List<ModCommand> SelectedCommands() =>
            _row >= FirstMod && _row < CheckNowRow ? _rows[_row - FirstMod].Commands : NoCommands;

        private int CheckNowRow => FirstMod + _rows.Count;

        /// <summary>The rows and their commands change while the window is open.</summary>
        private void RefreshRows()
        {
            _rows = _updater.Rows.FindAll(IsWorthShowing);
            _row = MenuCursor.Clamp(_row, 0, CheckNowRow + 1);
            _action = RowCursor.ClampAction(_action, SelectedCommands().Count);
            if (_guard.ArmedId != null && !StillArmed()) _guard.Reset();
        }

        private void Press(string id, ModCommand command, bool mouse)
        {
            _armedByMouse = mouse;
            if (_guard.Press(id, command, Time.unscaledTime)) _updater.Run(id, command);
        }

        /// <summary>False once the armed Remove is gone, or the controller has moved to another button. OnGUI does the same for the mouse.</summary>
        private bool StillArmed()
        {
            int index = _rows.FindIndex(r => r.Id == _guard.ArmedId);
            if (index < 0 || _rows[index].Busy || !_rows[index].Commands.Contains(ModCommand.Remove)) return false;
            return _armedByMouse || (index == _row - FirstMod && _rows[index].Commands[_action] == ModCommand.Remove);
        }

        /// <summary>The title already names the loader and its version, so its own row shows only when there is more to say.</summary>
        private static bool IsWorthShowing(ModRow row) =>
            row.Id != ModsFolder.LoaderId || row.Status != ModStatus.Enabled || row.Busy || row.Error != null
            || row.AvailableVersion != null || row.Commands.Count > 0;

        // ---- drawing --------------------------------------------------------------------

        private static readonly Color PanelColor = new Color(0.09f, 0.10f, 0.13f, 0.98f);
        private static readonly Color CardColor = new Color(0.14f, 0.155f, 0.195f);
        private static readonly Color SelectedCardColor = new Color(0.19f, 0.22f, 0.29f);
        private static readonly Color ButtonColor = new Color(0.24f, 0.265f, 0.33f);
        private static readonly Color PrimaryButtonColor = new Color(0.16f, 0.40f, 0.72f);
        private static readonly Color DangerButtonColor = new Color(0.70f, 0.20f, 0.18f);
        private static readonly Color TextColor = new Color(0.95f, 0.95f, 0.97f);
        private static readonly Color MutedColor = new Color(0.64f, 0.67f, 0.74f);
        private static readonly Color Green = new Color(0.42f, 0.85f, 0.50f);
        private static readonly Color Amber = new Color(1f, 0.76f, 0.30f);
        private static readonly Color Blue = new Color(0.47f, 0.75f, 1f);
        private static readonly Color Red = new Color(1f, 0.47f, 0.43f);

        private GUIStyle _bold, _text, _centered;
        private int _styledFor;
        private float _statusWidth, _buttonWidth;

        /// <summary>Two sizes only: bold for names, and one slightly smaller for everything else.</summary>
        private void EnsureStyles(int font)
        {
            if (_styledFor == font) return;
            _styledFor = font;
            _bold = new GUIStyle
            {
                font = GUI.skin.font, fontSize = font, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip,
            };
            _bold.normal.textColor = Color.white; // Label() tints it
            _text = new GUIStyle(_bold) { fontSize = Mathf.RoundToInt(font * 0.86f), fontStyle = FontStyle.Normal };
            _centered = new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };

            // Columns as wide as their longest text, so they line up and don't move when a row changes.
            _statusWidth = Width(_text, "Working...");
            foreach (ModStatus status in Enum.GetValues(typeof(ModStatus)))
                _statusWidth = Mathf.Max(_statusWidth, Width(_text, Text(status)));
            _statusWidth += font * 1.2f;
            _buttonWidth = Width(_text, ReallyRemove);
            foreach (ModCommand command in Enum.GetValues(typeof(ModCommand)))
                _buttonWidth = Mathf.Max(_buttonWidth, Width(_text, Text(command)));
            _buttonWidth += font * 1.2f;
        }

        private void OnGUI()
        {
            if (!_open) return;
            RefreshRows();

            int font = Mathf.Max(14, Screen.height / 46);
            EnsureStyles(font);

            float pad = font, gap = font * 0.5f;
            float line = font * 1.35f, controlHeight = font * 1.7f;
            float cardHeight = line * 2f + gap * 1.2f, rowStep = cardHeight + gap * 0.7f;
            float header = pad + controlHeight + gap, footer = gap + controlHeight + pad;

            _visible = Mathf.Clamp(Mathf.FloorToInt((Screen.height * 0.94f - header - footer) / rowStep), 1, MaxVisibleRows);
            _top = Mathf.Clamp(_top, 0, Mathf.Max(0, _rows.Count - _visible));

            int slots = 2;
            foreach (var row in _rows) slots = Mathf.Max(slots, row.Commands.Count);
            float buttonsWidth = slots * _buttonWidth + (slots - 1) * gap;
            float width = Mathf.Min(2f * pad + font * 29f + _statusWidth + buttonsWidth + 4f * gap, Screen.width * 0.96f);
            float height = header + rowStep * Mathf.Min(_visible, Mathf.Max(1, _rows.Count)) + footer;
            var area = new Rect(Mathf.Round((Screen.width - width) / 2f), Mathf.Round((Screen.height - height) / 2f), width, height);
            float x = area.x + pad, w = width - 2f * pad;

            // Clicks run after drawing, because a command replaces the rows.
            Action click = null;

            Fill(area, PanelColor, font * 0.6f);

            // Header: the title, what is pending, Close.
            float y = area.y + pad;
            string title = Mod.Name;
            float titleWidth = Width(_bold, title), versionWidth = Width(_text, Mod.Version);
            Label(new Rect(x, y, titleWidth, controlHeight), title, _bold, TextColor);
            Label(new Rect(x + titleWidth + gap, y, versionWidth, controlHeight), Mod.Version, _text, MutedColor);
            float noteX = x + titleWidth + versionWidth + gap * 4f;
            if (_updater.Pending != null)
                Label(new Rect(noteX, y, x + w - _buttonWidth - gap - noteX, controlHeight), _updater.Pending, _text, Amber);
            if (Button(new Rect(x + w - _buttonWidth, y, _buttonWidth, controlHeight), "Close", ButtonColor, true, _hasPlayer && _row == 0)) click = Hide;

            y = area.y + header;
            if (Event.current.type == EventType.ScrollWheel && area.Contains(Event.current.mousePosition))
            {
                _top = Mathf.Clamp(_top + (Event.current.delta.y > 0 ? 1 : -1), 0, Mathf.Max(0, _rows.Count - _visible));
                Event.current.Use();
            }

            if (_rows.Count == 0)
                Label(new Rect(x, y, w, cardHeight), "The list of mods is not here yet.", _text, MutedColor);

            bool mouseOnArmed = false;
            int end = Mathf.Min(_rows.Count, _top + _visible);
            for (int i = _top; i < end; i++)
            {
                var row = _rows[i];
                var card = new Rect(x, y + (i - _top) * rowStep, w, cardHeight);
                bool selected = _hasPlayer && i == _row - FirstMod;
                Fill(card, selected ? SelectedCardColor : CardColor, font * 0.35f);

                // Right: the commands, each in its own slot so the same command lines up between rows.
                float buttonsX = card.xMax - gap - buttonsWidth;
                float controlY = card.y + (cardHeight - controlHeight) / 2f;
                for (int c = 0; c < row.Commands.Count; c++)
                {
                    var command = row.Commands[c];
                    var rect = new Rect(buttonsX + c * (_buttonWidth + gap), controlY, _buttonWidth, controlHeight);
                    var color = command == ModCommand.Install || command == ModCommand.Update || command == ModCommand.Enable ? PrimaryButtonColor : ButtonColor;
                    bool armed = command == ModCommand.Remove && row.Id == _guard.ArmedId;
                    if (armed)
                    {
                        color = DangerButtonColor;
                        mouseOnArmed = rect.Contains(Event.current.mousePosition);
                    }
                    if (Button(rect, armed ? ReallyRemove : Text(command), color, !row.Busy, selected && c == _action))
                        click = () => Press(row.Id, command, true);
                }

                // Middle: the status.
                var statusColor = row.Busy ? Blue : ColorOf(row.Status);
                var pill = new Rect(buttonsX - gap * 1.5f - _statusWidth, card.y + (cardHeight - line) / 2f, _statusWidth, line);
                Fill(pill, new Color(statusColor.r, statusColor.g, statusColor.b, 0.16f), line / 2f);
                Label(pill, row.Busy ? "Working..." : Text(row.Status), _centered, statusColor);

                // Left: the name with its version, and the description or the last error below.
                float textX = card.x + gap * 1.5f, textWidth = pill.x - gap - textX;
                string name = ShortName(row.Name), about = row.Error ?? row.Description;
                float nameY = string.IsNullOrEmpty(about) ? card.y + (cardHeight - line) / 2f : card.y + gap * 0.6f;
                float nameWidth = Mathf.Min(Width(_bold, name), textWidth);
                bool here = row.Status != ModStatus.NotInstalled && row.Status != ModStatus.Disabled;
                Label(new Rect(textX, nameY, nameWidth, line), name, _bold, here ? TextColor : MutedColor);
                Label(new Rect(textX + nameWidth + gap, nameY, Mathf.Max(0f, textWidth - nameWidth - gap), line), Versions(row), _text,
                    row.InstalledVersion != null && row.AvailableVersion != null ? Blue : MutedColor);
                if (!string.IsNullOrEmpty(about))
                    Label(new Rect(textX, nameY + line, textWidth, line), about, _text, row.Error != null ? Red : MutedColor);
            }

            // The mouse has left the button it armed, or the list has scrolled from under it.
            if (_armedByMouse && !mouseOnArmed && Event.current.type == EventType.Repaint) _guard.Reset();

            // Footer: the last check, its error, Check now.
            y = area.yMax - pad - controlHeight;
            string checkText = _updater.IsChecking ? "Checking..." : "Check now";
            float checkWidth = Mathf.Max(_buttonWidth, Width(_text, "Checking...") + font * 1.2f);
            if (Button(new Rect(x + w - checkWidth, y, checkWidth, controlHeight), checkText, ButtonColor,
                !_updater.IsChecking && !Updater.DayInProgress, _hasPlayer && _row == CheckNowRow))
                click = _updater.CheckNow;
            string checkedAt = "Last check: " + LastCheck(_updater.LastCheckUtc);
            if (_rows.Count > _visible) checkedAt = $"{_top + 1}-{end} of {_rows.Count}     " + checkedAt;
            float checkedWidth = Width(_text, checkedAt);
            Label(new Rect(x, y, checkedWidth, controlHeight), checkedAt, _text, MutedColor);
            string problem = _updater.ReadOnlyReason ?? _updater.LastError;
            if (problem != null)
                Label(new Rect(x + checkedWidth + gap * 2f, y, Mathf.Max(0f, w - checkedWidth - checkWidth - gap * 4f), controlHeight), problem, _text, Red);

            click?.Invoke();
        }

        private static float Width(GUIStyle style, string text) => Mathf.Ceil(style.CalcSize(new GUIContent(text)).x) + 1f;

        private static void Label(Rect rect, string text, GUIStyle style, Color color)
        {
            var before = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(rect, text, style);
            GUI.contentColor = before;
        }

        private static void Fill(Rect rect, Color color, float radius) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);

        private bool Button(Rect rect, string text, Color color, bool enabled, bool highlighted)
        {
            float radius = rect.height * 0.2f;
            if (!enabled) color.a = 0.4f;
            else if (rect.Contains(Event.current.mousePosition)) color = Color.Lerp(color, Color.white, 0.15f);
            Fill(rect, color, radius);
            if (highlighted)
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, Amber, Mathf.Max(2f, rect.height * 0.07f), radius);
            Label(rect, text, _centered, enabled ? TextColor : MutedColor);
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static Color ColorOf(ModStatus status)
        {
            switch (status)
            {
                case ModStatus.Enabled: return Green;
                case ModStatus.RestartToApply: return Amber;
                case ModStatus.New: return Blue;
                case ModStatus.Failed: return Red;
                default: return MutedColor;
            }
        }

        /// <summary>Every mod here is a "PlateUp Something"; the first word only makes the list harder to scan.</summary>
        private static string ShortName(string name)
        {
            const string prefix = "PlateUp ";
            return name.StartsWith(prefix, StringComparison.Ordinal) && name.Length > prefix.Length ? name.Substring(prefix.Length) : name;
        }

        private static string LastCheck(DateTime? utc)
        {
            if (utc == null) return "never";
            var local = utc.Value.ToLocalTime();
            return local.ToString(local.Date == DateTime.Today ? "HH:mm" : "yyyy-MM-dd HH:mm");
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
                case ModStatus.NotInstalled: return "Not installed";
                case ModStatus.Failed: return "Failed to load";
                case ModStatus.NotManaged: return "Not managed";
                default: return status.ToString();
            }
        }

        private const string ReallyRemove = "Really remove?";

        private static string Text(ModCommand command) => command == ModCommand.RollBack ? "Roll back" : command.ToString();
    }
}
