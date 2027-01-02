using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string NicoWakeUpSeen = StoryPrefix + "nico.wake_up_seen";
        private const string NicoConfessionWakeUpSeen = StoryPrefix + "nico.confession_wake_up_seen";
        private static readonly TownRetailSelectionTable WakeUpSelection = TownRetailSelectionTable.CreateForScene3E5000();
        private readonly struct WakeUpVisitorDefinition
        {
            internal readonly string Id, English, Portuguese, PortraitPath;

            internal WakeUpVisitorDefinition(string id, string english, string portuguese, string portraitPath)
            {
                Id = id;
                English = english;
                Portuguese = portuguese;
                PortraitPath = portraitPath;
            }
        }

        // Entries 1-7 follow the order decoded from the retail home module.
        // WakeUpSelection retains its original priority/paired/cycling rules.
        private static readonly WakeUpVisitorDefinition[] WakeUpVisitors =
        {
            default,
            new WakeUpVisitorDefinition("nico", null, null, null),
            new WakeUpVisitorDefinition("selfi", null, null, null),
            new WakeUpVisitorDefinition("fur", null, null, null),
            new WakeUpVisitorDefinition("patty", null, null, null),
            new WakeUpVisitorDefinition("vivian", null, null, null),
            new WakeUpVisitorDefinition("mia", null, null, null),
            new WakeUpVisitorDefinition("cherrl", null, null, null)
        };

        private static readonly WakeUpVisitorDefinition WreathWakeUpVisitor = new("wreath", null, null, WreathPortrait);
        private static readonly WakeUpVisitorDefinition WeedyWakeUpVisitor = new("weedy", null, null, WeedyPortrait);
        private const string FamilyWakeCursorKey = StoryPrefix + "home.family_wake_cursor";

        // Mattress centers from the three captured bedroom meshes.
        private static readonly Vector2Int[] WakeUpBeds = { new(10, 12), new(10, 12), new(10, 14) };
        private const float MattressHeight = 0.5f;

        private bool _wakingInBed;
        private NPCController _wakeUpVisitor;
        private bool _wakeUpVisitorIsResident;
        private Vector3 _wakeUpResidentPosition;
        private Quaternion _wakeUpResidentRotation;
        private string _wakeUpReturnMessage;
        private Vector3 _wakeUpApproachStart;
        private bool _wakeUpVisitorLeaving;
        private bool _wakeUpVisitorArriving;
        // Talk waits for both visitors to reach the bedside.
        private bool _wakeUpKohUp;

        private void SetKohInBed(bool lying)
        {
            _wakingInBed = lying;
            // Keep the camera-facing art, but test its depth just above the mattress.
            // An upright depth plane lets the front edge of the bed cover the lower limbs.
            _player.GetComponent<Rendering.ActorSpriteDepth>()?.SetLyingSurface(lying ? MattressHeight + 0.02f : null);
            if (_kohSprite) _kohSprite.PresentSleep(lying, alreadyLying: lying);
        }

        private Vector3 HomeReturnPosition()
        {
            var mansion = BuiltKohHome();
            if (mansion != null) return ConstructionReturnPosition(mansion);
            foreach (var (door, interior) in _facadeInteriors)
            {
                if (!door || (interior != "KohHome" && Array.IndexOf(HomeScenes, interior) < 0)) continue;
                var outside = door.Threshold + Vector3.forward;
                return RetailTownActorPosition(outside, TownActorFootOffset);
            }
            if (UsingRetailTown) return _player.transform.position;
            return CellPosition(HomeDoorCell + Vector2Int.up);
        }

        private bool _towerReturnRevealing;
        private bool _towerReturnCover;

        private void CoverTowerReturn()
        {
            _towerReturnCover = true;
            _fadeToBlack = 1f;
            _mobileControls?.SetVisible(false);
        }

        private IEnumerator FadeInAfterTowerReturn(float seconds)
        {
            if (_towerReturnRevealing) yield break;
            _towerReturnRevealing = true;
            try
            {
                // Wait one frame so the bed pose and camera snap are rendered before the screen opens.
                yield return null;
                float start = _towerReturnCover ? 1f : _fadeToBlack;
                _fadeToBlack = start;
                _towerReturnCover = false;
                for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
                {
                    _fadeToBlack = Mathf.Lerp(start, 0f, elapsed / seconds);
                    yield return null;
                }
                _fadeToBlack = 0f;
            }
            finally { _towerReturnRevealing = false; }
        }

        private bool _wakeUpBeforeReveal; // still black: nobody walks or speaks yet

        private IEnumerator PlayWakeUp(bool survived, string returnMessage)
        {
            var bed = HomeLayoutCell(HouseIndex, WakeUpBeds[HouseIndex]);
            var exit = FindWakeUpCell(bed, MattressHeight);
            // If the bedroom is obstructed, still stage the bed pose first and
            // use the room's already validated arrival position after waking.
            bool hasExit = exit.x >= 0;
            if (!hasExit) exit = _playerCell;

            Vector3 bedPosition = CellPosition(bed);
            bedPosition.y = MattressHeight + TownActorFootOffset;
            var standingPosition = hasExit
                ? RetailTownActorPosition(CellPosition(exit), TownActorFootOffset) : _player.transform.position;

            _message = string.Empty;
            _player.transform.position = bedPosition;
            _playerCell = bed;
            _townFacing = hasExit ? new Vector2(exit.x - bed.x, exit.y - bed.y) : Vector2.up;
            if (_kohSprite) _kohSprite.SetFacing(_townFacing);
            SetKohInBed(true);
            StartFirstFloorPreload();
            UpdateCameraFollow(snap: true);
            // Place the morning visitor at the foot of the bed before Koh gets up (no walk in from the door).
            _wakeUpKohUp = false;
            var visitorCell = hasExit ? FindWakeUpCell(exit, MattressHeight) : exit;
            _wakeUpBeforeReveal = true;
            bool visiting = hasExit && visitorCell.x >= 0 && TryStartWakeUpVisit(visitorCell, survived, returnMessage);
            // The visitor was created after the room's own wait: give that art a moment too.
            double artDeadline = Time.realtimeSinceStartupAsDouble + ResidentRevealGraceSeconds;
            while (ResidentArtPending() && Time.realtimeSinceStartupAsDouble < artDeadline) yield return null;
            _wakeUpBeforeReveal = false;
            // The Tower return keeps the screen black until here: reveal Koh already lying in bed.
            StartCoroutine(FadeInAfterTowerReturn(0.6f));
            yield return new WaitForSecondsRealtime(0.85f);
            if (visiting && _nicoPowHoldKoh)
            {
                // Nico's morning call: Koh only gets up after the punch.
                for (float waited = 0f; !_nicoPunchLanded && _wakeUpVisitor && waited < 60f; waited += Time.unscaledDeltaTime)
                    yield return null;
            }
            _nicoPowHoldKoh = false;

            yield return GetUpFromBed(bedPosition, standingPosition);
            _playerCell = exit;
            _wakeUpKohUp = true;
            if (visiting) yield break;
            _message = returnMessage;
        }

        private IEnumerator GetUpFromBed(Vector3 bedPosition, Vector3 standingPosition)
        {
            SetKohInBed(false);
            const float duration = 0.35f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Clamp01(elapsed / duration);
                float horiz = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, progress) : progress;
                _player.transform.position = Vector3.Lerp(bedPosition, standingPosition, horiz) +
                    Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.18f);
                yield return null;
            }
            _player.transform.position = standingPosition;
            _kohSprite?.TriggerLandingSquash();
        }

        private Vector2Int FindWakeUpCell(Vector2Int near, float maxGroundHeight)
        {
            for (int distance = 1; distance <= 4; distance++)
                for (int z = -distance; z <= distance; z++)
                    for (int x = -distance; x <= distance; x++)
                    {
                        if (Mathf.Abs(x) + Mathf.Abs(z) != distance) continue;
                        var candidate = near + new Vector2Int(x, z);
                        var position = CellPosition(candidate);
                        if (candidate == _playerCell || !IsInHomeBedroom(HouseIndex, candidate) ||
                            TownTerrainHeight(position) >= maxGroundHeight || !TownPositionOpen(position)) continue;
                        return candidate;
                    }
            return new Vector2Int(-1, -1);
        }

        private bool TryStartWakeUpVisit(Vector2Int cell, bool survived, string returnMessage)
        {
            _wakeUpVisitorLeaving = false;
            BeginHomeGirlfriendsMorning();
            var reputation = TownReputation.Read();
            bool nicoThanks = StoryStage("nico") == NicoSecondDonation && !TownSaveVariables.GetBool(NicoWakeUpSeen) &&
                !reputation.IsFlagSet(TownReputation.NicoWakeUpFlag);
            bool nicoConfession = StoryStage("nico") == NicoConfessionWake && StoryNewDay("nico") &&
                !TownSaveVariables.GetBool(NicoConfessionWakeUpSeen) && !reputation.IsFlagSet(NicoCheroMorningFlag);
            byte entry = 0;
            var visitor = WreathWakeUpVisitor;
            string english = visitor.English;
            string portuguese = visitor.Portuguese;
            string portraitPath = visitor.PortraitPath;
            if (nicoThanks || nicoConfession) visitor = WakeUpVisitors[1];
            else
            {
                var selection = new TownRetailStorySelectionState
                {
                    EntryIndex = (byte)TownSaveVariables.GetInt(TownReputation.WakeCursorKey, byte.MaxValue)
                };
                entry = TownRetailStoryEventSelector.SelectCompletedEntry(reputation, selection, WakeUpSelection);
                if (entry != 0) TownSaveVariables.SetInt(TownReputation.WakeCursorKey, selection.EntryIndex);
                if (entry != 0 && (survived || WakeUpVisitors[entry].Id != "vivian"))
                {
                    visitor = WakeUpVisitors[entry];
                    english = visitor.English;
                    portuguese = visitor.Portuguese;
                    portraitPath = visitor.PortraitPath;
                }
                else entry = 0;
            }

            // Family mornings fill the no-guest slot; keep the seven romance routes' selection intact.
            bool familyVisit = entry == 0 && !nicoThanks && !nicoConfession;
            int familyCursor = TownSaveVariables.GetInt(FamilyWakeCursorKey);
            bool motherStoryMorning = reputation.IsFlagSet(WreathBeldoVisionSeenFlag) || TownSaveVariables.GetBool(BeldoClearedKey);
            if (familyVisit && !motherStoryMorning && (familyCursor & 1) != 0) visitor = WeedyWakeUpVisitor;
            // Before her route is complete, Nico also comes to wake Koh up with a blow (TOWN.BIN 0x41965C).
            _nicoPowWake = survived && familyVisit && !motherStoryMorning && StoryStage("nico") < StoryComplete && RollNicoMorningCall();
            if (_nicoPowWake) visitor = WakeUpVisitors[1];
            // Koh stays in bed until Nico's blow lands (see PlayWakeUp / NicoMorningPow).
            _nicoPowHoldKoh = _nicoPowWake;
            _nicoPunchLanded = false;
            var npc = _townPeople.Find(candidate => candidate && candidate.npcId == visitor.Id);
            _wakeUpVisitorIsResident = npc;
            if (!npc)
            {
                var prefab = FindStoryResidentPrefab(visitor.Id);
                if (!prefab && _interior.residentPrefabs != null)
                    prefab = Array.Find(_interior.residentPrefabs, candidate =>
                        candidate && candidate.TryGetComponent<NPCController>(out var resident) && resident.npcId == visitor.Id);
                if (!prefab) return false;
                npc = Spawn(prefab, cell, "Wake-up visitor").GetComponent<NPCController>();
            }
            _wakeUpVisitor = npc;
            if (familyVisit) TownSaveVariables.SetInt(FamilyWakeCursorKey, familyCursor == int.MaxValue ? 0 : familyCursor + 1);
            _wakeUpResidentPosition = npc.transform.position;
            _wakeUpResidentRotation = npc.transform.rotation;
            _wakeUpReturnMessage = returnMessage;
            Vector3 destination = RetailTownActorPosition(CellPosition(cell), 0f);
            _townFacing = new Vector2(cell.x - _playerCell.x, cell.y - _playerCell.y);
            if (_kohSprite) _kohSprite.SetFacing(_townFacing);
            // Use the bedroom passage rather than materializing next to Koh.
            var doorway = CellPosition(HomeLayoutCell(HouseIndex, BedroomDoors[HouseIndex]));
            doorway = RetailTownActorPosition(doorway, 0f);
            _wakeUpApproachStart = doorway;
            npc.transform.position = destination;
            Vector3 towardBed = _player.transform.position - destination;
            towardBed.y = 0f;
            if (towardBed.sqrMagnitude > 0.0001f) npc.transform.rotation = Quaternion.LookRotation(towardBed);
            npc.GetComponent<ActorLocomotionView>()?.Present(towardBed, 0f, false);

            if (nicoThanks)
            {
                TownSaveVariables.SetBool(NicoWakeUpSeen, true);
                reputation.ApplyOneTimeFlagOperation(TownReputation.NicoWakeUpFlag);
            }
            else if (nicoConfession)
            {
                TownSaveVariables.SetBool(NicoConfessionWakeUpSeen, true);
                reputation.ApplyOneTimeFlagOperation(NicoCheroMorningFlag);
                AdvanceTownStory("nico", NicoHouseGuard);
            }
            TownSaveVariables.SetInt(TownReputation.WakeEntryKey, entry);
            TownSaveVariables.Save();
            _wakeUpVisitorArriving = true;
            bool beldoCleared = TownSaveVariables.GetBool(BeldoClearedKey);
            bool specialNico = nicoThanks || nicoConfession ||
                (!beldoCleared && (TownSaveVariables.GetInt(TownReputation.HighestFloorKey) >= 39 ||
                    (TownRetailScriptFlags.CreatePersistent().IsFlagSet(NicoAfterBeldoVisionFlag) &&
                     !TownSaveVariables.GetBool(NicoTowerReportSeenKey))));
            if (ShouldAccompanyWakeUp(npc.npcId, survived, _nicoPowWake, specialNico, beldoCleared))
                PrepareWeedyWakeUpCompanion(npc);
            else ResetWeedyWakeUpCompanion();
            if (_weedyWakeUpCompanion) npc.transform.position = doorway;
            StartCoroutine(PlayWakeUpVisitorArrival(npc, destination, english, portuguese, portraitPath, survived,
                nicoThanks, nicoConfession));
            return true;
        }

        private IEnumerator PlayWakeUpVisitorArrival(NPCController npc, Vector3 destination, string english,
            string portuguese, string portraitPath, bool survived, bool nicoThanks, bool nicoConfession)
        {
            if (!npc) { _wakeUpVisitorArriving = false; yield break; }
            var room = _interior;
            while (_wakeUpBeforeReveal && npc && room == _interior) yield return null;
            yield return WalkWakeUpVisitorsTogether(npc, destination);
            if (!npc || room != _interior) yield break;
            while (!_wakeUpKohUp && !_nicoPowHoldKoh && npc && room == _interior) yield return null;
            if (room != _interior) yield break;
            _wakeUpVisitorArriving = false;
            if (!npc) yield break;
            _townFacing = new Vector2(npc.transform.position.x - _player.transform.position.x,
                npc.transform.position.z - _player.transform.position.z);
            if (_kohSprite && _townFacing.sqrMagnitude > 0.0001f) _kohSprite.SetFacing(_townFacing);
            Vector3 facing = _player.transform.position - npc.transform.position;
            facing.y = 0f;
            npc.GetComponent<ActorLocomotionView>()?.Present(facing, 0f, false);
            if (facing.sqrMagnitude > 0.0001f) npc.transform.rotation = Quaternion.LookRotation(facing);
            if (npc.npcId == "nico" && _nicoPowWake)
                NicoPowWakeUp(npc);
            else if (npc.npcId == "nico")
                NicoWakeUpStory(npc, survived, nicoThanks, nicoConfession);
            else if (npc.npcId == "selfi")
                SelfiWakeUpStory(npc, survived);
            else if (npc.npcId == "patty")
                PattyWakeUpStory(npc);
            else if (npc.npcId == "mia")
                MiaWakeUpStory(npc, survived);
            else if (npc.npcId == "vivian")
                VivianWakeUpStory(npc);
            else if (npc.npcId == "fur")
                FurWakeUpStory(npc, survived);
            else if (npc.npcId == "cherrl")
                CherrlWakeUpStory(npc);
            else if (npc.npcId == "wreath")
                WreathWakeUpStory(npc, survived);
            else if (npc.npcId == "weedy")
                WeedyWakeUpStory(npc);
            else StoryTalk(npc, english, portuguese, portraitPath);
        }

        private IEnumerator WalkWakeUpVisitor(NPCController npc, Vector3 target)
        {
            if (!npc) yield break;
            int version = _weedyWakeUpVersion;
            var room = _interior;
            var start = Vector2Int.RoundToInt(new Vector2(npc.transform.position.x, npc.transform.position.z));
            var goal = Vector2Int.RoundToInt(new Vector2(target.x, target.z));
            var queue = new Queue<Vector2Int>();
            var previous = new Dictionary<Vector2Int, Vector2Int>();
            queue.Enqueue(start);
            previous[start] = start;
            var steps = new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            while (queue.Count > 0 && previous.Count < 4096 && !previous.ContainsKey(goal))
            {
                var cell = queue.Dequeue();
                foreach (var step in steps)
                {
                    var next = cell + step;
                    if (previous.ContainsKey(next)) continue;
                    var point = CellPosition(next);
                    // Paired visitors share a narrow doorway; their paths may follow
                    // one another without treating the other visitor as permanent furniture.
                    Transform partner = npc == _weedyWakeUpCompanion
                        ? (_wakeUpVisitor ? _wakeUpVisitor.transform : null)
                        : (_weedyWakeUpCompanion ? _weedyWakeUpCompanion.transform : null);
                    if (!TownPositionOpenCore(point, TownTerrainHeight(point), npc.transform, TownActorRadius, partner)) continue;
                    previous[next] = cell;
                    queue.Enqueue(next);
                }
            }
            // Never substitute a straight line through the furniture if a route is blocked.
            if (!previous.ContainsKey(goal)) yield break;
            var route = new List<Vector3> { target };
            for (var cell = goal; cell != start; cell = previous[cell])
                route.Add(RetailTownActorPosition(CellPosition(cell), 0f));
            route.Reverse();
            float cycle = 0f;
            var locomotion = npc.GetComponent<ActorLocomotionView>();
            foreach (var point in route)
            {
                while (npc && version == _weedyWakeUpVersion && room == _interior && Vector3.Distance(npc.transform.position, point) > 0.01f)
                {
                    var direction = point - npc.transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.0001f) npc.transform.rotation = Quaternion.LookRotation(direction);
                    cycle += Time.unscaledDeltaTime * 15.75f;
                    locomotion?.Present(direction, cycle, true);
                    npc.transform.position = Vector3.MoveTowards(npc.transform.position, point, 5.0625f * Time.unscaledDeltaTime);
                    yield return null;
                }
                if (!npc || version != _weedyWakeUpVersion || room != _interior) yield break;
            }
            locomotion?.Present(npc.transform.forward, 0f, false);
        }

        private void FinishWakeUpVisit()
        {
            if (!_wakeUpVisitor || _wakeUpVisitorArriving || _wakeUpVisitorLeaving || _weedyWakeUpTransition || _nicoMorningPowPlaying) return;
            StartCoroutine(PlayWakeUpVisitorDeparture(_wakeUpVisitor));
        }

        private IEnumerator PlayWakeUpVisitorDeparture(NPCController npc)
        {
            _wakeUpVisitorLeaving = true;
            if (_weedyWakeUpAtBedside) yield return ReturnWeedyWakeUpCompanion();
            yield return WalkWakeUpVisitor(npc, _wakeUpApproachStart);
            if (_wakeUpVisitor != npc) yield break;
            if (_wakeUpVisitorIsResident)
                yield return WalkWakeUpVisitor(npc, _wakeUpResidentPosition);
            if (_wakeUpVisitor != npc) yield break;
            if (!_wakeUpVisitor)
            {
                _wakeUpVisitorLeaving = false;
                yield break;
            }
            if (_wakeUpVisitorIsResident)
            {
                _wakeUpVisitor.transform.rotation = _wakeUpResidentRotation;
                _wakeUpVisitor.GetComponent<ActorLocomotionView>()?.Present(
                    _wakeUpResidentRotation * Vector3.forward, 0f, false);
            }
            else
            {
                _wakeUpVisitor.gameObject.SetActive(false);
                RemoveGenerated(_wakeUpVisitor.gameObject);
            }
            _wakeUpVisitor = null;
            ResetWeedyWakeUpCompanion();
            _message = _wakeUpReturnMessage ?? string.Empty;
            _wakeUpReturnMessage = null;
            _wakeUpVisitorLeaving = false;
        }
    }
}
