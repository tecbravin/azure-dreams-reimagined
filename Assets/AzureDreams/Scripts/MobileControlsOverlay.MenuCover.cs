using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Menus win over the touch buttons they are drawn on. The GUI reports every window frame it draws while
    /// a menu is open; a touch inside one of them reaches the menu and never the control underneath.
    /// </summary>
    public sealed partial class MobileControlsOverlay
    {
        private static readonly List<Rect> MenuCover = new();
        private static int _menuCoverFrame = -10;

        /// <summary>True while the windows being drawn belong to an open menu.</summary>
        internal static bool CollectMenuCover { get; set; }

        /// <param name="area">Screen pixels, y up.</param>
        internal static void AddMenuCover(Rect area)
        {
            if (_menuCoverFrame != Time.frameCount)
            {
                _menuCoverFrame = Time.frameCount;
                MenuCover.Clear();
            }
            MenuCover.Add(area);
        }

        // Touches are read before the frame is drawn, so the last drawn frame still counts.
        internal static bool MenuCovers(Vector2 point)
        {
            if (Time.frameCount - _menuCoverFrame > 1) return false;
            for (int i = 0; i < MenuCover.Count; i++)
                if (MenuCover[i].Contains(point)) return true;
            return false;
        }

        bool ICanvasRaycastFilter.IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) => !MenuCovers(screenPoint);
    }
}
