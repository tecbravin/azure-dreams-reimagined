using System;
using System.Collections;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Habilidades de especie conferidas em dungeon/actor/select_creature_action_and_target.c e
    // nos arquivos dungeon/monster/*. As chances roll_actor_flag_once(N) do original valem
    // 1/N por ator (latch 0x8000). Habilidades direcionais consultam a casa em frente,
    // conforme select_creature_action_and_target.c.
    public sealed partial class TowerGameController
    {
        private const byte MeatItemId = 6;
        private const int LowMpThreshold = 64;      // has_low_actor_mp
        private const int MeatMpGain = 10;          // feed_actor_restore_mp: +0xA00
        private const int MeatThrowTiles = 3;
        private const int HypnosisRange = 16;
        private const int SleepSpellCue = 37;       // LaSleep: reaproveita o visual de sono
        private const sbyte SpeciesStatusTurns = 16;
        private const int HeightRiseLimit = 32;

        private readonly struct SpeciesTarget
        {
            internal readonly ActorRecord Actor;
            internal readonly Vector2Int Cell;
            internal SpeciesTarget(ActorRecord actor, Vector2Int cell) { Actor = actor; Cell = cell; }
        }

        // Efeitos aplicados depois do dano do turno: quem foi derrotado nao conclui a acao.
        private readonly List<(ActorRecord Caster, Action Effect)> _pendingSpeciesEffects = new();
        // Bolas de gelo do Glacier: resolvidas junto com o dano, ja nas posicoes finais.
        private readonly List<(ActorRecord Caster, Vector2Int Direction)> _pendingIceBoulders = new();
        private readonly List<(int Spell, int Level)> _speciesSpellScratch = new(MaxFamiliarSpells);

        // ----- Monstros selvagens ------------------------------------------------------------

        /// <summary>true = o monstro usou a habilidade da especie e gastou o turno.</summary>
        private bool TryWildSpeciesAbility(CreatureState creature, bool aware, ActorRecord target,
            Vector2Int targetCell, Vector2Int kohCell)
        {
            var actor = creature.Actor;
            var view = creature.View;
            var from = creature.Cell;
            var facingCell = from + HeadingStep(CurrentHeading(actor));
            bool facing = target != null && targetCell == facingCell && CanStrike(from, targetCell) && !IsSacredTile(targetCell);
            var toTarget = targetCell - from;
            if (TryWildLearnedSkill(creature)) return true;
            switch ((MonsterSpecies)actor.Species)
            {
                case MonsterSpecies.PULUNPA:
                    return TryCollarJack(creature, kohCell);
                case MonsterSpecies.DREAMIN:
                    return facing && !Combat.HasStatus(target, StatusId.SLEEP) && RollSpeciesAiOnce(actor, 2) &&
                        QueueHypnosis(actor, view, from, toTarget, new SpeciesTarget(target, targetCell));
                case MonsterSpecies.ZU:
                    return facing && !Combat.HasStatus(target, StatusId.PARALYSIS) && RollSpeciesAiOnce(actor, 2) &&
                        QueueZuRoar(actor, view, toTarget, target);
                case MonsterSpecies.MANDARA when target != null && TryQueueSpineWall(actor, view, from, targetCell):
                    return true;
                case MonsterSpecies.MANDARA:
                    return facing && !Combat.HasStatus(target, StatusId.CONFUSION) && RollSpeciesAiOnce(actor, 16) &&
                        QueueMandaraSpin(actor, view, from, new SpeciesTarget(target, targetCell));
                case MonsterSpecies.NOISE:
                    return RollSpeciesAiOnce(actor, 16) &&
                        TryAdjacentPartyFamiliar(from, StatusId.MAGIC_BIND, facingCell, out var singer) &&
                        QueueMagicBind(actor, view, singer.Cell - from, singer.Actor);
                case MonsterSpecies.CYCLONE:
                    return RollSpeciesAiOnce(actor, 8) &&
                        TryAdjacentPartyFamiliar(from, StatusId.PARALYSIS, facingCell, out var hungry) &&
                        QueueAnorexia(actor, view, hungry.Cell - from, hungry.Actor);
                case MonsterSpecies.BLUME:
                    return RollSpeciesAiOnce(actor, 4) &&
                        TryAdjacentPartyFamiliar(from, StatusId.BRAINWASH, null, out var puppet) &&
                        Mathf.Abs(TowerTileHeight(puppet.Cell) - TowerTileHeight(from)) <= HeightRiseLimit &&
                        QueueBrainwash(actor, view, puppet.Cell - from, puppet.Actor);
                case MonsterSpecies.BALOON:
                    return TileDistance(from, kohCell) == 1 && CanStrike(from, kohCell) &&
                        NeedsHealing(creature.Health, actor.MaxHp, actor.Level) && RollSpeciesAiOnce(actor, 16) &&
                        QueueBaloonFlight(actor, view, kohCell - from);
                case MonsterSpecies.SABER:
                case MonsterSpecies.SNOWMAN:
                    return TryFindAdjacentObstacle(actor, from, out var obstacle) &&
                        QueueObstacleBreak(actor, view, from, obstacle);
                case MonsterSpecies.WEADOG:
                    return aware && RollSpeciesAiOnce(actor, 32) && ActorRoomAt(from) >= 0 && AnyPartyFamiliarWithLowMp() &&
                        QueueMeatThrow(actor, view, from, HeadingStep(RoundedHeading(from, kohCell).Heading));
                case MonsterSpecies.METURTLE:
                    return TryWildCurlUp(creature, aware, kohCell) || TryWildGroupBoost(creature, target, HardbackSpell);
                case MonsterSpecies.METALBEE:
                    return TryWildCutter(creature, aware);
                case MonsterSpecies.TI_WU:
                    return TryWildGroupBoost(creature, target, RageSpell);
                case MonsterSpecies.HOLIP:
                    return TryWildMegaFlash(creature, target);
                case MonsterSpecies.DYNAMON:
                    return TryWildTumna(creature, target, targetCell);
                case MonsterSpecies.HOOTKUN:
                    return TryWildGlance(creature, target, targetCell);
                case MonsterSpecies.HOWHOOT:
                    return TryWildEvilEye(creature, target, targetCell);
                case MonsterSpecies.BOWDER:
                case MonsterSpecies.GUNDAGAL:
                case MonsterSpecies.LEOSTAR:
                    return TryWildFlameRush(creature, target, targetCell);
                case MonsterSpecies.MADILLON:
                case MonsterSpecies.KING_MADILLON:
                    return TryWildCurlUp(creature, aware, kohCell);
                case MonsterSpecies.LOUIE:
                    return TryWildDeathVacuum(creature, target, targetCell);
                case MonsterSpecies.GONPHANTO:
                    return target != null && CanCapture(new SpeciesTarget(target, targetCell)) && TryWildTouch(creature, target, targetCell) &&
                        QueueCapture(actor, view, targetCell - from, new SpeciesTarget(target, targetCell));
                case MonsterSpecies.DEMOROID:
                    return TryWildDance(creature);
                case MonsterSpecies.HEELAN:
                    return TryWildGoldStorm(creature);
                case MonsterSpecies.GECOLA:
                    return TryWildSelfDestruct(creature);
                case MonsterSpecies.CAPRAN when target == null || TileDistance(from, targetCell) > 1:
                    return TryWildGoo(creature, target, targetCell);
                case MonsterSpecies.CAPRAN:
                case MonsterSpecies.BLOODY:
                    return TryWildTouch(creature, target, targetCell) &&
                        QueueBloodsucking(actor, view, from, targetCell - from, new SpeciesTarget(target, targetCell));
                default:
                    return false;
            }
        }

        // ----- Comando de especie dos familiares ---------------------------------------------

        private bool IsDirectionalSpecies(ActorRecord actor) =>
            actor != null && (MonsterSpecies)EffectiveSpecies(actor) is MonsterSpecies.VOLCANO or MonsterSpecies.GLACIER or
                MonsterSpecies.BLUME or MonsterSpecies.DREAMIN or MonsterSpecies.ZU or MonsterSpecies.MANDARA or MonsterSpecies.NOISE or
                MonsterSpecies.CYCLONE or MonsterSpecies.SABER or MonsterSpecies.SNOWMAN or MonsterSpecies.WEADOG or
                MonsterSpecies.GOLEM or MonsterSpecies.TYRANT or MonsterSpecies.KILLER or MonsterSpecies.HOWHOOT or
                MonsterSpecies.BOWDER or MonsterSpecies.GUNDAGAL or MonsterSpecies.LEOSTAR or MonsterSpecies.LOUIE or MonsterSpecies.GONPHANTO or MonsterSpecies.BLOODY or
                MonsterSpecies.CAPRAN or MonsterSpecies.HOOTKUN or MonsterSpecies.DYNAMON or MonsterSpecies.GARUDA or MonsterSpecies.MANOEVA;

        private bool CanAimSpecies(ActorRecord actor, Vector2Int from, Vector2Int direction)
        {
            if (direction == Vector2Int.zero || !InsideMap(from + direction)) return false;
            return (MonsterSpecies)EffectiveSpecies(actor) switch
            {
                MonsterSpecies.VOLCANO => CanCreateRockAt(from, direction),
                MonsterSpecies.MANOEVA => ManoevaCopyTarget(actor, from, direction) != null,
                MonsterSpecies.BLUME => BlumeTarget(from, direction) != null,
                MonsterSpecies.DYNAMON => true,
                MonsterSpecies.HOOTKUN => EnemyInLine(actor, from, direction, GlanceRange).Actor != null,
                MonsterSpecies.HOWHOOT => EvilEyeTarget(actor, from, direction).Actor != null,
                MonsterSpecies.BOWDER or MonsterSpecies.GUNDAGAL or MonsterSpecies.LEOSTAR => FlameRushEnemy(actor, from, direction, out _).Actor != null,
                MonsterSpecies.GLACIER => IceBoulderStep(from, direction),
                MonsterSpecies.LOUIE => EnemyInLine(actor, from, direction, DeathVacuumRange).Actor != null,
                MonsterSpecies.GONPHANTO => CanCapture(TouchedEnemy(actor, from, direction)),
                MonsterSpecies.GARUDA => GarudaSeizeTarget(actor, from, direction).Actor != null,
                MonsterSpecies.BLOODY => TouchedEnemy(actor, from, direction).Actor != null,
                MonsterSpecies.CAPRAN => EnemyInLine(actor, from, direction, GooRange).Actor != null,
                _ => true
            };
        }

        /// <summary>Habilidades portadas neste arquivo; false = a especie nao e tratada aqui.</summary>
        private bool TryFamiliarSpeciesAbility(ActorRecord actor, GameObject view, Vector2Int from, Vector2Int direction)
        {
            var front = from + direction;
            bool used;
            switch ((MonsterSpecies)EffectiveSpecies(actor))
            {
                case MonsterSpecies.GLACIER:
                    used = QueueIceBoulder(actor, view, from, direction);
                    break;
                case MonsterSpecies.BLUME:
                    var enemy = BlumeTarget(from, direction);
                    used = enemy != null && QueueBrainwash(actor, view, direction, enemy, recruit: true);
                    break;
                case MonsterSpecies.MADILLON:
                case MonsterSpecies.KING_MADILLON:
                case MonsterSpecies.METURTLE:
                    used = QueueCurlUp(actor, view, direction == Vector2Int.zero ? HeadingStep(CurrentHeading(actor)) : direction);
                    break;
                case MonsterSpecies.LOUIE:
                    used = QueueDeathVacuum(actor, view, from, direction, EnemyInLine(actor, from, direction, DeathVacuumRange));
                    break;
                case MonsterSpecies.GONPHANTO:
                    used = QueueCapture(actor, view, direction, TouchedEnemy(actor, from, direction));
                    break;
                case MonsterSpecies.GECOLA:
                    used = QueueSelfDestruct(actor, view, from);
                    break;
                case MonsterSpecies.DEMOROID:
                    used = QueueDance(actor, view, from, direction == Vector2Int.zero ? HeadingStep(CurrentHeading(actor)) : direction);
                    break;
                case MonsterSpecies.CAPRAN:
                    used = QueueGoo(actor, view, from, direction, EnemyInLine(actor, from, direction, GooRange));
                    break;
                case MonsterSpecies.BLOODY:
                    used = QueueBloodsucking(actor, view, from, direction, TouchedEnemy(actor, from, direction));
                    break;
                case MonsterSpecies.BOWDER:
                case MonsterSpecies.GUNDAGAL:
                case MonsterSpecies.LEOSTAR:
                    var burned = FlameRushEnemy(actor, from, direction, out var landing);
                    used = QueueFlameRush(actor, view, from, direction, burned, landing);
                    break;
                case MonsterSpecies.HOLIP:
                    used = QueueMegaFlash(actor, view, from);
                    break;
                case MonsterSpecies.DYNAMON:
                    used = QueueTumna(actor, view, from, direction, FirstActorAlong(actor, from, direction, TumnaRange));
                    break;
                case MonsterSpecies.HOOTKUN:
                    used = QueueGlance(actor, view, from, direction, EnemyInLine(actor, from, direction, GlanceRange));
                    break;
                case MonsterSpecies.HOWHOOT:
                    used = QueueEvilEye(actor, view, from, direction, EvilEyeTarget(actor, from, direction));
                    break;
                case MonsterSpecies.DREAMIN:
                    used = QueueHypnosis(actor, view, from, direction, FirstActorAlong(actor, from, direction, HypnosisRange));
                    break;
                case MonsterSpecies.ZU:
                    used = TryActorAt(front, actor, out var barked) && CanStrike(from, front) &&
                        QueueZuRoar(actor, view, direction, barked);
                    break;
                case MonsterSpecies.MANDARA:
                    used = TryActorAt(front, actor, out var spun) && CanStrike(from, front) &&
                        QueueMandaraSpin(actor, view, from, new SpeciesTarget(spun, front));
                    break;
                case MonsterSpecies.NOISE:
                    used = TryActorAt(front, actor, out var muted) && CanStrike(from, front) && HasAnySpell(muted) &&
                        QueueMagicBind(actor, view, direction, muted);
                    break;
                case MonsterSpecies.CYCLONE:
                    used = TryActorAt(front, actor, out var patient) && CanStrike(from, front) &&
                        Combat.HasStatus(patient, StatusId.ANOREXIA) && QueueAnorexiaCure(actor, view, direction, patient);
                    break;
                case MonsterSpecies.SABER:
                case MonsterSpecies.SNOWMAN:
                    used = QueueObstacleBreak(actor, view, from, front) || QueueHeavyStrike(actor, view, from, direction);
                    break;
                case MonsterSpecies.WEADOG:
                    used = QueueMeatThrow(actor, view, from, direction);
                    break;
                case MonsterSpecies.GOLEM:
                    used = QueueGolemPunch(actor, view, from, direction);
                    break;
                case MonsterSpecies.TYRANT:
                    // First use transforms (no MP); in berserk form the command is the 8 MP berserk strike.
                    used = !IsBerserk(actor)
                        ? BeginTyrantBerserk(actor, view, direction == Vector2Int.zero ? _towerFacing : direction)
                        : QueueHeavyStrike(actor, view, from, direction, BerserkMp, 0x809, BerserkNum, BerserkDen);
                    break;
                case MonsterSpecies.KILLER:
                    used = QueueHeavyStrike(actor, view, from, direction, PsychedMp, 0x606, PsychedNum, PsychedDen,
                        T("revealed its true power!", "revelou seu verdadeiro poder!"));
                    break;
                case MonsterSpecies.STEALTH:
                    if (IsInvisible(actor)) { RevealActor(actor); used = true; }
                    else used = TryVanish(actor, view, direction == Vector2Int.zero ? _towerFacing : direction);
                    break;
                case MonsterSpecies.BALOON:
                    used = QueueBaloonLift(actor, view, direction == Vector2Int.zero ? _towerFacing : direction);
                    break;
                case MonsterSpecies.GARUDA:
                    used = QueueGarudaSeize(actor, view, from, direction, GarudaSeizeTarget(actor, from, direction));
                    break;
                default:
                    return false;
            }
            if (!used)
                AddSpeciesMessage(T("The familiar could not use that ability.", "O familiar não conseguiu usar a habilidade."));
            return true;
        }

        // ----- Habilidades -------------------------------------------------------------------

        // Gasta o MP (como no original, basta ter algum), mostra o gesto e agenda o efeito.
        private bool QueueSpeciesAbility(ActorRecord caster, GameObject view, Vector2Int direction, int mp,
            int sound, bool casting, Action effect)
        {
            if (!SpendMonsterMp(caster, mp * 256)) return false;
            RevertManoevaDisguise(caster);
            QueueMonsterSpriteAction(view, direction, casting: casting, sound: (RetailSfx)sound);
            if (effect != null) _pendingSpeciesEffects.Add((caster, effect));
            return true;
        }

        private bool QueueHypnosis(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction,
            SpeciesTarget target)
        {
            var name = TowerCombatName(caster);
            if (!QueueSpeciesAbility(caster, view, direction, 12, 0x812, true, () =>
                {
                    AddSpeciesMessage(T($"{name} used hypnosis.", $"{name} usou hipnose."));
                    if (target.Actor != null)
                        InflictByLuck(target.Actor, StatusId.SLEEP, 8, SpeciesStatusTurns,
                            "fell asleep", "adormeceu");
                })) return false;
            // Reimagined: no thrown orb for hypnosis; the swinging pocket watch (MonsterTurnSpriteView.DreaminWatch.cs) is the whole cue.
            return true;
        }

        // Rugido do Zu: protegido contra rugido nao sente; um familiar do grupo muda para uma
        // IA mais passiva; Koh, monstros e familiares em Esperar podem ficar paralisados.
        private bool QueueZuRoar(ActorRecord caster, GameObject view, Vector2Int direction, ActorRecord target)
        {
            var name = TowerCombatName(caster);
            return QueueSpeciesAbility(caster, view, direction, 8, 0x815, true, () =>
            {
                if (target.Hp == 0) return;
                var victim = TowerCombatName(target);
                AddSpeciesMessage(T($"{name} barked loudly.", $"{name} latiu alto."));
                if (IsTraitProtected(target, RoarProofTalent))
                {
                    GuardFeedback(target, true);
                    // Retail D_800E18F5.
                    AddSpeciesMessage(T($"{victim} was not affected by the barking.",
                        $"{victim} não foi afetado pelo latido."));
                    return;
                }
                if (TryMakeFamiliarPassive(target))
                {
                    // Retail D_800E195C.
                    AddSpeciesMessage(T($"{victim}'s behaviour changed!", $"O comportamento de {victim} mudou!"));
                    return;
                }
                InflictByLuck(target, StatusId.PARALYSIS, 16, SpeciesStatusTurns, "was paralyzed", "ficou paralisado");
            });
        }

        // Original: byte de IA +1 (0 agressivo ... 4 esperar). Correspondencia com o menu do
        // remake e inferida: Agressivo > Direto > Apoio > Seguir > Esperar; Mix Magic > Seguir.
        private bool TryMakeFamiliarPassive(ActorRecord target)
        {
            bool red = _familiar && target == _familiarActor;
            if (!red && target != _blueCollarAlly?.Actor) return false;
            var current = red && _familiarWaiting ? FamiliarAi.Wait : OrdersFor(target).Ai;
            if (current == FamiliarAi.Wait) return false;
            ApplyFamiliarAi(target, current switch
            {
                FamiliarAi.Aggressive => FamiliarAi.Direct,
                FamiliarAi.Direct => FamiliarAi.Support,
                FamiliarAi.Support => FamiliarAi.Follow,
                FamiliarAi.MixMagic => FamiliarAi.Follow,
                _ => FamiliarAi.Wait
            });
            return true;
        }

        private bool QueueMandaraSpin(ActorRecord caster, GameObject view, Vector2Int from, SpeciesTarget target)
        {
            var name = TowerCombatName(caster);
            if (!QueueSpeciesAbility(caster, view, target.Cell - from, 8, 0x60A, true, () =>
                {
                    if (target.Actor.Hp == 0) return;
                    AddSpeciesMessage(T($"{name} spun {TowerCombatName(target.Actor)} around.",
                        $"{name} fez {TowerCombatName(target.Actor)} girar."));
                    if (target.Actor == _playerActor)
                    {
                        _towerFacing = RollTowerDirection(allowDiagonals: true);
                        if (_kohSprite) _kohSprite.SetFacing(_towerFacing);
                    }
                    else MindOf(target.Actor).Heading = RollActorRange(8);
                    InflictByLuck(target.Actor, StatusId.CONFUSION, 40, SpeciesStatusTurns,
                        "became confused", "ficou confuso");
                })) return false;
            QueueSpellCue(0, UnitElement(caster), from, target.Cell, confuse: true); // Mandara's spin
            return true;
        }

        private bool QueueMagicBind(ActorRecord caster, GameObject view, Vector2Int direction, ActorRecord target)
        {
            int level = caster.Level;
            if (!QueueSpeciesAbility(caster, view, direction, 4, 0x80D, true, () =>
                InflictByLuck(target, StatusId.MAGIC_BIND, level * 4, level / 4 + 16,
                    "had its magic sealed", "teve a magia selada"))) return false;
            if (AssetMode.IsReimagined && TryActorCell(caster, out var from) && TryActorCell(target, out var to))
                _spellCues.Add(new SpellCue
                {
                    From = CellPosition(from) + Vector3.up * 0.6f, To = CellPosition(to) + Vector3.up * 0.5f,
                    Family = 17, Color = new Color(1f, 0.4f, 0.22f), Travel = 0.28f
                });
            return true;
        }

        private bool QueueAnorexia(ActorRecord caster, GameObject view, Vector2Int direction, ActorRecord target)
        {
            int level = target.Level; // request_random_slot_effect.c reads the victim's level
            if (!QueueSpeciesAbility(caster, view, direction, 4, 0x708, true, () =>
                    InflictByLuck(target, StatusId.ANOREXIA, 16, level / 4 + 32 + RollSpawnRange(4),
                        "lost its appetite", "perdeu o apetite"))) return false;
            if (TryActorCell(caster, out var from) && TryActorCell(target, out var to))
                QueueSpellCue(0, UnitElement(caster), from, to, cycloneSmoke: true);
            return true;
        }

        private bool QueueAnorexiaCure(ActorRecord caster, GameObject view, Vector2Int direction, ActorRecord target) =>
            QueueSpeciesAbility(caster, view, direction, 4, 0x708, true, () =>
            {
                if (target.Hp == 0) return;
                Status(target, StatusId.ANOREXIA, 0);
                AddSpeciesMessage(T($"{TowerCombatName(target)} got its appetite back.",
                    $"{TowerCombatName(target)} recuperou o apetite."));
            });

        // Lavagem cerebral: rand % sorte do alvo + nivel/4 >= 48.
        private ActorRecord BlumeTarget(Vector2Int from, Vector2Int direction)
        {
            var cell = from + direction;
            int index = CreatureAt(cell);
            if (index < 0 || !CanStrike(from, cell)) return null;
            var creature = _creatures[index];
            var actor = creature.Actor;
            // Keep scripted actors, obstacles and tower bosses in their encounter.
            return !creature.Boss && creature.Health > 0 && actor != null && actor.Hp > 0 &&
                TakesHolySide(actor) && !IsSubmerged(actor) ? actor : null;
        }

        // monster/blume/spawn_directional_particles_and_reset_actor.c spends 0x1000.
        // actor/state/toggle_attacker_target_status_pair.c uses caster luck + level/4 and PLAYER_SIDE for 0x10.
        private bool QueueBrainwash(ActorRecord caster, GameObject view, Vector2Int direction, ActorRecord target, bool recruit = false)
        {
            int bonus = caster.Level / 4;
            if (!QueueSpeciesAbility(caster, view, direction, 16, (int)RetailSfx.Spell, true, () =>
            {
                if (target.Hp == 0) return;
                int index = recruit ? CreatureIndexOf(target) : -1;
                if (recruit && index < 0) return;
                int luck = TargetLuck(recruit ? caster : target);
                if ((luck > 0 ? RollSpawnRange(luck) : 0) + bonus < 48 ||
                    !InflictSpeciesStatus(target, recruit ? StatusId.PLAYER_SIDE : StatusId.BRAINWASH, SpeciesStatusTurns))
                {
                    GuardFeedback(target, false);
                    AddSpeciesMessage(T($"{TowerCombatName(target)} resisted.", $"{TowerCombatName(target)} resistiu."));
                }
                else if (recruit)
                {
                    // Species callbacks run after indexed damage and deaths, before enemy planning.
                    var creature = _creatures[index];
                    _creatures.RemoveAt(index);
                    _thrownEggs.Add(new ThrownEggAlly
                    {
                        Actor = target, Cell = creature.Cell, View = creature.View,
                        OriginalEnemy = creature, Turns = int.MaxValue
                    });
                    BenefitFlash(target);
                    AddSpeciesMessage(T($"{TowerCombatName(target)} joined your side!", $"{TowerCombatName(target)} passou para o seu lado!"));
                }
                else
                    AddSpeciesMessage(T($"{TowerCombatName(target)} was brainwashed!",
                        $"{TowerCombatName(target)} sofreu lavagem cerebral!"));
            })) return false;
            if (AssetMode.IsReimagined && TryActorCell(caster, out var from) && TryActorCell(target, out var to))
                _spellCues.Add(new SpellCue
                {
                    From = CellPosition(from) + Vector3.up * 0.6f, To = CellPosition(to) + Vector3.up * 0.5f,
                    Family = 17, Color = new Color(0.95f, 0.42f, 0.92f), Travel = 0.32f
                });
            return true;
        }

        // rand % sorte < limite.
        private void InflictByLuck(ActorRecord target, sbyte status, int limit, int turns,
            string english, string portuguese)
        {
            if (target.Hp == 0) return;
            string name = TowerCombatName(target);
            int luck = TargetLuck(target);
            _statusShruggedOff = false;
            if ((luck <= 0 || RollSpawnRange(luck) < limit) && InflictSpeciesStatus(target, status, turns))
                AddSpeciesMessage(T($"{name} {english}!", $"{name} {portuguese}!"));
            else if (!_statusShruggedOff)
            {
                GuardFeedback(target, false);
                AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
            }
        }

        private int TargetLuck(ActorRecord target) => GoodBoyLuck(target, target == _playerActor && _area == Area.Tower
            ? KohLuckAtTowerTurn(_completedTowerTurns) : target.Luck);

        private bool InflictSpeciesStatus(ActorRecord target, sbyte status, int turns)
        {
            if (IsSubmerged(target) || (target == _playerActor && _testInvulnerable)) return false;
            Status(target, status, (sbyte)Mathf.Clamp(turns, 1, sbyte.MaxValue));
            return Combat.HasStatus(target, status);
        }

        private const int GarudaSeizeMp = 1;

        private SpeciesTarget GarudaSeizeTarget(ActorRecord garuda, Vector2Int from, Vector2Int direction)
        {
            var front = from + direction;
            return TryActorAt(front, garuda, out var target) && CanStrike(from, front) && !IsSacredTile(front) &&
                !IsSubmerged(target) && !IsObstacle(target) && !IsBoss(target) && !IsCaptured(target) &&
                !HasTalent(target, AbductProofTalents)
                ? new SpeciesTarget(target, front) : default;
        }

        // Familiar Garuda: teleports the target directly ahead to a random open tile (1 MP).
        private bool QueueGarudaSeize(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target)
        {
            if (target.Actor == null) return false;
            var cells = new List<Vector2Int>();
            var sameRoomCells = new List<Vector2Int>();
            int sourceRoom = ActorRoomAt(target.Cell);
            for (int y = 1; y < ActiveMapSize - 1; y++)
            for (int x = 1; x < ActiveMapSize - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!GarudaLandingOpen(cell) || _abductionReservedCells.Contains(cell)) continue;
                if (sourceRoom >= 0 && ActorRoomAt(cell) == sourceRoom) sameRoomCells.Add(cell);
                else cells.Add(cell);
            }
            if (cells.Count == 0) cells = sameRoomCells;
            if (cells.Count == 0) return false;
            var destination = cells[RollSpawnRange(cells.Count)];
            var victim = target.Actor;
            var victimFrom = target.Cell;
            if (!QueueSpeciesAbility(caster, view, direction, GarudaSeizeMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (victim.Hp == 0 || !GarudaLandingOpen(destination)) return;
                    if (IsCaptured(victim)) { ReportCaptureHeld(victim); return; }
                    SpawnFx(_fxMagic, CellPosition(victimFrom), TrapAnimationSpeed);
                    PlaceActorAt(victim, destination, snapPlayerCamera: false);
                    SpawnFx(_fxMagic, CellPosition(destination), TrapAnimationSpeed);
                    PlayTrapSound("705", CellPosition(destination));
                    if (AssetMode.IsReimagined && isActiveAndEnabled)
                    {
                        var windGlow = new Color(0.45f, 0.92f, 1f);
                        StartCoroutine(SpellLightFlash(CellPosition(victimFrom) + Vector3.up * 0.45f, windGlow, 1.8f));
                        StartCoroutine(SpellLightFlash(CellPosition(destination) + Vector3.up * 0.45f, windGlow, 1.8f));
                    }
                    AddSpeciesMessage(T($"{TowerCombatName(caster)} seized {TowerCombatName(victim)} and teleported it away!",
                        $"{TowerCombatName(caster)} usou Seize e teleportou {TowerCombatName(victim)} para longe!"));
                })) return false;
            _abductionReservedCells.Add(destination);
            return true;
        }

        // update_actor_approach_descent_return.c: familiar Baloon carries Koh up one floor for 32 MP (0x2000)
        // when its level is at least the current floor and another floor exists above.
        private const int BaloonLiftMp = 32;

        private bool QueueBaloonLift(ActorRecord caster, GameObject view, Vector2Int direction)
        {
            if (IsCaptured(caster)) { ReportCaptureHeld(caster); return true; }
            if (IsCaptured(_playerActor)) { ReportCaptureHeld(_playerActor); return true; }
            return QueueSpeciesAbility(caster, view, direction, BaloonLiftMp, (int)RetailSfx.ReturnBeam, true, () =>
            {
                if (!CanAscendFromFloor)
                {
                    AddSpeciesMessage(T("No more floors above you!", "Não há mais andares acima de você!"));
                    return;
                }
                if (BossLocksElevator)
                {
                    AddSpeciesMessage(BossSealMessage);
                    return;
                }
                if (ItemImmobilized(_playerActor))
                {
                    AddSpeciesMessage(T($"{HeroName} cannot be lifted right now.", $"{HeroName} não pode ser erguido agora."));
                    return;
                }
                if (caster.Level < EffectiveTowerFloor)
                {
                    AddSpeciesMessage(T($"{TowerCombatName(caster)}'s level is too low to lift {HeroName} on this floor.",
                        $"O nível de {TowerCombatName(caster)} é baixo demais para erguer {HeroName} neste andar."));
                    return;
                }
                AddSpeciesMessage(T($"{TowerCombatName(caster)} lifted {HeroName} up a floor!",
                    $"{TowerCombatName(caster)} ergueu {HeroName} para o próximo andar!"));
                _trapAnimationSpeed = TowerAnimationSpeed * 0.7f;
                _trapGoUp = true;
            });
        }

        // Voo do Baloon ferido (relocate_entity_after_animation.c): reaparece longe de Koh (distancia Manhattan 33+, 32 tentativas).
        private bool QueueBaloonFlight(ActorRecord caster, GameObject view, Vector2Int direction) =>
            QueueSpeciesAbility(caster, view, direction, 16, 0x80A, true, () =>
            {
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    var cell = new Vector2Int(1 + RollSpawnRange(ActiveMapSize - 2), 1 + RollSpawnRange(ActiveMapSize - 2));
                    var away = cell - _playerCell;
                    if (Mathf.Abs(away.x) + Mathf.Abs(away.y) < 33 || !IsOpenSpeciesTile(cell)) continue;
                    if (!TryActorCell(caster, out var from)) return;
                    if (IsCaptured(caster)) { ReportCaptureHeld(caster); return; }
                    SpawnFx(_fxMagic, CellPosition(from));
                    PlaceActorAt(caster, cell);
                    SpawnFx(_fxMagic, CellPosition(cell));
                    PlayRetailSound((RetailSfx)0x705, at: CellPosition(cell));
                    AddSpeciesMessage(T($"{TowerCombatName(caster)} floated away.",
                        $"{TowerCombatName(caster)} saiu voando."));
                    return;
                }
            });

        // ----- Cura propria e golpe confuso --------------------------------------------------

        // select_creature_action_and_target.c: quem tem Heal/Forth e esta com HP baixo para o
        // nivel cura a si mesmo, sem sorteio (entre os selvagens, Battnel e Nyuel com DeHeal).
        private bool TryMonsterSelfHeal(CreatureState creature)
        {
            var actor = creature.Actor;
            if (!CanCastMagic(actor) || (!NeedsHealing(creature.Health, actor.MaxHp, actor.Level) && !NyuelBossWantsHealing(creature))) return false;
            int spell = WildSpell(actor);
            int family = SpellFamily(spell);
            if (family is not (8 or 9)) return false;
            int cost = NativeSpellCost(spell);
            if ((actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor)) ||
                !SpendMonsterMp(actor, cost)) return false;
            RevertManoevaDisguise(actor);
            QueueMonsterSpriteAction(creature.View, HeadingStep(CurrentHeading(actor)), casting: true);
            QueueSpellCue(spell, UnitElement(actor), creature.Cell, creature.Cell);
            _pendingSpeciesEffects.Add((actor, () =>
            {
                int index = CreatureIndexOf(actor);
                if (index < 0) return;
                AdjustItemHealth(actor, SpellHealing(SpellForElement(spell, UnitElement(actor)), actor.Level, actor.Hp));
                actor.Hp = StatByte(_creatures[index].Health);
                AddSpeciesMessage(T($"{TowerCombatName(actor)} healed itself.", $"{TowerCombatName(actor)} se curou."));
            }));
            return true;
        }

        // Salal: every ailment goes, and lowered attack and defense come back (same routine as the curing items).
        private void CastSalal(ActorRecord target)
        {
            if (target == null || target.Hp == 0) return;
            bool ailing = HasAilment(target);
            RestoreConditions(target);
            BenefitFlash(target);
            string name = target == _playerActor ? HeroName : TowerCombatName(target);
            _message = ailing ? T($"{name} was cured of every ailment.", $"{name} foi curado de todos os males.")
                : T($"{name} has no ailment.", $"{name} não tem nenhum mal.");
        }

        // A wild monster that knows Salal cures itself as soon as it can act.
        private bool TryMonsterSelfCure(CreatureState creature)
        {
            var actor = creature.Actor;
            if (!HasAilment(actor) || !CanCastMagic(actor) || WildSpell(actor) != SalalSpell) return false;
            int cost = NativeSpellCost(SalalSpell);
            if ((actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor)) ||
                !SpendMonsterMp(actor, cost)) return false;
            QueueMonsterSpriteAction(creature.View, HeadingStep(CurrentHeading(actor)), casting: true);
            QueueSpellCue(SalalSpell, UnitElement(actor), creature.Cell, creature.Cell);
            _pendingSpeciesEffects.Add((actor, () =>
            {
                RestoreConditions(actor);
                AddSpeciesMessage(T($"{TowerCombatName(actor)} cured itself with Filwel.", $"{TowerCombatName(actor)} se curou com Filwel."));
            }));
            return true;
        }

        // check_entity_interaction_compatibility: confuso, qualquer vizinho serve de alvo.
        private bool HasAdjacentOther(ActorRecord self, Vector2Int from, Vector2Int kohCell)
        {
            for (int heading = 0; heading < 8; heading++)
            {
                var cell = from + HeadingStep(heading);
                if (!CanStrike(from, cell)) continue;
                int enemy = CreatureAt(cell);
                if ((self != _playerActor && cell == kohCell) ||
                    (_familiar && self != _familiarActor && cell == _familiarCell) ||
                    (enemy >= 0 && _creatures[enemy].Actor != self) ||
                    AnyThrownEggViewAt(cell, self)) return true;
            }
            return false;
        }

        // Golpe de um monstro confuso em outro monstro ou num familiar arremessado.
        private void StrikeBystander(CreatureState attacker, Vector2Int cell)
        {
            int enemy = CreatureAt(cell);
            var ally = enemy < 0 ? ThrownEggBlocking(cell) : null;
            var target = enemy >= 0 ? _creatures[enemy].Actor : ally?.Actor;
            if (target == null || target == attacker.Actor) return;
            int damage = WithItemCombatEffects(attacker.Actor, Mathf.Max(1, (int)attacker.Actor.CurrentAttack), target,
                attacker.Cell, cell);
            if (enemy >= 0) QueueCreatureDamage(attacker.Actor, enemy, damage, contact: true);
            else
            {
                target.Hp = StatByte(target.Hp - damage);
                RecordTowerHit(attacker.Actor, target, damage);
            }
        }

        // Familiar confuso acertando Koh ou outro aliado.
        private void QueueConfusedFriendlyStrike(ActorRecord actor, Vector2Int from, Vector2Int cell,
            Vector2Int kohCell)
        {
            var view = actor == _familiarActor ? _familiar : _blueCollarAlly?.View;
            QueueMonsterSpriteAction(view, cell - from, targetHeight: TowerTileHeight(cell) - TowerTileHeight(from));
            SpendMonsterMp(actor, IsBerserk(actor) ? BerserkMp * 256 : 256);
            var ally = ThrownEggBlocking(cell, actor);
            var target = cell == kohCell ? _playerActor :
                _familiar && actor != _familiarActor && cell == _familiarCell ? _familiarActor : ally?.Actor;
            if (target == null || IsSacredTile(cell)) return;
            int attack = actor == _familiarActor ? FamiliarWeaponDamage() : actor.CurrentAttack;
            int damage = WithItemCombatEffects(actor, attack, target, from, cell);
            if (target == _playerActor) _pendingPlayerDamage += damage;
            else if (target == _familiarActor) _pendingFamiliarDamage += damage;
            else if (target == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += damage;
            else target.Hp = StatByte(target.Hp - damage);
            RecordTowerHit(actor, target, damage, needsActiveFamiliar: target == _familiarActor);
            RevertManoevaDisguise(actor);
        }

        // ----- Obstaculos (Saber / Snowman) --------------------------------------------------

        private bool IsObstacleAt(Vector2Int cell, ActorRecord self)
        {
            if (IceBlockIndexAt(cell) >= 0) return true;
            int enemy = CreatureAt(cell);
            return enemy >= 0 && _creatures[enemy].Actor != self && _creatures[enemy].Actor.Species is >= 0x33 and <= 0x36 &&
                _creatures[enemy].Health > 0;
        }

        private bool TryFindAdjacentObstacle(ActorRecord actor, Vector2Int from, out Vector2Int cell)
        {
            for (int heading = 0; heading < 8; heading++)
            {
                cell = from + HeadingStep(heading);
                if (IsObstacleAt(cell, actor) && CanStrike(from, cell)) return true;
            }
            cell = default;
            return false;
        }

        private bool QueueObstacleBreak(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int cell)
        {
            if (!IsObstacleAt(cell, caster) || !CanStrike(from, cell)) return false;
            bool ice = IceBlockIndexAt(cell) >= 0;
            int rock = ice ? -1 : CreatureAt(cell);
            if (!QueueSpeciesAbility(caster, view, cell - from, 4, 0x606, false, () =>
                {
                    PlayRetailSound((RetailSfx)(ice ? 0x80B : 0x601), at: CellPosition(cell));
                    if (ice) RemoveIceBlock(cell);
                    AddSpeciesMessage(T($"{TowerCombatName(caster)} smashed the obstacle.",
                        $"{TowerCombatName(caster)} destruiu o obstáculo."));
                })) return false;
            if (rock >= 0) QueueCreatureDamage(caster, rock, Mathf.Max(1, _creatures[rock].Health));
            return true;
        }

        private void RemoveIceBlock(Vector2Int cell)
        {
            int index = IceBlockIndexAt(cell);
            if (index < 0) return;
            RemoveTowerWall(cell);
            SpawnFx(AssetMode.Load<GameObject>("FX/FX_Water"), CellPosition(cell) + Vector3.up * 0.5f);
            RemoveGenerated(_iceBlocks[index].view);
            _iceBlocks.RemoveAt(index);
        }

        // Saber/Snowman: native callbacks resolve a normal physical strike (multiplier 1).
        private bool QueueHeavyStrike(ActorRecord actor, GameObject view, Vector2Int from, Vector2Int direction,
            int mp = 4, int sound = 0x606, int num = 1, int den = 1, string message = null)
        {
            var cell = from + direction;
            int enemy = CreatureAt(cell);
            if (enemy < 0 || !CanStrike(from, cell) ||
                !QueueSpeciesAbility(actor, view, direction, mp, sound, false, null)) return false;
            if (message != null) AddSpeciesMessage($"{TowerCombatName(actor)} {message}");
            if (actor.Species == (byte)MonsterSpecies.KILLER) BeginKillerPresentation(view, direction);
            int attack = actor == _familiarActor ? FamiliarWeaponDamage() : actor.CurrentAttack;
            byte savedLuck = actor.Luck;
            try
            {
                // Explicit Killer species command forces the native psyched-up Luck, regardless of wild unlock.
                if (actor.Species == (byte)MonsterSpecies.KILLER) actor.Luck = 255;
                QueueCreatureDamage(actor, enemy, WithItemCombatEffects(actor, Mathf.Max(1, attack * num / den), _creatures[enemy].Actor,
                    from, cell), contact: true);
            }
            finally { actor.Luck = savedLuck; }
            return true;
        }

        // ----- Carne (Weadog) ----------------------------------------------------------------

        private static bool IsMeat(DungeonItemEntry item) =>
            item != null && item.Kind == CollarKind && item.Subtype == MeatItemId;

        private bool AnyPartyFamiliarWithLowMp() =>
            (_familiar && _familiarActor.CurrentMp < LowMpThreshold) ||
            (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 && _blueCollarAlly.Actor.CurrentMp < LowMpThreshold);

        private bool QueueMeatThrow(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction)
        {
            var landing = from;
            for (int i = 0; i < MeatThrowTiles && HasThrowPassage(landing, direction); i++) landing += direction;
            var name = TowerCombatName(caster);
            return QueueSpeciesAbility(caster, view, direction, 32, 0x707, false, () =>
            {
                if (DropTowerReward(landing, ItemSystem.CreateFloorItem(MeatItemId, CollarKind, 0)))
                    AddSpeciesMessage(T($"{name} threw a piece of meat.", $"{name} jogou um pedaço de carne."));
            });
        }

        // Com menos de 64 MP e carne na sala, o monstro vai ate ela antes de qualquer outra
        // acao. Pisar nela consome a carne sem recuperar MP (comportamento do jogo original).
        private bool TryPlanMeatWalk(ActorRecord actor, Vector2Int from, Func<Vector2Int, bool> open, out Vector2Int step)
        {
            step = Vector2Int.zero;
            if (actor.Species == (byte)MonsterSpecies.WEADOG || actor.CurrentMp >= LowMpThreshold ||
                _towerItemTraps == null) return false;
            int room = ActorRoomAt(from), best = int.MaxValue;
            if (room < 0) return false;
            Vector2Int meat = default;
            foreach (var cell in _itemMarkers.Keys)
            {
                int distance = TileDistance(from, cell);
                if (distance >= best || ActorRoomAt(cell) != room || !IsMeat(_towerItemTraps.GetItemAt(cell))) continue;
                best = distance;
                meat = cell;
            }
            if (best == int.MaxValue) return false;
            if (meat != from)
            {
                step = ApproachStep(actor, from, meat, open);
                return true;
            }
            if (Combat.HasStatus(actor, StatusId.ANOREXIA) || _towerItemTraps.TakeItem(from) == null) return false;
            if (_itemMarkers.Remove(from, out var view) && view) RemoveGenerated(view);
            PlayRetailSound(RetailSfx.Eat, at: CellPosition(from));
            AddSpeciesMessage(T($"{TowerCombatName(actor)} ate the meat.", $"{TowerCombatName(actor)} comeu a carne."));
            return true;
        }

        // feed_actor_restore_mp: com anorexia o familiar recusa qualquer comida.
        private bool RefusesByAnorexia(DungeonItemEntry item, ActorRecord actor)
        {
            if (item == null || actor == null || !Combat.HasStatus(actor, StatusId.ANOREXIA) ||
                item.Kind == ItemKind.Ball || (IsTrollWeapon(item) && IsTroll(actor))) return false;
            _message = T("The familiar has no appetite and refuses it.", "O familiar está sem apetite e recusa.");
            return true;
        }

        // ----- Bola de gelo (Glacier) --------------------------------------------------------

        // A bola (e quem ela empurra) segue em frente sem descer e subindo no maximo um bloco.
        private bool IceBoulderStep(Vector2Int cell, Vector2Int direction)
        {
            if (!HasTowerPassage(cell, direction)) return false;
            int rise = TowerTileHeight(cell + direction) - TowerTileHeight(cell);
            return rise >= 0 && rise <= HeightRiseLimit;
        }

        private bool IceBoulderPathClear(Vector2Int from, Vector2Int to)
        {
            var direction = new Vector2Int(Math.Sign(to.x - from.x), Math.Sign(to.y - from.y));
            for (var cell = from; cell != to; cell += direction)
                if (!IceBoulderStep(cell, direction)) return false;
            return true;
        }

        // glacier/find_nearby_eligible_entry.c accepts eligible actors of either faction and excludes
        // the four wall species (0x33..0x36); the moving-effect callback also rejects submerged actors.
        private bool CanIceBoulderPush(ActorRecord actor) => actor != null &&
            (actor.Species < 0x33 || actor.Species > 0x36) && !IsSubmerged(actor);

        // O MP e gasto mesmo que a bola se quebre no caminho.
        private bool QueueIceBoulder(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction)
        {
            if (!IceBoulderStep(from, direction) ||
                !QueueSpeciesAbility(caster, view, direction, 8, 0x80A, true, null)) return false;
            _pendingIceBoulders.Add((caster, direction));
            return true;
        }

        private void ResolveIceBoulders()
        {
            foreach (var (caster, direction) in _pendingIceBoulders)
            {
                int casterIndex = CreatureIndexOf(caster);
                // Koh age antes: um Glacier derrotado neste turno nao chega a lancar a bola.
                if (casterIndex >= 0 && _creatureDamage.ForTarget(casterIndex) >= _creatures[casterIndex].Health) continue;
                if (!TryActorCell(caster, out var from)) continue;
                var spawn = from + direction;
                AddSpeciesMessage(T($"{TowerCombatName(caster)} rolled a block of ice.",
                    $"{TowerCombatName(caster)} lançou um bloco de gelo."));
                if (!IceBoulderStep(from, direction))
                {
                    StartCoroutine(RollIceBoulder(spawn, spawn));
                    continue;
                }
                var position = spawn;
                ActorRecord victim = null;
                // The original associates an eligible occupant of the first cell before the effect starts.
                // Do not let that actor turn an immediate collision into a no-op.
                if (BellCellOccupied(spawn))
                {
                    if (!TryActorAt(spawn, caster, out var atSpawn) || !CanIceBoulderPush(atSpawn))
                    {
                        StartCoroutine(RollIceBoulder(spawn, spawn));
                        continue;
                    }
                    var pushedTo = PushWithIceBoulder(caster, atSpawn, spawn, direction);
                    StartCoroutine(RollIceBoulder(spawn, pushedTo));
                    continue;
                }
                while (IceBoulderStep(position, direction))
                {
                    var next = position + direction;
                    if (BellCellOccupied(next))
                    {
                        if (TryActorAt(next, caster, out var hit) && CanIceBoulderPush(hit))
                        {
                            victim = hit;
                            var pushedTo = PushWithIceBoulder(caster, victim, next, direction);
                            position = pushedTo - direction;
                        }
                        break;
                    }
                    position = next;
                }
                StartCoroutine(RollIceBoulder(spawn, position));
            }
            _pendingIceBoulders.Clear();
        }

        private Vector2Int PushWithIceBoulder(ActorRecord caster, ActorRecord target, Vector2Int from,
            Vector2Int direction)
        {
            // update_moving_item_effect pushes the attached actor forward until the next tile is blocked,
            // then applies the Glacier's elemental impact at the last reachable tile.
            GameObject targetView = IceBoulderActorView(target);
            var destination = from;
            while (!IsCaptured(target) && IceBoulderStep(destination, direction) && !BellCellOccupied(destination + direction))
                destination += direction;
            PlaceActorAt(target, destination, snapPlayerCamera: false);
            if (targetView && destination != from)
            {
                targetView.transform.position = CellPosition(from);
                StartCoroutine(AnimateIceBoulderPush(targetView, target == _playerActor, from, destination, direction));
            }
            else if (target == _playerActor)
                UpdateCameraFollow(snap: true);
            int message = _turnDamageMessages.Count;
            HitWithIceBoulder(caster, target);
            if (targetView && destination != from && _turnDamageMessages.Count > message)
                _icePushHits[message] = IcePushSecondsPerTile * TileDistance(from, destination);
            return destination;
        }

        private const float IcePushSecondsPerTile = 0.08f;
        // Hit message -> seconds until the pushed unit stops: the retail blow lands there, not where the push began.
        private readonly Dictionary<int, float> _icePushHits = new();

        private IEnumerator PresentHitAfterPush(ActorRecord target, ActorRecord source, int element, int damage, float seconds, int affinity)
        {
            yield return new WaitForSeconds(seconds);
            PlayRetailSound(RetailSfx.Hit, at: TowerActorPosition(target));
            PresentTowerHit(target, source, element, damage, false, affinity: affinity);
        }

        private GameObject IceBoulderActorView(ActorRecord actor)
        {
            int enemy = CreatureIndexOf(actor);
            if (enemy >= 0) return _creatures[enemy].View;
            if (actor == _playerActor) return _player;
            if (_familiar && actor == _familiarActor) return _familiar;
            if (_blueCollarAlly?.View && actor == _blueCollarAlly.Actor) return _blueCollarAlly.View;
            return ThrownEggOf(actor)?.View;
        }

        private IEnumerator AnimateIceBoulderPush(GameObject view, bool followsCamera, Vector2Int from,
            Vector2Int to, Vector2Int direction, bool sapphireSlide = false)
        {
            const float secondsPerTile = IcePushSecondsPerTile;
            var cell = from;
            float elapsed = sapphireSlide ? _sapphireDelta : 0f;
            while (view && cell != to)
            {
                var start = CellPosition(cell);
                if (sapphireSlide && AssetMode.IsReimagined && ParticlesEnabled)
                {
                    SprayIceChips(start, direction, false);
                }
                cell += direction;
                var end = CellPosition(cell);
                bool lastTile = cell == to;
                while (view && elapsed < secondsPerTile)
                {
                    float u = Mathf.Clamp01(elapsed / secondsPerTile);
                    float step = lastTile && AssetMode.IsReimagined ? Mathf.Sin(u * Mathf.PI * 0.5f) : u;
                    view.transform.position = Vector3.Lerp(start, end, step);
                    if (followsCamera) UpdateCameraFollow(snap: false);
                    yield return null;
                    elapsed += sapphireSlide ? _sapphireDelta : Time.deltaTime;
                }
                elapsed = sapphireSlide ? elapsed - secondsPerTile : 0f;
                if (view) view.transform.position = end;
            }
            if (sapphireSlide && view && AssetMode.IsReimagined && ParticlesEnabled)
            {
                if (!CanTowerStep(to, direction, _playerActor))
                    SprayIceChips(CellPosition(to), direction, true);
            }
            if (view && followsCamera) UpdateCameraFollow(snap: false);
        }

        // apply_attack_power_and_element_effects: poder (7 + nivel) * 2 com afinidade elemental de agua.
        private void HitWithIceBoulder(ActorRecord caster, ActorRecord target) => HitWithProjectile(caster, target, Element.Water);

        private void HitWithProjectile(ActorRecord caster, ActorRecord target, int element)
        {
            ClampPermanentAttributes(caster);
            ClampPermanentAttributes(target);
            if (BlocksDamage(target)) return;
            byte oldDefense = target.CurrentDefense, oldDefenseBonus = target.DefenseEquipBase;
            var oldShield = target.Shield;
            int damage;
            try
            {
                var shield = ActiveCombatShield(target);
                ApplyCombatDefense(target, shield);
                // glacier/update_moving_item_effect.c: apply_attack_power_and_element_effects(target, 7, level, ..., 2):
                // power 7 + caster level, water element against the target's element (same routine as spells).
                damage = Mathf.Max(1, -Combat.ResolveSpellDamage(caster, target, 7, caster.Level,
                    element, UnitElement(target) | GearElement(shield), caster.Level));
            }
            finally
            {
                target.CurrentDefense = oldDefense;
                target.DefenseEquipBase = oldDefenseBonus;
                target.Shield = oldShield;
            }
            RevertManoevaDisguise(target);
            QueueAbilityDamage(caster, target, damage, element);
        }

        /// <summary>Damage of an ability, applied with the other hits of the phase whoever the target is.</summary>
        private void QueueAbilityDamage(ActorRecord caster, ActorRecord target, int damage, int element)
        {
            int enemy = CreatureIndexOf(target);
            if (enemy >= 0)
            {
                QueueCreatureDamage(caster, enemy, damage, element: element);
                return;
            }
            if (target == _playerActor) _pendingPlayerDamage += damage;
            else if (target == _familiarActor) _pendingFamiliarDamage += damage;
            else if (target == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += damage;
            else target.Hp = StatByte(target.Hp - damage);
            RecordTowerHit(caster, target, damage, needsActiveFamiliar: target == _familiarActor, element: element);
        }

        private IEnumerator RollIceBoulder(Vector2Int from, Vector2Int to)
        {
            var view = CreateIceView(from, "Ice Boulder", out var lift);
            PlayRetailSound((RetailSfx)0x808, at: CellPosition(from));
            var start = view.transform.position;
            var end = start + CellPosition(to) - CellPosition(from);
            float duration = 0.08f * Mathf.Max(1, TileDistance(from, to));
            for (float elapsed = 0f; view && elapsed < duration; elapsed += Time.deltaTime)
            {
                float u = Mathf.Clamp01(elapsed / duration);
                float rollT = AssetMode.IsReimagined ? Mathf.Lerp(u, u * u, 0.30f) : u;
                view.transform.position = Vector3.Lerp(start, end, rollT);
                if (AssetMode.IsReimagined) view.transform.Rotate(Vector3.forward, -540f * Time.deltaTime, Space.Self);
                yield return null;
            }
            if (!view) yield break;
            PlayRetailSound((RetailSfx)0x80B, at: CellPosition(to));
            SpawnFx(AssetMode.Load<GameObject>("FX/FX_Water"), CellPosition(to) + Vector3.up * lift);
            RemoveGenerated(view);
        }

        // ----- Consultas ---------------------------------------------------------------------

        private bool HasAnySpell(ActorRecord actor)
        {
            FillFamiliarSpellList(actor, _speciesSpellScratch);
            return _speciesSpellScratch.Count > 0;
        }

        // A familiar in reach without the status, on the given tile when there is one. (Filter values
        // instead of a lambda: its closure was allocated for every monster on every turn.)
        private bool TryAdjacentPartyFamiliar(Vector2Int from, sbyte withoutStatus, Vector2Int? at, out SpeciesTarget target)
        {
            if (_familiar && _familiarHealth > 0 && Reachable(_familiarActor, _familiarCell))
            {
                target = new SpeciesTarget(_familiarActor, _familiarCell);
                return true;
            }
            var blue = _blueCollarAlly;
            if (blue?.View && blue.Actor.Hp > 0 && Reachable(blue.Actor, blue.Cell))
            {
                target = new SpeciesTarget(blue.Actor, blue.Cell);
                return true;
            }
            target = default;
            return false;

            bool Reachable(ActorRecord actor, Vector2Int cell) => !IsSubmerged(actor) &&
                !_manoevaDisguised.ContainsKey(actor) && CanStrike(from, cell) && !IsSacredTile(cell) &&
                (at == null || TryActorCell(actor, out var standing) && standing == at.Value) &&
                !Combat.HasStatus(actor, withoutStatus);
        }

        /// <summary>Quem ocupa a casa (Koh, familiares, ovos arremessados ou monstros), menos quem age.</summary>
        private bool TryActorAt(Vector2Int cell, ActorRecord self, out ActorRecord actor)
        {
            int enemy = CreatureAt(cell);
            actor = enemy >= 0 ? _creatures[enemy].Actor :
                cell == _playerCell ? _playerActor :
                _familiar && cell == _familiarCell ? _familiarActor :
                ThrownEggBlocking(cell)?.Actor;
            if (actor == null && _blueCollarAlly?.View && _blueCollarAlly.Cell == cell) actor = _blueCollarAlly.Actor;
            return actor != null && actor != self;
        }

        private bool TryActorCell(ActorRecord actor, out Vector2Int cell)
        {
            int enemy = CreatureIndexOf(actor);
            if (enemy >= 0) { cell = _creatures[enemy].Cell; return true; }
            if (actor == _playerActor) { cell = _playerCell; return true; }
            if (_familiar && actor == _familiarActor) { cell = _familiarCell; return true; }
            if (_blueCollarAlly?.View && actor == _blueCollarAlly.Actor) { cell = _blueCollarAlly.Cell; return true; }
            if (ThrownEggOf(actor) is { } ally && ally.View) { cell = ally.Cell; return true; }
            cell = default;
            return false;
        }

        private SpeciesTarget FirstActorAlong(ActorRecord self, Vector2Int from, Vector2Int direction, int range)
        {
            var cell = from;
            for (int i = 0; i < range; i++)
            {
                if (!FamiliarHasSight(cell, cell + direction)) break;
                cell += direction;
                if (TryActorAt(cell, self, out var actor)) return new SpeciesTarget(actor, cell);
            }
            return default;
        }

        private void PlaceActorAt(ActorRecord actor, Vector2Int cell, bool snapPlayerCamera = true)
        {
            GameObject view = null;
            int enemy = CreatureIndexOf(actor);
            if (enemy >= 0)
            {
                var creature = _creatures[enemy];
                creature.Cell = cell;
                _creatures[enemy] = creature;
                view = creature.View;
            }
            else if (actor == _playerActor)
            {
                _playerCell = cell;
                view = _player;
                _elevatorDeclined = false;
            }
            else if (_familiar && actor == _familiarActor)
            {
                _familiarCell = cell;
                view = _familiar;
            }
            else if (_blueCollarAlly?.View && actor == _blueCollarAlly.Actor)
            {
                _blueCollarAlly.Cell = cell;
                view = _blueCollarAlly.View;
            }
            else if (ThrownEggOf(actor) is { } ally)
            {
                ally.Cell = cell;
                view = ally.View;
            }
            SetActorCell(actor, cell);
            if (view) view.transform.position = CellPosition(cell);
            if (actor == _playerActor && snapPlayerCamera) UpdateCameraFollow(snap: true);
        }

        private void ResolveSpeciesEffects()
        {
            // Presentation must release offsets even when the caster died and its callback is skipped.
            ClearSpecialEffectPresentations(cancel: true);
            foreach (var (caster, effect) in _pendingSpeciesEffects)
                if (caster.Hp > 0) effect();
            _pendingSpeciesEffects.Clear();
            ReleaseLostCollars();
        }
    }
}
