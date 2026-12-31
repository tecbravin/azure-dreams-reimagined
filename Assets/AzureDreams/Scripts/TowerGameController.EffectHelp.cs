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
            GoldStormFamily => T($"Heals hurt allies within {GoldStormHealRange} tiles by a quarter of their max HP.",
                $"Cura aliados feridos a até {GoldStormHealRange} casas em um quarto do PV máximo."),
            _ => SpellVariant(id) switch
            {
                0 => T($"Deals fire damage. Power {DirectSpellPower(id)}.", $"Causa dano de fogo. Poder {DirectSpellPower(id)}."),
                1 => T($"Deals water damage. Power {DirectSpellPower(id)}.", $"Causa dano de água. Poder {DirectSpellPower(id)}."),
                _ => T($"Deals wind damage. Power {DirectSpellPower(id)}.", $"Causa dano de vento. Poder {DirectSpellPower(id)}.")
            }
        };

        private static string TalentEffect(int talentId) => talentId switch
        {
            0x00000001 => T("Always acts at double speed (two actions per turn).", "Age sempre com o dobro de velocidade (duas ações por turno)."),
            0x00000002 => T("Gains extra Max HP.", "Aumenta o PV máximo."),
            0x00000004 => T("Gains extra Max MP.", "Aumenta o PM máximo."),
            0x00000008 => T("Gains extra Attack.", "Aumenta o Ataque."),
            0x00000010 => T("Gains extra Defense.", "Aumenta a Defesa."),
            0x00000020 => T("Levels up faster.", "Sobe de nível mais rápido."),
            0x00000040 => T("Grants more EXP when defeated.", "Concede mais EXP ao ser derrotado."),
            0x00000080 => T("Spells deal extra damage.", "Magias causam dano extra."),
            0x00000100 => T("Halves all MP costs.", "Corta pela metade o custo de PM."),
            0x00000200 => T("Prevents being turned into a frog.", "Impede de virar sapo."),
            0x00000400 => T("Attributes and level cannot be lowered.", "Atributos e nível não podem ser reduzidos."),
            0x00000800 => T("Can step two tiles per turn.", "Pode andar duas casas por turno."),
            0x00001000 => T("Reduces bad effects from food and helps obey.", "Reduz efeitos ruins de comidas e ajuda na obediência."),
            0x00002000 => T("Fights loyally alongside Koh.", "Luta com lealdade ao lado de Koh."),
            0x00004000 => T("Protects against Attack reduction.", "Protege contra redução de Ataque."),
            0x00008000 => T("May shock attackers on contact.", "Pode eletrocutar quem atacar de perto."),
            0x00010000 => T("Prevents weapons and shields from rusting.", "Impede armas e escudos de enferrujarem."),
            0x00020000 => T("Cannot be abducted by Garuda.", "Não pode ser sequestrado por Garuda."),
            0x00040000 => T("Protects against Zu's roar.", "Protege contra o rugido do Zu."),
            0x00080000 => T("Protects against theft by Picket.", "Protege contra roubo do Picket."),
            0x00100000 => T("Immune to brainwashing.", "Imune à lavagem cerebral."),
            0x00200000 => T("Aggressive attacker; deals ferocious blows.", "Atacante agressivo; desfere golpes ferozes."),
            0x00400000 => T("Does not survive as the base in fusion.", "Não sobrevive como base na fusão."),
            0x00800000 => T("Survives as the base in fusion.", "Sobrevive como base na fusão."),
            0x01000000 => T("Doubles healing and recovery effects from items.", "Dobra efeitos de cura e recuperação de itens."),
            0x02000000 => T("Immune to sleep.", "Imune ao sono."),
            0x04000000 => T("Immune to confusion.", "Imune à confusão."),
            0x08000000 => T("Immune to blindness.", "Imune à cegueira."),
            0x10000000 => T("Immune to paralysis.", "Imune à paralisia."),
            0x20000000 => T("Immune to poison.", "Imune ao veneno."),
            0x40000000 => T("Immune to Magic Bind.", "Imune ao bloqueio de magia."),
            unchecked((int)0x80000000) => T("Can climb up to 3 tiles high instead of 1. Shared with Koh while active.",
                "Pode subir até 3 tiles de altura em vez de 1. Compartilhado com Koh quando ativo."),
            _ => null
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

        private string SpeciesCommandEffect(ActorRecord actor)
        {
            if (actor == null) return null;
            return (MonsterSpecies)EffectiveSpecies(actor) switch
            {
                MonsterSpecies.U_BOAT => IsSubmerged(actor)
                    ? T("Emerges from beneath the floor.", "Emerge do chão.")
                    : T("Dives underground, hiding from attacks until it surfaces.", "Mergulha no chão, evitando ataques até emergir."),
                MonsterSpecies.VOLCANO => T("Creates a rock obstacle on the tile ahead (4 MP).",
                    "Cria uma pedra como obstáculo na casa à frente (4 PM)."),
                MonsterSpecies.GLACIER => T("Rolls an ice boulder straight ahead, pushing units until they hit an obstacle (8 MP).",
                    "Lança um bloco de gelo em linha reta, empurrando unidades até baterem em um obstáculo (8 PM)."),
                MonsterSpecies.BLUME => T("Attempts to brainwash the enemy ahead to fight on your side (16 MP).",
                    "Tenta fazer lavagem cerebral no inimigo à frente para lutar ao seu lado (16 PM)."),
                MonsterSpecies.DREAMIN => T($"May put the first unit in line (up to {HypnosisRange} tiles) to sleep (12 MP).",
                    $"Pode fazer dormir a primeira unidade na linha de frente (até {HypnosisRange} casas) (12 PM)."),
                MonsterSpecies.HOWHOOT => T($"Stares at an enemy up to {EvilEyeRange} tiles away, dealing damage and draining HP ({EvilEyeMp} MP).",
                    $"Encara um inimigo a até {EvilEyeRange} casas, causando dano e roubando PV ({EvilEyeMp} PM)."),
                MonsterSpecies.BOWDER or MonsterSpecies.GUNDAGAL or MonsterSpecies.LEOSTAR =>
                    T($"Rushes up to {FlameRushRange} tiles in flames and strikes the enemy ahead for +25% damage ({FlameRushMp} MP).",
                        $"Avança até {FlameRushRange} casas em chamas e golpeia o inimigo à frente com +25% de dano ({FlameRushMp} PM)."),
                MonsterSpecies.MADILLON or MonsterSpecies.KING_MADILLON =>
                    T($"Rolls into a ball for {CurlUpTurns} turns, reducing damage taken to 1/4 ({CurlUpMp} MP).",
                        $"Enrola-se por {CurlUpTurns} turnos, reduzindo o dano recebido para 1/4 ({CurlUpMp} PM)."),
                MonsterSpecies.METURTLE =>
                    T($"Hides in its shell for {CurlUpTurns} turns, blocking all damage while immobile ({ShellMp} MP).",
                        $"Esconde-se no casco por {CurlUpTurns} turnos, bloqueando todo dano mas sem agir ({ShellMp} PM)."),
                MonsterSpecies.HOLIP =>
                    T($"Flashes brightly, trying to blind enemies in sight within {MegaFlashRange} tiles for {MegaFlashTurns} turns ({MegaFlashMp} MP).",
                        $"Emite um clarão, tentando cegar inimigos à vista a até {MegaFlashRange} casas por {MegaFlashTurns} turnos ({MegaFlashMp} PM)."),
                MonsterSpecies.DYNAMON =>
                    T($"Attempts to turn the first unit in line (up to {TumnaRange} tiles) into a frog ({TumnaPercent}% chance, {TumnaTurns} turns, {TumnaMp} MP).",
                        $"Tenta transformar a primeira unidade em linha reta (até {TumnaRange} casas) em sapo ({TumnaPercent}% de chance, {TumnaTurns} turnos, {TumnaMp} PM)."),
                MonsterSpecies.HOOTKUN =>
                    T($"Its glance may confuse the first enemy in line up to {GlanceRange} tiles away for {GlanceTurns} turns ({GlanceMp} MP).",
                        $"Seu olhar pode deixar o primeiro inimigo na linha (até {GlanceRange} casas) confuso por {GlanceTurns} turnos ({GlanceMp} PM)."),
                MonsterSpecies.LOUIE =>
                    T($"Pulls an enemy up to {DeathVacuumRange} tiles away toward itself and deals damage ({DeathVacuumMp} MP).",
                        $"Puxa um inimigo a até {DeathVacuumRange} casas para perto e causa dano ({DeathVacuumMp} PM)."),
                MonsterSpecies.GONPHANTO =>
                    T($"Holds an adjacent enemy for up to {CaptureTurns} turns so it cannot move or teleport ({CaptureMp} MP).",
                        $"Prende um inimigo adjacente por até {CaptureTurns} turnos, impedindo-o de se mover ou teleportar ({CaptureMp} PM)."),
                MonsterSpecies.GECOLA =>
                    T($"Explodes, dealing heavy fire damage to nearby enemies at the cost of its own life ({SelfDestructMp} MP).",
                        $"Explode, causando alto dano de fogo aos inimigos ao redor ao custo da própria vida ({SelfDestructMp} PM)."),
                MonsterSpecies.DEMOROID =>
                    T($"Raises evasion by {BoingEvasionPercent}% for {BoingEvasionTurns} turns for itself and Koh if within {DanceRange} tiles ({DanceMp} MP).",
                        $"Aumenta a esquiva em {BoingEvasionPercent}% por {BoingEvasionTurns} turnos para si e para Koh se estiver a até {DanceRange} casas ({DanceMp} PM)."),
                MonsterSpecies.BLOODY =>
                    T($"Bites the enemy ahead and heals HP equal to the damage dealt ({BloodsuckingMp} MP).",
                        $"Morde o inimigo à frente e recupera PV igual ao dano causado ({BloodsuckingMp} PM)."),
                MonsterSpecies.CAPRAN =>
                    T($"Spits sticky goo up to {GooRange} tiles away, slowing the target with no damage ({GooMp} MP).",
                        $"Cospe gosma a até {GooRange} casas para deixar o alvo lento, sem causar dano ({GooMp} PM)."),
                MonsterSpecies.ZU =>
                    T("Barks loudly at the target ahead, trying to paralyze it or soften a familiar's AI (8 MP).",
                        "Late alto para o alvo à frente, tentando paralisá-lo ou deixar a IA de um familiar mais passiva (8 PM)."),
                MonsterSpecies.MANDARA =>
                    T("Spins the adjacent target around and may confuse it (8 MP).",
                        "Gira o alvo adjacente e pode deixá-lo confuso (8 PM)."),
                MonsterSpecies.NOISE =>
                    T("Seals the adjacent target's magic (4 MP).",
                        "Sela a magia do alvo adjacente (4 PM)."),
                MonsterSpecies.CYCLONE =>
                    T("Cures loss of appetite on the adjacent ally (4 MP).",
                        "Cura a perda de apetite do aliado adjacente (4 PM)."),
                MonsterSpecies.SABER or MonsterSpecies.SNOWMAN =>
                    T("Breaks an obstacle ahead or performs a heavy strike (4 MP).",
                        "Quebra um obstáculo à frente ou desfere um golpe forte (4 PM)."),
                MonsterSpecies.WEADOG =>
                    T($"Throws meat up to {MeatThrowTiles} tiles ahead, restoring {MeatMpGain} MP to whoever eats it.",
                        $"Joga carne até {MeatThrowTiles} casas à frente, restaurando {MeatMpGain} PM de quem comer."),
                MonsterSpecies.BALOON =>
                    T($"Carries {HeroName} up one floor if another exists and its level is at least the current floor ({BaloonLiftMp} MP).",
                        $"Carrega {HeroName} um andar acima se houver e se o nível for ao menos igual ao andar atual ({BaloonLiftMp} PM)."),
                MonsterSpecies.GARUDA =>
                    T($"Teleports the target ahead to a random location ({GarudaSeizeMp} MP).",
                        $"Teleporta o alvo à frente para um local aleatório ({GarudaSeizeMp} PM)."),
                MonsterSpecies.MANOEVA =>
                    T($"Copies a monster 1 tile ahead, gaining its skills and spells without its stats ({ManoevaCopyMp} MP).",
                        $"Copia um monstro a 1 bloco de distância, ganhando suas habilidades e magias sem os atributos ({ManoevaCopyMp} PM)."),
                MonsterSpecies.GOLEM =>
                    T($"Launches a long-range rocket punch up to {GolemPunchRange} tiles ahead ({GolemPunchMp} MP).",
                        $"Dispara um soco à distância até {GolemPunchRange} casas à frente ({GolemPunchMp} PM)."),
                MonsterSpecies.TYRANT => IsBerserk(actor)
                    ? T($"Strikes while berserk ({BerserkMp} MP).", $"Golpeia em estado de fúria ({BerserkMp} PM).")
                    : T("Enters a berserk state for several turns.", "Entra em fúria por vários turnos."),
                MonsterSpecies.KILLER =>
                    T($"Performs a psyched-up strike ({PsychedMp} MP).", $"Desfere um golpe poderoso ({PsychedMp} PM)."),
                MonsterSpecies.STEALTH => IsInvisible(actor)
                    ? T("Becomes visible again.", "Torna-se visível novamente.")
                    : T($"Turns invisible until revealed ({VanishMp} MP).", $"Fica invisível até ser revelado ({VanishMp} PM)."),
                _ => null
            };
        }

        private string LearnedSkillEffect(ActorRecord actor)
        {
            if (actor == null) return null;
            return (MonsterSpecies)EffectiveSpecies(actor) switch
            {
                MonsterSpecies.DREAMIN =>
                    T($"Halves the luck of enemies within {LearnedSkillRange} tiles for {JinxTurns} turns ({JinxMp} MP).",
                        $"Corta pela metade a sorte de inimigos a até {LearnedSkillRange} casas por {JinxTurns} turnos ({JinxMp} PM)."),
                MonsterSpecies.BLUME =>
                    T($"Spreads a cloud that may poison enemies within {LearnedSkillRange} tiles ({SporesMp} MP).",
                        $"Espalha uma nuvem que pode envenenar inimigos a até {LearnedSkillRange} casas ({SporesMp} PM)."),
                MonsterSpecies.KRAKEN =>
                    T($"Releases an ink cloud that may blind enemies within {LearnedSkillRange} tiles ({InkMp} MP).",
                        $"Solta uma nuvem de tinta que pode cegar inimigos a até {LearnedSkillRange} casas ({InkMp} PM)."),
                MonsterSpecies.WEADOG =>
                    T($"Bites an adjacent enemy with a chance to poison it ({FangsMp} MP).",
                        $"Morde um inimigo adjacente com chance de envenená-lo ({FangsMp} PM)."),
                MonsterSpecies.MISSURE =>
                    T($"Covers Koh for {CoverTurns} turns, taking blows aimed at him at half damage ({CoverMp} MP).",
                        $"Cobre Koh por {CoverTurns} turnos, recebendo por ele os golpes pela metade do dano ({CoverMp} PM)."),
                MonsterSpecies.TYRANT =>
                    T($"Lashes an adjacent enemy for 120% attack damage and knocks it back {TailWhipTiles} tiles ({TailWhipMp} MP).",
                        $"Atinge um inimigo adjacente com 120% do ataque e o arremessa {TailWhipTiles} casas para trás ({TailWhipMp} PM)."),
                _ => null
            };
        }

        private string CommandDescription(ManualOrder order, int spellId, ActorRecord actor) => order switch
        {
            ManualOrder.Magic when spellId > 0 => SpellEffect(spellId),
            ManualOrder.Assist when spellId > 0 => MixEffect(spellId),
            ManualOrder.Species => SpeciesCommandEffect(actor),
            ManualOrder.SecondarySpecies => T($"Bites the enemy ahead and heals HP equal to the damage dealt ({BloodsuckingMp} MP).",
                $"Morde o inimigo à frente e recupera PV igual ao dano causado ({BloodsuckingMp} PM)."),
            ManualOrder.Learned => LearnedSkillEffect(actor),
            ManualOrder.Scout => T("Reveals the entire floor map, items, traps, monsters and the elevator (16 MP).",
                "Revela todo o mapa do andar, itens, armadilhas, monstros e o elevador (16 PM)."),
            ManualOrder.RevertForm => T("Returns to Manoeva's original form, losing copied skills and spells (0 MP).",
                "Volta à forma original da Manoeva, perdendo as habilidades e magias copiadas (0 PM)."),
            _ => null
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
            DrawDialogueFrame(box, pageCorner: false);
            DrawHudText(new Rect(box.x + 12f, box.y + 8f, box.width - 24f, box.height - 16f),
                _hoverEffect, style, dialogue: true);
            _hoverEffect = null;
        }
    }
}
