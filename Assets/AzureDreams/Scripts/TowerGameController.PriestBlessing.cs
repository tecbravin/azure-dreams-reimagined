using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined temple services (not in the retail game).
    /// - Free de-cursing: Jorda inspects the cursed gear Koh carries, bonks him and lifts every
    ///   curse. On the third visit he gives Koh a blessing that completes the quest: coins picked
    ///   up give 10% more gold (CreditCoinPickup) and the cursed (-1) roll of tower equipment is
    ///   51/1024 (~5%) less likely (TowerItemTrapManager.CreateTowerEquipment). The Dark Sword is
    ///   always cursed, so the blessing does not change it.
    /// - Temple level 2 sells the Restore Scroll (kind 5, id 4: revives a fainted familiar) for 1000G (user request;
    ///   it sold the De-curse Scroll before; the price is not from the original).
    /// </summary>
    public sealed partial class TowerGameController
    {
        internal const string PriestDecurseVisitsKey = "temple.decurse_visits";
        internal const string PriestBlessingKey = "temple.priest_blessing";
        private const int PriestBlessingVisits = 3;
        internal const int BlessedCurseReduction = 51; // of 1024, about 5 percentage points
        private const int TempleScrollId = 4; // Restore Scroll
        private const int TempleScrollPrice = 1000;

        internal static bool PriestBlessed => TownSaveVariables.GetBool(PriestBlessingKey);

        private static int BlessedCoinValue(int amount) =>
            PriestBlessed && amount > 0 ? amount + Mathf.Max(1, (amount + 9) / 10) : amount;

        private bool InTempleRoom => StoryRoom is "Interior_11_temple" or "Interior_12_temple_2";

        // Index and copy of each cursed item Koh carries: the copies only give the names Jorda says.
        private List<(int Index, DungeonItemEntry Item)> CarriedCursedItems()
        {
            var cursed = new List<(int, DungeonItemEntry)>();
            var items = _townInventory.DungeonItems;
            for (int i = 0; i < items.Count; i++)
                if (Inventory.IsCursedEquipment(items[i])) cursed.Add((i, items[i]));
            return cursed;
        }

        private bool TryPriestDecurse(NPCController npc)
        {
            var cursed = CarriedCursedItems();
            if (cursed.Count == 0) return false;
            int visits = TownSaveVariables.GetInt(PriestDecurseVisitsKey) + 1;
            bool blessing = visits == PriestBlessingVisits && !PriestBlessed;

            void Purify()
            {
                PlayRetailSound(RetailSfx.Punch);
                // The items he named, in the real inventory (the list held copies, so the curse used to stay).
                foreach (var (index, _) in cursed) _townInventory.RemoveCurseAt(index);
                TownSaveVariables.SetInt(PriestDecurseVisitsKey, visits);
                if (blessing) TownSaveVariables.SetBool(PriestBlessingKey, true);
                PersistTownProgress();
            }

            string names = string.Join(", ", cursed.ConvertAll(entry => InventoryItemName(entry.Item)));
            if (blessing)
                return JordaTalk(npc, "Again? Boy, you need a blessing.", "De novo? Rapaz, você precisa de uma bênção.",
                    () => JordaTalk(npc, "Mumble, mumble, mumble, mumble...", "Murmura, murmura, murmura, murmura...",
                        () => { Purify(); JordaTalk(npc, "*BONK!*", "*TOC!*",
                            () => JordaTalk(npc, "Done. You should feel more fortunate now.",
                                "Pronto. Você deve se sentir mais afortunado agora.",
                                () => JordaTalk(npc, "(Koh was blessed! Coins are worth 10% more and cursed items appear less often.)",
                                    "(Koh foi abençoado! As moedas valem 10% a mais e itens amaldiçoados aparecem menos.)"))); }));

            return JordaTalk(npc, "Hm? Let me have a look at that...", "Hm? Deixe-me dar uma olhada nisso...",
                () => JordaTalk(npc, $"Just as I thought. A curse clings to it: {names}.",
                    $"Como eu pensava. Há uma maldição nisso: {names}.",
                    () => { Purify(); JordaTalk(npc, "*BONK!*", "*TOC!*",
                        () => JordaTalk(npc, "There. The curse is gone. No charge, my boy.",
                            "Pronto. A maldição se foi. Não cobro nada, meu rapaz.")); }));
        }

        private bool JordaTempleShop(NPCController npc, string idleEn, string idlePt) =>
            JordaAsk(npc, "Welcome to the temple. Do you need anything?", "Bem-vindo ao templo. Precisa de algo?",
                (T($"Buy a Restore Scroll ({TempleScrollPrice}G)", $"Comprar Pergaminho de ressurreição ({TempleScrollPrice}G)"),
                    () => BuyTempleScroll(npc)),
                (T("Read the sacred book", "Ler o livro sagrado"), OpenJordaManual),
                (T("Just visiting.", "Só estou visitando."), () => JordaTalk(npc, idleEn, idlePt)));

        private void BuyTempleScroll(NPCController npc)
        {
            if (_gold < TempleScrollPrice)
            {
                JordaTalk(npc, "You don't have enough gold, my boy.", "Você não tem ouro suficiente, meu rapaz.");
                return;
            }
            if (!_townInventory.HasSpace())
            {
                JordaTalk(npc, "Your hands are full. Make some room first.", "Suas mãos estão cheias. Abra espaço primeiro.");
                return;
            }
            _gold -= TempleScrollPrice;
            _townInventory.AddDungeonItem(ItemSystem.CreateFloorItem(TempleScrollId, ItemSystem.Kind.Scroll, 0));
            PersistTownProgress();
            PlayRetailSound(RetailSfx.CoinPickup);
            JordaTalk(npc, "May it keep you safe in the tower.", "Que ele te proteja na torre.",
                () => JordaTalk(npc, $"(Received a Restore Scroll! -{TempleScrollPrice}G)",
                    $"(Você recebeu um Pergaminho de ressurreição! -{TempleScrollPrice}G)"));
        }
    }
}
