using System.Reflection;
using Kitchen;
using Kitchen.Modules;

namespace PlateUpModLoader
{
    /// <summary>The game's pause menu with a "Mods" button above the gap before Continue.</summary>
    public class ModsMainMenu : MainMenu
    {
        private int _playerId;
        private bool _added;

        /// <summary>
        /// Takes over <paramref name="original"/>, including its event handlers: the game connects those only
        /// when it creates its menus, so a menu swapped in later would otherwise have dead buttons.
        /// </summary>
        public ModsMainMenu(MainMenu original) : base(original.Container, original.ModuleList)
        {
            foreach (var field in typeof(Menu<MenuAction>).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                field.SetValue(this, field.GetValue(original));
        }

        public override void Setup(int player_id)
        {
            _playerId = player_id;
            _added = false;
            base.Setup(player_id);
        }

        // MainMenu.Setup adds one spacer, right before Continue. Our button goes in front of it.
        protected override TElement New<TElement>(bool add_to_module_list = true)
        {
            if (!_added && typeof(TElement) == typeof(SpacerElement))
            {
                _added = true;
                AddButton(LoaderHost.Instance?.Updater?.BadgeText ?? "Mods", _ => OpenWindow());
            }
            return base.New<TElement>(add_to_module_list);
        }

        private void OpenWindow()
        {
            int player = _playerId;
            RequestAction(PauseMenuAction.CloseMenu); // releases the menu's own lock first
            LoaderWindow.Open(player);
        }
    }
}
