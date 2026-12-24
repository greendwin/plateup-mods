using System.Reflection;
using Kitchen;
using PlateUpModLoader.Core;

namespace PlateUpModLoader
{
    /// <summary>The game's pause menu with a "Mod Loader" button on top.</summary>
    public class ModsMainMenu : MainMenu
    {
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
            AddButton(LoaderHost.Instance?.Updater?.MenuLabel ?? Badge.MenuName, _ => OpenWindow(player_id));
            base.Setup(player_id);
        }

        private void OpenWindow(int player)
        {
            RequestAction(PauseMenuAction.CloseMenu); // releases the menu's own lock first
            LoaderWindow.Open(player);
        }
    }
}
