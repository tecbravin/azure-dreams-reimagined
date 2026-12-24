using System;
using System.Collections.Generic;
using System.Globalization;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Which pages of Weedy's book are filled in. Retail keeps two bits per species (set_packed_2bit_flag, 0x8003E188) and
    /// the book (TOWN.BIN 0x8EAD68) shows a page only when the first is set. They are set when a blow of Koh's lands on the
    /// monster (resolve_attack_damage_and_effects), when an egg hatches, when a familiar evolves, when anybody becomes a
    /// frog, by the two arcade games, the bowling alley and the Nyuel race. Being in the same room is not enough.
    /// The monsters of Tao's Adventure (remake) enter as soon as one appears on a floor, or by hatching or evolving.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string MonsterBookKey = "home.monster_book_seen"; // page numbers, "0" while empty
        private const int TakopooPage = 31, MushromPage = 32, MalilingPage = 47, SoilclawPage = 48;
        // Species of the first 50 pages, table at 0x80127A40 of the book's code; 60 to 63 only live in the town's games.
        private static readonly byte[] RetailBookSpecies =
        {
            2, 3, 4, 5, 6, 7, 8, 22, 25, 28, 31, 34, 37, 40, 43, 45, 9, 10, 11, 12, 13, 14, 21, 24, 27, 30, 33, 36, 39, 42, 60, 61,
            15, 16, 17, 18, 19, 20, 23, 26, 29, 32, 35, 38, 41, 44, 62, 63, 1, 46
        };
        private readonly HashSet<int> _seenBookPages = new();
        private string _seenBookText; // saved text the set was read from

        private int MonsterBookPageOf(int species)
        {
            if (species is >= 1 and <= FrogSpecies) return Array.IndexOf(RetailBookSpecies, (byte)species) + 1;
            if (species <= FrogSpecies || !LoadWeedyBook()) return 0;
            foreach (var page in _weedyBook.pages)
                if (page.species == species) return page.number;
            return 0;
        }

        private HashSet<int> SeenBookPages()
        {
            string saved = TownSaveVariables.GetString(MonsterBookKey);
            if (saved == _seenBookText) return _seenBookPages;
            _seenBookText = saved;
            _seenBookPages.Clear();
            _seenBookPages.Add(1); // Kewne travels with Koh from the first day
            if (string.IsNullOrEmpty(saved)) RememberMonstersOfOlderSave();
            else
                foreach (var number in saved.Split(','))
                    if (int.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out int page) && page > 0) _seenBookPages.Add(page);
            return _seenBookPages;
        }

        /// <summary>A save from before the book was locked: the familiars Koh has and what lives on the floors he reached.</summary>
        private void RememberMonstersOfOlderSave()
        {
            void Add(int species) { int page = MonsterBookPageOf(species); if (page > 0) _seenBookPages.Add(page); }
            Add(_hatchedSpecies);
            foreach (var familiar in _bagFamiliars) Add(familiar.Species);
            foreach (var slot in ReadHutRoster()) Add(ReadHatchedSlot(slot));
            int highest = Mathf.Min(TownSaveVariables.GetInt(TownReputation.HighestFloorKey), TowerFloorRules.BeldoFloor - 1);
            for (int floor = 1; floor <= highest; floor++)
                foreach (var species in FirstTowerSpecies(floor) ?? Array.Empty<MonsterSpecies>()) Add((int)species);
            if (GuestMonstersAppear)
                foreach (var guest in Guests)
                    if (guest.First > 0 && guest.First <= highest) Add((int)guest.Species);
        }

        private void SeeMonster(int species) => SeeBookPage(MonsterBookPageOf(species));

        private void SeeBookPage(int page)
        {
            // Outside Play (tests) nothing is written to the player's progress.
            if (page <= 0 || !SeenBookPages().Add(page) || !Application.isPlaying) return;
            var numbers = new List<int>(_seenBookPages);
            numbers.Sort();
            _seenBookText = string.Join(",", numbers);
            TownSaveVariables.SetString(MonsterBookKey, _seenBookText);
        }

        private bool IsBookPageSeen(int index) => SeenBookPages().Contains(_weedyBook.pages[index].number);

        private bool LoadWeedyBook()
        {
            if (_weedyBook == null)
            {
                var asset = AssetMode.Load<TextAsset>("Town/WeedyBook/pages");
                if (asset) _weedyBook = JsonUtility.FromJson<MonsterBook>(asset.text);
            }
            return _weedyBook?.pages is { Length: > 0 };
        }
    }
}
