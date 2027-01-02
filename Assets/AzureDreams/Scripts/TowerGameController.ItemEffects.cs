using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int LevaFusionProtection = FamiliarSystem.LevaFusionProtection;
        private readonly Dictionary<ActorRecord, int> _mpProtection = new();
        private readonly Dictionary<ActorRecord, int> _doubleMpCost = new();
        private readonly List<ActorRecord> _pendingPoison = new();
        private readonly HashSet<ActorRecord> _revertedActors = new();
        private int _reflectionTurns, _reflectionElements;
        private int _holyBellTurns;
        private static readonly Vector2Int[] BellSteps =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        private const byte MazarrSeed = 3;
        private const byte LightSeed = 5;
        private const byte SeaSeed = 6;
        private const byte WindSeed = 7;
        private const byte LarSeed = 8;
        private const byte TovarSeed = 10;
        private const byte AlacSeed = 11; // owner's item (2026-12-23), not on the disc
        private const byte RedSand = 1;
        private const byte BlueSand = 2;
        private const byte WhiteSand = 3;
        private const int MaxRechargeableBallCharges = 98; // use_item_to_increase_ball_charges.c: up to 99
        private const int MaximumTemper = 99;
        private readonly List<(Vector2Int cell, GameObject view, int turns)> _iceBlocks = new();

        private void TickIceBlocks()
        {
            for (int i = _iceBlocks.Count - 1; i >= 0; i--)
            {
                var block = _iceBlocks[i];
                if (block.turns > 1) { _iceBlocks[i] = (block.cell, block.view, block.turns - 1); continue; }
                RemoveTowerWall(block.cell);
                RemoveGenerated(block.view);
                _iceBlocks.RemoveAt(i);
            }
        }
        private sealed class ThrownEggAlly
        {
            public GameObject View;
            public Vector2Int Cell;
            public ActorRecord Actor;
            public int Turns = 3;
            public CreatureState? OriginalEnemy;
            public bool Salamander;
            public SalamanderSpriteView SalamanderView;
        }
        private readonly List<ThrownEggAlly> _thrownEggs = new();

        private bool CanUseInventoryEffect(DungeonItemEntry item, bool giving, ActorRecord recipient=null)
        {
            var effectActor=recipient ?? _familiarActor;
            if (IsPortableElevator(item)) return !giving && CanUsePortableElevator;
            if (IsRay(item)) return !giving && _area == Area.Tower;
            if (giving && IsPlainFood(item)) return true; // refusal is decided by the species
            if (IsRoses(item)) return _area == Area.Tower || giving;
            if (IsOctopusDumplings(item)) return _area == Area.Tower;
            if (IsMeat(item)) return giving;
            return item.Kind switch
            {
                ItemKind.Herb => item.Subtype is >= 1 and <= TowerBundledHerbsSubtype and not 8,
                ItemKind.Fruit => (giving && (IsPitaFruit(item) || item.Subtype == 4)) || (_area == Area.Tower && (item.Subtype switch
                {
                    3 or 5 or 6 or 8 or 10 => true,
                    4 => giving && (!IsTroll(effectActor) ||
                        (CombatGear(effectActor, false) == null && CombatGear(effectActor, true) == null)),
                    7 => giving && CanRevertToEgg(effectActor),
                    9 => _familiar || _blueCollarAlly != null,
                    _ => false
                })),
                // Seeds can be fed to the active familiar from town storage as
                // well as used in the tower.  The individual effects decide
                // whether their target is valid.
                ItemKind.Seed => (_area == Area.Tower || giving) && item.Subtype is >= 1 and <= AlacSeed &&
                    // Elemental seeds are food for a familiar, never a usable
                    // Koh item.  This prevents consuming one with no effect.
                    (item.Subtype is not (LightSeed or SeaSeed or WindSeed) || giving),
                ItemKind.Scroll => item.Subtype is >= 1 and <= 7 &&
                    (item.Subtype == 5 || _area == Area.Tower) &&
                    (item.Subtype != 4 || !giving),
                ItemKind.Glasses => !giving && (IsTruthGlasses(item) || (_area == Area.Tower && item.Subtype == 2)),
                ItemKind.Bell => _area == Area.Tower && !giving && item.Subtype is >= 1 and <= 3,
                ItemKind.Loupe => _area == Area.Tower && item.Subtype is >= 1 and <= 5,
                ItemKind.Ball => _area == Area.Tower && CanCastMagic(giving ? effectActor : _playerActor) && item.Param > 0 &&
                    item.Subtype > 0 && item.Subtype < BallSpellIds.Length,
                ItemKind.Crystal => _area == Area.Tower && !giving && item.Subtype is >= 1 and <= 3 &&
                    (item.Subtype != 1 || TryFindHatchCell(out _)),
                ItemKind.Sand => !giving && item.Subtype is RedSand or BlueSand or WhiteSand,
                _ => false
            };
        }

        private static bool IsPitaFruit(DungeonItemEntry item) =>
            item.Kind == ItemKind.Fruit && item.Subtype is ItemSystem.Id.PitaFruit or ItemSystem.Id.BigPitaFruit;

        private static bool IsRestoreScroll(DungeonItemEntry item) =>
            item != null && item.Kind == ItemKind.Scroll && item.Subtype == 4;

        private static bool IsTruthGlasses(DungeonItemEntry item) =>
            item != null && item.Kind == ItemKind.Glasses && item.Subtype == 1;

        private static bool IsUnidentifiedItem(DungeonItemEntry item) =>
            Inventory.IsUnrevealedEquipment(item) || SecondTowerItems.IsUnknown(item) ||
            (item.Kind == MonsterEgg.Kind && !MonsterEgg.IdentifiedInTower(item));

        private static bool IsWhiteSand(DungeonItemEntry item) =>
            item != null && item.Kind == ItemKind.Sand && item.Subtype == WhiteSand;

        private static bool CanRechargeBall(DungeonItemEntry item) =>
            item.Kind == ItemKind.Ball && item.Param is >= 0 and <= MaxRechargeableBallCharges;

        private DungeonItemEntry SandUpgradeTarget(DungeonItemEntry sand)
        {
            bool shield = sand.Subtype == BlueSand;
            var equipment = CarriedInventory?.EquippedItem(PlayerEquipped, shield);
            if (equipment == null)
            {
                _message = shield
                    ? T("Equip a shield first.", "Equipe um escudo primeiro.")
                    : T("Equip a weapon first.", "Equipe uma arma primeiro.");
                return null;
            }
            if (!CanTemperEquipment(equipment, shield))
            {
                _message = T("Red Sand can temper swords, the Trained Wand and the Archmage Wand.",
                    "A areia vermelha pode aprimorar espadas, a Varinha de treino e a Varinha do Arquimago.");
                return null;
            }
            if (ItemSystem.GetEquipmentModifier(equipment) >= MaximumTemper)
            {
                _message = T("This equipment is already at +99.", "Este equipamento já está em +99.");
                return null;
            }
            return equipment;
        }

        private static bool CanTemperEquipment(DungeonItemEntry equipment, bool shield) =>
            shield ? equipment.Kind == ItemKind.Shield :
                equipment.Kind == ItemKind.Sword ||
                (equipment.Kind == ItemKind.Wand && equipment.Subtype is ItemSystem.Id.TrainedWand or ArchmageWandSubtype);

        private void TemperEquipment(DungeonItemEntry equipment, bool silent = false)
        {
            // apply_equipped_item_upgrade.c: a curse keeps the sand from working, and the sand is spent.
            if (Inventory.IsCursedEquipment(equipment))
            {
                string cursed = InventoryItemName(equipment);
                _message = T($"{cursed} is cursed: the sand had no effect.", $"{cursed} está amaldiçoado: a areia não fez efeito.");
                return;
            }
            equipment.Param++;
            if (!silent) PlayRetailSound(RetailSfx.Equip); // the tower show has its own sound
            if (IsSword(equipment, HolySword) && HasHolySwordProtection(_playerActor))
                Status(_playerActor, StatusId.CONFUSION, 0);
            string name = InventoryItemName(equipment);
            _message = equipment.Kind == ItemKind.Shield
                ? T($"{name} gained 1 defense.", $"{name} ganhou 1 ponto de defesa.")
                : T($"{name} gained 1 attack.", $"{name} ganhou 1 ponto de ataque.");
        }

        private void ApplyInventoryEffect(DungeonItemEntry item, ActorRecord target, bool thrown = false)
        {
            if (!(thrown && item.Kind is (ItemKind.Herb or ItemKind.Fruit)) && ResolveFeeding(item, target)) return;
            ClampPermanentAttributes(target);
            string recipient = target == _playerActor ? null : TowerCombatName(target);
            int hp = ItemTargetHealth(target), mp = target.CurrentMp, maxHp = target.MaxHp, maxMp = target.MaxMp;
            int attack = target.CurrentAttack, baseAttack = target.BaseAttack;
            int defense = target.CurrentDefense, baseDefense = target.BaseDefense;
            int level = target.Level, luck = target.Luck, agility = target.Agility;
            ApplyInventoryEffectCore(item, target, thrown, recipient);
            ClampPermanentAttributes(target);

            ShowItemRecovery(target, ItemTargetHealth(target) - hp, target.CurrentMp - mp);
            int hpGain = target.MaxHp - maxHp, mpGain = target.MaxMp - maxMp;
            if ((hpGain > 0 && item.Kind == ItemKind.Herb && item.Subtype == 1) ||
                (mpGain > 0 && IsPitaFruit(item)))
                PlayRetailSound(RetailSfx.AttributeIncrease);

            string name = recipient ?? HeroName;
            AppendItemAttributeGain(name, T("maximum HP", "vida máxima"), hpGain);
            AppendItemAttributeGain(name, T("maximum MP", "MP máximo"), mpGain);
            AppendItemAttributeGain(name, T("attack", "ataque"), Mathf.Max(target.CurrentAttack - attack, target.BaseAttack - baseAttack));
            AppendItemAttributeGain(name, T("defense", "defesa"), Mathf.Max(target.CurrentDefense - defense, target.BaseDefense - baseDefense));
            AppendItemAttributeGain(name, T("level", "nível"), target.Level - level);
            AppendItemAttributeGain(name, T("luck", "sorte"), target.Luck - luck);
            if (item.Kind == ItemKind.Seed && item.Subtype == AlacSeed)
                AppendItemAttributeGain(name, T("agility", "agilidade"), target.Agility - agility);
            if (target.CurrentMp > mp || hpGain > 0 || mpGain > 0 || target.CurrentAttack > attack ||
                target.CurrentDefense > defense || target.Level > level || target.Luck > luck || target.Agility > agility)
                BenefitFlash(target);
        }

        private string ItemUseMessage(DungeonItemEntry item, string recipient)
        {
            string name = InventoryItemName(item);
            return recipient == null ? T($"Used {name}.", $"Usou {name}.")
                : T($"Used {name} on {recipient}.", $"Usou {name} em {recipient}.");
        }

        private void AppendItemAttributeGain(string name, string attribute, int amount)
        {
            if (amount <= 0) return;
            _message = JoinTowerMessages(_message, T($"{name} increased {attribute} by {amount}!",
                $"{name} aumentou {attribute} em {amount}!"));
        }

        private int ItemTargetHealth(ActorRecord actor)
        {
            if (actor == _playerActor) return _health;
            if (actor == _familiarActor) return _familiarHealth;
            int enemy = CreatureIndexOf(actor);
            return enemy >= 0 ? _creatures[enemy].Health : actor.Hp;
        }

        private void ApplyInventoryEffectCore(DungeonItemEntry item, ActorRecord target, bool thrown, string recipient)
        {
            byte originalSpecies = target.Species;
            int changedGenus = 0;
            if (IsOctopusDumplings(item))
            {
                if (!thrown) PlayRetailSound(RetailSfx.Eat, at: TowerActorPosition(target));
                AdjustItemHealth(target, target.MaxHp);
                target.CurrentMp = target.MaxMp;
            }
            else if (item.Kind is ItemKind.Herb or ItemKind.Fruit)
            {
                if (!thrown) PlayRetailSound(target == _playerActor ? RetailSfx.Eat : RetailSfx.FeedFamiliar, at: TowerActorPosition(target));
                if (item.Kind == ItemKind.Herb) ApplyHerb(item, target);
                else
                {
                    if (target != _playerActor && !IsPitaFruit(item) && item.Subtype is not (7 or 9)) FeedMp(target, item);
                    ApplyFruit(item, target);
                }
            }
            else if (IsPortableElevator(item)) UsePortableElevator();
            else if (IsRay(item))
            {
                _message = ItemUseMessage(item, recipient);
                ApplyRay(item.Subtype);
                return;
            }
            else if (IsRoses(item))
            {
                // use_item_to_heal_small_random_amount.c
                if (!thrown) PlayRetailSound(target == _playerActor ? RetailSfx.Eat : RetailSfx.FeedFamiliar, at: TowerActorPosition(target));
                if (target != _playerActor) FeedMp(target, item);
                AdjustItemHealth(target, 7 + RollActorRange(4));
            }
            else if (IsMeat(item))
            {
                if (!thrown) PlayRetailSound(RetailSfx.FeedFamiliar, at: TowerActorPosition(target));
                target.CurrentMp = Mathf.Min(target.MaxMp, target.CurrentMp + PureHeartGain(target, FoodMode(target, item) == 1 ? 3 : MeatMpGain));
            }
            else if (item.Kind == ItemKind.Seed)
            {
                if (!thrown) PlayRetailSound(target == _playerActor ? RetailSfx.Eat : RetailSfx.FeedFamiliar, at: TowerActorPosition(target));
                if (target != _playerActor) FeedMp(target, item);
                changedGenus = ApplySeed(item.Subtype, target);
            }
            else if (item.Kind == ItemKind.Scroll)
            {
                SecondTowerItems.Learn(item);
                _message = ItemUseMessage(item, recipient);
                ApplyScroll(item, target);
                return;
            }
            // Dragon (e qualquer especie com likesMetal>0) come o sino em vez de toca-lo
            // quando ele e dado/jogado para ela - mesma mecanica de comer espada/escudo/moeda.
            else if (item.Kind == ItemKind.Bell &&
                !(target != _playerActor && (UnitProfile(target.Species)?.likesMetal ?? 0) > 0))
            {
                ApplyBell(item.Subtype);
            }
            else if (item.Kind == ItemKind.Glasses && item.Subtype == 2)
            {
                PlayRetailSound(RetailSfx.Spell);
                RevealStarGlassesTargets(revealMap: true);
            }
            else if (item.Kind == ItemKind.Loupe)
            {
                StartLoupeMarkers(item.Subtype);
                switch (item.Subtype)
                {
                    case 1: _seeElevator = true; break;
                    case 2: RevealTowerTraps(); break;
                    case 3: RevealTowerTraps(); _seeMonsters = true; RevealAllInvisible(); ActivateSeeAllLoupe(); break;
                    case 4: _seeMonsters = true; RevealAllInvisible(); break;
                    case 5: ActivateSeeAllLoupe(); break;
                }
            }
            else if (item.Kind == ItemKind.Ball) CastCrystalBall(item, target);
            else if (item.Kind == ItemKind.Crystal) ApplyCrystal(item.Subtype);
            else if (IsMetalItem(item))
            {
                if (!thrown) PlayRetailSound(target == _playerActor ? RetailSfx.Eat : RetailSfx.FeedFamiliar, at: TowerActorPosition(target));
                ApplyMetal(target);
            }
            SecondTowerItems.Learn(item);
            string used = ItemUseMessage(item, recipient);
            if (changedGenus != 0)
            {
                string genus = changedGenus switch
                {
                    Element.Fire => T("Fire", "Fogo"),
                    Element.Water => T("Water", "Água"),
                    _ => T("Wind", "Vento")
                };
                _message = T($"{used} {TowerCombatName(target)} is now {genus} genus.",
                    $"{used} {TowerCombatName(target)} agora é do gênero {genus}.");
            }
            else _message = originalSpecies == target.Species ? used : JoinTowerMessages(used, _message);
        }

        // Returns the genus selected by an elemental seed, or zero for every
        // other seed.  Callers can use this to give clear result feedback.
        private int ApplySeed(int subtype, ActorRecord target)
        {
            switch (subtype)
            {
                case 1:
                    target.BaseAttack = AttributeByte(target.BaseAttack + 1);
                    target.CurrentAttack = AttributeByte(target.CurrentAttack + 1);
                    target.EffectiveAttack = AttributeByte(target.EffectiveAttack + 1);
                    return 0;
                case 2:
                    target.BaseDefense = AttributeByte(target.BaseDefense + 1);
                    target.CurrentDefense = AttributeByte(target.CurrentDefense + 1);
                    target.EffectiveDefense = AttributeByte(target.EffectiveDefense + 1);
                    return 0;
                case MazarrSeed: ChangeActorLevel(target, 1); break;
                case 4:
                    target.Agility = AttributeByte(target.Agility + 1); // use_item_to_apply_speed_boost.c
                    Status(target, StatusId.SPEED, 8);
                    return 0;
                case LightSeed:
                    return ApplyGenusSeed(target, Element.Fire);
                case SeaSeed:
                    return ApplyGenusSeed(target, Element.Water);
                case WindSeed:
                    return ApplyGenusSeed(target, Element.Wind);
                case LarSeed: if (!ResistsDebuff(target)) ChangeActorLevel(target, -1); break;
                case 9: Status(target, StatusId.SPEED, -10); return 0;
                case TovarSeed: target.Luck = AttributeByte(target.Luck + 1); return 0;
                // Kept by familiars; Koh starts every climb with fresh attributes.
                case AlacSeed: target.Agility = AttributeByte(target.Agility + 1); return 0;
            }
            return 0;
        }

        private const int SameGenusSeedMp = 7; // with the 3 MP every seed feeds: 10

        /// <summary>New genus, or 0 when nothing changes: eaten by a monster of that genus the seed restores some MP.</summary>
        private int ApplyGenusSeed(ActorRecord target, int element)
        {
            if (target == _playerActor) return 0;
            if (UnitElement(target) == element)
            {
                target.CurrentMp = Mathf.Min(target.MaxMp, target.CurrentMp + PureHeartGain(target, SameGenusSeedMp));
                return 0;
            }
            ChangeSeedGenus(target, element);
            return element;
        }

        private static int SeedGenus(DungeonItemEntry item) => item?.Kind != ItemKind.Seed ? 0 :
            item.Subtype switch { LightSeed => Element.Fire, SeaSeed => Element.Water, WindSeed => Element.Wind, _ => 0 };

        private void ChangeSeedGenus(ActorRecord actor, int element)
        {
            actor.Flags14 = (actor.Flags14 & ~7) | element;
            actor.Flags1C = (actor.Flags1C & ~7) | element;
            int variant = element == Element.Fire ? 1 : element == Element.Water ? 2 : 3;
            int ConvertSpell(int id) => id <= 48 ? (id - 1) / 3 * 3 + variant : id; // later spells have no genus versions
            for (int slot = 0; slot < 3; slot++)
            {
                int offset = 8 + slot * 3;
                int id = actor.U8(offset);
                if (id != 0) actor.SetRaw(offset, StatByte(ConvertSpell(id)));
            }
            if (actor.Spells != null)
                foreach (var spell in actor.Spells)
                    if (spell != null && spell.SpellId > 0) spell.SpellId = ConvertSpell(spell.SpellId);

            var view = actor == _familiarActor ? _familiar :
                _creatures.Find(creature => creature.Actor == actor).View ??
                _thrownEggs.Find(ally => ally.Actor == actor)?.View;
            if (view && actor.Species == (byte)MonsterSpecies.PULUNPA && element != 0 && !IsBoss(actor))
                ShowCollarJackColours(view, false);
            if (view) MonsterPalettes.Apply(view, actor.Species, MonsterPalettes.ForElement(element));
        }

        private const int WaterCrystalRange = 8;

        private void ApplyCrystal(int subtype)
        {
            switch (subtype)
            {
                case 1:
                    if (!TryFindHatchCell(out var cell)) return;
                    var actor = new ActorRecord { Species = (byte)MonsterSpecies.SALAMAN };
                    TryGetLevelStats(actor.Species, _floor, out var stats);
                    ApplyFreshStats(actor, stats);
                    var summon = new ThrownEggAlly { Actor = actor, Cell = cell, Turns = 30, Salamander = true };
                    SpawnSalamanderView(summon);
                    _thrownEggs.Add(summon);
                    SpawnFx(_fxMagic, CellPosition(cell));
                    PlayRetailSound(RetailSfx.Summon, at: CellPosition(cell));
                    break;
                case 2:
                    PlayWaterCrystal();
                    RestoreNearbyFamiliarVitals();
                    PlayRetailSound(RetailSfx.Restore);
                    break;
                case 3:
                    // First tower: immediate departure; second tower: a normal turn starts/shortens the charge.
                    if (InSecondTower) ChargeSecondTowerWindCrystal();
                    else _returnWithCrystal = true;
                    break;
            }
        }

        private void SpawnSalamanderView(ThrownEggAlly summon)
        {
            var prefab = RegisteredMonsterPrefab((int)MonsterSpecies.SALAMAN);
            var visualSpecies = prefab ? MonsterSpecies.SALAMAN : MonsterSpecies.FLAME;
            if (!prefab) prefab = MonsterPrefab(visualSpecies);
            summon.View = SpawnActor(prefab, summon.Cell, "Salamander - Fire Crystal",
                species: (int)visualSpecies, palette: MonsterPaletteVariant.Fire);
            summon.SalamanderView = summon.View.AddComponent<SalamanderSpriteView>();
            summon.SalamanderView.Initialize();
            ConfigureLocomotion(summon.View);
        }

        private void RestoreSalamanderSummons()
        {
            var occupied = new List<Vector2Int> { _playerCell, _stairCell };
            if (_familiar) occupied.Add(_familiarCell);
            if (_blueCollarAlly != null) occupied.Add(_blueCollarAlly.Cell);
            foreach (var summon in _thrownEggs)
            {
                if (!summon.Salamander) continue;
                var preferred = _playerCell + Vector2Int.right;
                summon.Cell = UsesManagedTowerLayout
                    ? FindManagedActorCell(preferred, occupied.ToArray())
                    : FindOpenCell(preferred, occupied.ToArray());
                occupied.Add(summon.Cell);
                SpawnSalamanderView(summon);
            }
        }

        private void RestoreNearbyFamiliarVitals()
        {
            RestoreConditions(_playerActor);
            // Owner rule (2026-12-22): Koh recovers all his HP too.
            int kohGain = KohMaxHealth - _health;
            if (kohGain > 0)
            {
                AdjustItemHealth(_playerActor, kohGain);
                ShowItemRecovery(_playerActor, kohGain, 0);
            }
            var nearby = new HashSet<Vector2Int> { _playerCell };
            var pending = new Queue<(Vector2Int Cell, int Distance)>();
            pending.Enqueue((_playerCell, 0));
            while (pending.Count > 0)
            {
                var (cell, distance) = pending.Dequeue();
                if (distance == WaterCrystalRange) continue;
                foreach (var step in BellSteps)
                {
                    var next = cell + step;
                    if (CanTowerStep(cell, step) && nearby.Add(next)) pending.Enqueue((next, distance + 1));
                }
            }
            if (_familiar && nearby.Contains(_familiarCell) || _carriedFamiliar)
                RestoreVitals(_familiarActor);
            foreach (var ally in _thrownEggs)
                if (!ally.Salamander && ally.View && ally.Actor.Hp > 0 && nearby.Contains(ally.Cell))
                    RestoreVitals(ally.Actor);

            void RestoreVitals(ActorRecord actor)
            {
                int hp = ItemTargetHealth(actor), mp = actor.CurrentMp;
                RestoreConditions(actor);
                actor.Hp = actor.MaxHp;
                actor.CurrentMp = actor.MaxMp;
                if (actor == _familiarActor) _familiarHealth = actor.Hp;
                ShowItemRecovery(actor, actor.Hp - hp, actor.CurrentMp - mp);
            }
        }

        private bool _returnWithCrystal;

        private void AdjustItemHealth(ActorRecord actor, int delta)
        {
            if (delta > 0) BenefitFlash(actor);
            delta = PureHeartGain(actor, delta);
            if (actor == _playerActor)
                _health = Mathf.Clamp(_health + delta, 0, KohMaxHealth);
            else if (actor == _familiarActor)
                _familiarHealth = Mathf.Clamp(_familiarHealth + delta, 0, FamiliarMaxHealth);
            else if (_thrownEggs.Exists(ally => ally.Actor == actor))
                actor.Hp = StatByte(Mathf.Clamp(actor.Hp + delta, 0, actor.MaxHp));
            else
            {
                for (int i = 0; i < _creatures.Count; i++)
                {
                    var monster = _creatures[i];
                    if (monster.Actor != actor) continue;
                    monster.Health = Mathf.Clamp(monster.Health + delta, 0,
                        Mathf.Max(monster.Health, MonsterMaxHealth(actor)));
                    _creatures[i] = monster;
                    break;
                }
            }
        }

        private const sbyte BlindnessTurns = 20;

        // Alguns familiares passam uma de suas proprias imunidades a status para Koh
        // enquanto estao fora da bolsa e o acompanhando ativamente - ex: o talento
        // Owner rule (2026-11-30), overriding Clay Halo 3.2: active familiars
        // share immunities with Koh. Bag/dead/frog familiars supply no protection.
        private bool HasActiveFamiliarImmunity(ActorRecord actor, int immunity) =>
            immunity != 0 && actor == _playerActor &&
            (((_familiar || _carriedFamiliar) && _familiarActor != null && _familiarActor.Hp > 0 &&
                HasTalent(_familiarActor, immunity)) ||
             (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 && HasTalent(_blueCollarAlly.Actor, immunity)));

        private void Status(ActorRecord actor, sbyte status, sbyte turns, bool exactTurns = false)
        {
            if (turns != 0 && BossResistsStatus(actor, status, turns)) return;
            // Green flash (Reimagined): a protective status, or a harmful one being cured.
            if (turns != 0 ? IsBeneficialStatus(status) && !(status == StatusId.SPEED && turns < 0)
                    : !IsBeneficialStatus(status) && Combat.HasStatus(actor, status))
                BenefitFlash(actor);
            if (turns != 0)
            {
                if (status == StatusId.CONFUSION && HasHolySwordProtection(actor)) { GuardFeedback(actor, true); return; }

                int immunity = status switch
                {
                    StatusId.SLEEP => SleepProofTalent,
                    StatusId.CONFUSION => 0x04000000,
                    StatusId.BLIND => 0x08000000,
                    StatusId.PARALYSIS => 0x10000000,
                    StatusId.POISON => 0x20000000,
                    StatusId.MAGIC_BIND => 0x40000000,
                    StatusId.BRAINWASH => 0x00100000,
                    StatusId.FROG => FrogProofTalent,
                    _ => 0
                };
                if (status == StatusId.POISON && actor == _playerActor && KohHasSet(EquipmentSet.Penicilin)) { GuardFeedback(actor, true); return; }
                if (HasTalent(actor, immunity) || HasActiveFamiliarImmunity(actor, immunity))
                {
                    if (IsAilment(status, turns)) GuardFeedback(actor, true);
                }
                else if (!ShrugsOffStatus(actor, status, turns))
                {
                    ActorStatusEffects.SetOrClear(actor, status, status == StatusId.BLIND && !exactTurns ? BlindnessTurns : turns);
                    if (Combat.HasStatus(actor, status)) StatusDetail(actor, status, turns);
                }
                if (IsAilment(status, turns) && Combat.HasStatus(actor, status)) BreakChaosRegeneration(actor);
                if (status == StatusId.FROG && IsFrog(actor)) SeeMonster(FrogSpecies);
                if (actor == _playerActor && status == StatusId.FROG && IsFrog(actor)) DropCarriedObjectForFrog();
                return;
            }
            if (status == StatusId.POISON) _pendingPoison.Remove(actor);
            for (int i = 0; i < 4; i++)
                if (actor.StatusId(i) == status)
                {
                    NoteStatusEnded(actor, status, actor.StatusValue(i));
                    actor.SetStatus(i, 0, 0);
                }
        }
        private static bool IsAilment(sbyte id, sbyte value) =>
            id is StatusId.SLEEP or StatusId.CONFUSION or StatusId.BLIND or StatusId.PARALYSIS or
                StatusId.POISON or StatusId.MAGIC_BIND or StatusId.CURSE or StatusId.FROG or
                StatusId.BRAINWASH or StatusId.MP_DRAIN or StatusId.ANOREXIA ||
            (id == StatusId.SPEED && value < 0);

        private static bool HasAilment(ActorRecord actor)
        {
            if (actor == null) return false;
            for (int i = 0; i < 4; i++)
                if (IsAilment(actor.StatusId(i), actor.StatusValue(i))) return true;
            return false;
        }

        private void RestoreConditions(ActorRecord actor)
        {
            _pendingPoison.Remove(actor);
            for (int i = 0; i < 4; i++)
            {
                sbyte id = actor.StatusId(i);
                if (!IsAilment(id, actor.StatusValue(i))) continue;
                NoteStatusEnded(actor, id, actor.StatusValue(i));
                actor.SetStatus(i, 0, 0);
            }
            RestoreAttack(actor);
            RestoreDefense(actor);
            _doubleMpCost.Remove(actor);
        }

        private static void RestoreAttack(ActorRecord actor) =>
            actor.CurrentAttack = AttributeByte(Mathf.Max(actor.CurrentAttack, actor.EffectiveAttack));

        private static void RestoreDefense(ActorRecord actor) =>
            actor.CurrentDefense = AttributeByte(Mathf.Max(actor.CurrentDefense, actor.EffectiveDefense));

        private void ApplyMedicinalHerb(ActorRecord actor, int recovery = 0, bool raisesMaxHp = true)
        {
            if (recovery <= 0) recovery = 32 + RollActorRange(8); // use_random_healing_item.c
            int health = ItemTargetHealth(actor);
            if (raisesMaxHp && health > 0 && health == actor.MaxHp && actor.MaxHp < byte.MaxValue)
            {
                actor.BaseHp = AttributeByte(actor.BaseHp + 1);
                actor.MaxHp++;
                actor.Hp = actor.MaxHp;
            }
            AdjustItemHealth(actor, recovery);
        }

        private void ApplyHerb(DungeonItemEntry item, ActorRecord actor)
        {
            switch (item.Subtype)
            {
                case 1: ApplyMedicinalHerb(actor); break;
                // Shop herbs (Barry, Hush) heal but never raise max HP (owner, 2026-12-17).
                case ShopMedicinalHerbSubtype: ApplyMedicinalHerb(actor, raisesMaxHp: false); break;
                // Bundled Herbs (shop) heal 150 but never raise max HP (owner, 2026-12-17).
                case BundledHerbsSubtype: ApplyMedicinalHerb(actor, BundledHerbsRecovery, raisesMaxHp: false); break;
                // Bundled Herbs (second tower) heal 150 and raise max HP by 1 when full (owner, 2026-12-27).
                case TowerBundledHerbsSubtype: ApplyMedicinalHerb(actor, BundledHerbsRecovery, raisesMaxHp: true); break;
                case 2: Status(actor, StatusId.POISON, 0); break;
                case 3: Status(actor, StatusId.CONFUSION, 0); break;
                case 4: Status(actor, StatusId.SLEEP, 0); break;
                case 5: RestoreConditions(actor); break;
                case 6: RestoreAttack(actor); break;
                case 7: RestoreDefense(actor); break;
                case 9: Status(actor, StatusId.POISON, 8); break;
                case 10: Status(actor, StatusId.PARALYSIS, 8); break;
                case 11: if (!ResistsDebuff(actor) && actor.CurrentAttack > 1) actor.CurrentAttack--; break;
                case 12: if (!ResistsDebuff(actor) && actor.CurrentDefense > 1) actor.CurrentDefense--; break;
                case 13: Status(actor, StatusId.SLEEP, 8); break;
                case 14: Status(actor, StatusId.BLIND, 0); break;
            }
            // Owner rule (2026-11-30): any herb completely restores Nyuel's MP.
            if ((MonsterSpecies)actor.Species == MonsterSpecies.NYUEL) actor.CurrentMp = actor.MaxMp;
            // Other monsters use extracted unit_progression.likesVegetation.
            else if (actor != _playerActor)
                actor.CurrentMp = Mathf.Min(actor.MaxMp, actor.CurrentMp + PureHeartGain(actor, UnitProfile(actor.Species)?.likesVegetation ?? 3));
        }

        // Espadas e todos os escudos exceto Wood(1)/Leather(2)/Mirror(3)/Diamond(7) contam
        // como "metal" para fins de alimentacao (ex: Dragon), assim como moedas (cobre/prata/
        // ouro) e todos os sinos (Holy/Malicious/Familiar). Ids conforme o catalogo em
        // Resources/Town/Retail/inventory_text.json.
        private static readonly HashSet<int> NonMetalShieldIds = new() { 1, 2, 3, 7 };

        private static bool IsMetalItem(DungeonItemEntry item) =>
            item.Kind == ItemKind.Sword || (item.Kind == ItemKind.Shield && !NonMetalShieldIds.Contains(item.Subtype)) ||
            item.Kind == ItemKind.Coin || item.Kind == ItemKind.Bell;

        // Alimentar um monstro com metal (espada/escudo) recupera MP de acordo com o quanto
        // a especie "gosta" de metal (likesMetal no unit_progression.json) - mesma mecanica
        // de likesPitas/likesBigPitas usada para Pita Fruit. O Dragon e a unica especie com
        // likesMetal alto nos dados atuais; qualquer outra especie simplesmente nao reage
        // (likesMetal padrao = 0), igual ao "dislike" do jogo original.
        private void ApplyMetal(ActorRecord actor)
        {
            if (actor == _playerActor) return;
            int recovery = UnitProfile(actor.Species)?.likesMetal ?? 0;
            if (recovery <= 0) return;
            actor.CurrentMp = Mathf.Min(actor.MaxMp, actor.CurrentMp + PureHeartGain(actor, recovery));
        }

        private void ApplyFruit(DungeonItemEntry item, ActorRecord actor)
        {
            switch (item.Subtype)
            {
                case 1: case 2:
                    if (actor == _playerActor) break;
                    bool isFamiliar = actor == _familiarActor || (_blueCollarAlly != null && actor == _blueCollarAlly.Actor);
                    // Match the HUD even when the fractional MP byte is nonzero after fusion.
                    if (actor.CurrentMp >= actor.MaxMp)
                    {
                        actor.BaseMp = AttributeByte(actor.BaseMp + 1);
                        actor.MaxMp = AttributeByte(actor.MaxMp + 1);
                        actor.CurrentMp = actor.MaxMp;
                    }
                    else
                    {
                        var diet = UnitProfile(actor.Species);
                        int recovery = item.Subtype == 1 ? diet?.likesPitas ?? 50 : diet?.likesBigPitas ?? 100;
                        if (isFamiliar && _area != Area.Tower)
                            actor.CurrentMp = actor.MaxMp;
                        else
                            actor.CurrentMp = Mathf.Min(actor.MaxMp, actor.CurrentMp + PureHeartGain(actor, recovery));
                    }
                    break;
                case 3: Status(actor, StatusId.FROG, 32); break;
                case 4:
                    if (actor == _familiarActor || actor == _blueCollarAlly?.Actor ||
                        _bagFamiliars.Exists(familiar => familiar.Actor == actor))
                        actor.Flags14 |= LevaFusionProtection;
                    break;
                case 5: _mpProtection[actor] = 16; break;
                case 6:
                    _doubleMpCost[actor] = 32 + (_towerRun?.Rng != null
                        ? RollSpawnRange(32)
                        : UnityEngine.Random.Range(0, 32));
                    break;
                case 7: RevertToEgg(actor); break;
                case 8: Status(actor, StatusId.ANGER, 96); break;
                case 9:
                    var target = actor == _playerActor ? (_familiar ? _familiarActor : _blueCollarAlly?.Actor) : actor;
                    if (target != null) UseOleem(target, returnHome: true);
                    break;
                case 10: actor.CurrentMp = 0; break;
            }
        }

        private Vector2Int? FruitTargetCell(ActorRecord actor)
        {
            if (actor == null || actor == _playerActor) return null;
            if (actor == _familiarActor)
                return _carriedFamiliar ? _playerCell : _familiar ? _familiarCell : (Vector2Int?)null;
            foreach (var ally in _thrownEggs)
                if (ally.Actor == actor && ally.View) return ally.Cell;
            foreach (var enemy in _creatures)
                if (enemy.Actor == actor) return enemy.Cell;
            return null;
        }

        private bool TryFindEggDrop(ActorRecord actor, out Vector2Int drop)
        {
            drop = default;
            if (actor == null ||
                actor.Species < 3 || !IsTowerMonster(actor.Species) || IsFrog(actor) || FindEggSpecies(EggSpeciesAfterRoche(actor)) == null || FruitTargetCell(actor) is not { } cell) return false;
            return TryFindDiscardCell(cell, out drop);
        }

        private bool CanRevertToEgg(ActorRecord actor) => TryFindEggDrop(actor, out _);

        private void RevertToEgg(ActorRecord actor)
        {
            if (!TryFindEggDrop(actor, out var drop) ||
                !PlaceInventoryItem(drop, MonsterEgg.Encode(EggSpeciesAfterRoche(actor),
                    UnityEngine.Random.Range(0, 8), true, 75 + RollActorRange(16)))) return;
            if (_carriedFamiliar && actor == _familiarActor && drop == _playerCell)
                _discardedUnderKoh = drop;
            RemoveFruitTarget(actor, out _);
        }

        private bool RemoveFruitTarget(ActorRecord actor, out bool familiar)
        {
            familiar = false;
            if (actor == _familiarActor && (_familiar || _carriedFamiliar))
            {
                PutFamiliarInBag();
                _runInventory?.ClearEquipped(FamiliarEquipped);
                _familiarDefinition = null;
                _familiarActor = new ActorRecord();
                _hatchedSpecies = 0;
                _familiarDefeated = false;
                familiar = true;
                return true;
            }
            if (_blueCollarAlly?.Actor == actor)
            {
                _bagFamiliars.Remove(_blueCollarFamiliar);
                PutBlueCollarFamiliarInBag();
                familiar = true;
                return true;
            }
            var ally = _thrownEggs.Find(entry => entry.Actor == actor);
            if (ally != null)
            {
                RemoveGenerated(ally.View);
                _thrownEggs.Remove(ally);
                return true;
            }
            int enemy = CreatureIndexOf(actor);
            if (enemy < 0) return false;
            _revertedActors.Add(actor);
            AdjustItemHealth(actor, -_creatures[enemy].Health);
            return true;
        }

        private static int GearElement(DungeonItemEntry item)
        {
            if (item == null) return 0;
            int elementIndex = item.Kind switch
            {
                ItemKind.Sword => item.Subtype - 5,
                ItemKind.Wand => item.Subtype == FireStaffSubtype ? 0 : item.Subtype - 6,
                ItemKind.Shield => item.Subtype - 8,
                _ => -1
            };
            return elementIndex is >= 0 and < 3 ? 1 << elementIndex : 0;
        }

        private int UnitElement(ActorRecord actor)
        {
            if (IsGuy(actor)) return TripleGenus;
            if (actor == _playerActor && KohElement is var koh && koh != 0) return koh;
            int genus = actor.Flags14 & 7;
            if (genus is Element.Fire or Element.Water or Element.Wind) return genus;
            if (actor.Species == (byte)MonsterSpecies.PICKET)
            {
                if (_carriedMonster.Actor == actor && _carriedMonster.CarriesWaterMedal) return Element.Water;
                foreach (var creature in _creatures)
                    if (creature.Actor == actor && creature.CarriesWaterMedal) return Element.Water;
            }
            return UnitProfile(actor.Species)?.nativeElement ?? 0;
        }

        private DungeonItemEntry CombatGear(ActorRecord actor, bool shield)
        {
            if (actor == _playerActor) return _runInventory?.EquippedItem(PlayerEquipped, shield);
            if (actor == _familiarActor) return (shield ? actor.Shield : actor.Weapon) ?? CarriedInventory?.EquippedItem(FamiliarEquipped, shield);
            if (actor == _blueCollarAlly?.Actor) return (shield ? actor.Shield : actor.Weapon) ?? CarriedInventory?.EquippedItem(BlueFamiliarEquipped, shield);
            return shield ? actor.Shield : actor.Weapon;
        }

        private DungeonItemEntry ActiveCombatShield(ActorRecord actor) =>
            IsFrog(actor) ? null : CombatGear(actor, true);

        private const int MirrorShield = 3;
        private const int LiveShield = 11;

        internal const byte DarkSword = 9;
        // Rare shield (1 in 5000 floor items): DEF 6, always spawns cursed and raises damage taken by 10%.
        internal const byte DarkShield = 12;
        // Gold Shield (id 13): DEF 1, resale 1000 G; never rusts because rust needs more than 1 DEF.
        internal const byte GoldShield = 13;
        // Demon Hunter Shield (id 14): DEF 3, spells and magic impacts deal 30% less damage to the wearer.
        internal const byte DemonHunterShield = 14;
        // Spike Shield (id 15): DEF 3 and ATK 3. Rust and sand change only its DEF, like any shield.
        internal const byte SpikeShield = 15;
        private const int SpikeShieldAttack = 3;
        private const byte GoldSword = 1;
        private const byte VitalSword = 8;
        private const byte HolySword = 10;
        private const byte SeraphimKeepsake = 11;
        private const byte SeraphimSword = 12;

        private static bool IsSword(DungeonItemEntry item, byte subtype) =>
            item?.Kind == ItemKind.Sword && item.Subtype == subtype;

        private bool HasHolySwordProtection(ActorRecord actor)
        {
            if (actor != _playerActor) return false;
            var weapon = CombatGear(actor, false);
            return IsSword(weapon, HolySword) && ItemSystem.GetEquipmentModifier(weapon) >= 20;
        }

        private bool RustEquippedGear(ActorRecord actor)
        {
            // Clay Halo 3.2: inherited Rust-proof also protects a Troll's weapons.
            if (HasTalent(actor, 0x00010000) || HasActiveFamiliarImmunity(actor, 0x00010000)) return false;
            var weapon = CombatGear(actor, false);
            var shield = CombatGear(actor, true);
            bool rustWeapon = weapon?.Kind == ItemKind.Sword && weapon.Subtype != GoldSword &&
                weapon.Param > sbyte.MinValue && Inventory.EquipmentStat(weapon, InventoryText.Find(weapon)) > 1;
            bool rustShield = shield?.Kind == ItemKind.Shield && shield.Subtype is not (1 or 2 or MirrorShield or 7) &&
                shield.Param > sbyte.MinValue && Inventory.EquipmentStat(shield, InventoryText.Find(shield)) > 1;
            if (rustWeapon) weapon.Param--;
            if (rustShield) shield.Param--;
            if (actor != _playerActor) return rustWeapon || rustShield;
            if (rustWeapon && rustShield)
                _message = T("Your sword and shield rusted. You lost 1 ATK and 1 DEF.",
                    "Sua espada e seu escudo enferrujaram. Você perdeu 1 ATQ e 1 DEF.");
            else if (rustWeapon)
                _message = T("Your sword rusted and lost 1 ATK.", "Sua espada enferrujou e perdeu 1 ATQ.");
            else if (rustShield)
                _message = T("Your shield rusted and lost 1 DEF.", "Seu escudo enferrujou e perdeu 1 DEF.");
            return rustWeapon || rustShield;
        }

        private const byte LifeWand = 3;
        private const byte ParalyzeWand = 4;
        private const byte MoneyWand = 5;
        private const byte SealWand = 9;
        private const sbyte WandStatusTurns = 8;

        private void ResolveWandHit(byte wand, ActorRecord target)
        {
            switch (wand)
            {
                case LifeWand:
                    AdjustItemHealth(_playerActor, 1 + RollSpawnRange(4));
                    break;
                case ParalyzeWand when target.Hp > 0 && RollCombatItemEffect(20):
                    Status(target, StatusId.PARALYSIS, WandStatusTurns);
                    break;
                case SealWand when target.Hp > 0 && RollCombatItemEffect(20):
                    Status(target, StatusId.MAGIC_BIND, WandStatusTurns);
                    break;
            }
        }

        private static byte MoneyWandCoin(int floor) => floor <= 15 ? ItemSystem.Id.CopperCoin :
            floor <= 30 ? ItemSystem.Id.SilverCoin : ItemSystem.Id.GoldCoin;

        private string DropMoneyWandCoins(CreatureState creature)
        {
            if (!RollCombatItemEffect(30)) return null;
            var coin = ItemSystem.CreateFloorItem(MoneyWandCoin(_floor), ItemKind.Coin, 0);
            if (_towerItemTraps == null || !DropTowerReward(creature.Cell, coin))
            {
                CreditCoinPickup(coin);
                return null;
            }
            if (AssetMode.IsReimagined && _area == Area.Tower)
            {
                var pos = CellPosition(creature.Cell) + Vector3.up * 0.35f;
                if (ParticlesEnabled) SpawnFx(_fxMagic, pos);
                PlayRetailSound(RetailSfx.SandSparkle, at: pos, gain: 0.5f);
            }
            string monster = TowerCombatName(creature.Actor);
            return T($"{monster} turned into coins.", $"{monster} se transformou em moedas.");
        }

        private bool RollCombatItemEffect(int percent) => _towerRun?.Rng != null && RollSpawnRange(100) < percent;

        private static int ApplyDemonHunterShield(int damage, DungeonItemEntry shield) =>
            damage > 0 && shield?.Kind == ItemKind.Shield && shield.Subtype == DemonHunterShield
                ? Mathf.Max(1, (damage * 7 + 5) / 10) : damage;

        private static int ApplyDarkShieldPenalty(int damage, DungeonItemEntry shield) =>
            damage > 0 && shield?.Kind == ItemKind.Shield && shield.Subtype == DarkShield ? (damage * 11 + 5) / 10 : damage;

        private static int ApplyElementalShield(int damage, int attackElements, DungeonItemEntry shield)
        {
            if (damage <= 0 || shield?.Kind != ItemKind.Shield || (GearElement(shield) & attackElements) == 0)
                return damage;
            return damage / 2 + damage % 2;
        }

        private bool ReflectMonsterSpell(ActorRecord target, int element) => SpellMirrorActive(target, element) ||
            (ActiveCombatShield(target)?.Subtype == MirrorShield && RollCombatItemEffect(30));

        private void ApplyLiveShield(ActorRecord defender, ActorRecord attacker, int damage)
        {
            int returned = damage / 5;
            if (returned == 0 || BlocksDamage(attacker) || !RollCombatItemEffect(20)) return;
            int enemy = CreatureIndexOf(attacker);
            if (enemy >= 0) QueueCreatureDamage(defender, enemy, returned);
            else
            {
                if (attacker == _playerActor) _pendingPlayerDamage += returned;
                else if (attacker == _familiarActor) _pendingFamiliarDamage += returned;
                else if (attacker == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += returned;
                else
                {
                    var ally = _thrownEggs.Find(entry => entry.Actor == attacker);
                    if (ally == null) return;
                    ally.Actor.Hp = StatByte(ally.Actor.Hp - returned);
                }
                RecordTowerHit(defender, attacker, returned);
            }
            if (AssetMode.IsReimagined && _area == Area.Tower && !IsSubmerged(defender) &&
                TowerViewOf(defender) is { } defView && defView.activeInHierarchy)
            {
                var counterColor = new Color(0.45f, 1f, 0.62f);
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(defView, counterColor);
                AddDetail(defView.transform.position + Vector3.up * 0.45f, Detail.Resist, counterColor, 0.48f);
                ShowCombatPopup(defView, T("Counter!", "Contra!"), counterColor, 0.9f);
            }
            AddSpeciesMessage(T($"{TowerCombatName(defender)}'s Live Shield struck back!",
                $"O Escudo Vivo de {TowerCombatName(defender)} revidou!"));
        }

        private static void ApplyCombatDefense(ActorRecord target, DungeonItemEntry shield, bool bypassShield = false)
        {
            if (bypassShield || IsFrog(target))
                target.DefenseEquipBase = 0;
            else if (shield != null)
                target.DefenseEquipBase = (byte)Inventory.EquipmentStat(shield, InventoryText.Find(shield));
            else
                target.DefenseEquipBase = (byte)target.DefenseBonus();
            target.Shield = null;
        }

        private bool BlocksDamage(ActorRecord target) =>
            IsSubmerged(target) || (target == _playerActor && _testInvulnerable) ||
            Combat.HasStatus(target, StatusId.DAMAGE_GUARD);

        private static int IntrinsicWeaponDamage(ActorRecord actor, DungeonItemEntry weapon) =>
            (MonsterSpecies)actor.Species switch
            {
                MonsterSpecies.DEATH or MonsterSpecies.GOLEM => 4,
                MonsterSpecies.GHOSH => 6,
                MonsterSpecies.KILLER => 8,
                (MonsterSpecies)56 => 32, // Beldo in combat, distinct from the vision
                MonsterSpecies.TROLL when weapon?.Kind == ItemKind.Sword => weapon.Subtype switch
                {
                    13 => 8,
                    14 => 2,
                    15 => 1,
                    _ => 0
                },
                _ => 0
            };

        // Owner's rules, not in the original. They need the height difference that already changes a blow (32 units, one step).
        private const int UBoatBelowBonus = 15, UnivernAboveBonus = 10;

        /// <summary>
        /// Extra damage, in percent, of the species that fight better from below or above. U-Boat strikes upwards at full
        /// strength (the usual loss is lifted) plus its bonus; Univern adds its own to the usual gain from higher ground.
        /// </summary>
        private static int SpeciesHeightBonus(ActorRecord actor, ActorRecord target)
        {
            int above = target.GroundHeight - actor.GroundHeight; // the record holds PSX height: negative is up
            if (actor.Species == (byte)MonsterSpecies.U_BOAT && above <= -32)
            {
                actor.GroundHeight = target.GroundHeight;
                return UBoatBelowBonus;
            }
            return actor.Species == (byte)MonsterSpecies.UNIVERN && above >= 32 ? UnivernAboveBonus : 0;
        }

        private int WithItemCombatEffects(ActorRecord actor, int attack, ActorRecord target,
            Vector2Int attackerCell, Vector2Int targetCell, int mixElement = 0, int mixLevel = 0)
        {
            ClampPermanentAttributes(target);
            ClampPermanentAttributes(actor);
            attack = Mathf.Max(1, attack);
            if (BlocksDamage(target)) { GuardFeedback(target, true); return 0; }
            var weapon = CombatGear(actor, false);
            if (IsSword(weapon, RustySwordSubtype) && RollCombatItemEffect(10)) return 0;
            bool trollSword = IsTroll(actor) && IsTrollWeapon(weapon) && weapon.Subtype == 13;
            var shield = trollSword ? null : ActiveCombatShield(target);
            byte oldDefense = target.CurrentDefense;
            byte oldDefenseBonus = target.DefenseEquipBase;
            var oldShield = target.Shield;
            int oldTargetFlags = target.Flags1C;
            int oldActorFlags = actor.Flags1C;
            byte oldHitBaseline = actor.HitBaseline;
            byte oldLuck = actor.Luck;
            short oldActorHeight = actor.GroundHeight, oldTargetHeight = target.GroundHeight;
            try
            {
                // Original height rule (resolve_attack_damage_and_effects, Combat.HeightModifier): from 32 units above the
                // target, attack power +1/8; from 32 below, -1/8. The record holds PSX height (negative is up).
                actor.GroundHeight = (short)-TowerTileHeight(attackerCell);
                target.GroundHeight = (short)-TowerTileHeight(targetCell);
                int heightBonus = SpeciesHeightBonus(actor, target);
                if (MonsterExhausted(target) && target != _playerActor) target.Flags1C |= ActorFlag.MP_EMPTY;
                if (Combat.HasStatus(target, StatusId.SLEEP)) target.Flags1C |= ActorFlag.ASLEEP;
                if (Combat.HasStatus(target, StatusId.PARALYSIS)) target.Flags1C |= ActorFlag.PARALYZED;
                if (Combat.HasStatus(target, StatusId.BLIND)) target.Flags1C |= ActorFlag.BLIND;
                byte weaponAccuracy = PhysicalWeaponAccuracy(actor, weapon, attackerCell, targetCell);
                actor.HitBaseline = Combat.HasStatus(actor, StatusId.BLIND)
                    ? AttributeByte(weaponAccuracy - 32)
                    : weaponAccuracy;
                // killer/update_eligible_actor_action_alt.c: psyched attacks temporarily use Luck 255.
                actor.Luck = actor.Species == (byte)MonsterSpecies.KILLER &&
                    RollSpeciesAiOnce(actor, 64) ? (byte)255 : AttackLuck(actor);
                if (actor == _playerActor)
                    actor.HitBaseline = AttributeByte(actor.HitBaseline + KohAccuracyBonus(actor.Luck, RollActorRange(100)));
                target.Shield = trollSword ? null : shield;

                int weaponModifier = IsTroll(actor) && IsTrollWeapon(weapon) ? ItemSystem.GetEquipmentModifier(weapon) : 0;
                int power = 2 * (attack + RageBonus(actor) + IntrinsicWeaponDamage(actor, weapon) + weaponModifier);
                bool critical = false;
                var rng = _towerRun?.Rng;
                if (rng != null)
                {
                    var prepared = Combat.PrepareDirectionalAttack(actor, target, rng);
                    if (prepared == null) { NoteTowerEvasion(actor, target); return 0; }
                    // Remake minimum 1% evasion, supplementing only a capable target's
                    // already-failed native dodge roll; disabled dodging stays disabled.
                    if (!Combat.IsIncapacitatedForPhysicalAttack(target))
                    {
                        var (dodges, outcomes) = Combat.PhysicalDodgeRoll(target);
                        if (dodges * 100 < outcomes && AdjustRolledChance(false, dodges, outcomes, 0))
                        { NoteTowerEvasion(actor, target); return 0; }
                    }
                    if (target == _playerActor && actor != _playerActor && KohHasSet(EquipmentSet.KungFu) && RollCombatItemEffect(10))
                    { NoteTowerEvasion(actor, target); return 0; }
                    if (target == _playerActor && !Combat.IsIncapacitatedForPhysicalAttack(target) &&
                        RollCombatItemEffect(KohExtraEvasion))
                    { NoteTowerEvasion(actor, target); return 0; }
                    if (_boingEvasion.ContainsKey(target) && !Combat.IsIncapacitatedForPhysicalAttack(target) &&
                        RollCombatItemEffect(BoingEvasionPercent))
                    { NoteTowerEvasion(actor, target); return 0; }
                    if (HasSharedTalent(target, QuickStepTalent) && !Combat.IsIncapacitatedForPhysicalAttack(target) &&
                        RollCombatItemEffect(QuickStepPercent))
                    { NoteTowerEvasion(actor, target); return 0; }
                    if (actor == _playerActor) SeeMonster(target.Species);
                    if (actor == _playerActor && KohHasSet(EquipmentSet.Terraform)) TryTerraform(attackerCell, targetCell);
                    power += prepared.AttackPower - 2 * (actor.CurrentAttack + actor.AttackBonus());

                    int baseCritOutcomes = 1 + ((actor.Flags1C & ActorFlag.ANGRY) != 0 ? actor.Luck >> 1 : actor.Luck >> 6);
                    int critAdjustment = IsSword(weapon, DarkSword) ? 30 :
                        IsSword(weapon, SeraphimSword) || IsSword(weapon, SeraphimKeepsake) ? 20 :
                        HasHolySwordProtection(actor) ? 10 : 0;
                    if (HasHolySwordProtection(target)) critAdjustment -= 20;
                    // Atrocious talent (Killer): flat +10% crit chance, independent of weapon.
                    if (HasTalent(actor, AtrociousTalent)) critAdjustment += 10;
                    if (actor == _playerActor && KohHasSet(EquipmentSet.IronFist)) critAdjustment += 5;

                    // The fruit adds half the base critical rate. Gear adds percentage points.
                    int adjustment = critAdjustment * 256 + (Combat.HasStatus(actor, StatusId.ANGER) ? baseCritOutcomes * 100 : 0);
                    critical = AdjustRolledChance(prepared.Critical, baseCritOutcomes * 2, 256, adjustment);
                    if (critical) NoteTowerCritical(actor, target);
                }

                ApplyCombatDefense(target, shield, bypassShield: trollSword);
                ApplyHardback(target);
                // Retail sword mixtures increase prepared attack power by power * level / (level + 1).
                if (mixLevel > 0) power += power * mixLevel / (mixLevel + 1);
                int attackElements = UnitElement(actor) | GearElement(weapon) | mixElement;
                RememberElements(actor, target, attackElements, GearElement(shield), false);
                int damage = -Combat.ResolvePhysicalDamage(actor, target, power, critical,
                    attackElements, UnitElement(target) | GearElement(shield));
                damage = ApplyDarkShieldPenalty(ApplyElementalShield(damage, attackElements, shield), shield);
                if (shield?.Subtype == LiveShield) ApplyLiveShield(target, actor, damage);
                if (!IsSword(weapon, VitalSword) && damage > 0) RevertManoevaDisguise(target);
                damage = ApplyKohSetOnDefense(target, damage);
                damage = ApplyKohSetOnHit(actor, target, damage);
                // Guy's ghost is vulnerable to his own sword.
                if (IsGuy(target) && (IsSword(weapon, SeraphimSword) || IsSword(weapon, SeraphimKeepsake))) damage *= 2;
                if (damage > 0 && heightBonus > 0) damage += Mathf.Max(1, Mathf.RoundToInt(damage * heightBonus / 100f));
                if (damage > 0 && IsSword(weapon, HolySword)) WeakenChaosBoss(target);
                damage = CurlGuard(target, WeakenedDamage(damage, actor));
                if (damage > 0) damage = TryManoevaSplit(target, damage, IsSword(weapon, VitalSword));
                return damage;
            }
            finally
            {
                target.CurrentDefense = oldDefense;
                target.DefenseEquipBase = oldDefenseBonus;
                target.Shield = oldShield;
                target.Flags1C = oldTargetFlags;
                actor.Flags1C = oldActorFlags;
                actor.HitBaseline = oldHitBaseline;
                actor.Luck = oldLuck;
                actor.GroundHeight = oldActorHeight;
                target.GroundHeight = oldTargetHeight;
            }
        }

        private byte AttackLuck(ActorRecord actor)
        {
            int luck = actor == _playerActor && _area == Area.Tower
                ? KohLuckAtTowerTurn(_completedTowerTurns)
                : actor.Luck;
            luck = GoodBoyLuck(actor, luck);
            if (Combat.HasStatus(actor, StatusId.CURSE)) luck = luck * 3 / 4;
            return AttributeByte(luck);
        }

        private static int KohLuckAtTowerTurn(int turn)
        {
            // 4096-turn cycle: 64 at entry, 96 at turn 1024, 32 at turn 3072.
            // A sinusoid matches the reference's near-linear arcs and slowdown
            // around the extrema without introducing a discontinuity.
            float phase = Mathf.PI * 2f * (turn % 4096) / 4096f;
            return Mathf.Clamp(Mathf.RoundToInt(64f + 32f * Mathf.Sin(phase)), 32, 96);
        }

        private const int KohAccuracyPercent = 5; // owner's rule (2026-12-23), over the original accuracy

        // The roll hits when baseline + 4 * (random % Luck) reaches 128: each 4 of baseline is worth 1/Luck. The fraction is
        // drawn, so the bonus is the same number of percentage points at any Luck.
        private static int KohAccuracyBonus(int luck, int roll100) => 4 * ((KohAccuracyPercent * luck + roll100) / 100);

        private static byte PhysicalWeaponAccuracy(ActorRecord actor, DungeonItemEntry weapon,
            Vector2Int attackerCell, Vector2Int targetCell)
        {
            if (actor.Species == 0)
            {
                if (weapon?.Kind == ItemKind.Wand) return 124;
                if (weapon?.Kind != ItemKind.Sword) return 126;
                return weapon.Subtype switch
                {
                    1 => 124, // Gold Sword
                    2 => 118, // Copper Sword
                    3 or 4 => 116, // Iron / Steel Sword
                    5 or 6 or 7 or VitalSword => 120, // elemental / Vital swords
                    DarkSword => 96,
                    HolySword => 120,
                    SeraphimSword or SeraphimKeepsake => 124,
                    _ => 124
                };
            }

            if ((MonsterSpecies)actor.Species == MonsterSpecies.TROLL)
            {
                if (weapon?.Kind != ItemKind.Sword) return 124;
                int accuracy = weapon.Subtype switch
                {
                    14 => 116, // Troll Hammer
                    15 => 112, // Bow Gun
                    13 => 120, // Troll Sword
                    _ => 124
                };
                if (weapon.Subtype == 15)
                {
                    int distance = Mathf.Abs(targetCell.x - attackerCell.x) + Mathf.Abs(targetCell.y - attackerCell.y);
                    accuracy = Mathf.Max(1, accuracy - Mathf.Max(0, distance - 1) * 4);
                }
                return (byte)accuracy;
            }

            return (MonsterSpecies)actor.Species == (MonsterSpecies)56 ? (byte)128 : (byte)124;
        }

        // Change an existing binary roll while preserving its outcome for an unmodified chance.
        private static int MinimumCombatChanceAdjustment(int favorable, int total, int adjustment) =>
            Mathf.Clamp(adjustment, total - favorable * 100, (total - favorable) * 100);

        private bool AdjustRolledChance(bool success, int favorable, int total, int adjustment)
        {
            // Numerator is favorable*100+adjustment over total*100: floor at 1%.
            adjustment = MinimumCombatChanceAdjustment(favorable, total, adjustment);
            if (!success && adjustment > 0)
                return RollSpawnRange(100 * (total - favorable)) < adjustment;
            if (success && adjustment < 0)
                return favorable > 0 && RollSpawnRange(100 * favorable) >= -adjustment;
            return success;
        }

        private static int WandSpellPower(DungeonItemEntry wand, int power, int spellLevel, int element)
        {
            // Archmage applies the elemental wands' multiplier to every genus.
            if (IsArchmageWand(wand)) return power * 2 + spellLevel;
            if (wand?.Kind != ItemKind.Wand || wand.Subtype is < ItemSystem.Id.ScarletWand or > ItemSystem.Id.GulfWand ||
                (GearElement(wand) & element) == 0) return power;

            // Use the retail matching-wand multiplier at effect variant 1.
            // ResolveSpellDamage adds spellLevel to power before calculating damage.
            return power * 2 + spellLevel;
        }

        private int SpellOrImpactDamage(ActorRecord target, int power, int spellLevel, int element = 0, ActorRecord caster = null)
        {
            ClampPermanentAttributes(target);
            ClampPermanentAttributes(caster);
            if (BlocksDamage(target)) { GuardFeedback(target, true); return 0; }
            var shield = ActiveCombatShield(target);
            byte oldDefense = target.CurrentDefense;
            byte oldDefenseBonus = target.DefenseEquipBase;
            var oldShield = target.Shield;
            try
            {
                ApplyCombatDefense(target, shield);
                ApplyHardback(target);
                if (caster != null) power = WandSpellPower(CombatGear(caster, false), power, spellLevel, element);
                RememberElements(caster, target, element, GearElement(shield), true);
                int damage = SpellDamage(target, power, spellLevel, element, UnitElement(target) | GearElement(shield));
                damage = ApplyDemonHunterShield(ApplyDarkShieldPenalty(ApplyElementalShield(damage, element, shield), shield), shield);
                damage = CurlGuard(target, ApplyDivineProtection(WeakenedDamage(damage, caster), target));
                if (caster != null && damage > 0) RevertManoevaDisguise(target);
                if (damage > 0) damage = TryManoevaSplit(target, damage);
                return CapBossDamage(damage, target);
            }
            finally
            {
                target.CurrentDefense = oldDefense;
                target.DefenseEquipBase = oldDefenseBonus;
                target.Shield = oldShield;
            }
        }

        private static void TickItemTimer(Dictionary<ActorRecord, int> timer, ActorRecord actor)
        {
            if (!timer.TryGetValue(actor, out int turns)) return;
            if (turns <= 1) timer.Remove(actor); else timer[actor] = turns - 1;
        }

        private static bool IsFrog(ActorRecord actor) => actor != null && Combat.HasStatus(actor, StatusId.FROG);

        private static bool ItemImmobilized(ActorRecord actor) =>
            Combat.HasStatus(actor, StatusId.SLEEP) || Combat.HasStatus(actor, StatusId.PARALYSIS);

        private void ApplyBell(int subtype)
        {
            if (subtype is 1 or 2) StartBellFlash(subtype);
            switch (subtype)
            {
                case 1: _holyBellTurns = 15; break;
                case 2:
                    for (int i = 0; i < _creatures.Count; i++)
                        if (_creatures[i].Health > 0) ChangeActorLevel(_creatures[i].Actor, 1);
                    if (_carriedMonster.Actor != null && _carriedMonster.Health > 0)
                        ChangeActorLevel(_carriedMonster.Actor, 1);
                    break;
                case 3: GatherFloorFamiliars(); break;
            }
        }

        private int BellRoomAt(Vector2Int cell)
        {
            var dungeon = _towerFloorLayout?.Dungeon;
            if (dungeon == null) return -1;
            EnsureRoomIndex(dungeon);
            return _roomByCell.TryGetValue(cell, out int room) ? room : -1;
        }

        private readonly HashSet<Vector2Int> _bellVisited = new();
        private readonly Queue<(Vector2Int Cell, Vector2Int First)> _bellQueue = new();

        private Vector2Int HolyBellStep(Vector2Int from)
        {
            int room = BellRoomAt(from);
            if (room >= 0)
            {
                var visited = _bellVisited;
                var pending = _bellQueue;
                visited.Clear();
                pending.Clear();
                visited.Add(from);
                pending.Enqueue((from, Vector2Int.zero));
                while (pending.Count > 0)
                {
                    var (cell, first) = pending.Dequeue();
                    foreach (var step in BellSteps)
                    {
                        var next = cell + step;
                        if (visited.Contains(next) || !CanTowerStep(cell, step) || next == _stairCell || IsSacredTile(next) ||
                            (first == Vector2Int.zero && BellCellOccupied(next)) || !visited.Add(next)) continue;
                        if (BellRoomAt(next) != room) return first == Vector2Int.zero ? step : first;
                        pending.Enqueue((next, first == Vector2Int.zero ? step : first));
                    }
                }
                return Vector2Int.zero;
            }

            // In corridors, keep away from Koh and avoid entering another room.
            Vector2Int best = Vector2Int.zero;
            int bestDistance = Distance(from, _playerCell);
            foreach (var step in BellSteps)
            {
                var next = from + step;
                int distance = Distance(next, _playerCell);
                if (distance <= bestDistance || BellRoomAt(next) >= 0 || !CanTowerStep(from, step) ||
                    next == _stairCell || IsSacredTile(next) || BellCellOccupied(next)) continue;
                best = step;
                bestDistance = distance;
            }
            return best;
        }

        private bool BellCellOccupied(Vector2Int cell) =>
            cell == _playerCell || CreatureAt(cell) >= 0 || (_familiar && cell == _familiarCell) ||
            ThrownEggBlocking(cell) != null;

        private void GatherFloorFamiliars()
        {
            var allies = _thrownEggs.FindAll(ally => ally.View && ally.Turns > 0 && ally.Actor.Hp > 0);
            bool redActive = _familiar && _familiarHealth > 0;
            int count = allies.Count + (redActive ? 1 : 0);
            if (count == 0) return;
            PlayRetailSound(RetailSfx.CoinBounce); // apply_familiar_call_item, 0x501

            int room = BellRoomAt(_playerCell);
            var destinations = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int> { _playerCell };
            var pending = new Queue<Vector2Int>();
            pending.Enqueue(_playerCell);
            while (pending.Count > 0 && destinations.Count < count)
            {
                var cell = pending.Dequeue();
                foreach (var step in BellSteps)
                {
                    var next = cell + step;
                    if (!CanTowerStep(cell, step) || (room >= 0 && BellRoomAt(next) != room) ||
                        !visited.Add(next)) continue;
                    pending.Enqueue(next);
                    if (next == _stairCell || CreatureAt(next) >= 0 || TrapAt(next) is { IsActive: true }) continue;
                    destinations.Enqueue(next);
                    if (destinations.Count == count) break;
                }
            }

            // If space is scarce, keep tiles occupied by familiars already in the room.
            bool limitedSpace = destinations.Count < count;
            if (limitedSpace)
            {
                var free = destinations.Count;
                for (int i = 0; i < free; i++)
                {
                    var cell = destinations.Dequeue();
                    if (!BellCellOccupied(cell)) destinations.Enqueue(cell);
                }
            }
            if (redActive && destinations.Count > 0 && (!limitedSpace || room < 0 || BellRoomAt(_familiarCell) != room))
                TeleportFamiliar(_familiar, _familiarActor, ref _familiarCell);
            foreach (var ally in allies)
            {
                if (destinations.Count == 0) break;
                if (limitedSpace && room >= 0 && BellRoomAt(ally.Cell) == room) continue;
                TeleportFamiliar(ally.View, ally.Actor, ref ally.Cell);
            }

            void TeleportFamiliar(GameObject view, ActorRecord actor, ref Vector2Int cell)
            {
                if (IsCaptured(actor)) { ReportCaptureHeld(actor); return; }
                cell = destinations.Dequeue();
                SetActorCell(actor, cell);
                var destination = CellPosition(cell);
                if (_turnBusy && _player && !_finishSequentialImmediately)
                {
                    if (_bellCrystals.Count == 0) PlayRetailSound(RetailSfx.ReturnMagic);
                    _bellCrystals.Add(new FamiliarCrystal(view, _bellCrystals.Count, CrystalElement(actor), destination));
                }
                else view.transform.position = destination;
            }
        }

        private readonly Dictionary<Vector2Int, (GameObject View, int Turns)> _sacredTiles = new();
        // Retained for FloorMesh's tower-cleanup path; the procedural Holy Scroll
        // view now owns its shared radial sprites instead.
        private Sprite _sacredTileSprite;

        private bool IsSacredTile(Vector2Int cell) => _sacredTiles.ContainsKey(cell);

        private void CreateSacredTile(Vector2Int cell)
        {
            CreateScrollTile(cell, false);
        }

        private void CreateScrollTile(Vector2Int cell, bool malicious)
        {
            var tiles = malicious ? _maliciousTiles : _sacredTiles;
            if (tiles.TryGetValue(cell, out var existing))
            {
                tiles[cell] = (existing.View, 20);
                return;
            }
            var view = new GameObject(malicious ? "Malicious tile" : "Sacred tile");
            view.transform.SetParent(transform, true);
            view.transform.SetPositionAndRotation(new Vector3(cell.x, TowerGroundY(cell) + 0.018f, cell.y),
                Quaternion.Euler(90f, 0f, 0f));
            // Original create_central_and_child_effects (dispatch.c) creates a
            // central sprite plus eleven pulsing lights around the affected tile.
            var circle = view.AddComponent<HolyScrollCircleView>();
            if (malicious) circle.SetMalicious();
            SpellGlow.Attach(view, malicious ? new Color(.62f, .24f, 1f) : new Color(1f, .9f, .58f), .42f, 2.8f, flicker: .06f);
            _generated.Add(view);
            tiles.Add(cell, (view, 20));
        }

        private void TickSacredTiles()
        {
            TickScrollTiles(_sacredTiles);
            TickScrollTiles(_maliciousTiles);
        }

        private readonly List<Vector2Int> _scrollCells = new();
        private void TickScrollTiles(Dictionary<Vector2Int, (GameObject View, int Turns)> tiles)
        {
            if (tiles.Count == 0) return;
            _scrollCells.Clear();
            foreach (var key in tiles.Keys) _scrollCells.Add(key);
            foreach (var cell in _scrollCells)
            {
                var tile = tiles[cell];
                if (tile.Turns > 1) tiles[cell] = (tile.View, tile.Turns - 1);
                else
                {
                    RemoveGenerated(tile.View);
                    tiles.Remove(cell);
                }
            }
        }

        private bool _demoItemsConvertedToGold;

        private void TurnGroundItemsIntoGold()
        {
            if (_towerItemTraps == null)
            {
                if (_demoItemsConvertedToGold) return;
                _demoItemsConvertedToGold = true;
                if (_hasLoot)
                {
                    _itemMarkers[_lootCell] = _salvageMarker;
                    _hasLoot = false;
                    _salvageMarker = null;
                }
                foreach (var cell in new List<Vector2Int>(_itemMarkers.Keys))
                {
                    ConsumeFloorMarker(_itemMarkers, cell);
                    _itemMarkers[cell] = CreateGroundItemView(cell, ItemSystem.ConvertToGold(null));
                }
                return;
            }
            foreach (var cell in _towerFloorLayout.OpenCells)
            {
                var item = _towerItemTraps.GetItemAt(cell);
                if (item == null || item.Kind == ItemKind.Coin) continue;
                var gold = ItemSystem.ConvertToGold(item);
                item.Kind = gold.Kind;
                item.Subtype = gold.Subtype;
                item.Param = gold.Param;
                item.Flags = gold.Flags;
                ConsumeFloorMarker(_itemMarkers, cell);
                _itemMarkers[cell] = CreateGroundItemView(cell, item);
            }
        }

        private void TickMovementSpeed(ActorRecord actor)
        {
            if (actor == null) return;
            int turns = MovementSpeedTurns(actor);
            if (turns != 0) Status(actor, StatusId.SPEED, (sbyte)(turns - System.Math.Sign(turns)));
        }

        private void TickItemStatuses(ActorRecord actor, bool carried = false)
        {
            if (!carried)
            {
                TickItemTimer(_mpProtection, actor);
                TickItemTimer(_doubleMpCost, actor);
                if (actor != null)
                {
                    TickItemTimer(_berserkActors, actor);
                    TickCurl(actor);
                    TickItemTimer(_coveringActors, actor);
                    TickItemTimer(_jinxedActors, actor);
                    if (_drainedActors.ContainsKey(actor)) _pendingDrain.Add(actor);
                    TickItemTimer(_drainedActors, actor);
                    TickBoingEvasion(actor);
                    TickGroupBoosts(actor);
                    HealSleepingNaplass(actor);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                sbyte id = actor.StatusId(i);
                sbyte value = actor.StatusValue(i);
                if (id is 0 or StatusId.CURSE || (carried && id is not (StatusId.SLEEP or StatusId.FROG))) continue;
                if (id == StatusId.POISON && value > 0) _pendingPoison.Add(actor);
                if (id == StatusId.MP_DRAIN && value > 0 && !_mpProtection.ContainsKey(actor)) actor.CurrentMp = Mathf.Max(0, actor.CurrentMp - 1);
                if (value is 1 or -1) NoteStatusEnded(actor, id, value);
                value = (sbyte)(value - System.Math.Sign(value));
                actor.SetStatus(i, value == 0 ? (sbyte)0 : id, value);
            }
        }

        private void ResolvePoisonDamage()
        {
            // Retail caps poison using HP after the other damage committed this turn.
            foreach (var actor in _pendingPoison)
            {
                if (actor.Hp <= 1 || (actor == _playerActor && _testInvulnerable)) continue;
                int damage = ChaosBarrier(Mathf.Min(actor.Hp - 1, (actor.MaxHp + 15) / 16), actor);
                if (damage == 0) continue;
                int remaining = actor.Hp - damage;
                AdjustItemHealth(actor, -damage);
                actor.Hp = StatByte(remaining);
                if (actor == _playerActor) _towerRun?.SetHealth(_health);
                // Out of sight the damage still counts, but without sparks, camera shake and a log line every step.
                int monster = CreatureIndexOf(actor);
                if (monster < 0 || SeesMonsterFight(_creatures[monster].Cell))
                {
                    StatusDetail(actor, StatusId.POISON, 1);
                    if (AssetMode.IsReimagined && !IsSubmerged(actor) &&
                        TowerViewOf(actor) is { } poisonView && poisonView.activeInHierarchy)
                        AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(poisonView, new Color(0.68f, 0.30f, 1f));
                    RecordTowerHazard(actor, damage, "poison", "envenenamento");
                }
            }
            _pendingPoison.Clear();
            ResolveJinxDrain();
        }

        private static bool CanCastMagic(ActorRecord actor) =>
            !IsFrog(actor) && !ItemImmobilized(actor) && !Combat.HasStatus(actor, StatusId.MAGIC_BIND);

        private void CastCrystalBall(DungeonItemEntry item, ActorRecord caster)
        {
            bool onSelf = _cureOrbOnSelf;
            _cureOrbOnSelf = false;
            if (!CanCastMagic(caster) || IsSubmerged(caster)) return;
            if (caster == _familiarActor && !SpendMonsterMp(caster, 256)) return;
            Vector2Int origin = caster == _familiarActor ? _familiarCell : _playerCell;
            int spell = BallSpellIds[item.Subtype];
            bool area = IsAreaOrb(spell);
            bool confused = caster == _playerActor ? KohIsConfused : Combat.HasStatus(caster, StatusId.CONFUSION);
            Vector2Int direction = confused && item.Subtype is not (6 or 7)
                ? RollTowerDirection(allowDiagonals: true) : _towerFacing;
            ActorRecord target = null;
            Vector2Int end = origin;
            Vector2Int lastFree = origin;
            for (int distance = 1; !area && distance <= 16; distance++)
            {
                var cell = origin + direction * distance;
                if (!InsideMap(cell) || _walls.Contains(cell)) break;
                end = cell;
                int enemy = CreatureAt(cell);
                if (enemy >= 0 && !IsSubmerged(_creatures[enemy].Actor)) { target = _creatures[enemy].Actor; break; }
                if (_familiar && caster != _familiarActor && cell == _familiarCell && !IsSubmerged(_familiarActor))
                { target = _familiarActor; break; }
                if (_blueCollarAlly?.Cell == cell && !IsSubmerged(_blueCollarAlly.Actor))
                { target = _blueCollarAlly.Actor; break; }
                if (caster != _playerActor && cell == _playerCell) { target = _playerActor; break; }
                if (cell != _stairCell && !_npcCells.Contains(cell) && !_itemMarkers.ContainsKey(cell)) lastFree = cell;
            }
            int family = SpellFamily(spell);
            // A cure with nobody in its way, or asked for, is for the one who casts it (owner's rule).
            if (IsCureSpell(spell) && (onSelf || target == null) && (caster == _playerActor || caster == _familiarActor))
            { target = caster; end = lastFree = origin; }
            int element = family <= 4 ? Element.Fire : family <= 9 || spell is 44 or 49 ? Element.Water : Element.Wind;
            bool self = family is 5 or 6;
            if (self) target = WardRecipient(caster, origin, direction, out end);
            bool reflected = !self && target != null && target != caster &&
                (caster != _playerActor ? ReflectMonsterSpell(target, element) : SpellMirrorActive(target, element));
            Vector2Int destination = reflected ? origin : family == 7 && lastFree != origin ? origin + direction : end;
            if (area) QueueAreaOrbCues(spell, caster, origin);
            else QueueSpellCue(spell, element, origin, destination, reflected ? end : null,
                pillarBall: item.Subtype == 4);
            int level = BallCastLevel; // the charges never set the power of a thrown ball
            _spellImpactAction += () => ResolveCrystalBall(spell, element, caster, reflected ? caster : target,
                origin, destination, direction, lastFree, level, item);
        }

        private bool IsProtectedLiftCell(Vector2Int cell) =>
            cell == _stairCell || (_towerFloorLayout != null && cell == _towerFloorLayout.StairsDownCell) ||
            (HasSecondTowerElevator && cell == SecondTowerElevatorCell);

        private void RaiseSpellBlock(Vector2Int ice, int level, int variant)
        {
            bool iceberg = variant == 1;
            if (iceberg && IsProtectedLiftCell(ice)) return;
            AddTowerWall(ice);
            var view = CreateMarker(ice, "Ice Rock", EarlyTowerTiles ? EarlyTowerTiles : _accentMaterial, PrimitiveType.Cube, 0.75f);
            // DeaRock raises a wall of fire, DeRock an iceberg and DeoRock a tornado.
            if (iceberg) view.AddComponent<TowerObstacleArtView>().Initialize(true, .195f);
            SpellRockView.Attach(view, iceberg ? "Iceberg" : variant == 0 ? "HotRock" : "Tornado", .18f, classicOnly: iceberg);
            if (iceberg) SpellGlow.Attach(view, new Color(.36f, .74f, 1f), .28f, 2.6f);
            else if (variant == 0) SpellGlow.Attach(view, new Color(1f, .45f, .12f), .8f, 3.6f, flicker: .16f);
            else SpellGlow.Attach(view, new Color(.45f, 1f, .62f), .38f, 3f, flicker: .08f);
            _iceBlocks.Add((ice, view, SpellRockHealth(level)));
        }

        private void ResolveCrystalBall(int spell, int element, ActorRecord caster, ActorRecord target,
            Vector2Int origin, Vector2Int end, Vector2Int direction, Vector2Int lastFree, int level, DungeonItemEntry item = null)
        {
            spell = SpellForElement(spell, element);
            int family = SpellFamily(spell);
            switch (family)
            {
                // Direct Dark Wave protects Koh; its mixture is offensive (Clay Halo).
                case 15: Status(_playerActor, StatusId.DAMAGE_GUARD, 8); return;
                case 5: ApplyWall(target ?? caster, spell, level); return;
                case 6: ApplyMirror(target ?? caster, spell, level); return;
                case 7:
                    Vector2Int ice = origin + direction;
                    if (lastFree != origin && InsideMap(ice) && !_walls.Contains(ice) &&
                        ice != _playerCell && ice != _stairCell && !_npcCells.Contains(ice) && !_itemMarkers.ContainsKey(ice) &&
                        (!_familiar || ice != _familiarCell) && CreatureAt(ice) < 0 && !BellCellOccupied(ice))
                    {
                        RaiseSpellBlock(ice, level, SpellVariant(spell));
                    }
                    return;
                case 16 when spell == AcidRainSpell:
                    ResolveAcidRain(caster, origin, level, element);
                    return;
                case RageFamily or HardbackFamily: CastGroupBoost(caster, spell, level); return;
                case SalalFamily: CastSalal(target ?? caster); return;
                case GoldStormFamily: HealByGoldStorm(caster, origin); return;
                case BoingFamily: RaiseEvasion(caster); return;
                case FlashFamily: ResolveFlashOrb(caster, origin); return;
                case JinxFamily: ResolveJinxOrb(target); return;
            }
            sbyte status = DirectSpellStatus(spell);
            if (status != 0)
            {
                ApplyDirectSpellStatus(caster, target, end, spell, level, spread: target != caster);
                return;
            }
            if (target == null) return;
            switch (family)
            {
                case 8:
                case 9:
                    int hp = ItemTargetHealth(target);
                    AdjustItemHealth(target, SpellHealing(spell, level, hp));
                    if (item == null) return;
                    ShowItemRecovery(target, ItemTargetHealth(target) - hp, 0);
                    if (target != _playerActor) _message = ItemUseMessage(item, TowerCombatName(target));
                    return;
                case 13: ApplyDown(caster, target, spell, level); return;
            }

            int power = DirectSpellPower(spell);
            if (power <= 0) return;
            int damage = ChaosBarrier(SpellOrImpactDamage(target, power, SpellDamageLevel(caster, level), element, caster), target);
            int creature = CreatureIndexOf(target);
            if (creature >= 0 && _creatures[creature].Health > 0 && damage >= _creatures[creature].Health)
                _finishingBlows[target] = (caster, 0);
            AdjustItemHealth(target, -damage);
            RecordTowerHit(caster, target, damage, element: element);
            if (target != caster && ActiveCombatShield(target)?.Subtype == LiveShield)
                ApplyLiveShield(target, caster, damage);
        }

        // Area damage requested by the owner. Room targeting and the three-cell corridor
        // fallback are a remake reconstruction; the generic retail use_magic_ball.c
        // does not establish these exact bounds or the existing family-16 power.
        private void ResolveAcidRain(ActorRecord caster, Vector2Int origin, int level, int element)
        {
            int room = BellRoomAt(origin);
            int power = DirectSpellPower(AcidRainSpell);
            int effectiveLevel = SpellDamageLevel(caster, level);
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Health <= 0 || IsSubmerged(creature.Actor) ||
                    (room >= 0 && BellRoomAt(creature.Cell) != room) ||
                    (room < 0 && Mathf.Max(Mathf.Abs(creature.Cell.x - origin.x), Mathf.Abs(creature.Cell.y - origin.y)) > 3)) continue;

                int damage = ChaosBarrier(SpellOrImpactDamage(creature.Actor, power, effectiveLevel, element, caster), creature.Actor);
                if (damage <= 0) continue;
                if (damage >= creature.Health) _finishingBlows[creature.Actor] = (caster, 0);
                AdjustItemHealth(creature.Actor, -damage);
                RecordTowerHit(caster, creature.Actor, damage, element: element);
                if (ActiveCombatShield(creature.Actor)?.Subtype == LiveShield)
                    ApplyLiveShield(creature.Actor, caster, damage);
            }
        }

        private void ResolveThrownItem(DungeonItemEntry item, ActorRecord target, Vector2Int impact, Vector2Int landing)
        {
            if (target != null && target == _fallenKewneActor)
            {
                ReviveFallenKewne();
                return;
            }
            // A Barong with MP left swallows whatever is thrown at it, the Oleem included (owner rule, 2026-12-24;
            // also the original). Without MP the Oleem takes it away like any other monster.
            bool elevator = target != null && IsPortableElevator(item);
            if (!elevator && TryRecycleThrownItem(target, impact)) return;
            if (IsSword(item, HolySword)) WeakenChaosBoss(target); // thrown at it
            if (TryBossDeflectThrownItem(item, target, impact)) return;
            if (elevator) UseOleem(target, returnHome: false);
            else if (item.Kind == MonsterEgg.Kind)
            {
                var data = FindEggSpecies(item.Subtype);
                if (data == null) return;
                bool occupied = landing == _playerCell || CreatureAt(landing) >= 0 ||
                    (_familiar && landing == _familiarCell) || _thrownEggs.Exists(ally => ally.Cell == landing);
                if (occupied && !TryFindHatchCell(out landing))
                { _message = T("There is no room for the egg to hatch.", "Não há espaço para o ovo chocar."); return; }
                var view = SpawnActor(HatchedFamiliarPrefab(item.Subtype), landing, data.name + " (thrown egg)",
                    species: item.Subtype, palette: FamiliarPalette(item.Subtype));
                ConfigureLocomotion(view);
                SeeMonster(item.Subtype);
                var actor = new ActorRecord { Species = item.Subtype };
                int hatchLevel = Mathf.Clamp(EffectiveTowerFloor, 1, 99);
                if (!TryGetLevelStats(item.Subtype, hatchLevel, out var stats))
                    stats = new LevelStats { level = hatchLevel, hp = data.hp, mp = data.mp, atk = data.attack, def = data.defense };
                ApplyFreshStats(actor, stats);
                _thrownEggs.Add(new ThrownEggAlly { View = view, Cell = landing, Actor = actor });
                SpawnFx(_fxMagic, CellPosition(landing));
                PlayRetailSound(RetailSfx.Summon, at: CellPosition(landing));
                _message = $"{data.name} " + T("hatched at level ", "nasceu no nível ") + hatchLevel + ".";
            }
            else if (target != null && item.Kind == ItemKind.Seed && item.Subtype is >= 1 and <= AlacSeed)
                ApplyInventoryEffect(item, target, thrown: true);
            else if (target != null && item.Kind == ItemKind.Scroll && item.Subtype is 1 or 2)
            {
                ApplyTileScroll(item, target, impact, InventoryItemName(item));
            }
            else if (target != null && item.Kind is ItemKind.Herb or ItemKind.Fruit)
            {
                if (item.Kind == ItemKind.Fruit && item.Subtype is 7 or 9)
                {
                    if (item.Subtype == 7 && !CanRevertToEgg(target)) DropItemNear(impact, item);
                    else if (item.Subtype == 7) RevertToEgg(target);
                    else UseOleem(target, returnHome: false);
                }
                // Owner rule (2026-12-22): a thrown herb or fruit always works on whoever it hits, even healing an enemy.
                else ApplyInventoryEffect(item, target, thrown: true);
            }
            else if (target != null && (IsMeat(item) || IsRoses(item) || IsOctopusDumplings(item)))
                ApplyInventoryEffect(item, target, thrown: true);
            else if (target != null) ResolveThrownImpact(item, target, impact);
        }

        private void PrepareThrownEggTurn(Vector2Int? reservedCell, Vector2Int kohDestination, ThrownEggAlly pushedAlly)
        {
            foreach (var ally in _thrownEggs)
            {
                if (ally == _blueCollarAlly || ally.Turns <= 0 || !ally.View) continue;
                ally.Turns--;
                if (ally == pushedAlly || MonsterExhausted(ally.Actor) || ItemImmobilized(ally.Actor) ||
                    SlowBlocksAction(ally.Actor) || (!ally.Salamander && _creatures.Count == 0)) continue;
                int target = -1;
                int start = ally.Salamander ? 0 : RollSpawnRange(_creatures.Count);
                if (!ally.Salamander) target = start;
                for (int i = 0; i < _creatures.Count; i++)
                {
                    int candidate = (start + i) % _creatures.Count;
                    int distance = TileDistance(ally.Cell, _creatures[candidate].Cell);
                    if (ally.Salamander && (target < 0 || distance < TileDistance(ally.Cell, _creatures[target].Cell)))
                        target = candidate;
                    if (!CanStrike(ally.Cell, _creatures[candidate].Cell)) continue;
                    target = candidate;
                    break;
                }
                bool blind = Combat.HasStatus(ally.Actor, StatusId.BLIND);
                bool confused = Combat.HasStatus(ally.Actor, StatusId.CONFUSION);
                var cell = target >= 0 ? _creatures[target].Cell : _playerCell;
                if (target >= 0 && !IsFrog(ally.Actor) && !blind && CanStrike(ally.Cell, cell))
                {
                    var direction = confused ? RollTowerDirection(allowDiagonals: true) : cell - ally.Cell;
                    cell = ally.Cell + direction;
                    if (confused) target = CanStrike(ally.Cell, cell) ? CreatureAt(cell) : -1;
                    QueueMonsterSpriteAction(ally.View, direction);
                    if (ally.SalamanderView) ally.SalamanderView.PresentAttack(direction);
                    SpendMonsterMp(ally.Actor, 256);
                    if (target >= 0)
                        QueueCreatureDamage(ally.Actor, target, WithItemCombatEffects(ally.Actor, ally.Actor.CurrentAttack,
                            _creatures[target].Actor, ally.Cell, cell), contact: true);
                }
                else
                {
                    bool Available(Vector2Int tile) => tile != reservedCell && tile != _playerCell && tile != kohDestination &&
                        (!_familiar || tile != _familiarCell) && CreatureAt(tile) < 0 &&
                        !_thrownEggs.Exists(other => other != ally && other.View && other.Cell == tile) &&
                        !IsRevealedActiveTrap(tile);
                    Vector2Int ToTarget(Vector2Int origin) => ApproachStep(ally.Actor, origin, cell, direction =>
                        CanTowerStep(origin, direction) && origin + direction != _stairCell && Available(origin + direction));
                    var step = confused || blind ? RandomTowerStep(ally.Cell) : ToTarget(ally.Cell);
                    var next = ally.Cell + step;
                    if (!Available(next) || IsHeldByVine(ally.Actor)) continue;
                    var extraStep = ally.Salamander && !confused && !blind ? ToTarget(next) : step;
                    var extra = next + extraStep;
                    if (step != Vector2Int.zero && extraStep != Vector2Int.zero &&
                        (MovementSpeedTurns(ally.Actor) > 0 || (ally.Salamander && HasTalent(ally.Actor, QuickTalent))) && extra != _stairCell &&
                        TrapAt(next) is not { IsActive: true } && CanTowerStep(next, extraStep) &&
                        CanClimbTowerHeight(ally.Cell, extra) && Available(extra))
                        next = extra;
                    ally.View.GetComponent<ActorLocomotionView>()?.FaceMonster(new Vector3(step.x, 0f, step.y));
                    ally.View.GetComponent<KewneSpriteView>()?.Face(step);
                    if (ally.SalamanderView) ally.SalamanderView.Face(step);
                    ally.Cell = next;
                    ally.View.transform.position = CellPosition(next);
                    if (step != Vector2Int.zero)
                    {
                        if (_doubleMpCost.ContainsKey(ally.Actor)) SpendMonsterMp(ally.Actor, 256);
                        TriggerTrapFor(next, ally.Actor);
                        if (ally.Actor.Hp == 0) ally.Turns = 0;
                    }
                }
            }
        }

        private void CompleteThrownEggTurn()
        {
            ResolveHolySideSwitch();
            if (_blueCollarAlly != null && _blueCollarAlly.Actor.Hp == 0)
            {
                _blueCollarFamiliar.Defeated = true;
                PutBlueCollarFamiliarInBag();
            }
            for (int i = _thrownEggs.Count - 1; i >= 0; i--)
            {
                var ally = _thrownEggs[i];
                if (ally.OriginalEnemy is CreatureState enemy)
                {
                    if (ally.View && ally.Actor.Hp > 0)
                    {
                        if (Combat.HasStatus(ally.Actor, StatusId.PLAYER_SIDE)) continue;
                        enemy.Cell = ally.Cell;
                        enemy.Health = ally.Actor.Hp;
                        _creatures.Add(enemy);
                        _thrownEggs.RemoveAt(i);
                        continue;
                    }
                    if (enemy.CarriesWaterMedal) DropWaterMedal(ally.Cell);
                    DropEnemyStolenItem(ally.Actor, ally.Cell);
                    DropViperCarriedEgg(ally.Actor, ally.Cell);
                }
                else if (ally.Turns > 0) continue;
                if (_thrownEggs[i].View) RetireTowerHitView(_thrownEggs[i].View);
                _thrownEggs.RemoveAt(i);
            }
        }
    }
}
