using System;
using System.Collections.Generic;
using System.Text;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Retail second-tower item rules (dungeon mode 2, 0x80012090 == 2).
    ///
    /// * Entering the tower calls mark_category_items_flag_400(2): every item type of the categories whose
    ///   itemCategoryTable flag byte has bit 2 set (SLUS 0x80073414: herbs, fruits, seeds, balls, scrolls,
    ///   bells, glasses, loupes, sand) loses its identification (flag 0x400), and
    ///   shuffle_enabled_item_category_pointers reshuffles the records' appearance names (record +0x0C), so
    ///   select_item_data shows "red herb", "heavy ball"... until the type is identified.  Sand bags have no
    ///   appearance names (+0x0C is a number), so they keep their names here.
    /// * build_cumulative_item_weights only admits items whose definition flag 0x40 is set while the mode is
    ///   2, and weighs every item by its rarity bits (flags &amp; 0x3000: 0x80 / 0x55 / 0x20 / 1).
    /// </summary>
    internal static class SecondTowerItems
    {
        private const string SeedKey = "tower2.item_seed";
        private const string KnownKey = "tower2.known_items";

        private static bool _active;
        private static readonly Dictionary<int, int> Appearance = new();
        private static readonly HashSet<int> Known = new();

        // Record +0x0C strings of the retail records (Japanese in SLUS), indexed by item id - 1.
        private static readonly Dictionary<byte, (string en, string pt)[]> Names = new()
        {
            [ItemSystem.Kind.Herb] = new[]
            {
                ("Red herb", "Erva vermelha"), ("Blue herb", "Erva azul"), ("Yellow herb", "Erva amarela"),
                ("Black herb", "Erva preta"), ("Green herb", "Erva verde"), ("Pink herb", "Erva rosa"),
                ("White herb", "Erva branca"), ("Gray herb", "Erva cinza"), ("Purple herb", "Erva roxa"),
                ("Light blue herb", "Erva azul-clara"), ("Gold herb", "Erva dourada"), ("Silver herb", "Erva prateada"),
                ("Orange herb", "Erva laranja"), ("Vermilion herb", "Erva escarlate"), ("Navy herb", "Erva azul-marinho"),
            },
            [ItemSystem.Kind.Fruit] = new[]
            {
                ("Red fruit", "Fruta vermelha"), ("Blue fruit", "Fruta azul"), ("Black fruit", "Fruta preta"),
                ("Green fruit", "Fruta verde"), ("Yellow fruit", "Fruta amarela"), ("Pink fruit", "Fruta rosa"),
                ("White fruit", "Fruta branca"), ("Brown fruit", "Fruta marrom"), (null, null),
                ("Light blue fruit", "Fruta azul-clara"),
            },
            [ItemSystem.Kind.Seed] = new[]
            {
                ("Red seed", "Semente vermelha"), ("Blue seed", "Semente azul"), ("Black seed", "Semente preta"),
                ("White seed", "Semente branca"), ("Yellow seed", "Semente amarela"), ("Purple seed", "Semente roxa"),
                ("Green seed", "Semente verde"), ("Light blue seed", "Semente azul-clara"),
                ("Gold seed", "Semente dourada"), ("Silver seed", "Semente prateada"),
                ("Orange seed", "Semente laranja"),
            },
            [ItemSystem.Kind.Ball] = new[]
            {
                ("Warped orb", "Orbe deformado"), ("Bright orb", "Orbe brilhante"), ("Heavy orb", "Orbe pesado"),
                ("Light orb", "Orbe leve"), ("Pretty orb", "Orbe bonito"), ("Small orb", "Orbe pequeno"),
                ("Large orb", "Orbe grande"), ("Dirty orb", "Orbe sujo"), ("Slimy orb", "Orbe viscoso"),
                ("Warm orb", "Orbe morno"), ("Shining orb", "Orbe reluzente"), ("Rough orb", "Orbe áspero"),
                ("Clear orb", "Orbe transparente"), ("Bumpy orb", "Orbe irregular"), ("Cold orb", "Orbe gelado"), (null, null),
                ("Smooth orb", "Orbe liso"), ("Round orb", "Orbe redondo"),
                ("Bouncy orb", "Orbe saltitante"), ("Glossy orb", "Orbe lustroso"), ("Gloomy orb", "Orbe sombrio"),
            },
            [ItemSystem.Kind.Scroll] = new[]
            {
                ("Luxurious scroll", "Pergaminho luxuoso"), ("Tattered scroll", "Pergaminho esfarrapado"),
                ("Old scroll", "Pergaminho velho"), ("Miraculous scroll", "Pergaminho milagroso"),
                ("New scroll", "Pergaminho novo"), ("Thin scroll", "Pergaminho fino"), ("Thick scroll", "Pergaminho grosso"),
            },
            [ItemSystem.Kind.Bell] = new[]
            {
                ("Large bell", "Sino grande"), ("Small bell", "Sino pequeno"), ("Old bell", "Sino velho"),
            },
            [ItemSystem.Kind.Glasses] = new[]
            {
                ("Round glasses", "Óculos redondos"), ("Square glasses", "Óculos quadrados"),
            },
            [ItemSystem.Kind.Loupe] = new[]
            {
                ("Light blue loupe", "Lupa azul-clara"), ("Purple loupe", "Lupa roxa"), ("Brown loupe", "Lupa marrom"),
                ("White loupe", "Lupa branca"), ("Black loupe", "Lupa preta"),
            },
        };

        internal static bool Active => _active;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => End();

        private static int Key(byte kind, byte subtype) => kind * 256 + subtype;

        private static bool HasAppearance(byte kind, byte subtype) =>
            Names.TryGetValue(kind, out var names) && subtype >= 1 && subtype <= names.Length && names[subtype - 1].en != null;

        /// <summary>Enter the second tower: a fresh entry reshuffles, a resumed save restores the stored run.</summary>
        internal static void Begin(bool freshEntry, int newSeed)
        {
            int seed = newSeed;
            Known.Clear();
            if (!freshEntry && TownSaveVariables.HasValue(SeedKey))
            {
                seed = TownSaveVariables.GetInt(SeedKey);
                foreach (var token in TownSaveVariables.GetString(KnownKey).Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (int.TryParse(token, out int key)) Known.Add(key);
            }
            TownSaveVariables.SetInt(SeedKey, seed);
            SaveKnown();
            Shuffle(seed);
            _active = true;
        }

        internal static void End()
        {
            _active = false;
            Known.Clear();
            Appearance.Clear();
        }

        private static void Shuffle(int seed)
        {
            Appearance.Clear();
            foreach (var pair in Names)
            {
                var ids = new List<byte>();
                for (int i = 0; i < pair.Value.Length; i++)
                    if (pair.Value[i].en != null) ids.Add((byte)(i + 1));
                var faces = new List<byte>(ids);
                var random = new Random(seed ^ (pair.Key * 0x9E37));
                for (int i = faces.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (faces[i], faces[j]) = (faces[j], faces[i]);
                }
                for (int i = 0; i < ids.Count; i++) Appearance[Key(pair.Key, ids[i])] = faces[i];
            }
        }

        internal static bool IsUnknown(DungeonItemEntry item) => item != null && IsUnknown(item.Kind, item.Subtype);

        internal static bool IsUnknown(int kind, int subtype) =>
            _active && HasAppearance((byte)kind, (byte)subtype) && !Known.Contains(Key((byte)kind, (byte)subtype));

        internal static string AppearanceName(DungeonItemEntry item)
        {
            var names = Names[item.Kind];
            int face = Appearance.TryGetValue(Key(item.Kind, item.Subtype), out int f) ? f : item.Subtype;
            var name = names[face - 1];
            return GameLanguage.Text(name.en, name.pt);
        }

        /// <summary>Identifies the item's whole type (use, Truth Glasses).</summary>
        internal static bool Learn(DungeonItemEntry item)
        {
            if (!IsUnknown(item)) return false;
            Known.Add(Key(item.Kind, item.Subtype));
            SaveKnown();
            return true;
        }

        private static void SaveKnown()
        {
            var text = new StringBuilder();
            foreach (int key in Known) text.Append(key).Append(',');
            TownSaveVariables.SetString(KnownKey, text.ToString());
        }

        // (kind, id, rarity weight, mode-2 only) from the SLUS item records, categories 1-10 and 15-17.
        // Records flagged 0x10 (never generated) are left out.  Eggs come from the port's egg roll.
        private static readonly (byte kind, byte id, int weight, bool tower2)[] Loot =
        {
            (1,2,128,false),(1,3,128,false),(1,4,128,false),(1,5,32,false),(1,6,128,false),(1,7,128,true),
            (1,9,128,true),(1,10,128,true),(1,11,128,true),(1,12,128,true),(1,13,128,true),(1,14,128,false),
            (1,15,128,false),(1,17,64,true),(2,1,128,true),(2,2,1,true),(2,3,85,false),
            (2,4,32,false), // Leva Fruit: reduced from 85 to the uncommon tier in both towers.
            (2,5,32,false),
            (2,6,85,false),(2,7,1,false),(2,8,85,false),(2,10,85,true),(3,1,32,false),(3,2,32,false),
            (3,3,32,false),(3,4,128,false),(3,5,85,false),(3,6,85,false),(3,7,85,false),(3,8,128,true),
            (3,9,128,true),(3,10,32,true),(4,1,32,false),(4,2,32,false),(4,3,32,false),(4,4,32,false),
            (4,5,32,false),(4,6,32,false),(4,7,32,false),(4,8,32,false),(4,9,32,false),(4,10,32,true),(4,11,32,false), // 10 DeForth and 15 LoGrave: owner, second tower only
            (4,12,32,false),(4,13,32,false),(4,14,32,false),(4,15,32,true),(4,17,32,false),(4,18,32,false),(4,19,32,false),(4,20,32,false),(4,21,32,false),(5,1,85,false),(5,2,85,false),
            (5,3,32,false),(5,4,32,false),(5,5,128,false),(5,6,128,true),(5,7,32,true),(6,1,32,false),
            (6,2,32,false),(6,3,32,false),(7,1,85,false),(7,2,32,false),(7,3,32,false),(8,1,128,false),
            (8,2,128,false),(9,1,128,false),(9,2,128,false),(9,4,128,false),(9,5,128,false),(10,1,85,false),
            (10,2,85,false),(10,3,85,false),(15,1,85,false),(15,2,128,false),(15,3,128,false),(15,4,85,false),
            (15,5,32,false),(15,6,32,false),(15,7,32,false),(15,8,32,false),(15,9,1,false),(15,10,1,false),
            (15,13,32,false),(15,14,32,false),(15,15,1,false),(16,1,128,false),(16,2,1,true),(16,3,32,false),
            (16,4,85,false),(16,5,32,false),(16,6,85,false),(16,7,85,false),(16,8,85,false),(16,9,32,false),(16,11,2,false),
            (17,1,128,false),(17,2,128,false),(17,3,32,false),(17,4,85,false),(17,5,85,false),(17,6,85,false),
            (17,7,32,false),(17,8,32,false),(17,9,32,false),(17,10,32,false),(17,11,32,false),
            (12,9,128,false), // Oleem: the disc keeps the generated Oleem as kind 12 id 9 (RemapRetailItem)
            // Remake equipment (not on the disc), in both towers. Archmage Wand stays as rare as the old 1/5000
            // roll; Dark Shield as rare as the Dark Sword; Rusty Sword a common junk find; Gold and Demon Hunter
            // shields at the uncommon weight.
            (15,16,85,false),(17,12,1,false),(17,13,32,false),(17,14,32,false),(17,15,32,false), // 15 Spike Shield
            (3,11,32,false), // Alacseed
            (12,17,32,false),(12,18,32,false),(12,19,32,false), // Fire, Water and Wind Ray
        };

        // Seeding: the three new balls and the portable elevator. Without their options only DeForth and LoGrave are
        // found, in the second tower (Loot).
        private static readonly (byte kind, byte id, int weight)[] SeedBalls = { (4, 10, 32), (4, 15, 32), (4, 16, 32) };
        internal static int CarriedElevators;

        private static DungeonItemEntry RollSeedLoot(Func<int, int> roll, bool secondTower, SeedRules rules)
        {
            bool barong = rules.Is(SeedOption.BarongItems);
            // "Barong-only": what the first tower's floors never hold (tower2). Weight 1-2 items become uncommon.
            int Weight(int weight, bool tower2) => tower2 && !secondTower && !barong ? 0 : barong && weight <= 2 ? 16 : weight;
            var pool = new List<(byte kind, byte id, int weight)>(Loot.Length + 4);
            foreach (var entry in Loot)
                if (Weight(entry.weight, entry.tower2) is var weight && weight > 0) pool.Add((entry.kind, entry.id, weight));
            if (rules.Is(SeedOption.NewBalls))
                foreach (var ball in SeedBalls)
                    if (!pool.Exists(entry => entry.kind == ball.kind && entry.id == ball.id)) pool.Add(ball);
            if (rules.Is(SeedOption.PortableElevators))
                pool.Add((12, TowerGameController.PortableElevatorSubtype, CarriedElevators >= 2 ? 6 : 32));
            int total = 0;
            foreach (var entry in pool) total += entry.weight;
            int pick = roll(total);
            foreach (var entry in pool)
                if ((pick -= entry.weight) < 0) return CreateLoot(entry.kind, entry.id, roll);
            return new DungeonItemEntry(1, ItemSystem.Kind.Herb, 0, 0);
        }

        private static DungeonItemEntry CreateLoot(byte kind, byte id, Func<int, int> roll)
        {
            if (kind is ItemSystem.Kind.Sword or ItemSystem.Kind.Wand or ItemSystem.Kind.Shield)
                return TowerItemTrapManager.CreateTowerEquipment(kind, id, roll(1024));
            sbyte param = kind == ItemSystem.Kind.Ball ? (sbyte)(id == 17 ? 1 : 4 + roll(4)) : (sbyte)0;
            (kind, id) = RemapRetailItem(kind, id);
            return new DungeonItemEntry(id, kind, param, 0);
        }

        private static int _lootTotal = -1, _firstTowerLootTotal = -1;

        /// <summary>
        /// select_weighted_floor_item (spawn.c): mode 2 takes every record, the first tower (mode 0) skips
        /// the flag-0x40 ones. Eggs are not in this table: they come from the port's egg roll.
        /// </summary>
        internal static DungeonItemEntry RollLoot(Func<int, int> roll, bool secondTower = true)
        {
            var rules = SeedRules.Active;
            if (rules.Is(SeedOption.BarongItems) || rules.Is(SeedOption.NewBalls) || rules.Is(SeedOption.PortableElevators))
                return RollSeedLoot(roll, secondTower, rules);
            if (_lootTotal < 0)
            {
                _lootTotal = _firstTowerLootTotal = 0;
                foreach (var entry in Loot)
                {
                    _lootTotal += entry.weight;
                    if (!entry.tower2) _firstTowerLootTotal += entry.weight;
                }
            }
            int pick = roll(secondTower ? _lootTotal : _firstTowerLootTotal);
            foreach (var entry in Loot)
            {
                if (entry.tower2 && !secondTower) continue;
                pick -= entry.weight;
                if (pick >= 0) continue;
                return CreateLoot(entry.kind, entry.id, roll);
            }
            return new DungeonItemEntry(1, ItemSystem.Kind.Herb, 0, 0);
        }

        /// <summary>
        /// The disc generates its floor Medicinal Herb as herb 15; the remake uses herb 15 for the shop herb and herb 1
        /// for the tower one, so tower-made herb 15 becomes herb 1 (owner, 2026-12-17: shop herbs never spawn in the tower).
        /// </summary>
        internal static (byte kind, byte id) RemapRetailItem(byte kind, byte id) =>
            kind == ItemSystem.Kind.Herb && id == 15 ? (kind, (byte)1)
            : kind == 12 && id == 9 ? (ItemSystem.Kind.Fruit, (byte)9) // Oleem record of the collar/misc category
            : (kind, id);
    }
}
