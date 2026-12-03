using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>Wires ActorGroundShadow (Rendering/ActorGroundShadow.cs) to the game state.</summary>
    public sealed partial class TowerGameController
    {
        private void InstallGroundShadows()
        {
            ActorGroundShadow.GroundSampler = SampleShadowGround;
            // render_active_sprite_parts_and_shadows is dungeon code: Classic shows shadows in the tower only.
            ActorGroundShadow.ClassicShadowsAllowed = () => _area == Area.Tower;
        }

        /// <summary>Terrain height under a world position, so a jumping actor keeps its shadow on the floor.</summary>
        private float? SampleShadowGround(Vector3 position)
        {
            if (_area == Area.Tower)
            {
                if (!UsesManagedTowerLayout || _towerFloorLayout == null) return null;
                return TowerGroundY(new Vector2Int(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.z)));
            }
            // Outdoors and inside buildings alike: _townHeights holds the active room's height grid.
            if (!UsingRetailTown) return null;
            return TownTerrainHeight(position);
        }
    }
}
