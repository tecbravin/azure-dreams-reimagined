using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<GarudaAbductionPresentation> _garudaPresentations = new(2);
        private readonly HashSet<Vector2Int> _abductionReservedCells = new();
        private readonly List<MonsterTurnSpriteView> _killerPresentations = new(2);
        private readonly List<GolemRocketPunchView> _golemPresentations = new(2);
        private float _specialPresentationDuration;

        private void PresentSpecialEffects(float progress)
        {
            SampleCollarJack(progress);
            for (int i = 0; i < _flameRushes.Count; i++) _flameRushes[i].Sample(this, progress);
            for (int i = 0; i < _golemPresentations.Count; i++)
                if (_golemPresentations[i]) _golemPresentations[i].Sample(progress);
            for (int i = 0; i < _garudaPresentations.Count; i++)
            {
                var show = _garudaPresentations[i];
                if (show.ConsumeTakeoffSound(progress)) PlayRetailSound((RetailSfx)0x802);
                show.Sample(progress);
            }
        }

        private void ClearSpecialEffectPresentations(bool cancel = false)
        {
            if (cancel)
                for (int i = 0; i < _garudaPresentations.Count; i++) _garudaPresentations[i].Cancel();
            if (cancel)
                for (int i = 0; i < _flameRushes.Count; i++) _flameRushes[i].Cancel();
            _flameRushes.Clear();
            ClearCollarJackPresentations();
            _garudaPresentations.Clear();
            _abductionReservedCells.Clear();
            for (int i = 0; i < _killerPresentations.Count; i++)
                if (_killerPresentations[i]) _killerPresentations[i].EndKillerSpecial();
            _killerPresentations.Clear();
            for (int i = 0; i < _golemPresentations.Count; i++)
                if (_golemPresentations[i]) _golemPresentations[i].Finish();
            _golemPresentations.Clear();
            _specialPresentationDuration = 0f;
        }

        private void BeginKillerPresentation(GameObject actor, Vector2Int direction)
        {
            if (!actor) return;
            if (_planningEarly) { DeferKiller(actor, direction); return; }
            var view = actor.GetComponentInChildren<MonsterTurnSpriteView>();
            if (!view) return;
            float duration = view.BeginKillerSpecial(direction);
            if (duration <= 0f) return;
            _killerPresentations.Add(view);
            _specialPresentationDuration = Mathf.Max(_specialPresentationDuration, duration);
        }

        private void BeginGolemPresentation(GameObject actor, Vector2Int from, Vector2Int direction)
        {
            if (!actor) return;
            if (_planningEarly) { DeferGolem(actor, from, direction); return; }
            var source = actor.GetComponentInChildren<MonsterTurnSpriteView>();
            if (!source) return;
            var target = from;
            for (int i = 0; i < GolemPunchRange && HasTowerPassage(target, direction); i++)
            {
                target += direction;
                if (BellCellOccupied(target)) break;
            }
            // golem/create_randomized_offset_object.c entry0x3F,32 animation ticks.
            var show = GolemRocketPunchView.Create(transform, source,
                CellPosition(from) + Vector3.up * .3f, CellPosition(target) + Vector3.up * .3f, _gameCamera);
            if (!show) return;
            _golemPresentations.Add(show);
            _specialPresentationDuration = Mathf.Max(_specialPresentationDuration,
                GolemRocketPunchView.NativeAnimationTicks / 60f);
        }

        private bool QueueGarudaAbduction(ActorRecord carrier, ActorRecord passenger,
            Vector2Int from, Vector2Int passengerFrom)
        {
            var carrierView = ActorView(carrier);
            var passengerView = ActorView(passenger);
            if (!carrierView || !passengerView || carrier.Hp == 0 || passenger.Hp == 0) return false;
            var direction = passengerFrom - from;
            if (direction == Vector2Int.zero) return false;
            var cells = new List<Vector2Int>();
            var sameRoomCells = new List<Vector2Int>();
            // garuda/update_garuda_paired_move.c: choose a free paired landing with equal terrain heights,
            // prefer another room and put Garuda on the reverse-facing neighbouring tile.
            int sourceRoom = ActorRoomAt(passengerFrom);
            for (int y = 1; y < ActiveMapSize - 1; y++)
            for (int x = 1; x < ActiveMapSize - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                var birdCell = cell - direction;
                if (!GarudaLandingOpen(cell) || !GarudaLandingOpen(birdCell) ||
                    _abductionReservedCells.Contains(cell) || _abductionReservedCells.Contains(birdCell) ||
                    TowerTileHeight(cell) != TowerTileHeight(birdCell) ||
                    !HasTowerPassage(cell, -direction)) continue;
                if (sourceRoom >= 0 && ActorRoomAt(cell) == sourceRoom) sameRoomCells.Add(cell);
                else cells.Add(cell);
            }
            // The native code accepts the current room when the floor has fewer than two rooms.
            if (cells.Count == 0) cells = sameRoomCells;
            if (cells.Count == 0) return false;
            var destination = cells[RollSpawnRange(cells.Count)];
            var carrierDestination = destination - direction;
            var presentation = new GarudaAbductionPresentation(carrierView.transform, passengerView.transform,
                CellPosition(carrierDestination), CellPosition(destination));
            if (!SpendMonsterMp(carrier, 256)) return false;
            QueueMonsterSpriteAction(carrierView, direction, casting: true, silent: true);
            _abductionReservedCells.Add(destination); _abductionReservedCells.Add(carrierDestination);
            _garudaPresentations.Add(presentation);
            _specialPresentationDuration = Mathf.Max(_specialPresentationDuration, GarudaAbductionPresentation.Duration);
            // Commit only at the end, after surviving-actor checks. Cancellation restores both actors.
            _pendingSpeciesEffects.Add((carrier, () =>
            {
                if (passenger.Hp == 0 || !presentation.Alive) { presentation.Cancel(); return; }
                if (!GarudaLandingOpen(destination) || !GarudaLandingOpen(carrierDestination))
                { presentation.Cancel(); return; }
                PlaceActorAt(carrier, carrierDestination);
                PlaceActorAt(passenger, destination);
            }));
            return true;
        }

        private bool GarudaLandingOpen(Vector2Int cell) =>
            InsideMap(cell) && cell != _stairCell && !_walls.Contains(cell) && !_npcCells.Contains(cell) &&
            !BellCellOccupied(cell) && TrapAt(cell) is not { IsActive: true } && !IsSacredTile(cell);
    }
}
