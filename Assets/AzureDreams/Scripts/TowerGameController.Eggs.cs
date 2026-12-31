using System;
using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string ActiveEggSpeciesKey = "home.active_hatched_species";
        private const string StoredEggPrefix = "egg:";
        private const string HatchedPrefix = "hatched:";
        private const string EmptyHutSlot = "empty";
        [Serializable] private sealed class EggSpecies
        {
            public int id, hp, attack, defense, mp;
            public string name;
            public bool forSale;
        }
        [Serializable] private sealed class EggWeight { public int species, weight; }
        [Serializable] private sealed class EggFloor { public int floor; public EggWeight[] choices; }
        [Serializable] private sealed class EggCatalog { public EggSpecies[] species; public EggFloor[] floors; }
        private EggCatalog _eggCatalog;
        private EggFamiliarPrefabs _eggFamiliarPrefabs;

        private GameObject HatchedFamiliarPrefab(int species)
        {
            var prefab = RegisteredMonsterPrefab(species);
            return prefab ? prefab : MonsterPrefab((MonsterSpecies)species);
        }

        private GameObject RegisteredMonsterPrefab(int species)
        {
            if (!_eggFamiliarPrefabs) _eggFamiliarPrefabs = AssetMode.Load<EggFamiliarPrefabs>("Town/Retail/EggFamiliarPrefabs");
            return _eggFamiliarPrefabs ? _eggFamiliarPrefabs.Find(species) : null;
        }
        private readonly Dictionary<int, ActorDefinition> _hatchedDefinitions = new();
        private int _hatchedSpecies;
        private ActorRecord _parkedFamiliarActor;
        private ActorDefinition _parkedFamiliarDefinition;
        private int _parkedFamiliarSpecies;
        private int _warmingEggIndex = -1;
        private Vector2Int? _warmingGroundEgg;
        private bool _warmingStepPending;
        private bool _warmingNeedsRelease;
        private float _warmingHoldStarted = -1f;
        private const float WarmingHoldDelay = 0.25f;
        private GameObject _warmingEggView;
        private Vector3 _warmingEggBaseScale = Vector3.one;
        private bool IsWarmingEgg => _warmingEggIndex >= 0 || _warmingGroundEgg.HasValue;

        private void BeginEggWarming(int index, Vector2Int? ground = null)
        {
            _warmingEggIndex = index;
            _warmingGroundEgg = ground;
            _warmingStepPending = false;
            _warmingNeedsRelease = _interact?.IsPressed() == true;
            _warmingHoldStarted = -1f;
            _inventoryOpen = false;
            _groundItemPrompt = null;
            if (!ground.HasValue && _runInventory != null && index >= 0 && index < _runInventory.DungeonItems.Count)
            {
                // The egg is its own pivot: sit its base on the tile floor instead of deriving the height from Koh's
                // root (which put the egg's centre at floor level, so it sank into the ground).
                float floor = TowerGroundY(_playerCell);
                _warmingEggView = CreateEggView(_playerCell, _runInventory.DungeonItems[index], floor + WorldItemHeight);
                if (_warmingEggView && _warmingEggView.TryGetComponent<SpriteRenderer>(out var eggRenderer) && eggRenderer.sprite)
                    _warmingEggView.transform.position += Vector3.up * (floor - eggRenderer.bounds.min.y);
                if (_warmingEggView)
                {
                    var egg = _runInventory.DungeonItems[index];
                    BindGroundItemIcon(_warmingEggView, ItemIconName(egg.Kind, egg.Subtype, GroundIconSlot(egg.Kind, egg.Subtype)));
                    _warmingEggBaseScale = _warmingEggView.transform.localScale;
                }
            }
            _kohSprite?.PresentWarming(true);
        }

        private void StopEggWarming()
        {
            _warmingEggIndex = -1;
            _warmingGroundEgg = null;
            _warmingStepPending = false;
            _warmingNeedsRelease = false;
            _warmingHoldStarted = -1f;
            if (_warmingEggView) RemoveGenerated(_warmingEggView);
            _warmingEggView = null;
            _kohSprite?.PresentWarming(false);
        }

        private bool HandleEggWarming()
        {
            if (!IsWarmingEgg) return false;
            if (_area != Area.Tower) { StopEggWarming(); return false; }
            if (_warmingEggView && AssetMode.IsReimagined)
            {
                float t = Time.unscaledTime;
                float pulse = 1f + 0.045f * Mathf.Sin(t * 6.5f);
                float wobble = 0.03f * Mathf.Sin(t * 9.5f);
                _warmingEggView.transform.localScale = new Vector3(
                    _warmingEggBaseScale.x * (pulse - wobble),
                    _warmingEggBaseScale.y * (pulse + wobble),
                    _warmingEggBaseScale.z);
            }
            if (_cancel?.WasPressedThisFrame() == true) { StopEggWarming(); return true; }
            if (_interact == null) return true;
            bool pressed = _interact.WasPressedThisFrame();
            bool held = _interact.IsPressed();
            if (!held)
            {
                _warmingNeedsRelease = false;
                _warmingHoldStarted = -1f;
                return true;
            }
            if (_warmingNeedsRelease)
            {
                if (!pressed) return true;
                _warmingNeedsRelease = false;
            }
            if (pressed)
            {
                _warmingHoldStarted = Time.unscaledTime;
                ScheduleInventoryAction(() => _warmingStepPending = true);
                return true;
            }
            if (_warmingHoldStarted < 0f) _warmingHoldStarted = Time.unscaledTime;
            if (Time.unscaledTime - _warmingHoldStarted >= WarmingHoldDelay)
                ScheduleInventoryAction(() => _warmingStepPending = true);
            return true;
        }
        private ActorDefinition PersistentFamiliar => _parkedFamiliarActor != null ? _parkedFamiliarDefinition : _familiarDefinition;
        private int PersistentEggSpecies => _parkedFamiliarActor != null ? _parkedFamiliarSpecies : _hatchedSpecies;

        private EggCatalog GetEggCatalog()
        {
            if (_eggCatalog == null)
            {
                var asset = AssetMode.Load<TextAsset>("Town/Retail/egg_catalog");
                if (asset) _eggCatalog = JsonUtility.FromJson<EggCatalog>(asset.text);
            }
            return _eggCatalog;
        }

        private EggSpecies FindEggSpecies(int id)
        {
            var entries = GetEggCatalog()?.species;
            if (entries == null) return null;
            foreach (var entry in entries) // plain loop: names are asked for by the HUD every frame
                if (entry.id == id) return entry;
            return null;
        }

        private string DescribeEgg(DungeonItemEntry egg)
        {
            bool identified = _area == Area.Town || MonsterEgg.IdentifiedInTower(egg);
            string color = MonsterEgg.ColorOf(egg);
            string translatedColor = color switch
            {
                "White" => "branco", "Red" => "vermelho", "Blue" => "azul", "Green" => "verde",
                "Yellow" => "amarelo", "Purple" => "roxo", "Orange" => "laranja", _ => "rosa"
            };
            string name = identified ? FindEggSpecies(egg.Subtype)?.name ?? T("Unknown species", "Espécie desconhecida") : color;
            return T($"{name} Egg", identified ? $"Ovo de {name}" : $"Ovo {translatedColor}") + $" ({MonsterEgg.HeatOf(egg)}%)";
        }

        private GameObject CreateEggView(Vector2Int cell, DungeonItemEntry egg, float height)
        {
            var instance = CreateTownAsset("MonsterEgg", DescribeEgg(egg),
                new Vector3(cell.x, height, cell.y), Quaternion.identity);
            if (!instance) return null;
            instance.GetComponent<MonsterEgg>().Bind(_area == Area.Town ? MonsterEgg.Identify(egg) : egg);
            if (!instance.TryGetComponent<Rendering.ActorGroundShadow>(out _)) instance.AddComponent<Rendering.ActorGroundShadow>();
            var sprite = instance.GetComponent<SpriteRenderer>().sprite;
            if (sprite) instance.transform.localScale = Vector3.one *
                (0.35f * WorldItemScale / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            return instance;
        }

        /// <summary>The form this species evolves from, or the species itself.</summary>
        internal static int PreviousForm(int species) => (MonsterSpecies)species switch
        {
            MonsterSpecies.KING_MADILLON => (int)MonsterSpecies.MADILLON,
            MonsterSpecies.HOWHOOT => (int)MonsterSpecies.HOOTKUN,
            MonsterSpecies.DEMOROID => (int)MonsterSpecies.AGOIL,
            MonsterSpecies.GUNDAGAL => (int)MonsterSpecies.BOWDER,
            MonsterSpecies.LEOSTAR => (int)MonsterSpecies.GUNDAGAL,
            _ => species is 3 or 5 or 7 or 9 or 11 or 13 or 15 or 17 or 19 ? species + 1 : species
        };

        /// <summary>Owner's rule: evolved monsters have no egg of their own, only the first form of their line.</summary>
        internal static int EggForm(int species)
        {
            for (int before; (before = PreviousForm(species)) != species;) species = before;
            return species;
        }

        internal static bool HasOwnEgg(int species) => species != (int)MonsterSpecies.FROG && EggForm(species) == species;

        private static bool IsRandomTowerEggSpecies(int species) =>
            (GuestMonstersAppear || !IsGuestMonster(species)) && HasOwnEgg(species) &&
            (MonsterSpecies)species is not MonsterSpecies.HIKEWNE;

        private int _eggFindCounter;

        private void PlaceGeneratedEgg()
        {
            if (!TowerFloorRules.AllowsRandomMonsters(_floor)) return;
            // dungeon/level/spawn.c, populate_floor_item_records: 0x3626 carries
            // over via snapshot_inventory_and_familiars.c (0x3624).
            _eggFindCounter += 0x33 + RollSpawnRange(4);
            if (RollSpawnRange(4) != 0 || _eggFindCounter < 0x101) return;
            var floors = GetEggCatalog()?.floors;
            var choices = floors == null ? null : Array.Find(floors, e => e.floor == _floor)?.choices;
            if (InSecondTower) choices = SecondTowerEggChoices(floors);
            if (choices == null || choices.Length == 0) return;
            bool anySpecies = Seed.Is(SeedOption.RandomEggs);
            int total = 0;
            foreach (var choice in choices)
                if (anySpecies && !IsGuestMonster(choice.species) || IsRandomTowerEggSpecies(choice.species)) total += Mathf.Max(0, choice.weight);
            if (total <= 0) return;
            var candidates = new List<Vector2Int>();
            foreach (var cell in _towerFloorLayout.OpenCells)
            {
                if (cell == _playerCell || cell == _stairCell || (_familiar && cell == _familiarCell) ||
                    _npcCells.Contains(cell) || CreatureAt(cell) >= 0 || _towerItemTraps.GetItemAt(cell) != null ||
                    _towerFloorLayout.Dungeon.Grid[cell.y, cell.x] != DungeonGenerator.TileType.Floor) continue;
                candidates.Add(cell);
            }
            if (candidates.Count == 0) return;
            int roll = RollSpawnRange(total);
            for (int i = 0; i < choices.Length; i++)
            {
                var choice = choices[i];
                if ((!anySpecies || IsGuestMonster(choice.species)) && !IsRandomTowerEggSpecies(choice.species)) continue;
                roll -= Mathf.Max(0, choice.weight);
                if (roll >= 0) continue;
                if (_towerItemTraps.TryPlaceItem(candidates[RollSpawnRange(candidates.Count)],
                    MonsterEgg.CreateTowerSpawn((byte)SeedFloorEgg(choice.species, i), identified: false,
                        color: RollSpawnRange(8), heat: 1 + RollSpawnRange(40))))
                    _eggFindCounter &= 0x3F;
                return;
            }
        }

        private ActorDefinition EggFamiliarDefinition(int species)
        {
            if (_hatchedDefinitions.TryGetValue(species, out var definition)) return definition;
            var data = FindEggSpecies(species);
            if (data == null) return null;
            definition = ScriptableObject.CreateInstance<ActorDefinition>();
            definition.Configure(data.name, ActorKind.Familiar, data.hp, data.attack, 0.16f, Color.white, null);
            _hatchedDefinitions.Add(species, definition);
            return definition;
        }

        private bool EquipHatchedFamiliar(int species, int level)
        {
            var definition = EggFamiliarDefinition(species);
            if (!definition) return false;
            var data = FindEggSpecies(species);
            SeeMonster(species);
            _hatchedSpecies = species;
            _familiarDefinition = definition;
            _familiarActor = new ActorRecord { Species = (byte)species };
            if (!TryGetLevelStats(species, level, out var stats))
                stats = new LevelStats { level = level, hp = data.hp, mp = data.mp, atk = data.attack, def = data.defense };
            ApplyFreshStats(_familiarActor, stats);
            _familiarHealth = FamiliarMaxHealth;
            _familiarWaiting = _familiarDefeated = false;
            return true;
        }

        private void RestorePersistentFamiliar()
        {
            if (_parkedFamiliarActor == null) return;
            _familiarActor = _parkedFamiliarActor;
            _familiarDefinition = _parkedFamiliarDefinition;
            _hatchedSpecies = _parkedFamiliarSpecies;
            _parkedFamiliarActor = null;
            _parkedFamiliarDefinition = null;
            _parkedFamiliarSpecies = 0;
        }

        private void WarmSelectedEgg()
        {
            if (_area != Area.Tower) return;
            if (_carriedView)
            {
                _message = T("Put down what you are holding before warming an egg.", "Coloque no chão o que está segurando antes de aquecer um ovo.");
                return;
            }
            int index = SelectedRawIndex;
            BeginEggWarming(index);
        }

        private void CompleteEggWarming()
        {
            if (!_warmingStepPending) return;
            _warmingStepPending = false;
            if (_warmingGroundEgg.HasValue)
            {
                UseGroundItem(_warmingGroundEgg.Value);
                return;
            }
            int index = _warmingEggIndex;
            if (index < 0 || _runInventory == null) return;
            var items = _runInventory.DungeonItems;
            if (index >= items.Count || items[index].Kind != MonsterEgg.Kind) return;
            var egg = MonsterEgg.Warm(items[index], 1 + RollSpawnRange(4));
            _runInventory.ReplaceDungeonItem(index, MonsterEgg.Kind, egg);
            if (_warmingEggView && _warmingEggView.TryGetComponent<MonsterEgg>(out var view)) view.Bind(egg);
            HatchWarmedEgg(egg, () => _runInventory.ConsumeDungeonItem(index, MonsterEgg.Kind));
        }

        private void HatchWarmedEgg(DungeonItemEntry egg, Action consumeEgg)
        {
            int heat = MonsterEgg.HeatOf(egg);
            _message = DescribeEgg(egg);
            if (heat < 100)
            {
                PlayEggWarmSound(heat);
                BenefitFlash(_playerActor);
                return;
            }
            if (FindEggSpecies(egg.Subtype) == null)
            { _message = T("This egg's species cannot hatch here.", "O ovo desta espécie não pode chocar aqui."); return; }
            bool redAvailable = !_familiar && !CollarTaken(false);
            bool blueAvailable = !redAvailable && HasBlueCollar && !_blueCollarAlly?.View && !CollarTaken(true);
            Vector2Int cell = default;
            if ((redAvailable || blueAvailable) && !TryFindHatchCell(out cell))
            { _message = T("The egg is ready. Warm it again with an empty tile beside Koh.", "O ovo está pronto. Aqueça-o de novo com um espaço livre ao lado de Koh."); return; }
            var definition = EggFamiliarDefinition(egg.Subtype);
            var data = FindEggSpecies(egg.Subtype);
            var actor = new ActorRecord { Species = egg.Subtype };
            if (!TryGetLevelStats(egg.Subtype, _floor, out var stats))
                stats = new LevelStats { level = _floor, hp = data.hp, mp = data.mp, atk = data.attack, def = data.defense };
            ApplyFreshStats(actor, stats);
            // Tower hatchlings belong only to this expedition. This flag also follows
            // collar/bag swaps and checkpoints, blocks hut returns, and expires in town.
            var hatchling = new BagFamiliar { Definition = definition, Actor = actor, Species = egg.Subtype,
                Temporary = true };
            _bagFamiliars.Add(hatchling);
            consumeEgg();
            SeeMonster(egg.Subtype);
            StopEggWarming();
            if (redAvailable)
            {
                ActivateBagFamiliar(hatchling);
                _familiarInBag = _familiarDefeated = false;
                _familiarCell = cell;
                _familiar = SpawnFamiliar();
                _familiarLocomotion = ConfigureLocomotion(_familiar);
                _familiarAnimation = _familiar.GetComponentInChildren<AzureDreamsReimagined.Rendering.PsxSpriteRenderer>();
                Animate(_familiarAnimation, false);
            }
            else if (blueAvailable) SpawnBlueCollarFamiliar(hatchling, cell, animateSummon: true);
            var hatchPos = CellPosition(redAvailable || blueAvailable ? cell : _playerCell);
            PlayEggHatchSound(hatchPos);
            if (AssetMode.IsReimagined && ParticlesEnabled) SpawnFx(_fxDust, hatchPos);
            BenefitFlash(_playerActor);
            _message = T($"{definition.DisplayName} hatched at level {_floor}!", $"{definition.DisplayName} nasceu no nível {_floor}!");
        }

        private bool TryFindHatchCell(out Vector2Int cell)
        {
            foreach (var delta in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
            {
                var candidate = _playerCell + delta;
                if (!CanTowerStep(_playerCell, delta) || candidate == _stairCell || CreatureAt(candidate) >= 0 ||
                    (_familiar && candidate == _familiarCell) ||
                    _thrownEggs.Exists(ally => ally.View && ally.Cell == candidate)) continue;
                cell = candidate;
                return true;
            }
            cell = default;
            return false;
        }

        private static string EncodeHutEgg(DungeonItemEntry egg)
            => $"{StoredEggPrefix}{egg.Subtype}:{egg.Param}:{egg.Flags}";

        private static bool TryReadHutEgg(string slot, out DungeonItemEntry egg)
        {
            egg = null;
            if (!slot.StartsWith(StoredEggPrefix, StringComparison.Ordinal)) return false;
            var data = slot.Split(':');
            if (data.Length != 4 || !byte.TryParse(data[1], out var id) ||
                !sbyte.TryParse(data[2], out var heat) || !byte.TryParse(data[3], out var flags)) return false;
            egg = new DungeonItemEntry(id, MonsterEgg.Kind, heat, flags);
            return true;
        }

        private static string FamiliarSlotId(string slot)
        {
            int separator = slot.IndexOf('@');
            return separator < 0 ? slot : slot.Substring(0, separator);
        }

        private static int FamiliarSlotExperience(string slot)
        {
            var fields = slot.Split('@');
            return fields.Length >= 2 && int.TryParse(fields[1], out int experience)
                ? Mathf.Max(0, experience) : 0;
        }

        private static int ReadHatchedSlot(string slot)
        {
            slot = FamiliarSlotId(slot);
            return slot.StartsWith(HatchedPrefix, StringComparison.Ordinal) &&
                   int.TryParse(slot.Substring(HatchedPrefix.Length), out int id) ? id : 0;
        }
    }
}
