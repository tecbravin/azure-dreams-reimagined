using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Monster Shop "Magic Infusion": the Master raises one spell of a familiar for 500G a level
    /// (several at once), as long as the spell level stays below the familiar's own level. Works on the active
    /// familiar and on every familiar kept in the hut (_bagFamiliars), editing the same native
    /// spell slots (offsets 8/11/14) that ball learning, fusion and level-ups use.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int MagicInfusionCost = 500;
        private readonly List<(string Name, ActorRecord Actor)> _infusionFamiliars = new();
        private ActorRecord _infusionTarget;
        private string _infusionTargetName;

        private void OpenMagicInfusion()
        {
            _infusionFamiliars.Clear();
            if (_familiarDefinition && _familiarActor != null) _infusionFamiliars.Add((FamiliarDisplayName, _familiarActor));
            foreach (var familiar in _bagFamiliars)
                if (!familiar.Temporary && familiar.Actor != null && familiar.Definition)
                    _infusionFamiliars.Add((familiar.Name, familiar.Actor));
            _infusionTarget = null;
            _shopPurchaseMessage = null;
            SetMonsterShopPage(MonsterShopPage.InfusionFamiliar);
        }

        private void SelectInfusionFamiliar(int index)
        {
            if (index < 0 || index >= _infusionFamiliars.Count) return;
            (_infusionTargetName, _infusionTarget) = _infusionFamiliars[index];
            _shopPurchaseMessage = null;
            SetMonsterShopPage(MonsterShopPage.InfusionSpell);
        }

        private List<(int Spell, int Level)> InfusionSpells =>
            _infusionTarget != null ? FamiliarSpellList(_infusionTarget) : new List<(int Spell, int Level)>();

        private static string InfusionSpellName(int spell) => CommandSpellName(spell);

        private string InfusionSpellRow((int Spell, int Level) spell)
        {
            int cap = Mathf.Max(1, (int)_infusionTarget.Level);
            string name = InfusionSpellName(spell.Spell);
            return spell.Level >= cap || spell.Spell == SalalSpell // its effect does not depend on the level
                ? $"{name}   LV {spell.Level}   " + T("(max)", "(máx.)")
                : $"{name}   LV {spell.Level} → {spell.Level + 1}   {MagicInfusionCost}G";
        }

        private void OpenInfusionAmount(int index)
        {
            var spells = InfusionSpells;
            if (_infusionTarget == null || index < 0 || index >= spells.Count) return;
            var (spell, level) = spells[index];
            _monsterShopSelection = index;
            int most = spell == SalalSpell ? 0 : AffordableSteps(_gold, Mathf.Max(1, (int)_infusionTarget.Level) - level, _ => MagicInfusionCost);
            if (most == 0) { InfuseSelectedSpell(index); return; } // says why it can't
            string name = InfusionSpellName(spell);
            _shopPurchaseMessage = null;
            _upgradeAmount = new UpgradeAmount
            {
                Title = T("Magic Infusion", "Infusão Mágica"), Max = most, ActionEn = "Infuse", ActionPt = "Infundir",
                Question = count => T($"Raise {_infusionTargetName}'s {name} from LV {level} to LV {level + count} for {count * MagicInfusionCost} G?",
                    $"Subir {name} de {_infusionTargetName} do NÍV {level} para o NÍV {level + count} por {count * MagicInfusionCost} G?"),
                Confirm = count => InfuseSelectedSpell(index, count)
            };
        }

        private void InfuseSelectedSpell(int index, int levels = 1)
        {
            var spells = InfusionSpells;
            if (_infusionTarget == null || index < 0 || index >= spells.Count) return;
            var (spell, level) = spells[index];
            string name = InfusionSpellName(spell);
            int cap = Mathf.Max(1, (int)_infusionTarget.Level);
            if (spell == SalalSpell)
            {
                _shopPurchaseMessage = T($"{name} already cures everything.", $"{name} já cura tudo.");
                return;
            }
            if (levels < 1 || level + levels > cap)
            {
                _shopPurchaseMessage = T($"{name} can't go above {_infusionTargetName}'s level (LV {cap}).",
                    $"{name} não pode passar do nível de {_infusionTargetName} (NÍV {cap}).");
                return;
            }
            int price = levels * MagicInfusionCost;
            if (_gold < price)
            {
                _shopPurchaseMessage = T("You don't have enough gold.", "Você não tem ouro suficiente.");
                return;
            }

            // An implicit native spell is written to slot 0 first so it can hold its own level.
            bool anyStored = false;
            for (int slot = 0; slot < MaxFamiliarSpells; slot++) anyStored |= _infusionTarget.U8(SpellSlotOffset(slot)) != 0;
            if (!anyStored) WriteSpellSlot(_infusionTarget, 0, spell, level);
            bool written = false;
            for (int slot = 0; slot < MaxFamiliarSpells && !written; slot++)
                if (_infusionTarget.U8(SpellSlotOffset(slot)) == spell)
                {
                    WriteSpellSlot(_infusionTarget, slot, spell, level + levels);
                    written = true;
                }
            if (!written) return;

            _gold -= price;
            PersistTownProgress();
            PlayRetailSound(RetailSfx.Restore);
            _shopPurchaseMessage = T($"{_infusionTargetName}'s {name} rose to LV {level + levels}. (Paid {price}G.)",
                $"{name} de {_infusionTargetName} subiu para o NÍV {level + levels}. (Pagou {price}G.)");
            _message = _shopPurchaseMessage;
            _monsterShopSelection = index;
        }

        private string MagicInfusionDialogue() => _monsterShopPage == MonsterShopPage.InfusionFamiliar
            ? _shopPurchaseMessage ?? (_infusionFamiliars.Count == 0
                ? T("You don't have any familiars.", "Você não tem nenhum familiar.")
                : T($"Magic Infusion: I'll strengthen one spell for {MagicInfusionCost}G a level.\nA spell can't exceed the familiar's level. Which familiar?",
                    $"Infusão Mágica: fortaleço uma magia por {MagicInfusionCost}G o nível.\nA magia não pode passar do nível do familiar. Qual familiar?"))
            : _shopPurchaseMessage ?? (InfusionSpells.Count == 0
                ? T($"{_infusionTargetName} doesn't know any spells.", $"{_infusionTargetName} não conhece nenhuma magia.")
                : T($"{_infusionTargetName} (LV {(int)_infusionTarget.Level}). Which spell?",
                    $"{_infusionTargetName} (NÍV {(int)_infusionTarget.Level}). Qual magia?"));

        private void DrawMagicInfusionOptions()
        {
            bool familiars = _monsterShopPage == MonsterShopPage.InfusionFamiliar;
            int count = ShopOptionCount;
            int first = _monsterShopSelection / ShopPageSize * ShopPageSize;
            var spells = familiars ? null : InfusionSpells;
            for (int i = first; i < Mathf.Min(first + ShopPageSize, count); i++)
            {
                string label = familiars
                    ? $"{_infusionFamiliars[i].Name}   LV {(int)_infusionFamiliars[i].Actor.Level}"
                    : InfusionSpellRow(spells[i]);
                if (DrawShopOption(i, i - first, label, familiars ? 0 : spells[i].Spell)) { SelectMonsterShopOption(i); break; }
            }
            if (familiars && count > ShopPageSize)
            {
                bool prevEnabled = GUI.enabled;
                GUI.enabled = prevEnabled && first > 0;
                if (ShopArrowButton(MonsterShopArrowRect(0), true)) { _monsterShopSelection = Mathf.Max(0, first - ShopPageSize); PlayRetailSound(RetailSfx.Cursor); }
                GUI.enabled = prevEnabled && first + ShopPageSize < count;
                if (ShopArrowButton(MonsterShopArrowRect(1), false)) { _monsterShopSelection = Mathf.Min(Mathf.Max(0, count - 1), first + ShopPageSize); PlayRetailSound(RetailSfx.Cursor); }
                GUI.enabled = prevEnabled;
            }
            if (ShopBackButton(MonsterShopBackRect)) MagicInfusionBack();
        }

        private void MagicInfusionBack()
        {
            PlayRetailSound(RetailSfx.Cancel);
            _shopPurchaseMessage = null;
            if (_monsterShopPage == MonsterShopPage.InfusionSpell) SetMonsterShopPage(MonsterShopPage.InfusionFamiliar);
            else SetMonsterShopPage(MonsterShopPage.Services);
        }
    }
}
