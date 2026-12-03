using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Resource 0x2B, tile 0x6F: five bowl layers, the uppermost at native Z=-80.
        // Keep the retail pedestal in both styles; only the flame presentation changes.
        private void BuildRetailBraziers(RetailTowerFloor retail)
        {
            if (retail.TextureSet != "tiles_t2") return;
            for (int y = 0; y < retail.SideLength; y++)
            for (int x = 0; x < retail.SideLength; x++)
            {
                int index = retail.Index(x, y);
                if (retail.Kind[index] != 111) continue;
                var fire = new GameObject("Retail brazier fire");
                fire.transform.SetParent(transform, true);
                fire.transform.position = new Vector3(x, (retail.Value[index] + 80) * RetailUnit, y);
                _generated.Add(fire);
                _retailSurfaces.Add(fire);
                if (AssetMode.IsReimagined) fire.AddComponent<TowerBrazierFire>().Initialize(true);
                else fire.AddComponent<RetailBrazierFlame>().Initialize();
            }
        }
    }
}
