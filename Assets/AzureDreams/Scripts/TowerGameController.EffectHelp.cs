using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private string _hoverEffect;

        private static string EquipmentEffect(EquipmentSet set) => set switch
        {
            EquipmentSet.BurningSkin => T("Physical attackers take damage.", "Quem acerta Koh com um ataque físico também sofre dano."),
            EquipmentSet.ManaSap => T("Hits have a 10% chance to restore 1 MP to active familiars.", "Cada acerto tem 10% de chance de restaurar 1 PM dos familiares ativos."),
            EquipmentSet.Terraform => T("Attacking a target at or above Koh’s height raises his tile one level.", "Ao atacar um alvo na mesma altura ou acima, Koh eleva o próprio piso em um nível."),
            EquipmentSet.IronFist => T("Critical hit chance rises by 5 percentage points.", "A chance de acerto crítico aumenta em 5 pontos percentuais."),
            EquipmentSet.SteelResolve => T("10% chance to take only 1 damage from a physical hit.", "10% de chance de sofrer só 1 de dano em um golpe físico."),
            EquipmentSet.Penicilin => T("Prevents poisoning.", "Koh fica imune a veneno."),
            EquipmentSet.Lifeline => T("Raises HP regeneration to 3.", "A regeneração de vida aumenta para 3 PV."),
            EquipmentSet.KungFu => T("Grants a 10% chance to dodge physical hits.", "Koh tem 10% de chance extra de esquivar de golpes físicos."),
            EquipmentSet.MeekWrath => T("Hits have a 30% chance to poison the target.", "Cada acerto tem 30% de chance de envenenar o alvo."),
            EquipmentSet.DivineProtection => T("Reduces damage taken by 10%.", "Koh recebe 10% menos dano."),
            EquipmentSet.Corruption => T("Active familiars share the damage Koh would take.", "Os familiares ativos dividem entre si o dano que Koh sofreria."),
            EquipmentSet.HeroResolve => T("10% chance to deal double damage.", "10% de chance de causar dano em dobro."),
            EquipmentSet.RiskManagement => T("Taking damage grants gold equal to the floor number.", "Ao sofrer dano, Koh ganha ouro igual ao número do andar."),
            EquipmentSet.Witcher => T("Hits have a 20% chance to blind the target.", "Cada acerto tem 20% de chance de cegar o alvo."),
            _ => null
        };

        private static string SpellEffect(int id) => SpellFamily(id) switch
        {
            4 => T("May poison the target.", "Pode envenenar o alvo."),
            5 when id == 16 => T("Protects against fire.", "Protege contra fogo."),
            5 when id == 18 => T("Protects against wind.", "Protege contra vento."),
            5 => T("Protects against water.", "Protege contra água."),
            6 when id == 19 => T("Reflects wind spells.", "Reflete magias de vento."),
            6 when id == 21 => T("Reflects water spells.", "Reflete magias de água."),
            6 => T("Reflects spells of all elements.", "Reflete magias de todos os elementos."),
            7 => T("Creates an obstacle on the tile ahead.", "Cria um obstáculo na casa à frente."),
            8 => T("Restores HP to the target or caster.", "Recupera PV do alvo ou de quem lançou a magia."),
            9 when id == 29 => T("Restores up to 200 HP.", "Recupera até 200 PV."),
            9 => T("Restores a large amount of HP.", "Recupera uma grande quantidade de PV."),
            10 when id == 33 => T("May blind the target.", "Pode cegar o alvo."),
            10 => T("May confuse the target.", "Pode confundir o alvo."),
            11 => T("May paralyze the target.", "Pode paralisar o alvo."),
            12 => T("May put the target to sleep.", "Pode fazer o alvo dormir."),
            13 when id == 40 => T("May halve the target’s attack.", "Pode reduzir o ataque do alvo pela metade."),
            13 when id == 41 => T("May halve the target’s defense.", "Pode reduzir a defesa do alvo pela metade."),
            13 => T("May lower the target’s level by one.", "Pode reduzir o nível do alvo em 1."),
            15 => T("Protects Koh from damage for 8 turns.", "Protege Koh contra dano por 8 turnos."),
            16 => T("Acid rain damages enemies in an area.", "A chuva ácida causa dano em área."),
            CutterFamily => T($"Slicing wind hits every enemy in sight within {Cutter.Range} tiles. Power {Cutter.Power}.",
                $"Vento cortante atinge todos os inimigos à vista a até {Cutter.Range} casas. Poder {Cutter.Power}."),
            RageFamily => T($"Raises the attack of the caster and its group by the spell's level for {BoostTurns} turns.",
                $"Aumenta o ataque de quem lança e do grupo no valor do nível da magia, por {BoostTurns} turnos."),
            HardbackFamily => T($"Raises the defense of the caster and its group by the spell's level for {BoostTurns} turns.",
                $"Aumenta a defesa de quem lança e do grupo no valor do nível da magia, por {BoostTurns} turnos."),
            SalalFamily => T("Cures every status ailment of the target or caster.", "Cura todos os estados ruins do alvo ou de quem lançou a magia."),
            _ => SpellVariant(id) switch
            {
                0 => T($"Deals fire damage. Power {DirectSpellPower(id)}.", $"Causa dano de fogo. Poder {DirectSpellPower(id)}."),
                1 => T($"Deals water damage. Power {DirectSpellPower(id)}.", $"Causa dano de água. Poder {DirectSpellPower(id)}."),
                _ => T($"Deals wind damage. Power {DirectSpellPower(id)}.", $"Causa dano de vento. Poder {DirectSpellPower(id)}.")
            }
        };

        private string MixEffect(int id) => MixtureFor(id).Type switch
        {
            Mixture.DarkWave => T("Defeats non-boss enemies in the 3×3 area ahead.", "Derrota os inimigos na área de 3×3 à frente, exceto chefes."),
            Mixture.Area => MixSpellElement(id, InventoryCollarActor(_commandCollar)) == Element.Fire
                ? T("Hits enemies within 3 tiles of Koh.", "Atinge inimigos a até 3 casas de Koh.")
                : T("Hits the whole room or the enemy ahead in a corridor.", "Atinge a sala toda ou o inimigo à frente em um corredor."),
            Mixture.Wave => T("Sends an elemental wave forward.", "Lança uma onda elemental para a frente."),
            Mixture.Summon => T("Launches an elemental shot forward.", "Dispara um projétil elemental para a frente."),
            Mixture.None => T("Cannot be mixed.", "Esta magia não pode ser combinada."),
            _ => T("Adds elemental power to Koh’s strike.", "Adiciona poder elemental ao golpe de Koh.")
        };

        private static bool EffectHovered(Rect rect)
        {
            if (Event.current.type != EventType.Repaint || !rect.Contains(Event.current.mousePosition)) return false;
            DrawHudFill(rect, new Color(1f, .84f, .35f, .16f));
            return true;
        }

        private void DrawEffectDialogue(Rect box)
        {
            var style = InventoryFitStyle(_messageStyle, MinTextSize, true);
            float needed = CachedTextHeight(style, _hoverEffect, box.width - 24f) + 20f;
            if (needed > box.height) box.yMin = box.yMax - needed;
            DrawDialogueFrame(box);
            DrawHudText(new Rect(box.x + 12f, box.y + 8f, box.width - 24f, box.height - 16f),
                _hoverEffect, style, dialogue: true);
            _hoverEffect = null;
        }
    }
}
