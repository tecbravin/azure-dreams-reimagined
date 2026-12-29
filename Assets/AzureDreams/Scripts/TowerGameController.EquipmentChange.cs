using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        /// <summary>
        /// What Koh's attack/defense from equipment would become with this item: "ATK 5 → 8 (+3)".
        /// Empty for what he wears, what he cannot wear and what is still unidentified.
        /// </summary>
        private string EquipmentChange(DungeonItemEntry item)
        {
            if (!Equipment(item) || Equipped(item) || IsTrollWeapon(item) ||
                Inventory.IsUnrevealedEquipment(item) || IsUnidentifiedItem(item)) return string.Empty;
            int weapon = EquipmentBonus(CarriedInventory, PlayerEquipped, false);
            int spikes = CarriedInventory?.EquippedItem(PlayerEquipped, true) is { Subtype: SpikeShield } ? SpikeShieldAttack : 0;
            int stat = Inventory.EquipmentStat(item, InventoryText.Find(item));
            if (item.Kind != ItemKind.Shield)
                return StatChange(T("ATK", "ATQ"), weapon + spikes, stat + spikes);
            string defense = StatChange(T("DEF", "DEF"), EquipmentBonus(CarriedInventory, PlayerEquipped, true), stat);
            int newSpikes = item.Subtype == SpikeShield ? SpikeShieldAttack : 0;
            return newSpikes == spikes ? defense
                : defense + "   " + StatChange(T("ATK", "ATQ"), weapon + spikes, weapon + newSpikes);
        }

        private static string StatChange(string label, int now, int then) =>
            $"{label} {now} → {then} ({(then == now ? "=" : (then - now).ToString("+0;-0"))})";
    }
}
