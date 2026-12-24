using System;
using System.Collections.Generic;
using System.Reflection;
using Kitchen;
using UnityEngine;

namespace PlateUpModLoader
{
    /// <summary>
    /// Puts <see cref="ModsMainMenu"/> into the pause menu. The game rebuilds its menus on every open, in Update;
    /// this runs in LateUpdate, so the swap is done before the frame is drawn.
    /// </summary>
    public static class PauseMenuHook
    {
        private const float SearchInterval = 0.25f;

        private static FieldInfo _menus, _activePlayer;
        private static MethodInfo _setMenu;
        private static PlayerPauseView[] _views = new PlayerPauseView[0];
        private static float _nextSearch;
        private static bool _off;

        public static void LateUpdate()
        {
            if (_off) return;
            try
            {
                if (_menus == null) FindMembers();
                FindViews();
                foreach (var view in _views)
                    if (view != null) Hook(view);
            }
            catch (Exception e)
            {
                _off = true;
                Mod.Log("No Mod Loader button in the pause menu, use F7: " + (e is TargetInvocationException ? e.InnerException : e));
            }
        }

        private static void FindMembers()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            _activePlayer = typeof(LocalMenuView<MenuAction>).GetField("ActivePlayer", flags) ?? throw new MissingFieldException("ActivePlayer");
            _setMenu = typeof(PlayerPauseView).GetMethod("SetMenu", flags) ?? throw new MissingMethodException("SetMenu");
            _menus = typeof(LocalMenuView<MenuAction>).GetField("Menus", flags) ?? throw new MissingFieldException("Menus");
        }

        /// <summary>The view lives as long as its scene: search only when there is none, or one was destroyed.</summary>
        private static void FindViews()
        {
            if (_views.Length > 0 && Array.TrueForAll(_views, v => v != null)) return;
            if (Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + SearchInterval;
            _views = UnityEngine.Object.FindObjectsOfType<PlayerPauseView>();
        }

        private static void Hook(PlayerPauseView view)
        {
            if ((int)_activePlayer.GetValue(view) == 0) return; // closed
            var menus = (Dictionary<Type, Menu<MenuAction>>)_menus.GetValue(view);
            // Only the game's own menu: ours is already in place, and another mod's isn't ours to replace.
            if (!menus.TryGetValue(typeof(MainMenu), out var menu) || menu.GetType() != typeof(MainMenu)) return;
            menus[typeof(MainMenu)] = new ModsMainMenu((MainMenu)menu);
            // Freshly opened, so the main menu is what is showing: build it again with our button.
            _setMenu.Invoke(view, new object[] { typeof(MainMenu), true, false });
        }
    }
}
