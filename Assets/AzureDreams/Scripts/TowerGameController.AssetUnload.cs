using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Rooms are additive scenes and everything else comes from Resources, so Unity never unloaded anything on
    /// its own: every room, resident, monster sheet, runtime mesh and sprite seen stayed in memory for the whole
    /// session. Unreferenced assets are now released while the door fade covers the screen.
    /// Whatever only a MaterialPropertyBlock points to is NOT seen by that unload: keep the texture in a field
    /// too (TownHouseDoor, TownExteriorArtView). Validation/SessionLeaks/Unload.cs reports any that is missed.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // The unload walks every loaded object, so it does not run at every door.
        private const int RoomsPerAssetUnload = 4;
        private const int RoomsPerAssetUnloadMobile = 2;
        private int _roomsSinceAssetUnload;

        // Dropping a warmed shader would bring back the compile hitch the title warm-up paid for.
        private static readonly HashSet<Shader> WarmedShaders = new();

        private bool AssetUnloadDue(bool afterTower)
        {
            _roomsSinceAssetUnload++;
            if (!afterTower && _roomsSinceAssetUnload < (MobileProfile.Active ? RoomsPerAssetUnloadMobile : RoomsPerAssetUnload))
                return false;
            return CanUnloadAssets();
        }

        // Cutscenes keep assets only in their running coroutines, which the unload does not look at.
        private bool CanUnloadAssets() => Application.isPlaying && _titlePage == TitlePage.Closed &&
            _prologue == Prologue.Off && !HomecomingPlaying && !InRaceCourse && _beldoScene == BeldoScene.None;

        private IEnumerator UnloadUnusedAssets()
        {
            _roomsSinceAssetUnload = 0;
            yield return Resources.UnloadUnusedAssets();
        }

        // A run up the tower never leaves the area, so nothing was unloaded between the first floor and the return:
        // its door, the swapped weapons' sheets and the monsters' fallback sheets stayed.
        private const int FloorsPerAssetUnload = 5;
        private const int FloorsPerAssetUnloadMobile = 3;
        private int _floorsSinceAssetUnload;

        /// <summary>
        /// Called where a pause does not show: as the elevator starts to move (it accelerates from zero) and while the
        /// trap doors keep the screen black. Frees what the floors before this one left behind.
        /// </summary>
        private void UnloadPreviousFloorsAssets(int destination)
        {
            if (_floor > 2 && !_innerTowerDoor) ReleaseTowerEntranceArt(); // cached for the first floor's gate only
            if (++_floorsSinceAssetUnload < (MobileProfile.Active ? FloorsPerAssetUnloadMobile : FloorsPerAssetUnload)) return;
            // Beldo's floors have just been prewarmed; that art is only referenced once the floor exists.
            if (destination is 31 or TowerFloorRules.BeldoFloor || !CanUnloadAssets()) return;
            _floorsSinceAssetUnload = 0;
            Resources.UnloadUnusedAssets();
        }

        /// <summary>The system is running out of memory: worth a hitch.</summary>
        private void UnloadAssetsForLowMemory()
        {
            if (_changingInterior || !CanUnloadAssets()) return;
            _roomsSinceAssetUnload = 0;
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }
    }
}
