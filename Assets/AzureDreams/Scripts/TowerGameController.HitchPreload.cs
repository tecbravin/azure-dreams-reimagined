using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Preloads found by the 2026-12-09 profiler captures: first-use loads caused gameplay hitches
    // (monster reinforcements 26-111 ms, Koh's first HD action bank 49 ms).
    public sealed partial class TowerGameController
    {
        /// <summary>Warms the HD art of every species this floor can spawn (reinforcements included).</summary>
        private void PreloadFloorMonsterArt()
        {
            if (!AssetMode.IsReimagined || !TowerFloorRules.AllowsRandomMonsters(_floor)) return;
            if (InSecondTower)
            {
                foreach (var species in _secondTowerGroups)
                    if (species != 0) MonsterTurnSpriteView.PreloadHdPresentation((int)species);
                return;
            }
            foreach (var species in TowerEncounterTable.FloorSpecies(_floor))
                MonsterTurnSpriteView.PreloadHdPresentation((int)species);
        }

        // Koh's Redesigned action banks (Resources, uncompressed, up to 3648x960): the first lift/attack/hit
        // used to read the whole PNG synchronously in play. They are loaded a few at a time during screen
        // transitions (black screen) instead. A background Resources.LoadAsync was tried first and removed:
        // while the loading thread reads such a large object it holds the persistent-manager lock, and any
        // main-thread sprite change (town cat/birds, 40-93 ms) waited for it (deep profiler 2026-12-09).
        private static readonly string[] KohActionBanks =
        {
            "lift", "attack", "hit", "bag", "warming", "sleep", "return", "dining", "bath", "swimming", "swimsuit", "rider"
        };
        private readonly List<Object> _kohActionBanks = new();
        private int _nextKohActionBank;
        private bool _kohActionBanksWanted;

        /// <summary>A game started (or the style changed): load Koh's banks at the next transitions.</summary>
        private void StartKohActionPreload()
        {
            _kohActionBanks.Clear();
            _nextKohActionBank = 0;
            _kohActionBanksWanted = AssetMode.IsReimagined;
        }

        /// <summary>Loads up to <paramref name="count"/> banks; called while the screen is covered.</summary>
        private void LoadKohActionBanksInTransition(int count)
        {
            if (!_kohActionBanksWanted || !AssetMode.IsReimagined) return;
            for (; count > 0 && _nextKohActionBank < KohActionBanks.Length; _nextKohActionBank++, count--)
            {
                var bank = AssetMode.Load<Texture2D>("Tower/KohActionsHD/" + KohActionBanks[_nextKohActionBank]);
                if (bank) _kohActionBanks.Add(bank); // held so it stays resident until the style changes
            }
            if (_nextKohActionBank >= KohActionBanks.Length) _kohActionBanksWanted = false;
        }
    }
}
