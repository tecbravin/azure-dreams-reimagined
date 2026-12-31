using System.Collections;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Guy's ghost, the boss of the second tower's 100th floor (owner's rules, not in the original).
    /// 700 HP and 500 MP do not fit the one-byte record: the HP lives in CreatureState.Health and the MP is 250 with
    /// every cost halved (ConservedMpCost). He counts as fire, water and wind at once, takes double damage from the
    /// Seraphim and brainwashes familiars. An eight-turn cycle: on the seventh he teleports four tiles back; on the eighth he
    /// strikes along the line to Koh (70 fixed damage) or eats a fruit (40 HP).
    /// Defeated, he kneels before Koh, says goodbye and fades away.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int GuyRetreatEvery = 7, GuyRetreatTiles = 4, GuyFruitHealing = 40, GuyLineDamage = 70;
        private const int GuyBrainwashOdds = 4, GuyBrainwashRange = 6;
        private const int TripleGenus = Element.Fire | Element.Water | Element.Wind;

        private int _guyTurns;
        private int _guyActionToken;
        private bool _guyFollowsUp;
        private bool _guyKneeling;
        private GameObject _guyGhost; // defeated: waits for the end of the turn to say goodbye
        private Vector2Int _guyGhostCell;

        private static bool IsGuy(ActorRecord actor) => actor != null && actor.Species == (byte)MonsterSpecies.GUY;

        /// <summary>Full HP of a monster; a boss may have more than its one-byte record can hold.</summary>
        // Bosses whose HP passes a byte keep their real maximum here (SpawnBossAt).
        private readonly System.Collections.Generic.Dictionary<ActorRecord, int> _bossMaxHealth = new();
        private static readonly System.Collections.Generic.Dictionary<ActorRecord, int> BossMpDivisor = new();

        private int MonsterMaxHealth(ActorRecord actor) =>
            actor != null && _bossMaxHealth.TryGetValue(actor, out int max) ? max : actor?.MaxHp ?? 0;

        /// <summary>A three-genus caster uses each spell's own element instead of its three at once.</summary>
        private int CastElement(ActorRecord caster, int spell)
        {
            bool drawn = Seed[SeedOption.EnemyElements] >= 2 && spell is > 0 and <= 45 && CreatureIndexOf(caster) >= 0;
            if (!IsGuy(caster) && !drawn || spell <= 0) return UnitElement(caster);
            return SpellVariant(spell) switch { 0 => Element.Fire, 1 => Element.Water, _ => Element.Wind };
        }

        private void PrepareGuyBoss(GameObject view)
        {
            ClearSoulStrike();
            _guyTurns = 0;
            _guyFollowsUp = false;
            _guyKneeling = false;
            if (!view.TryGetComponent<RetailTownResidentSpriteView>(out var resident)) return;
            resident.SetSpectralPalette(true);
            StreamedArtWait.End(resident); // an invisible boss would be worse than the original sprite
            // Ready for the farewell. Leased to him: freed with the floor, not pinned until the next one.
            AssetMode.LoadForOwner<Texture2D>("Town/Residents/Retail/gy_kneel", resident);
            if (AssetMode.IsReimagined) AssetMode.LoadForOwner<Texture2D>("Tower/GuyAttack", resident);
        }

        private void UpdateGuyKneelPose()
        {
            if (_floorBoss?.Species != MonsterSpecies.GUY || _guyGhost) return;
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Boss && IsGuy(_creatures[i].Actor) && _creatures[i].Health > 0)
                {
                    UpdateGuyKneelPose(_creatures[i]);
                    return;
                }
        }

        private void UpdateGuyKneelPose(CreatureState guy)
        {
            if (!guy.Boss || !IsGuy(guy.Actor) || !guy.View || _guyGhost) return;
            bool outOfMp = guy.Actor.CurrentMp <= 0 || guy.Actor.MpRaw <= 0;
            if (outOfMp == _guyKneeling) return;
            var resident = guy.View.GetComponent<RetailTownResidentSpriteView>();
            if (!resident) return;
            string bank = outOfMp ? GuyKneelBank : "gy";
            if (!RetailResidentBanks.ApplyBank(guy.View, bank)) return;
            _guyKneeling = outOfMp;
            resident.SetSpectralPalette(true);
            StreamedArtWait.End(resident);
            _guyActionToken++;
            resident.ResumeLocomotion();
        }

        // ----- turns ---------------------------------------------------------------------------

        private bool TryGuyTurn(CreatureState creature, bool aware, Vector2Int kohCell)
        {
            if (!creature.Boss || !IsGuy(creature.Actor)) return false;
            UpdateGuyKneelPose(creature);
            if (_soulStrikeFacing != Vector2Int.zero)
            {
                if (_completedTowerTurns != _soulStrikeTurn)
                {
                    _guyTurns++;
                    ReleaseSoulStrike(creature);
                }
                return true;
            }
            if (!aware) return false;
            var actor = creature.Actor;
            var from = creature.Cell;
            if (_guyFollowsUp)
            {
                _guyFollowsUp = false;
                _guyTurns = 0;
                bool hurt = creature.Health < MonsterMaxHealth(actor);
                if (GuyLineReaches(from, kohCell) && (!hurt || RollActorRange(2) == 0))
                {
                    GuyLineStrike(creature, kohCell);
                    return true;
                }
                if (!hurt) return false;
                EatGuyFruit(actor);
                return true;
            }
            if (++_guyTurns >= GuyRetreatEvery && FindGuyRetreat(actor, from, kohCell) is { } retreat)
            {
                _guyFollowsUp = true;
                _pendingSpeciesEffects.Add((actor, () => GuyTeleports(actor, retreat)));
                return true;
            }
            return TryChargeSoulStrike(creature) || TryGuyBrainwash(creature) || TryGuySpell(creature);
        }

        private bool GuyLineReaches(Vector2Int from, Vector2Int kohCell)
        {
            if (from == kohCell || !IsAligned(from, kohCell) || IsSacredTile(kohCell)) return false;
            var step = new Vector2Int(System.Math.Sign(kohCell.x - from.x), System.Math.Sign(kohCell.y - from.y));
            for (var cell = from; cell != kohCell; cell += step)
            {
                if (!HasTowerPassage(cell, step)) return false;
                // He dashes up to Koh: nobody may stand in the way.
                if (cell != from && !GuyDashCellFree(cell, from)) return false;
            }
            return true;
        }

        private bool GuyDashCellFree(Vector2Int cell, Vector2Int guyCell)
        {
            if (!InsideMap(cell) || cell == _playerCell || _walls.Contains(cell)) return false;
            if (_towerFloorLayout != null && !_towerFloorLayout.IsWalkable(cell.x, cell.y)) return false;
            if (_familiar && _familiarHealth > 0 && cell == _familiarCell) return false;
            if (_blueCollarAlly != null && _blueCollarAlly.View && _blueCollarAlly.Actor.Hp > 0 && cell == _blueCollarAlly.Cell) return false;
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Health > 0 && _creatures[i].Cell == cell && _creatures[i].Cell != guyCell) return false;
            for (int i = 0; i < _thrownEggs.Count; i++)
                if (_thrownEggs[i].View && _thrownEggs[i].Turns > 0 && _thrownEggs[i].Actor.Hp > 0 && _thrownEggs[i].Cell == cell) return false;
            return true;
        }

        private void GuyLineStrike(CreatureState guy, Vector2Int kohCell)
        {
            var step = new Vector2Int(System.Math.Sign(kohCell.x - guy.Cell.x), System.Math.Sign(kohCell.y - guy.Cell.y));
            // Owner (2026-12-18): a dash along the line that stops right in front of Koh, then the fixed 70-damage blow.
            var dashTo = kohCell - step;
            QueueMonsterSpriteAction(guy.View, step, sound: RetailSfx.CycloneDash);
            if (dashTo != guy.Cell)
            {
                var actor = guy.Actor;
                _pendingSpeciesEffects.Add((actor, () => GuyDash(actor, dashTo)));
            }
            AddSpeciesMessage(T("Guy dashes at Koh!", "Guy avança contra Koh!"));
            if (BlocksDamage(_playerActor)) return;
            _pendingPlayerDamage += GuyLineDamage;
            RecordTowerHit(guy.Actor, _playerActor, GuyLineDamage);
        }

        private void GuyDash(ActorRecord guy, Vector2Int to)
        {
            int index = CreatureIndexOf(guy);
            if (index < 0) return;
            var view = _creatures[index].View;
            var startCell = _creatures[index].Cell;
            var dashStep = new Vector2Int(System.Math.Sign(to.x - startCell.x), System.Math.Sign(to.y - startCell.y));
            var from = view ? view.transform.position : CellPosition(to);
            for (var cell = startCell; cell != to; cell += dashStep)
                SpawnFx(_fxMagic, CellPosition(cell));
            PlaceActorAt(guy, to);
            PresentGuyAction(view, dashStep, casting: false);
            if (view && isActiveAndEnabled) StartCoroutine(SlideGuyDash(view, from, view.transform.position));
        }

        private System.Collections.IEnumerator SlideGuyDash(GameObject view, Vector3 from, Vector3 to)
        {
            const float duration = 0.18f;
            int ghostsSpawned = 0;
            for (float t = 0f; t < duration && view; t += Time.deltaTime)
            {
                float progress = Mathf.Clamp01(t / duration);
                float eased = AssetMode.IsReimagined ? 1f - (1f - progress) * (1f - progress) : progress;
                view.transform.position = Vector3.Lerp(from, to, eased);
                if (AssetMode.IsReimagined && ghostsSpawned < 3 && progress >= 0.15f + ghostsSpawned * 0.30f)
                {
                    DodgeAfterImage(view, Vector3.zero);
                    ghostsSpawned++;
                }
                yield return null;
            }
            if (view) view.transform.position = to;
        }

        private void EatGuyFruit(ActorRecord guy) => _pendingSpeciesEffects.Add((guy, () =>
        {
            if (CreatureIndexOf(guy) < 0) return;
            int before = _creatures[CreatureIndexOf(guy)].Health;
            AdjustItemHealth(guy, GuyFruitHealing);
            int healed = _creatures[CreatureIndexOf(guy)].Health - before;
            PlayRetailSound(RetailSfx.Eat, at: TowerActorPosition(guy));
            ShowItemRecovery(guy, healed, 0);
            AddSpeciesMessage(T($"Guy ate a fruit and recovered {healed} HP.", $"Guy comeu uma fruta e recuperou {healed} PV."));
        }));

        /// <summary>Four tiles straight back from Koh, or as far back as the floor allows; the two nearest diagonals next.</summary>
        private Vector2Int? FindGuyRetreat(ActorRecord guy, Vector2Int from, Vector2Int kohCell)
        {
            int back = RoundedHeading(kohCell, from).Heading;
            for (int tiles = GuyRetreatTiles; tiles > 0; tiles--)
                foreach (int turn in new[] { 0, 1, 7 })
                {
                    var cell = from + HeadingStep((back + turn) & 7) * tiles;
                    if (InsideMap(cell) && CanGarudaBossTeleportTo(cell, guy)) return cell;
                }
            return null;
        }

        private void GuyTeleports(ActorRecord guy, Vector2Int cell)
        {
            // Somebody may have stepped there since the plan was made.
            if (!TryActorCell(guy, out var from) || !CanGarudaBossTeleportTo(cell, guy)) return;
            SpawnFx(_fxMagic, CellPosition(from), TrapAnimationSpeed);
            PlaceActorAt(guy, cell);
            SpawnFx(_fxMagic, CellPosition(cell), TrapAnimationSpeed);
            PlayTrapSound("705", CellPosition(cell));
            AddSpeciesMessage(T("Guy vanishes and steps back!", "Guy desaparece e recua!"));
        }

        private bool TryGuyBrainwash(CreatureState guy)
        {
            if (RollActorRange(GuyBrainwashOdds) != 0) return false;
            if (_familiar && _familiarHealth > 0 && Open(_familiarActor, _familiarCell)) return Wash(_familiarActor, _familiarCell);
            var blue = _blueCollarAlly;
            return blue?.View && blue.Actor.Hp > 0 && Open(blue.Actor, blue.Cell) && Wash(blue.Actor, blue.Cell);

            bool Open(ActorRecord familiar, Vector2Int cell) => !Combat.HasStatus(familiar, StatusId.BRAINWASH) &&
                !IsSubmerged(familiar) && TileDistance(guy.Cell, cell) <= GuyBrainwashRange && FamiliarHasSight(guy.Cell, cell);
            bool Wash(ActorRecord familiar, Vector2Int cell) =>
                QueueBrainwash(guy.Actor, guy.View, HeadingStep(RoundedHeading(guy.Cell, cell).Heading), familiar);
        }

        private static readonly int[] GuyAttackTicks = { 6, 18, 8 };

        /// <summary>Physical strikes use the full Seraphim sword sheet in Redesigned mode (Tower/GuyAttack); spells raise the sword (column 0).</summary>
        private bool PresentGuyAction(GameObject view, Vector2Int direction, bool casting) =>
            PresentGuySwordPose(view, direction, casting, fixedColumn: casting ? 0 : -1, hold: false);

        private bool PresentGuySwordPose(GameObject view, Vector2Int direction, bool casting, int fixedColumn, bool hold = false)
        {
            if (!view || !view.TryGetComponent<RetailTownResidentSpriteView>(out var resident) ||
                !resident.UsesResidentPath("Town/Residents/Retail/gy")) return false;
            resident.Present(new Vector3(direction.x, 0f, direction.y), false);
            bool usingExternal = AssetMode.IsReimagined &&
                AssetMode.Load<Texture2D>("Tower/GuyAttack") is { } attackSheet &&
                resident.PlayExternalAttack(attackSheet, GuyAttackTicks, fixedColumn);
            bool started = usingExternal || resident.PlayClip(casting ? "action_04" : "attack");
            int token = ++_guyActionToken;
            if (started && (!usingExternal || !hold) && isActiveAndEnabled)
                StartCoroutine(EndGuyAction(resident, token));
            return true;
        }

        private IEnumerator EndGuyAction(RetailTownResidentSpriteView guy, int token)
        {
            yield return WaitSeconds(32f / 60f); // the clip's own length
            if (guy && token == _guyActionToken) guy.ResumeLocomotion();
        }

        // ----- farewell ------------------------------------------------------------------------

        private bool KeepGuyForFarewell(CreatureState creature)
        {
            if (!creature.Boss || !IsGuy(creature.Actor) || !creature.View) return false;
            ClearSoulStrike();
            _guyGhost = creature.View;
            _guyGhostCell = creature.Cell;
            DisableColliders(_guyGhost);
            return true;
        }

        private bool TryStartGuyFarewell()
        {
            if (!_guyGhost || _turnBusy || _area != Area.Tower || _health <= 0) return false;
            var ghost = _guyGhost;
            _guyGhost = null;
            StartBeldoScene(BeldoScene.Farewell, GuyFarewellScript(_beldoGeneration, ghost));
            return true;
        }

        private IEnumerator GuyFarewellScript(int scene, GameObject ghost)
        {
            PlayAreaMusic(PrologueFatherMusicCue);
            var toKoh = _playerCell - _guyGhostCell;
            var resident = ghost.GetComponent<RetailTownResidentSpriteView>();
            void FaceKoh() { if (resident) resident.Present(new Vector3(toKoh.x, 0f, toKoh.y), false); }
            if (resident) resident.ResumeLocomotion();
            FaceKoh();
            if (toKoh != Vector2Int.zero) TryTowerFace(new Vector2Int(System.Math.Sign(-toKoh.x), System.Math.Sign(-toKoh.y)));
            yield return new WaitForSecondsRealtime(.6f);
            if (scene != _beldoGeneration || !ghost) yield break;

            yield return SquashGuy(ghost, 1f, .84f, .12f);
            if (scene != _beldoGeneration || !ghost) yield break;
            if (RetailResidentBanks.ApplyBank(ghost, GuyKneelBank) && resident)
            {
                resident.SetSpectralPalette(true);
                StreamedArtWait.End(resident);
            }
            FaceKoh();
            yield return SquashGuy(ghost, 1.12f, 1f, .16f);
            yield return new WaitForSecondsRealtime(.4f);
            if (scene != _beldoGeneration || !ghost) yield break;

            string portrait = AssetMode.IsReimagined ? GuyKneelingPortrait : "Dialogue/Guy_variant2_frame0";
            yield return BeldoSay(scene, "Guy", portrait,
                "I knew you would become the greatest monster tamer.\nTake good care of your mother and your sister.\nI love you, son.",
                "Eu sabia que você se tornaria o melhor domador.\nCuide bem da sua mãe e da sua irmã.\nEu te amo, filho.");
            if (scene != _beldoGeneration) yield break;
            BeldoCloseWindow();
            SpawnFx(_fxMagic, CellPosition(_guyGhostCell));
            const float fade = 1.8f;
            for (float t = 0f; t < fade && resident; t += Time.unscaledDeltaTime)
            {
                resident.SetSpectralPalette(true, .62f * (1f - t / fade));
                yield return null;
            }
            if (scene != _beldoGeneration) yield break;
            if (ghost) RemoveGenerated(ghost);
            yield return new WaitForSecondsRealtime(.5f);
            if (scene != _beldoGeneration) yield break;
            BeldoEndScene();
            PlayAreaMusic(TowerMusicCue(_floor));
        }

        private static IEnumerator SquashGuy(GameObject ghost, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds && ghost; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / seconds);
                float y = Mathf.Lerp(from, to, AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, u) : u);
                float x = AssetMode.IsReimagined ? 1f / Mathf.Sqrt(Mathf.Max(0.25f, y)) : 1f;
                ghost.transform.localScale = new Vector3(x, y, 1f);
                yield return null;
            }
            if (ghost) ghost.transform.localScale = Vector3.one;
        }
    }
}
