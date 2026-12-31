using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Owner's rule, not original: for ten turns after a bad status ends (by time, item or cure) the same unit has a
    /// 30% chance to shrug that status off, on top of the normal hit roll. Plus Naplass's sleep and Tyrant's fury.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int StatusResistanceTurns = 10, StatusResistanceChance = 30;
        private readonly Dictionary<(ActorRecord Actor, sbyte Status), int> _statusResistances = new();
        private readonly List<(ActorRecord Actor, sbyte Status)> _resistanceScratch = new();
        private bool _statusShruggedOff;

        private static bool LeavesResistance(sbyte status, int value) => status is StatusId.SLEEP or StatusId.CONFUSION or
            StatusId.BLIND or StatusId.PARALYSIS or StatusId.POISON or StatusId.MAGIC_BIND or StatusId.FROG or
            StatusId.BRAINWASH or StatusId.MP_DRAIN or StatusId.ANOREXIA || status == StatusId.SPEED && value < 0;

        private void NoteStatusEnded(ActorRecord actor, sbyte status, int value)
        {
            if (LeavesResistance(status, value))
            {
                _statusResistances[(actor, status)] = StatusResistanceTurns;
                StatusDetail(actor, status, 0);
                if (AssetMode.IsReimagined && _area == Area.Tower && actor != null && actor.Hp > 0 && !IsSubmerged(actor) &&
                    (actor == _playerActor || actor == _familiarActor || actor == _blueCollarAlly?.Actor))
                {
                    BenefitFlash(actor);
                    string label = status switch
                    {
                        StatusId.SLEEP => T("Woke up!", "Acordou!"),
                        StatusId.PARALYSIS => T("Unparalyzed!", "Livre!"),
                        StatusId.CONFUSION or StatusId.BRAINWASH => T("Clear head!", "Lúcido!"),
                        StatusId.POISON or StatusId.BLIND or StatusId.MAGIC_BIND => T("Cured!", "Curado!"),
                        _ => null
                    };
                    if (label != null && TowerViewOf(actor) is { } view && view.activeInHierarchy)
                        ShowCombatPopup(view, label, new Color(0.42f, 1f, 0.76f), 0.9f);
                }
            }
        }

        private void TickStatusResistances()
        {
            if (_statusResistances.Count == 0) return;
            _resistanceScratch.Clear();
            _resistanceScratch.AddRange(_statusResistances.Keys);
            foreach (var key in _resistanceScratch)
                if (key.Actor.Hp == 0 || _statusResistances[key] <= 1) _statusResistances.Remove(key);
                else _statusResistances[key]--;
        }

        private bool ShrugsOffStatus(ActorRecord actor, sbyte status, int value)
        {
            // Naplass's own naps are its habit, not an affliction.
            if (!LeavesResistance(status, value) || !_statusResistances.ContainsKey((actor, status)) ||
                status == StatusId.SLEEP && actor.Species == (byte)MonsterSpecies.NAPLASS ||
                RollActorRange(100) >= StatusResistanceChance) return false;
            _statusShruggedOff = true;
            GuardFeedback(actor, false);
            string name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
            return true;
        }

        /// <summary>A sleeping Naplass recovers one HP per turn.</summary>
        private void HealSleepingNaplass(ActorRecord actor)
        {
            if (actor.Species == (byte)MonsterSpecies.NAPLASS && actor.Hp > 0 && actor.Hp < actor.MaxHp &&
                Combat.HasStatus(actor, StatusId.SLEEP)) AdjustItemHealth(actor, 1);
        }

        /// <summary>A berserk familiar with no enemy in reach turns on Koh or on the other familiar beside it.</summary>
        private bool TryBerserkFriendlyStrike(ActorRecord actor, Vector2Int from, Vector2Int kohCell)
        {
            if (!IsBerserk(actor) || IsFrog(actor) || IsSubmerged(actor) || FindAdjacentFamiliarEnemy(from) >= 0) return false;
            int start = RollActorRange(8);
            for (int i = 0; i < 8; i++)
            {
                var cell = from + HeadingStep((start + i) % 8);
                bool friend = cell == kohCell || _familiar && actor != _familiarActor && cell == _familiarCell ||
                    ThrownEggBlocking(cell, actor) != null;
                if (!friend || IsSacredTile(cell) || !CanStrike(from, cell)) continue;
                QueueConfusedFriendlyStrike(actor, from, cell, kohCell);
                return true;
            }
            return false;
        }
    }
}
