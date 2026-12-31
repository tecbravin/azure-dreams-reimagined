using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private Texture2D _towerTrapTexture;
        private const sbyte PrisonTrapTurns = 16;
        private Sprite _towerTrapSprite;
        private readonly Dictionary<TowerTrapEffect, Sprite> _trapSprites = new();
        // Visual 'mola aberta' (go_up2) mostrado so no Reimagined depois que a armadilha de
        // Go Up e ativada - no Classic nao ha uma segunda imagem, entao ela fica null e o
        // marcador simplesmente mantem o sprite normal (igual ao comportamento de antes).
        private Sprite _goUpSprungSprite;
        private bool _goUpSprungChecked;
        private readonly Dictionary<Vector2Int, (int Original, int Until)> _trapTerrainChanges = new();
        private int _trapReversalUntil;
        private bool _trapGoUp;
        private bool _goUpTransition;
        private bool _trapGoDown;
        private bool _goDownTransition;

        // Vertical offset of Koh during the Go Up / Go Down trap motion. The camera target subtracts it,
        // so the camera stays on the floor while Koh shoots upward or drops through it.
        private float _trapKohLift;

        private System.Collections.IEnumerator AnimateKohTrapMotion(bool up)
        {
            var koh = _player;
            if (!koh) yield break;
            var origin = koh.transform.position;
            // Go Up: straight up, accelerating hard (about 75 units/s at the end). Go Down: Koh drops through the floor.
            float delay = up ? 0.12f : 0.05f, duration = up ? 0.55f : 0.75f;
            for (float wait = 0f; wait < delay && koh; wait += Time.unscaledDeltaTime) yield return null;
            for (float elapsed = 0f; elapsed < duration && koh; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed;
                _trapKohLift = up ? 70f * t * t : -22f * t * t;
                koh.transform.position = origin + Vector3.up * _trapKohLift;
                yield return null;
            }
        }

        private void RestoreKohAfterTrapMotion(Vector3 origin)
        {
            _trapKohLift = 0f;
            if (_player) _player.transform.position = origin;
        }

        private System.Collections.IEnumerator PlayGoUpTransition()
        {
            _goUpTransition = true;
            HideTowerTransitionControls();
            var kohOrigin = _player ? _player.transform.position : Vector3.zero;
            StartCoroutine(AnimateKohTrapMotion(true));
            try
            {
                yield return new WaitForSecondsRealtime(.32f / (TowerAnimationSpeed * .7f));
                const float fadeSeconds = 0.3f;
                for (float elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.unscaledDeltaTime * 0.7f)
                {
                    _fadeToBlack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeSeconds));
                    yield return null;
                }
                _fadeToBlack = 1f;
                UnloadPreviousFloorsAssets(_floor + 1);
                yield return new WaitForSecondsRealtime(2f);
                RestoreKohAfterTrapMotion(kohOrigin);
                CompleteElevatorAscent();
            }
            finally
            {
                _trapKohLift = 0f;
                _fadeToBlack = 0f;
                _goUpTransition = false;
                _trapAnimationSpeed = TowerAnimationSpeed;
            }
        }

        // Armadilha Go Down: mesma apresentacao (fade para preto) do Go Up, mas descendo um
        // andar em vez de subir - nao ha elevador/mola envolvido, e so o alcapao abrindo.
        private System.Collections.IEnumerator PlayGoDownTransition()
        {
            _goDownTransition = true;
            HideTowerTransitionControls();
            var kohOrigin = _player ? _player.transform.position : Vector3.zero;
            StartCoroutine(AnimateKohTrapMotion(false));
            try
            {
                const float fadeSeconds = 0.3f;
                for (float elapsed = 0f; elapsed < fadeSeconds; elapsed += Time.unscaledDeltaTime * 0.7f)
                {
                    _fadeToBlack = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeSeconds));
                    yield return null;
                }
                _fadeToBlack = 1f;
                UnloadPreviousFloorsAssets(_floor - 1);
                yield return new WaitForSecondsRealtime(2f);
                RestoreKohAfterTrapMotion(kohOrigin);
                CompleteTrapDescent();
            }
            finally
            {
                _trapKohLift = 0f;
                _fadeToBlack = 0f;
                _goDownTransition = false;
                _trapAnimationSpeed = TowerAnimationSpeed;
            }
        }

        private void CompleteTrapDescent()
        {
            _towerRun.JumpToFloor(Mathf.Max(1, _floor - 1));
            _floor = _towerRun.Floor;
            BuildTowerFloor();
            _towerRun.CompleteFloorTransition();
            _message = T($"You fall through to {TowerFloorLabel(_floor)}.", $"Você cai para o {TowerFloorLabel(_floor)}.");
            AddBossFloorHint();
            AddKewneFloorHint();
        }
        private float _trapAnimationSpeed = TowerAnimationSpeed;
        // trap.c create_dual_grid_trap_effect / update_long_lived_trap_effect: Crack (id 15) and Upheaval (id 16)
        // move a 5x5 patch, each tile by a random 1..3 levels (0x20 each), hold it 16 turns, then restore it.
        private const int TerrainTrapTurns = 16, TerrainTrapRadius = 2;
        private int _terrainTrapUntil = -1;
        private const float TrapVisualScale = 0.8f;
        private const float TrapMarkerWidth = 1.10f * TrapVisualScale;
        private static readonly Vector2Int[] TrapCross =
        {
            Vector2Int.zero, Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        private Sprite TrapSprite(TowerTrapEffect effect)
        {
            if (_trapSprites.TryGetValue(effect, out var sprite)) return sprite;
            string resourceName = effect switch
            {
                TowerTrapEffect.GoUp => "Go_up_trap",
                TowerTrapEffect.GoDown => "Go_down_trap",
                TowerTrapEffect.Upheaval => "Upheaval",
                _ => $"{effect}_trap"
            };
            var texture = AssetMode.Load<Texture2D>($"Tower/Traps/{resourceName}");
            if (texture)
            {
                texture.filterMode = FilterMode.Point;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
                _trapSprites.Add(effect, sprite);
                return sprite;
            }
            if (!_towerTrapSprite && _towerTrapTexture)
                _towerTrapSprite = Sprite.Create(_towerTrapTexture,
                    new Rect(0, 0, _towerTrapTexture.width, _towerTrapTexture.height), Vector2.one * 0.5f);
            return _towerTrapSprite;
        }

        private Sprite GoUpSprungSprite()
        {
            if (_goUpSprungChecked) return _goUpSprungSprite;
            _goUpSprungChecked = true;
            var texture = AssetMode.Load<Texture2D>("Tower/Traps/Go_up_trap_sprung");
            if (texture)
            {
                texture.filterMode = FilterMode.Point;
                _goUpSprungSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
            }
            return _goUpSprungSprite;
        }
        private readonly Dictionary<Vector2Int, TowerTrapState> _demoTraps = new();
        private Vector2Int? _trapRearmCell;
        private Vector2Int? _trapDisarmCell;

        private TowerTrapState TrapAt(Vector2Int cell) => _towerItemTraps != null
            ? _towerItemTraps.TrapAt(cell) : _demoTraps.TryGetValue(cell, out var trap) ? trap : null;

        private static bool EnteredTowerCell(Vector3 from, Vector2Int cell) =>
            Mathf.RoundToInt(from.x) != cell.x || Mathf.RoundToInt(from.z) != cell.y;

        private readonly Dictionary<Vector2Int, (SpriteRenderer sprite, float started)> _trapVisuals = new();

        private void CreateTrapMarker(Vector2Int cell)
        {
            var marker = new GameObject("Tower Trap");
            marker.transform.SetParent(transform, true);
            marker.transform.SetPositionAndRotation(new Vector3(cell.x, 0.025f + TowerGroundY(cell), cell.y),
                TrapMarkerRotation());
            var sprite = marker.AddComponent<SpriteRenderer>();
            sprite.sprite = TrapSprite(TrapAt(cell)?.Effect ?? TowerTrapEffect.Slam);
            if (sprite.sprite) marker.transform.localScale = Vector3.one * (TrapMarkerWidth / sprite.sprite.bounds.size.x);
            _generated.Add(marker);
            _trapMarkers.Add(cell, marker);
            _trapVisuals[cell] = (sprite, float.NegativeInfinity);
            RefreshTrapMarker(cell);
        }

        private Quaternion TrapMarkerRotation() =>
            // The artwork already contains perspective and raised mechanisms.
            // Tilting it slightly above the floor preserves that volume instead
            // of projecting it a second time as a flat floor decal.
            Quaternion.Euler(55f, _gameCamera ? _gameCamera.transform.eulerAngles.y : 0f, 0f);

        private static Color TrapTint(bool armed, bool rune, float phase, bool hd)
        {
            float pulse = rune ? Mathf.Sin(phase) : 0;
            if (!hd) return new Color(1, 1, 1, rune ? (armed ? 1f : .5f) * (.78f + .22f * pulse) : armed ? .5f : 1f);
            if (!armed) return new Color(.67f, .69f, .73f, .55f);
            return new Color(1, 1, 1, rune ? .91f + .09f * pulse : 1f);
        }

        private static Vector2 TrapMotion(float t, bool rearming, bool rune)
        {
            if (t < 0 || t >= 1) return Vector2.one;
            float wave = Mathf.Sin(Mathf.PI * t);
            if (rune) return Vector2.one * (1 + .18f * wave);
            float press = t < .24f ? Mathf.SmoothStep(0, 1, t / .24f)
                : Mathf.SmoothStep(1, 0, (t - .24f) / .76f);
            float rebound = .08f * wave * Mathf.Sin(3 * Mathf.PI * t);
            return rearming ? new Vector2(1 - .06f * wave, 1 + .24f * wave + rebound)
                : new Vector2(1 + .085f * press, 1 - .42f * press + rebound);
        }

        private void AnimateTrapMarkerEffects()
        {
            if (_trapVisuals.Count == 0) return;
            var rotation = TrapMarkerRotation();
            foreach (var pair in _trapVisuals)
            {
                var (sprite, started) = pair.Value;
                if (!sprite || !sprite.gameObject.activeSelf) continue;
                var trap = TrapAt(pair.Key);
                if (trap != null && trap.IsRevealed)
                    PresentTrapMarker(pair.Key, sprite, started, trap, rotation);
            }
        }

        private void PresentTrapMarker(Vector2Int cell, SpriteRenderer renderer, float started, TowerTrapState trap, Quaternion rotation)
        {
            bool hd = AssetMode.IsReimagined;
            bool rune = trap.Effect is TowerTrapEffect.Seal or TowerTrapEffect.Frog;
            float phase = Time.time * 2.2f + cell.x * .7f + cell.y * .9f;
            float t = hd ? (Time.time - started) / .32f : 1;
            var tint = TrapTint(trap.IsActive, rune, phase, hd);
            if (t >= 0 && t < 1)
            {
                float flash = Mathf.Sin(Mathf.PI * t);
                tint = Color.Lerp(tint, trap.IsActive ? new Color(.64f, 1, .88f) : new Color(1, .83f, .45f), flash);
                if (rune) rotation *= Quaternion.Euler(0, 0, 18 * flash);
            }
            renderer.color = tint;
            if (!renderer.sprite) return;
            var size = TrapMotion(t, trap.IsActive, rune);
            var bounds = renderer.sprite.bounds;
            float scale = TrapMarkerWidth / bounds.size.x;
            var tr = renderer.transform;
            tr.localScale = new Vector3(size.x * scale, size.y * scale, scale);
            float halfHeight = bounds.extents.y * size.y * scale;
            float y = TowerGroundY(cell) + .025f + halfHeight * Mathf.Abs((rotation * Vector3.up).y);
            if (rune && t < 1) y += .5f * TrapMarkerWidth * size.x * Mathf.Abs((rotation * Vector3.right).y);
            tr.SetPositionAndRotation(new Vector3(cell.x, y, cell.y), rotation);
        }

        private void RefreshTrapMarker(Vector2Int cell, bool animate = false)
        {
            if (!_trapVisuals.TryGetValue(cell, out var visual) || !visual.sprite) return;
            var trap = TrapAt(cell);
            bool visible = trap?.IsRevealed == true;
            var renderer = visual.sprite;
            renderer.gameObject.SetActive(visible);
            if (!visible) return;
            if (trap.IsActive) _sprungGoUpTraps.Remove(cell);
            bool sprung = trap.Effect == TowerTrapEffect.GoUp && !trap.IsActive && _sprungGoUpTraps.Contains(cell);
            var replacement = sprung ? GoUpSprungSprite() : null;
            renderer.sprite = replacement ? replacement : TrapSprite(trap.Effect);
            if (animate && AssetMode.IsReimagined)
            {
                visual.started = Time.time;
                _trapVisuals[cell] = visual;
            }
            PresentTrapMarker(cell, renderer, visual.started, trap, TrapMarkerRotation());
        }

        private void RevealTowerTraps(bool rearm = false)
        {
            foreach (var cell in _trapMarkers.Keys)
            {
                var trap = TrapAt(cell);
                if (trap == null) continue;
                bool wasActive = trap.IsActive;
                trap.Reveal();
                if (rearm)
                {
                    if (_towerItemTraps != null) _towerItemTraps.TryRearmTrap(cell);
                    else trap.Rearm();
                }
                RefreshTrapMarker(cell, !wasActive && trap.IsActive);
            }
        }

        private void DiscoverTrapWithAttack(Vector2Int cell)
        {
            var trap = TrapAt(cell);
            if (trap == null || !trap.RevealByAttack(out bool awardExperience)) return;
            RefreshTrapMarker(cell, animate: true);
            if (AssetMode.IsReimagined)
            {
                var pos = CellPosition(cell) + Vector3.up * 0.25f;
                if (ParticlesEnabled) SpawnFx(_fxDust, pos);
                if (isActiveAndEnabled) StartCoroutine(SpellLightFlash(pos, new Color(0.86f, 0.56f, 1f), 1.4f));
                PlayRetailSound(RetailSfx.SandSparkle, at: pos, gain: 0.35f);
            }
            if (!awardExperience)
            {
                _message = T("Koh reveals a trap.", "Koh revela uma armadilha.");
                return;
            }
            AddExperience(_playerActor, 2, ref _health);
            _towerRun?.SetHealth(_health);
            _message = T("Koh reveals a trap and gains 2 XP.", "Koh revela uma armadilha e ganha 2 XP.");
        }

        private void TriggerTrapFor(Vector2Int cell, ActorRecord actor, bool enemy = false)
        {
            if (IsSubmerged(actor) || BossIgnoresTrap(cell, actor)) return;
            bool deferMinimapReveal = enemy && !IsInKohsTrapRoom(cell, BellRoomAt(_playerCell));
            bool sprung = _towerItemTraps != null
                ? _towerItemTraps.TryTriggerTrap(cell, deferMinimapReveal)
                : TrapAt(cell)?.Spring(deferMinimapReveal) == true;
            if (!sprung) return;
            ClampPermanentAttributes(actor);
            var effect = TrapAt(cell).Effect;
            if (effect == TowerTrapEffect.GoUp) _sprungGoUpTraps.Add(cell);
            RefreshTrapMarker(cell, animate: true);
            bool audible = TrapSoundAudible(effect, actor, cell);
            if (audible) PlayTrapSound(TrapCue(effect), CellPosition(cell));
            switch (effect)
            {
                case TowerTrapEffect.Stench:
                    ParticleFxLibrary.Stench(CellPosition(cell));
                    if (ResistsDebuff(actor)) { GuardFeedback(actor, true); break; }
                    // Remake addition: Weaken uses current stats, cured by restoratives/return.
                    // Permanent and effective baselines remain intact; stats never fall below 1.
                    if (actor.CurrentAttack > 1) actor.CurrentAttack--;
                    if (actor.CurrentDefense > 1) actor.CurrentDefense--;
                    PresentDownEffect(actor, T("ATK/DEF -1", "ATQ/DEF -1"));
                    break;
                case TowerTrapEffect.Rust:
                    if (RustEquippedGear(actor))
                    {
                        if (audible) PlayTrapSound("615", CellPosition(cell));
                        if (AssetMode.IsReimagined && !IsSubmerged(actor) &&
                            TowerViewOf(actor) is { } rustView && rustView.activeInHierarchy)
                        {
                            var rustColor = new Color(0.95f, 0.48f, 0.16f);
                            AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(rustView, rustColor);
                            ShowCombatPopup(rustView, T("Rust!", "Ferrugem!"), rustColor, 0.9f);
                        }
                    }
                    break;
                case TowerTrapEffect.Prison:
                    if (_towerRun?.Rng == null || RollSpawnRange(Mathf.Max(1, AttackLuck(actor))) < 0x40)
                    {
                        Status(actor, StatusId.PARALYSIS, PrisonTrapTurns);
                        if (audible) StartCoroutine(PlayPrisonTrapSounds(CellPosition(cell)));
                    }
                    break;
                case TowerTrapEffect.Chaos: Status(actor, StatusId.CONFUSION, ChaosTurns); break;
                case TowerTrapEffect.Blind: Status(actor, StatusId.BLIND, BlindnessTurns); break;
                case TowerTrapEffect.Poison: Status(actor, StatusId.POISON, 8); break;
                case TowerTrapEffect.Frog: Status(actor, StatusId.FROG, 20); break;
                case TowerTrapEffect.Sleep: Status(actor, StatusId.SLEEP, 8); break;
                case TowerTrapEffect.Slow: Status(actor, StatusId.SPEED, -16); break;
                case TowerTrapEffect.Seal:
                    if (actor != _playerActor) Status(actor, StatusId.MAGIC_BIND, 20);
                    break;
                case TowerTrapEffect.GoUp:
                    StartCoroutine(PresentGoUpSpring(cell));
                    if (actor == _playerActor && CanAscendFromFloor &&
                        _towerRun?.CurrentState == TowerRunManager.State.InTower)
                    {
                        _trapGoUp = true;
                        _trapAnimationSpeed = TowerAnimationSpeed * 0.7f; // GoUp traps work 30% slower
                    }
                    else if (actor == _playerActor && InSecondTower && AtSecondTowerTop) ShowNoMoreFloors();
                    break;
                case TowerTrapEffect.GoDown:
                    // Sem restricao extra de andar: a armadilha ja nao e gerada nos andares
                    // 1, 2, 3 e 40 (TowerItemTrapManager.GeneratedTrapEffect), entao o andar
                    // de destino (_floor - 1) nunca fica abaixo de 3. JumpToFloor nao tem
                    // limite inferior, igual ao usado pelo elevador para subir.
                    if (actor == _playerActor && _towerRun?.CurrentState == TowerRunManager.State.InTower)
                        _trapGoDown = true;
                    break;
                case TowerTrapEffect.Reversal:
                    if (actor != _playerActor) break;
                    // Retail only rumbles when the view starts turning; a second trap while turned is silent.
                    if (_trapReversalUntil <= _completedTowerTurns) PlayTrapSound("818");
                    _trapReversalUntil = _completedTowerTurns + 21;
                    break;
                case TowerTrapEffect.Bump:
                    WakeUnitsOnFloor();
                    if (AssetMode.IsReimagined)
                    {
                        if (ParticlesEnabled) SpawnFx(_fxDust, CellPosition(cell) + Vector3.up * 0.2f);
                        if (audible) ShakeCamera(0.07f, 0.18f);
                    }
                    break;
                case TowerTrapEffect.Crack: ChangeTrapTerrain(cell, -TowerFloorManager.TerrainBlockHeight); break;
                case TowerTrapEffect.Upheaval: ChangeTrapTerrain(cell, TowerFloorManager.TerrainBlockHeight); break;
                case TowerTrapEffect.Warp: WarpTrapActor(cell, actor); break;
                case TowerTrapEffect.Bomb: ExplodeTrap(cell); break;
                case TowerTrapEffect.Slam:
                    StartCoroutine(PresentSlamTrap(cell,
                        DamageFromTrap(actor, 10, "a Slam trap", "uma armadilha de impacto")));
                    break;
            }
            if (effect == TowerTrapEffect.Stench)
            {
                string name = TowerCombatName(actor);
                _message = T($"{name} triggers a Stench trap. ATK and DEF decrease by 1 (minimum 1).",
                    $"{name} ativa uma armadilha de fedor. ATK e DEF diminuem em 1 (mínimo 1).");
            }
            else if (actor == _playerActor && effect != TowerTrapEffect.Rust)
            {
                var name = TrapDisplayName(effect);
                _message = T($"Koh steps on a trap ({name}).", $"Koh pisa em uma armadilha ({name}).");
            }
        }

        private string TrapDisplayName(TowerTrapEffect effect) => effect switch
        {
            TowerTrapEffect.Stench => T("Stench", "Fedor"),
            TowerTrapEffect.Blind => T("Blinder", "Cegueira"),
            TowerTrapEffect.Bomb => T("Bomb", "Bomba"),
            TowerTrapEffect.Bump => T("Bump", "Despertar"),
            TowerTrapEffect.Chaos => T("Chaos", "Caos"),
            TowerTrapEffect.Crack => T("Crack", "Fenda"),
            TowerTrapEffect.Frog => GameLanguage.Sense("Frog", "Sapo", "カエル"),
            TowerTrapEffect.GoUp => GameLanguage.Sense("Go up", "Subida", "上の階へ", it: "Salita", ru: "Подъём"),
            TowerTrapEffect.GoDown => T("Go down", "Descida"),
            TowerTrapEffect.Poison => GameLanguage.Sense("Poison", "Veneno", "毒"),
            TowerTrapEffect.Prison => T("Prison", "Prisão"),
            TowerTrapEffect.Reversal => T("Reversal", "Inversão"),
            TowerTrapEffect.Seal => T("Seal", "Selo"),
            TowerTrapEffect.Slam => T("Slam", "Impacto"),
            TowerTrapEffect.Sleep => T("Sleep", "Sono"),
            TowerTrapEffect.Slow => T("Slow", "Lentidão"),
            TowerTrapEffect.Upheaval => T("Upheaval", "Elevação"),
            TowerTrapEffect.Warp => T("Warp", "Teleporte"),
            _ => T("Rust", "Ferrugem")
        };

        // 0x50D as the weight appears, 0x701 while it falls, the 0x601 damage hit when it lands.
        private System.Collections.IEnumerator PresentSlamTrap(Vector2Int cell, bool hurts)
        {
            var end = CellPosition(cell);
            var rock = CreatePrimitive(PrimitiveType.Sphere, "Slam trap weight",
                end + Vector3.up * 2f, Vector3.one * 0.4f, _wallMaterial, false);
            bool hdWeight = AssetMode.IsReimagined;
            if (hdWeight)
            {
                rock.transform.localScale = new Vector3(.72f, .64f, .68f);
                rock.AddComponent<TowerObstacleArtView>().Initialize(false);
            }
            PlayTrapSound("50D", end);
            const float fallSeconds = TrapLandingTick * RetailTrapTick;
            bool whistled = false;
            float elapsed = 0f;
            while (rock && elapsed < fallSeconds)
            {
                yield return null;
                elapsed += Time.deltaTime;
                if (!whistled && elapsed >= TrapWhistleTick * RetailTrapTick)
                {
                    whistled = true;
                    PlayTrapSound("701", end);
                }
                float fall = Mathf.Clamp01(elapsed / fallSeconds);
                if (rock)
                {
                    rock.transform.position = end + Vector3.up * Mathf.Lerp(2f, hdWeight ? .31f : 0f, fall * fall);
                    if (hdWeight) rock.transform.rotation = Quaternion.Euler(26f * (1f - fall), 55f * fall, 0f);
                }
            }
            if (!rock) yield break;
            if (hurts) PlayTrapSound("601", end);
            if (hdWeight) ShakeCamera(0.06f, 0.16f);
            SpawnFx(_fxDust, end, TrapAnimationSpeed);
            if (hdWeight && ParticlesEnabled)
                AddDetail(end + Vector3.up * .24f, Detail.Stone, new Color(.79f, .62f, .44f), .4f);
            RemoveGenerated(rock);
        }

        private bool DamageFromTrap(ActorRecord actor, int power, string source, string sourcePt)
        {
            if (actor.Hp == 0 || (actor == _playerActor && _testInvulnerable)) return false;
            int damage = Mathf.Min(actor.Hp, ChaosBarrier(SpellOrImpactDamage(actor, power, actor.Level), actor));
            if (damage <= 0) return false;
            int remaining = actor.Hp - damage;
            AdjustItemHealth(actor, -damage);
            actor.Hp = StatByte(remaining);
            if (actor == _playerActor) _towerRun?.SetHealth(_health);
            RecordTowerHazard(actor, damage, source, sourcePt);
            return true;
        }

        // trap.c create_five_part_target_effect + advance_trap_effect_and_process_collisions: the centre hits with
        // power 12; four parts (directions 0/2/4/6) then advance one tile per tick for 8 ticks, hitting with power 6
        // and clearing the floor object (trap) and ground item on every tile they reach. Walls do not stop them.
        // Both use Koh's level (dungeon_actor_ring_anchor->level).
        private const int BombArmLength = 8, BombCentrePower = 12, BombArmPower = 6;

        private static IEnumerable<(Vector2Int Cell, bool Centre)> BombTrapCells(Vector2Int center)
        {
            yield return (center, true);
            foreach (var direction in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
                for (int step = 1; step <= BombArmLength; step++)
                    yield return (center + direction * step, false);
        }

        private void ExplodeTrap(Vector2Int center)
        {
            StartCoroutine(PresentBlastTrap(center));
            bool hit = false;
            int level = _playerActor?.Level ?? 1;
            foreach (var (cell, centre) in BombTrapCells(center))
            {
                if (!InsideMap(cell)) continue;
                int power = centre ? BombCentrePower : BombArmPower;
                if (!centre) DestroyBombedObjects(cell);
                if (cell == _playerCell) hit |= DamageFromBomb(_playerActor, power, level);
                if (_familiar && cell == _familiarCell) hit |= DamageFromBomb(_familiarActor, power, level);
                if (_blueCollarAlly?.View && _blueCollarAlly.Cell == cell) hit |= DamageFromBomb(_blueCollarAlly.Actor, power, level);
                int enemy = CreatureAt(cell);
                if (enemy >= 0) hit |= DamageFromBomb(_creatures[enemy].Actor, power, level);
                foreach (var ally in _thrownEggs)
                    if (ally.View && ally.Cell == cell) hit |= DamageFromBomb(ally.Actor, power, level);
            }
            if (hit) PlayTrapSound("601", CellPosition(center)); // the retail damage routine's hit, together with the blast
        }

        private void DestroyBombedObjects(Vector2Int cell)
        {
            _towerItemTraps?.TakeItem(cell);
            ConsumeFloorMarker(_itemMarkers, cell);
            if (_hasLoot && _lootCell == cell)
            {
                _hasLoot = false;
                if (_salvageMarker) RemoveGenerated(_salvageMarker);
                _salvageMarker = null;
            }
            if (_towerItemTraps?.TrapAt(cell) != null || _demoTraps.ContainsKey(cell))
            {
                _towerItemTraps?.RemoveTrapAt(cell);
                _demoTraps.Remove(cell);
                _sprungGoUpTraps.Remove(cell);
                _trapVisuals.Remove(cell);
            if (_trapMarkers.Remove(cell, out var marker) && marker) RemoveGenerated(marker);
            }
        }

        private bool DamageFromBomb(ActorRecord actor, int power, int kohLevel)
        {
            if (actor == null || actor.Hp == 0 || (actor == _playerActor && _testInvulnerable)) return false;
            int damage = Mathf.Min(actor.Hp, ChaosBarrier(SpellOrImpactDamage(actor, power, kohLevel), actor));
            if (damage <= 0) return false;
            int remaining = actor.Hp - damage;
            AdjustItemHealth(actor, -damage);
            actor.Hp = StatByte(remaining);
            if (actor == _playerActor) _towerRun?.SetHealth(_health);
            RecordTowerHazard(actor, damage, "a Bomb trap", "uma armadilha de bomba");
            return true;
        }

        private void WakeUnitsOnFloor()
        {
            Wake(_playerActor, _player);
            if (_familiar || _carriedFamiliar) Wake(_familiarActor, _familiar ? _familiar : _carriedView);
            foreach (var creature in _creatures) Wake(creature.Actor, creature.View);
            foreach (var ally in _thrownEggs) Wake(ally.Actor, ally.View);
            if (_blueCollarAlly != null) Wake(_blueCollarAlly.Actor, _blueCollarAlly.View);
            if (_carriedMonster.Actor != null) Wake(_carriedMonster.Actor, _carriedView);

            void Wake(ActorRecord actor, GameObject view)
            {
                if (actor == null) return;
                Status(actor, StatusId.SLEEP, 0);
                if (!view) return;
                if (actor == _playerActor && _kohSprite) _kohSprite.PresentSleep(false);
                bool exhausted = MonsterExhausted(actor), paralyzed = Combat.HasStatus(actor, StatusId.PARALYSIS);
                view.GetComponentInChildren<MonsterTurnSpriteView>()?.PresentStatus(false, exhausted, paralyzed);
                view.GetComponent<KewneSpriteView>()?.PresentStatus(false, exhausted, paralyzed);
            }
        }

        private void ChangeTrapTerrain(Vector2Int center, int heightDelta)
        {
            if (_towerFloorLayout?.Heights == null || !UsesManagedTowerLayout || InTowerTutorial) return;
            // While one Crack/Upheaval patch is raised or lowered, another one does nothing (floor flags 0xC0000000).
            if (_terrainTrapUntil > _completedTowerTurns) return;
            int direction = heightDelta < 0 ? -1 : 1;
            var changes = new Dictionary<Vector2Int, int>();
            for (int dy = -TerrainTrapRadius; dy <= TerrainTrapRadius; dy++)
            for (int dx = -TerrainTrapRadius; dx <= TerrainTrapRadius; dx++)
            {
                var cell = center + new Vector2Int(dx, dy);
                // Adaptation: the original moves every tile of the patch; the port keeps walls and the elevator still.
                if (!_towerFloorLayout.IsWalkable(cell.x, cell.y) || cell == _stairCell) continue;
                int current = TowerTileHeight(cell);
                int original = _trapTerrainChanges.TryGetValue(cell, out var active) ? active.Original : current;
                _trapTerrainChanges[cell] = (original, _completedTowerTurns + TerrainTrapTurns + 1);
                int levels = RollActorRange(3) + 1; // random_dungeon_range_16(1, 3)
                changes[cell] = original + direction * levels * TowerFloorManager.TerrainBlockHeight;
            }
            if (changes.Count > 0) _terrainTrapUntil = _completedTowerTurns + TerrainTrapTurns + 1;
            if (changes.Count == 0) return;
            ApplyTowerHeightChanges(cell => changes.TryGetValue(cell, out int height) ? height : TowerTileHeight(cell));
            PlayTrapSound("818x4"); // 0x818 every 8 ticks while the floor moves
        }

        private void RestoreExpiredTrapTerrain()
        {
            if (_trapTerrainChanges.Count == 0) return;
            Dictionary<Vector2Int, int> expired = null;
            foreach (var pair in _trapTerrainChanges)
            {
                if (pair.Value.Until > _completedTowerTurns) continue;
                expired ??= new Dictionary<Vector2Int, int>();
                expired.Add(pair.Key, pair.Value.Original);
            }
            if (expired == null) return;
            foreach (var cell in expired.Keys) _trapTerrainChanges.Remove(cell);
            ApplyTowerHeightChanges(cell => expired.TryGetValue(cell, out int height) ? height : TowerTileHeight(cell));
            PlayTrapSound("818x4"); // and again while it moves back
        }

        private void WarpTrapActor(Vector2Int from, ActorRecord actor)
        {
            if (IsCaptured(actor)) { ReportCaptureHeld(actor); return; }
            if (HasSharedTalent(actor, LoyalFriendTalent))
            {
                GuardFeedback(actor, true);
                AddSpeciesMessage(T($"A loyal friend keeps {TowerCombatName(actor)} here!", $"Um amigo leal manteve {TowerCombatName(actor)} aqui!"));
                return;
            }
            var cells = new List<Vector2Int>();
            for (int y = 1; y < ActiveMapSize - 1; y++)
            for (int x = 1; x < ActiveMapSize - 1; x++)
            {
                var cell = new Vector2Int(x, y);
                if (cell == from || cell == _stairCell || _walls.Contains(cell) || _npcCells.Contains(cell) ||
                    BellCellOccupied(cell) || TrapAt(cell) is { IsActive: true } || IsSacredTile(cell)) continue;
                cells.Add(cell);
            }
            if (cells.Count == 0) return;
            var destination = cells[RollSpawnRange(cells.Count)];
            GameObject view;
            if (actor == _playerActor)
            {
                _playerCell = destination;
                view = _player;
                _elevatorDeclined = false;
            }
            else if (actor == _familiarActor)
            {
                _familiarCell = destination;
                view = _familiar;
            }
            else
            {
                int index = CreatureIndexOf(actor);
                if (index >= 0)
                {
                    var creature = _creatures[index];
                    creature.Cell = destination;
                    _creatures[index] = creature;
                    view = creature.View;
                }
                else
                {
                    var ally = _thrownEggs.Find(candidate => candidate.Actor == actor);
                    if (ally == null) return;
                    ally.Cell = destination;
                    view = ally.View;
                }
            }
            SetActorCell(actor, destination);
            SpawnFx(_fxMagic, CellPosition(from), TrapAnimationSpeed);
            if (view) view.transform.position = CellPosition(destination);
            SpawnFx(_fxMagic, CellPosition(destination), TrapAnimationSpeed);
            if (AssetMode.IsReimagined && isActiveAndEnabled)
            {
                var warpGlow = new Color(0.45f, 0.88f, 1f);
                StartCoroutine(SpellLightFlash(CellPosition(from) + Vector3.up * 0.45f, warpGlow, 1.7f));
                StartCoroutine(SpellLightFlash(CellPosition(destination) + Vector3.up * 0.45f, warpGlow, 1.7f));
            }
            if (actor == _playerActor) UpdateCameraFollow(snap: true);
        }

        private bool TryOpenTrapRearm()
        {
            if (_area != Area.Tower) return false;
            var cell = _playerCell + _towerFacing;
            if (TrapAt(cell) is { IsRevealed: true, IsActive: true })
            {
                _trapDisarmCell = cell;
                return true;
            }
            if (TrapAt(cell) is not { IsRevealed: true, IsActive: false }) cell = _playerCell;
            if (TrapAt(cell) is not { IsRevealed: true, IsActive: false }) return false;
            _trapRearmCell = cell;
            return true;
        }

        private bool HandleTrapRearmInput()
        {
            if (!_trapRearmCell.HasValue && !_trapDisarmCell.HasValue) return false;
            if (_cancel?.WasPressedThisFrame() == true)
            {
                _trapRearmCell = null;
                _trapDisarmCell = null;
            }
            else if (_trapDisarmCell.HasValue && _interact?.WasPressedThisFrame() == true) ConfirmTrapDisarm();
            else if (_interact?.WasPressedThisFrame() == true) ConfirmTrapRearm();
            return true;
        }

        private void ConfirmTrapDisarm()
        {
            if (!_trapDisarmCell.HasValue) return;
            var cell = _trapDisarmCell.Value;
            _trapDisarmCell = null;
            if (TrapAt(cell) is not { IsRevealed: true, IsActive: true }) return;
            ScheduleInventoryAction(() =>
            {
                bool awardExperience;
                bool disarmed;
                if (_towerItemTraps != null)
                    disarmed = _towerItemTraps.TryDisarmTrap(cell, out awardExperience);
                else if (_demoTraps.TryGetValue(cell, out var trap))
                    disarmed = trap.Disarm(out awardExperience);
                else
                {
                    disarmed = false;
                    awardExperience = false;
                }
                if (!disarmed) return;
                PlayTrapRearmSound(CellPosition(cell), disarm: true);
                if (AssetMode.IsReimagined && ParticlesEnabled) SpawnFx(_fxDust, CellPosition(cell));
                RefreshTrapMarker(cell, animate: true);
                if (!awardExperience)
                {
                    _message = T("Koh disarms the trap.", "Koh desarma a armadilha.");
                    return;
                }
                int award = Mathf.Max(1, EffectiveTowerFloor); // the number shown on the HUD, in either tower
                AddExperience(_playerActor, award, ref _health);
                _towerRun?.SetHealth(_health);
                _message = T($"Koh disarms the trap and gains {award} XP.", $"Koh desarma a armadilha e ganha {award} XP.");
            });
        }

        private void ConfirmTrapRearm()
        {
            if (!_trapRearmCell.HasValue) return;
            var cell = _trapRearmCell.Value;
            _trapRearmCell = null;
            if (TrapAt(cell) is not { IsRevealed: true, IsActive: false }) return;
            ScheduleInventoryAction(() =>
            {
                if (_towerItemTraps != null) _towerItemTraps.TryRearmTrap(cell);
                else _demoTraps[cell].Rearm();
                PlayTrapRearmSound(CellPosition(cell));
                RefreshTrapMarker(cell, TrapAt(cell)?.IsActive == true);
            });
        }

        private void DrawTrapRearm(float width, float height)
        {
            bool disarm = _trapDisarmCell.HasValue;
            if (!disarm && !_trapRearmCell.HasValue) return;
            string question = disarm ? T("Disarm this trap?", "Desarmar esta armadilha?")
                                     : T("Rearm this trap?", "Reativar esta armadilha?");
            const float buttonHeight = 42f;
            float w = Mathf.Min(460f, width - 16f);
            var style = InventoryFitStyle(_bodyStyle, _bodyStyle.fontSize, true);
            float labelHeight = Mathf.Max(24f, CachedTextHeight(style, question, w - 2f * WindowDesignSystem.Padding) + 4f);
            float h = Mathf.Min(height - 12f, 2f * WindowDesignSystem.Padding + WindowDesignSystem.Footer +
                labelHeight + 2f * (buttonHeight + HudRowGap + WindowDesignSystem.Gap));
            BeginHudPanelMenu(disarm ? "trap_disarm" : "trap_rearm", new Rect((width-w)*.5f, (height-h)*.5f, w, h));
            HudMenuLabel(question, _bodyStyle, wrap: true);
            HudFormSkip(WindowDesignSystem.Gap);
            bool yes = HudMenuButton(WithInteractHint("Yes", "Sim"), selected: true, height: buttonHeight);
            HudFormSkip(WindowDesignSystem.Gap);
            bool no = HudMenuButton(WithCancelHint("No", "Não"), height: buttonHeight);
            EndHudPanelMenu();
            if (yes)
            {
                PlayRetailSound(RetailSfx.Confirm);
                if (disarm) ConfirmTrapDisarm();
                else ConfirmTrapRearm();
            }
            else if (no)
            {
                PlayRetailSound(RetailSfx.Cancel);
                if (disarm) _trapDisarmCell = null;
                else _trapRearmCell = null;
            }
        }
    }
}
