using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Every rule of the Seeding menu. Codes already shared must keep working when the game gains options, so:
    /// add new ones right before Count (never reorder, reuse or remove), never change the default of an existing one
    /// (codes only store what differs from it) and never renumber the meaning of a value. A Max may grow freely.
    /// Documentation/SeedCodes.golden.txt keeps old codes and what they must still mean.
    /// </summary>
    internal enum SeedOption
    {
        Gold, RandomMonsters, RandomSpells, EnemyElements, StarterMonster, DormantSpells, MonsterRate, PortableElevators,
        BarongItems, ItemRate, Survival, TrapRate,
        TrapWarp, TrapSlam, TrapFrog, TrapPrison, TrapUpheaval, TrapGoUp, TrapSleep, TrapGoDown, TrapSeal, TrapReversal,
        TrapStench, TrapChaos, TrapBlinder, TrapBump, TrapRust, TrapSlow, TrapBomb, TrapPoison, TrapCrack, MonsterDen,
        RandomEggs, RandomStarterItems, KohElement, StarterElement, NoEntryLimit, BlueCollar, AllLiftable, BarongFirstFloor,
        NewBalls, SingleRooms, LevelMinutes, SecondTowerOpen, SeededTower, FullBlacksmith,
        Count
    }

    /// <summary>Which numbers a randomised rule draws: each rule has its own stream of the seed number.</summary>
    internal enum SeedSalt { Monsters = 1, Spells, Elements, SpellElements, Eggs, StarterItems, KohElement, StarterElement, Floor, Survival }

    /// <summary>
    /// The rules of the current game (Seeding menu) and their code, "XXXX-XXXX-...". A game without a seed uses
    /// <see cref="Default"/>, where every option changes nothing. Everything random "by type" is a pure function of
    /// (Number, salt, what), so everybody who types the same code gets the same game.
    /// </summary>
    internal sealed class SeedRules
    {
        internal const string CodeKey = "seed.code", AppliedKey = "seed.applied", VisitsKey = "seed.visits";
        internal const int MaxItems = 20, MaxGold = 999999;
        private const int Version = 1, VersionBits = 3, NumberBits = 32, CountBits = 7, CheckBits = 15;
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // no I, L, O, U: codes are read aloud and retyped

        internal static readonly SeedRules Default = new();
        private static SeedRules _active;

        internal uint Number;
        internal readonly List<(byte Kind, byte Id)> Items = new();
        private readonly int[] _values = new int[(int)SeedOption.Count];

        internal SeedRules()
        {
            for (int i = 0; i < _values.Length; i++) _values[i] = Range((SeedOption)i).Default;
        }

        internal int this[SeedOption option]
        {
            get => _values[(int)option];
            set
            {
                var range = Range(option);
                _values[(int)option] = Mathf.Clamp(value, range.Min, range.Max);
            }
        }

        internal bool Is(SeedOption option) => _values[(int)option] != 0;

        internal static (int Min, int Max, int Default) Range(SeedOption option) => option switch
        {
            SeedOption.Gold => (0, MaxGold, 0),
            SeedOption.EnemyElements => (0, 3, 0),   // game's own, by type, each spawn + own spells, each spawn + spells by type
            SeedOption.StarterMonster => (0, 63, 0), // 0 = Kewne
            SeedOption.DormantSpells => (0, 2, 0),   // no, starting type, all
            SeedOption.MonsterRate or SeedOption.ItemRate or SeedOption.TrapRate => (1, 5, 3),
            >= SeedOption.TrapWarp and <= SeedOption.MonsterDen => (1, 4, 3), // off, less, average, more
            SeedOption.KohElement => (0, 4, 0),      // none, fire, water, wind, random
            SeedOption.StarterElement => (0, 5, 0),  // its own, fire, water, wind, random, atypical
            SeedOption.LevelMinutes => (0, 30, 0),
            _ => (0, 1, 0)
        };

        internal bool ChangesNothing
        {
            get
            {
                if (Items.Count > 0) return false;
                for (int i = 0; i < _values.Length; i++)
                    if (_values[i] != Range((SeedOption)i).Default) return false;
                return true;
            }
        }

        // ------------------------------------------------------------------ current game
        /// <summary>Never null. Kept until the save changes (TownSaveVariables tells it).</summary>
        internal static SeedRules Active => _active ??= Decode(TownSaveVariables.GetString(CodeKey)) ?? Default;

        internal static bool HasSeed => !ReferenceEquals(Active, Default);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget() => _active = null;

        /// <summary>Validation only: rules for objects tested outside a game. Null returns to the save's.</summary>
        internal static void UseForValidation(SeedRules rules) => _active = rules;

        // ------------------------------------------------------------------ numbers from the seed
        /// <summary>A stable 32-bit number for (seed, stream, what). Not string.GetHashCode: it must match everywhere.</summary>
        internal static uint Mix(uint number, SeedSalt salt, int a = 0, int b = 0, int c = 0)
        {
            unchecked
            {
                uint h = Step(number ^ 0x9E3779B9u);
                h = Step(h + (uint)salt * 0x85EBCA6Bu);
                h = Step(h + (uint)a * 0xC2B2AE35u);
                h = Step(h + (uint)b * 0x27D4EB2Fu);
                return Step(h + (uint)c * 0x165667B1u);
            }
        }

        private static uint Step(uint h)
        {
            unchecked
            {
                h ^= h >> 16; h *= 0x7FEB352Du;
                h ^= h >> 15; h *= 0x846CA68Bu;
                return h ^ (h >> 16);
            }
        }

        internal int Pick(int count, SeedSalt salt, int a = 0, int b = 0, int c = 0) =>
            count <= 1 ? 0 : (int)(Mix(Number, salt, a, b, c) % (uint)count);

        // ------------------------------------------------------------------ the code
        internal SeedRules Copy()
        {
            var copy = new SeedRules { Number = Number };
            Array.Copy(_values, copy._values, _values.Length);
            copy.Items.AddRange(Items);
            return copy;
        }

        internal string Encode()
        {
            var bits = new List<bool>(160);
            Write(bits, Version, VersionBits);
            Write(bits, Number, NumberBits);
            // Options up to the last one changed. A later build reads the ones after that as defaults, and an older
            // build accepts a code from a later one as long as it uses no option the older one lacks.
            int options = _values.Length;
            while (options > 0 && _values[options - 1] == Range((SeedOption)(options - 1)).Default) options--;
            Write(bits, (uint)options, CountBits);
            for (int i = 0; i < options; i++)
            {
                bool changed = _values[i] != Range((SeedOption)i).Default;
                bits.Add(changed);
                if (changed) WriteValue(bits, (uint)_values[i]);
            }
            Write(bits, (uint)Items.Count, 5);
            foreach (var item in Items)
            {
                Write(bits, item.Kind, 5);
                Write(bits, item.Id, 7);
            }
            while (bits.Count % 5 != 0) bits.Add(false);
            Write(bits, Checksum(bits, bits.Count), CheckBits);
            var text = new StringBuilder(bits.Count / 4);
            for (int i = 0; i < bits.Count; i += 5)
            {
                if (i > 0 && i % 20 == 0) text.Append('-');
                text.Append(Alphabet[(int)Read(bits, i, 5)]);
            }
            return text.ToString();
        }

        /// <summary>Null when the text is not a whole, valid code. Case, spaces and hyphens do not matter.</summary>
        internal static SeedRules Decode(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 300) return null;
            var bits = new List<bool>(text.Length * 5);
            foreach (char raw in text)
            {
                char letter = char.ToUpperInvariant(raw);
                if (letter == '-' || char.IsWhiteSpace(letter)) continue;
                letter = letter switch { 'O' => '0', 'I' or 'L' => '1', _ => letter };
                int value = Alphabet.IndexOf(letter);
                if (value < 0) return null;
                Write(bits, (uint)value, 5);
            }
            int end = bits.Count - CheckBits;
            if (end < VersionBits + NumberBits + CountBits || Read(bits, end, CheckBits) != Checksum(bits, end)) return null;
            int at = 0;
            if (!Take(bits, end, ref at, VersionBits, out uint version) || version != Version) return null;
            var rules = new SeedRules();
            if (!Take(bits, end, ref at, NumberBits, out rules.Number) || !Take(bits, end, ref at, CountBits, out uint options)) return null;
            if (options > rules._values.Length) return null; // uses an option of a newer build, which would be lost silently
            for (int i = 0; i < options; i++)
            {
                if (!Take(bits, end, ref at, 1, out uint changed)) return null;
                if (changed == 0) continue;
                var range = Range((SeedOption)i);
                if (!TakeValue(bits, end, ref at, out uint value) || value < range.Min || value > range.Max) return null;
                rules._values[i] = (int)value;
            }
            if (!Take(bits, end, ref at, 5, out uint count) || count > MaxItems) return null;
            for (int i = 0; i < count; i++)
            {
                if (!Take(bits, end, ref at, 5, out uint kind) || !Take(bits, end, ref at, 7, out uint id) || id == 0) return null;
                rules.Items.Add(((byte)kind, (byte)id));
            }
            return rules;
        }

        // Length first, then the number: the size never depends on an option's current maximum.
        private static void WriteValue(List<bool> bits, uint value)
        {
            int length = 1;
            while (value + 1 >> length != 0) length++;
            for (int i = 1; i < length; i++) bits.Add(false);
            Write(bits, value + 1, length);
        }

        private static bool TakeValue(List<bool> bits, int end, ref int at, out uint value)
        {
            value = 0;
            int length = 1;
            while (at < end && !bits[at]) { at++; length++; }
            if (length > 30 || !Take(bits, end, ref at, length, out value)) return false;
            value--;
            return true;
        }

        private static void Write(List<bool> bits, uint value, int count)
        {
            for (int i = count - 1; i >= 0; i--) bits.Add((value >> i & 1) != 0);
        }

        private static uint Read(List<bool> bits, int at, int count)
        {
            uint value = 0;
            for (int i = 0; i < count; i++) value = value << 1 | (bits[at + i] ? 1u : 0u);
            return value;
        }

        private static bool Take(List<bool> bits, int end, ref int at, int count, out uint value)
        {
            value = 0;
            if (at + count > end) return false;
            value = Read(bits, at, count);
            at += count;
            return true;
        }

        private static uint Checksum(List<bool> bits, int count)
        {
            uint hash = 2166136261u;
            for (int i = 0; i < count; i++) hash = unchecked((hash ^ (bits[i] ? 0xA5u : 0x3Cu)) * 16777619u);
            return (hash ^ hash >> 15) & (1u << CheckBits) - 1;
        }
    }

    /// <summary>Seeds the player saved, outside the game's own progress (a new game does not erase them).</summary>
    internal static class SavedSeeds
    {
        internal const int Max = 50, NameLimit = 24;
        private const string Key = "ad_saved_seeds";
        [Serializable] internal sealed class Entry { public string name, code; }
        [Serializable] internal sealed class Book { public List<Entry> seeds = new(); }

        internal static List<Entry> Load() => Parse(PlayerPrefs.GetString(Key, string.Empty)).seeds;

        internal static Book Parse(string json)
        {
            try
            {
                var book = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Book>(json);
                if (book?.seeds == null) return new Book();
                // A seed made by a newer build stays in the list; it is refused only when picked.
                book.seeds.RemoveAll(seed => seed == null || string.IsNullOrWhiteSpace(seed.code));
                return book;
            }
            catch (ArgumentException) { return new Book(); }
        }

        internal static void Store(List<Entry> seeds)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(new Book { seeds = seeds }));
            PlayerPrefs.Save();
        }

        /// <summary>Newest first; the same code is kept once, with its last name. False when the list is full.</summary>
        internal static bool Add(List<Entry> seeds, string name, string code)
        {
            seeds.RemoveAll(seed => seed.code == code);
            if (seeds.Count >= Max) return false;
            seeds.Insert(0, new Entry { name = name, code = code });
            return true;
        }
    }
}
