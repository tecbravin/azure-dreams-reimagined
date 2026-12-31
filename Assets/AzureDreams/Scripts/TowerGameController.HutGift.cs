using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using ItemKind = AzureDreams.Core.ItemSystem.Kind;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Monster Hut, "Give item" (owner request, 2026-12-24; not in the original): uses an item of the bag or of the
    /// storage on a stored familiar. Only items with a lasting effect are offered; one that would change nothing is kept.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int HutGiftPanel = 4, HutGiftRowsPerPage = 6;
        private readonly List<(bool Depot, int Index, DungeonItemEntry Item)> _hutGifts = new();
        private int _hutGiftSelection;
        private bool _hutGiftConfirm;
        private string _hutGiftFeedback;

        // The herb is the tower's (1): the shop's (15) only heals, and stored familiars are always healthy.
        private static bool IsHutGift(DungeonItemEntry item) => item != null && !SecondTowerItems.IsUnknown(item) && (item.Kind switch
        {
            ItemKind.Herb => item.Subtype == 1,
            ItemKind.Fruit => item.Subtype is 1 or 2 or 4, // Pita, Big Pita, Leva
            ItemKind.Seed => item.Subtype is 2 or MazarrSeed or LightSeed or SeaSeed or WindSeed or TovarSeed or AlacSeed, // 2: Shomuro
            _ => TeachesFamiliar(item)
        });

        private void OpenHutGift()
        {
            _homePanel = HutGiftPanel;
            _hutGiftSelection = 0;
            _hutGiftConfirm = false;
            _hutGiftFeedback = null;
            ReadHutGifts();
        }

        private void ReadHutGifts()
        {
            _hutGifts.Clear();
            foreach (bool depot in new[] { false, true })
            {
                var items = StorageSide(depot).DungeonItems;
                for (int i = 0; i < items.Count; i++)
                    if (IsHutGift(items[i])) _hutGifts.Add((depot, i, items[i]));
            }
            _hutGiftSelection = Mathf.Clamp(_hutGiftSelection, 0, Mathf.Max(0, _hutGifts.Count - 1));
        }

        private void HandleHutGiftInput()
        {
            if (_cancel?.WasPressedThisFrame() == true) BackFromHutGift();
            else if (_hutGifts.Count == 0) return;
            else if (_interact?.WasPressedThisFrame() == true)
            {
                if (_hutGiftConfirm) GiveHutItem();
                else ChooseHutGift(_hutGiftSelection);
            }
            else if (!_hutGiftConfirm)
            {
                int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
                int next = Mathf.Clamp(_hutGiftSelection + step, 0, _hutGifts.Count - 1);
                if (next == _hutGiftSelection) return;
                _hutGiftSelection = next;
                PlayRetailSound(RetailSfx.Cursor);
            }
        }

        private void BackFromHutGift()
        {
            PlayRetailSound(RetailSfx.Cancel);
            if (_hutGiftConfirm) _hutGiftConfirm = false;
            else _homePanel = 2;
        }

        private void ChooseHutGift(int index)
        {
            _hutGiftSelection = index;
            _hutGiftConfirm = true;
            _hutGiftFeedback = null;
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void GiveHutItem()
        {
            _hutGiftConfirm = false;
            if (_hutGiftSelection >= _hutGifts.Count) return;
            var (depot, index, expected) = _hutGifts[_hutGiftSelection];
            var source = StorageSide(depot);
            var items = source.DungeonItems;
            var roster = ReadHutRoster();
            var familiar = HutFusionFamiliar(roster[_hutSlot]);
            if (familiar == null || index >= items.Count || items[index].Kind != expected.Kind ||
                items[index].Subtype != expected.Subtype || items[index].Param != expected.Param) { ReadHutGifts(); return; }

            string log = _message;
            _message = null;
            bool changed = ApplyHutGift(expected, familiar);
            _hutGiftFeedback = _message;
            _message = log;
            if (!changed || !source.ConsumeDungeonItem(index, expected.Kind))
            {
                if (string.IsNullOrEmpty(_hutGiftFeedback))
                    _hutGiftFeedback = T($"{InventoryItemName(expected)} would have no effect on {familiar.Name}.",
                        $"{InventoryItemName(expected)} não teria efeito em {familiar.Name}.");
                PlayRetailSound(RetailSfx.LiftFail);
                return;
            }
            PlayRetailSound(expected.Kind == ItemKind.Ball ? RetailSfx.Restore : RetailSfx.FeedFamiliar);
            roster[_hutSlot] = EncodeFamiliar(familiar.Definition, familiar.Species, familiar.Actor, familiar.Nickname);
            SaveHutRoster(roster);
            RefreshInventoryCommands();
            ReadHutGifts();
        }

        /// <summary>Applies the item to a stored familiar and leaves the result in _message. False when nothing changed.</summary>
        private bool ApplyHutGift(DungeonItemEntry item, BagFamiliar familiar)
        {
            var actor = familiar.Actor;
            string name = familiar.Name;
            if (item.Kind == ItemKind.Ball)
            {
                string spell = CommandSpellName(SpellForElement(BallSpellIds[item.Subtype], UnitElement(actor)));
                int learnedLevel = Mathf.Clamp(BallSpellLevel(item.Param), 1, 99);
                switch (TeachFamiliarSpell(actor, item, out _))
                {
                    case SpellLearnResult.Learned:
                        _message = T($"{name} learned {spell}!", $"{name} aprendeu {spell}!");
                        return true;
                    case SpellLearnResult.Improved:
                        _message = T($"{name}'s {spell} rose to LV {learnedLevel}.", $"{spell} de {name} subiu para o NÍV {learnedLevel}.");
                        return true;
                    case SpellLearnResult.NoRoom:
                        _message = T($"{name} cannot learn more than {MaxFamiliarSpells} spells.",
                            $"{name} não pode aprender mais de {MaxFamiliarSpells} magias.");
                        return false;
                    default:
                        _message = T($"{name} already knows {spell}.", $"{name} já conhece {spell}.");
                        return false;
                }
            }
            if (RefusesLevaFruit(item, actor)) return false; // says why

            if (SeedGenus(item) is var seed && seed != 0 && seed == UnitElement(actor))
            {
                // Eaten all the same (owner's rule); a stored familiar already has all its MP.
                _message = ItemUseMessage(item, name);
                return true;
            }

            var before = CaptureActor(actor);
            int hp = actor.MaxHp, mp = actor.MaxMp, defense = actor.CurrentDefense, luck = actor.Luck, agility = actor.Agility, level = actor.Level;
            int genus = 0;
            // A familiar that levels up may evolve: SetActorLevel looks for it among Koh's familiars.
            _bagFamiliars.Add(familiar);
            try
            {
                if (item.Kind == ItemKind.Herb) ApplyMedicinalHerb(actor);
                else if (item.Kind == ItemKind.Seed) genus = ApplySeed(item.Subtype, actor);
                else if (item.Subtype == 4) actor.Flags14 |= LevaFusionProtection;
                else ApplyFruit(item, actor);
            }
            finally { _bagFamiliars.Remove(familiar); }
            ClampPermanentAttributes(actor);
            RestoreTownFamiliarVitals(actor);
            var after = CaptureActor(actor);
            if (before.Length == after.Length)
            {
                bool same = true;
                for (int i = 0; i < before.Length; i++) if (before[i] != after[i]) { same = false; break; }
                if (same) return false;
            }

            _message = JoinTowerMessages(ItemUseMessage(item, name), _message);
            if (genus != 0)
            {
                string element = genus == Element.Fire ? T("Fire", "Fogo") : genus == Element.Water ? T("Water", "Água") : T("Wind", "Vento");
                _message = JoinTowerMessages(_message, T($"{name} is now {element} genus.", $"{name} agora é do gênero {element}."));
            }
            AppendItemAttributeGain(name, T("level", "nível"), actor.Level - level);
            if (actor.Level != level) return true; // the level already explains every other gain
            AppendItemAttributeGain(name, T("maximum HP", "vida máxima"), actor.MaxHp - hp);
            AppendItemAttributeGain(name, T("maximum MP", "MP máximo"), actor.MaxMp - mp);
            AppendItemAttributeGain(name, T("defense", "defesa"), actor.CurrentDefense - defense);
            AppendItemAttributeGain(name, T("luck", "sorte"), actor.Luck - luck);
            AppendItemAttributeGain(name, T("agility", "agilidade"), actor.Agility - agility);
            return true;
        }

        private string HutGiftLabel((bool Depot, int Index, DungeonItemEntry Item) gift) => InventoryItemName(gift.Item) +
            (gift.Item.Kind == ItemKind.Ball ? $" ({gift.Item.Param})" : "") + " · " + (gift.Depot ? T("Storage", "Depósito") : T("Bag", "Sacola"));

        private void DrawHutGift(float width, float height)
        {
            string stored = ReadHutRoster()[_hutSlot];
            var definition = HutDefinition(stored);
            if (!definition) { _homePanel = 0; return; }
            string nickname = HutFamiliarNickname(stored), name = string.IsNullOrEmpty(nickname) ? definition.DisplayName : nickname;
            int pageCount = _hutGifts.Count > HutGiftRowsPerPage ? (_hutGifts.Count + HutGiftRowsPerPage - 1) / HutGiftRowsPerPage : 1;
            int currentPage = _hutGiftSelection / HutGiftRowsPerPage + 1;
            string title = T($"Give an item to {name}", $"Dar item para {name}");
            if (!_hutGiftConfirm && pageCount > 1) title += $" ({currentPage}/{pageCount})";
            FlexBegin(title);
            if (_hutGiftConfirm && _hutGiftSelection < _hutGifts.Count)
            {
                var gift = _hutGifts[_hutGiftSelection].Item;
                FlexText(T($"Use {InventoryItemName(gift)} on {name}?", $"Usar {InventoryItemName(gift)} em {name}?"));
                FlexText(InventoryDescription(gift));
                if (SeedGenus(gift) is var seed && seed != 0 && HutFusionFamiliar(stored) is { } eater && seed == UnitElement(eater.Actor))
                    FlexText(T($"{name} is already of this genus: it will only restore MP.", $"{name} já é desse gênero: só vai recuperar PM."));
                FlexPair(0, WithInteractHint("Give", "Dar"), FlexBack, WithCancelHint("Back", "Voltar"), selectedIndex: 0);
                switch (FlexShowCentered(width, height))
                {
                    case 0: GiveHutItem(); break;
                    case FlexBack: BackFromHutGift(); break;
                }
                return;
            }
            FlexText(_hutGiftFeedback ?? (_hutGifts.Count > 0 ? T("Choose an item.", "Escolha um item.") :
                T("You have no suitable item in the bag or in the storage.", "Você não tem nenhum item adequado na sacola nem no depósito.")));
            int first = _hutGiftSelection / HutGiftRowsPerPage * HutGiftRowsPerPage;
            for (int i = first; i < Mathf.Min(first + HutGiftRowsPerPage, _hutGifts.Count); i++)
                FlexButton(i, HutGiftLabel(_hutGifts[i]), i == _hutGiftSelection);
            FlexFooter(first > 0, first + HutGiftRowsPerPage < _hutGifts.Count);
            int picked = FlexShowCentered(width, height);
            if (picked == FlexPrevious) { _hutGiftSelection = first - HutGiftRowsPerPage; PlayRetailSound(RetailSfx.Cursor); }
            else if (picked == FlexNext) { _hutGiftSelection = first + HutGiftRowsPerPage; PlayRetailSound(RetailSfx.Cursor); }
            else if (picked == FlexBack) BackFromHutGift();
            else if (picked >= 0) ChooseHutGift(picked);
        }
    }
}
