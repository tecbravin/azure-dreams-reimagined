using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private TownSouvenirStallView _tshirtStall;

        private void CreateTshirtStall(NPCController seller)
        {
            if (!seller || _interior || !UsingRetailTown || !StoryBuilding("fountain")) return;
            if (_tshirtStall) return;
            // Owner-adjusted seller anchor (73,75), one tile screen-left, dialogue TOWN.BIN 0x2CEE5A.
            // Counter dimensions/placement are reconstructed from the owner's screenshot;
            // the actual retail counter mesh has not been identified.
            // Owner asked for the stall to face screen-down (+Z) instead of turning toward the plaza.
            var forward = Vector3.forward;
            var root = new GameObject("T-shirt souvenir stand"); root.transform.SetParent(transform,true);
            root.transform.SetPositionAndRotation(seller.transform.position,Quaternion.LookRotation(forward));
            seller.transform.rotation=root.transform.rotation;
            // The stall keeper stays on one native neutral cel; animated idle cels morph his face.
            if (seller.TryGetComponent<RetailTownResidentSpriteView>(out var sellerView))
            {
                sellerView.Present(forward, false);
                sellerView.PlayClip("action_00");
            }
            _generated.Add(root); _tshirtStall=root.AddComponent<TownSouvenirStallView>();_tshirtStall.Configure();
        }

        private bool TshirtStallBlocks(Vector3 position,float radius) => !_interior && _tshirtStall && _tshirtStall.Blocks(position,radius);
    }
}
