using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Dogura Chaos, the boss of the second tower's 95th floor (owner's rules; not in the original).
    /// 500 HP, 700 MP, attack 170, defense 150. Takes half the damage of any source while it has at least half its MP.
    /// Skills: Vacuum (pulls distant targets or items toward it), Jinx, Skewer (a thrust at one target), Death Ball (a
    /// high-damage toxic projectile) and Flame Rush. Power, range and MP are the remake's.
    /// Demonic Regeneration: at 40% HP or less it spends a turn preparing and on the next pays 100 MP for 200 HP. Once
    /// an ailment or the Holy Sword has touched it, it never tries again in that fight, even if it was already preparing.
    /// The Holy Sword also takes away the halved damage and a fifth of the damage it deals, until the end of the fight.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int RegenerationBelowPercent = 40, RegenerationMp = 100, RegenerationHp = 200;
        private const int ChaosSkillOdds = 2;
        private const int SkewerRange = 2, SkewerMp = 14;
        private const int DeathBallRange = 8, DeathBallMp = 28, DeathBallPower = 28, DeathBallPoisonLimit = 32, DeathBallPoisonTurns = 8;

        private const int ChaosWeakenedPercent = 80;

        private bool _chaosPreparing, _chaosRegenerationBroken, _chaosBarrierDown, _chaosWeakened;

        private void ResetChaosBoss() => _chaosPreparing = _chaosRegenerationBroken = _chaosBarrierDown = _chaosWeakened = false;

        private bool IsChaosBoss(ActorRecord actor) =>
            actor != null && actor.Species == (byte)MonsterSpecies.DOGURA_CHAOS && IsBoss(actor);

        private static bool HasHalfItsMp(ActorRecord actor) => actor.MpRaw * 2 >= actor.MaxMp * 256;

        /// <summary>Half of any damage until its MP falls below half. Called once per damage, where it is dealt.</summary>
        private int ChaosBarrier(int damage, ActorRecord target) =>
            damage > 0 && !_chaosWeakened && IsChaosBoss(target) && HasHalfItsMp(target) ? Mathf.Max(1, damage / 2) : damage;

        /// <summary>Hit or struck by a thrown Holy Sword: no more barrier nor regeneration, and weaker blows and spells.</summary>
        private void WeakenChaosBoss(ActorRecord actor)
        {
            if (_chaosWeakened || !IsChaosBoss(actor)) return;
            _chaosWeakened = _chaosBarrierDown = _chaosRegenerationBroken = true;
            _chaosPreparing = false;
            ShowChaosBarrierBreak(actor, holy: true);
            AddSpeciesMessage(T("Divine protection weakens Dogura!", "A proteção divina enfraquece Dogura!"));
        }

        private void ShowChaosBarrierBreak(ActorRecord actor, bool holy)
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower || actor == null) return;
            var view = TowerViewOf(actor);
            if (!view) return;
            var pos = view.transform.position + Vector3.up * 0.55f;
            var tint = holy ? new Color(1f, 0.92f, 0.42f) : new Color(0.84f, 0.42f, 1f);
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(view, tint);
            AddDetail(pos, Detail.Immune, tint, 0.62f);
            if (ParticlesEnabled) SpawnFx(_fxMagic, pos);
            if (isActiveAndEnabled) StartCoroutine(SpellLightFlash(pos, tint, holy ? 2.4f : 1.9f));
            ShakeCamera(holy ? 0.10f : 0.07f, 0.22f);
        }

        private int WeakenedDamage(int damage, ActorRecord attacker) =>
            damage > 0 && _chaosWeakened && IsChaosBoss(attacker) ? Mathf.Max(1, damage * ChaosWeakenedPercent / 100) : damage;

        /// <summary>An ailment took hold.</summary>
        private void BreakChaosRegeneration(ActorRecord actor)
        {
            if (_chaosRegenerationBroken || !IsChaosBoss(actor)) return;
            _chaosRegenerationBroken = true;
            _chaosPreparing = false;
            string name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} can no longer use Demonic Regeneration!", $"{name} não consegue mais usar a Regeneração demoníaca!"));
        }

        private bool TryChaosTurn(CreatureState boss, ActorRecord target, Vector2Int targetCell)
        {
            var actor = boss.Actor;
            string name = TowerCombatName(actor);
            if (!_chaosBarrierDown && !HasHalfItsMp(actor))
            {
                _chaosBarrierDown = true;
                ShowChaosBarrierBreak(actor, holy: false);
                AddSpeciesMessage(T($"{name}'s barrier is gone!", $"A barreira de {name} se desfez!"));
            }
            if (TryRegeneration(boss, name)) return true;
            return target != null && !IsSacredTile(targetCell) && RollActorRange(ChaosSkillOdds) == 0 && TryChaosSkill(boss, target, targetCell);
        }

        private bool TryRegeneration(CreatureState boss, string name)
        {
            var actor = boss.Actor;
            bool preparing = _chaosPreparing;
            _chaosPreparing = false;
            if (_chaosRegenerationBroken || !CanCastMagic(actor) || actor.MpRaw < ConservedMpCost(actor, RegenerationMp * 256)) return false;
            var facing = HeadingStep(CurrentHeading(actor));
            if (preparing)
            {
                if (!QueueSpeciesAbility(actor, boss.View, facing, RegenerationMp, (int)RetailSfx.Spell, true, () =>
                    {
                        int index = CreatureIndexOf(actor);
                        if (index < 0) return;
                        int before = _creatures[index].Health;
                        AdjustItemHealth(actor, RegenerationHp);
                        int healed = _creatures[index].Health - before;
                        PlayRetailSound(RetailSfx.AttributeIncrease, at: TowerActorPosition(actor));
                        ShowItemRecovery(actor, healed, 0);
                        AddSpeciesMessage(T($"Demonic Regeneration! {name} recovered {healed} HP.", $"Regeneração demoníaca! {name} recuperou {healed} PV."));
                    })) return false;
                ChaosGlow(boss.Cell);
                return true;
            }
            if (boss.Health * 100 > MonsterMaxHealth(actor) * RegenerationBelowPercent) return false;
            _chaosPreparing = true;
            QueueMonsterSpriteAction(boss.View, facing, casting: true, sound: RetailSfx.Spell);
            ChaosGlow(boss.Cell);
            AddSpeciesMessage(T($"{name} is preparing Demonic Regeneration!", $"{name} está preparando a Regeneração demoníaca!"));
            return true;
        }

        // Dark lights gathering on it from the four sides.
        private void ChaosGlow(Vector2Int cell)
        {
            for (int i = 0; i < 4; i++)
                _spellCues.Add(new SpellCue
                {
                    From = CellPosition(cell) + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 1.2f + Vector3.up * 0.2f,
                    To = CellPosition(cell) + Vector3.up * 0.7f, Family = 17, Color = new Color(0.75f, 0.15f, 0.45f),
                    Travel = 0.35f, Delay = 0.05f * i
                });
        }

        /// <summary>One of the five that can reach the target from here, starting from a random one.</summary>
        private bool TryChaosSkill(CreatureState boss, ActorRecord target, Vector2Int targetCell)
        {
            int first = RollActorRange(5);
            for (int i = 0; i < 5; i++)
                if (UseChaosSkill((first + i) % 5, boss, new SpeciesTarget(target, targetCell))) return true;
            return false;
        }

        private bool UseChaosSkill(int skill, CreatureState boss, SpeciesTarget target)
        {
            var actor = boss.Actor;
            var from = boss.Cell;
            int distance = TileDistance(from, target.Cell);
            bool aligned = IsAligned(from, target.Cell);
            var direction = HeadingStep(RoundedHeading(from, target.Cell).Heading);
            switch (skill)
            {
                case 0: // Vacuum: useless on somebody already beside it
                    return CanCastMagic(actor) && (aligned && distance is >= 2 and <= DeathVacuumRange &&
                        FirstActorAlong(actor, from, direction, DeathVacuumRange).Actor == target.Actor &&
                        QueueDeathVacuum(actor, boss.View, from, direction, target, "Vacuum", "Vácuo", power: 0) || QueueItemVacuum(boss));
                case 1:
                    return CanCastMagic(actor) && QueueJinx(actor, boss.View, from);
                case 2:
                    return aligned && distance <= SkewerRange && QueueSkewer(boss, direction, target);
                case 3:
                    return CanCastMagic(actor) && distance <= DeathBallRange && FamiliarHasSight(from, target.Cell) && QueueDeathBall(boss, direction, target);
                default:
                    return aligned && distance is >= 2 and <= FlameRushRange &&
                        FlameRushVictim(actor, from, direction, out var landing) is { Actor: not null } seen && seen.Actor == target.Actor &&
                        QueueFlameRush(actor, boss.View, from, direction, seen, landing);
            }
        }

        /// <summary>The nearest item on the floor two to four tiles away, in sight, is dragged to its feet.</summary>
        private bool QueueItemVacuum(CreatureState boss)
        {
            if (_towerItemTraps == null) return false;
            var from = boss.Cell;
            Vector2Int? prey = null;
            foreach (var cell in _itemMarkers.Keys)
                if (TileDistance(from, cell) is >= 2 and <= DeathVacuumRange && _towerItemTraps.GetItemAt(cell) != null &&
                    FamiliarHasSight(from, cell) && (prey == null || TileDistance(from, cell) < TileDistance(from, prey.Value))) prey = cell;
            if (prey is not { } source) return false;
            var actor = boss.Actor;
            if (!QueueSpeciesAbility(actor, boss.View, HeadingStep(RoundedHeading(from, source).Heading), DeathVacuumMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (!TryFindDiscardCell(from, out var free) || TileDistance(from, free) >= TileDistance(from, source)) return;
                    var item = _towerItemTraps.TakeItem(source);
                    if (item == null) return;
                    if (_itemMarkers.Remove(source, out var view) && view) RemoveGenerated(view);
                    if (!PlaceInventoryItem(free, item)) PlaceInventoryItem(source, item); // never lost
                })) return false;
            string name = TowerCombatName(actor), pulled = InventoryItemName(_towerItemTraps.GetItemAt(source));
            AddSpeciesMessage(T($"{name}'s Vacuum pulls in {pulled}!", $"O Vácuo de {name} puxa: {pulled}!"));
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(source) + Vector3.up * 0.3f, To = CellPosition(from) + Vector3.up * 0.55f, Family = 17,
                Color = new Color(0.5f, 0.2f, 0.85f), Travel = 0.4f
            });
            return true;
        }

        /// <summary>One thrust with a longer reach and a quarter more force than its ordinary blow.</summary>
        private bool QueueSkewer(CreatureState boss, Vector2Int direction, SpeciesTarget target)
        {
            var actor = boss.Actor;
            if (!FoesAround(actor, boss.Cell, SkewerRange).Exists(foe => foe.Actor == target.Actor) ||
                !CanStrike(target.Cell - direction, target.Cell) ||
                !QueueSpeciesAbility(actor, boss.View, direction, SkewerMp, (int)RetailSfx.MonsterAttack, false, null)) return false;
            string name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} used Skewer!", $"{name} usou Empalar!"));
            QueueAbilityDamage(actor, target.Actor, WithItemCombatEffects(actor, actor.CurrentAttack * 5 / 4, target.Actor,
                target.Cell - direction, target.Cell), UnitElement(actor));
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(boss.Cell) + Vector3.up * 0.6f, To = CellPosition(target.Cell) + Vector3.up * 0.4f, Family = 17,
                Color = new Color(0.85f, 0.85f, 1f), Travel = 0.15f
            });
            return true;
        }

        /// <summary>A heavy toxic shot at one target; the poison can be resisted.</summary>
        private bool QueueDeathBall(CreatureState boss, Vector2Int direction, SpeciesTarget target)
        {
            var actor = boss.Actor;
            if (!QueueSpeciesAbility(actor, boss.View, direction, DeathBallMp, (int)RetailSfx.Spell, true, () =>
                    InflictByLuck(target.Actor, StatusId.POISON, DeathBallPoisonLimit, DeathBallPoisonTurns, "was poisoned", "foi envenenado"))) return false;
            string name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} spat a Death Ball!", $"{name} cuspiu a Bola da morte!"));
            int damage = SpellOrImpactDamage(target.Actor, DeathBallPower, actor.Level, 0, actor);
            if (damage > 0) QueueAbilityDamage(actor, target.Actor, damage, 0);
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(boss.Cell) + Vector3.up * 1.1f, To = CellPosition(target.Cell) + Vector3.up * 0.4f, Family = 17,
                Color = new Color(0.4f, 0.75f, 0.1f), Impact = "FX_Smoke", Travel = 0.4f
            });
            return true;
        }
    }
}
