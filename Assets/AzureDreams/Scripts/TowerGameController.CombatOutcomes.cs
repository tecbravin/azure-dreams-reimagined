using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;
using AzureDreamsReimagined.Rendering;
using CoreActor = AzureDreams.Core.ActorRecord;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Evasion and critical presentation, from resolve_attack_damage_and_effects
    /// (decomp src/dungeon/effect/screen/change.c):
    ///  - Miss/evasion (attacker flag 0x04000000 left set by prepare_directional_attack): value popup -1,
    ///    which the popup code turns into the "MISS!!" text (DUNGEON.BIN 0xA3BA8), a log message, and no
    ///    hit sound (0x601 is only played on the damage path).
    ///  - Critical (attacker flag 0x01000000): sound 0x700, then create_type_212_object(attacker&amp;0x2000, 4):
    ///    a full-screen additive flash (draw_fullscreen_fade: intensity 0xC0/4 * frames left = 192, 144,
    ///    96, 48 over 4 frames; red only unless the attacker flag 0x2000 is set), then the normal 0x601 hit.
    ///    The damage popup itself is the same red number.
    /// The original log texts sit in DUNGEON.BIN behind its dictionary text coding (0xFB63E..) and were
    /// not decoded: the log lines here are the remake's own wording.
    /// Reimagined adds: a larger golden number, a burst of gold sparks, a stronger shake and a target flash on
    /// criticals; a translucent after-image sliding aside, a dust puff and a whoosh on evasions.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private readonly List<(CoreActor Attacker, CoreActor Target)> _turnEvasions = new();
        private readonly HashSet<(CoreActor, CoreActor)> _turnCriticals = new();
        private float _criticalFlashStarted = -10f;
        private bool _criticalFlashRed;
        private Texture2D _criticalFlashTexture;
        private const int DodgeAfterImagePoolLimit = 12;
        private readonly List<DodgeAfterImageEntry> _dodgeAfterImages = new(DodgeAfterImagePoolLimit);
        private int _activeDodgeAfterImages;

        private sealed class DodgeAfterImageEntry
        {
            internal GameObject Root;
            internal SpriteRenderer Renderer;
            internal float Elapsed;
            internal float Duration;
            internal Vector3 From;
            internal Vector3 Aside;
            internal Material DefaultMaterial;
        }

        private void NoteTowerEvasion(CoreActor attacker, CoreActor target)
        {
            if (attacker == null || target == null) return;
            _turnEvasions.Add((attacker, target));
        }

        private void NoteTowerCritical(CoreActor attacker, CoreActor target)
        {
            if (attacker == null || target == null) return;
            _turnCriticals.Add((attacker, target));
        }

        private readonly CoreActor[] _criticalBarActors = new CoreActor[3];
        private readonly float[] _criticalBarUntil = new float[3];

        private Texture2D _dangerHorizontal, _dangerVertical;

        private static Texture2D CreateDangerRamp(bool horizontal)
        {
            const int size = 32;
            var ramp = new Texture2D(horizontal ? size : 1, horizontal ? 1 : size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size];
            for (int i = 0; i < size; i++)
            {
                float t = 1f - i / (size - 1f);
                pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * t * t));
            }
            ramp.SetPixels32(pixels);
            ramp.Apply(false, true);
            return ramp;
        }

        /// <summary>Below a quarter of his HP: the red border of the screen and +10% evasion (owner's rule).</summary>
        private bool KohLowOnHealth => _health > 0 && _health * 4 < KohMaxHealth;
        private const int KohEvasionPercent = 5, LowHealthEvasionPercent = 10;
        /// <summary>Owner's rule: evasion of physical blows added to the one Koh gets from his agility.</summary>
        private int KohExtraEvasion => KohEvasionPercent + (KohLowOnHealth ? LowHealthEvasionPercent : 0);

        private void DrawLowHealthBorder()
        {
            if (!_lowHealthBorderEnabled || _area != Area.Tower || !KohLowOnHealth) return;
            if (!_dangerHorizontal) _dangerHorizontal = CreateDangerRamp(true);
            if (!_dangerVertical) _dangerVertical = CreateDangerRamp(false);

            float w = Screen.width, h = Screen.height;
            float depth = Mathf.Min(w, h) * .16f;
            var previous = GUI.color;
            GUI.color = new Color(1f, .15f, .075f, .31f + .16f * Mathf.Sin(Time.unscaledTime * Mathf.PI));
            // UV origin is bottom left. Overlap the fades for a softer glow in the corners.
            GUI.DrawTexture(new Rect(0, 0, depth, h), _dangerHorizontal);
            GUI.DrawTextureWithTexCoords(new Rect(w - depth, 0, depth, h), _dangerHorizontal, new Rect(1, 0, -1, 1));
            GUI.DrawTexture(new Rect(0, h - depth, w, depth), _dangerVertical);
            GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, depth), _dangerVertical, new Rect(0, 1, 1, -1));
            GUI.color = previous;
        }

        private string TakeTowerEvasionMessages()
        {
            string report = null;
            foreach (var (attacker, target) in _turnEvasions)
            {
                if (IsUnseenMonsterFight(attacker, target)) continue;
                var view = TowerViewOf(target);
                if (view && !IsSubmerged(target))
                {
                    ShowCombatPopup(view, "MISS!!", Color.white, 1f);
                    if (target == _playerActor && _kohSprite && !IsFrog(target)) PresentKohDodge(attacker);
                    else if (AssetMode.IsReimagined) DodgeJuice(view, attacker, target);
                }
                string name = TowerCombatName(target);
                string source = TowerCombatName(attacker);
                // Original NTSC-U combat text (DUNGEON.BIN 0xFAC8C table; D_800E0D92 0xFB632 + D_800E0DB8 0xFB658;
                // decomp src/dungeon/effect/screen/change.c): "<attacker>'s attack" / "<target> deflected an attack."
                report = JoinTowerMessages(report, T($"{source}'s attack: {name} deflected an attack.",
                    $"Ataque de {source}: {name} desviou do ataque."));
            }
            _turnEvasions.Clear();
            return report;
        }

        private double _criticalStopUntil;
        private float _scaleBeforeCritical;

        private void BeginCriticalStop(double now) => BeginHitstop(now, 0.040);

        private void BeginHitstop(double now, double seconds)
        {
            if (ReduceMotionEnabled || seconds <= 0.0) return;
            // Simultaneous hits share one pause. Leave an existing pause alone.
            if (_criticalStopUntil != 0 || Time.timeScale <= 0f) return;
            _scaleBeforeCritical = Time.timeScale;
            _criticalStopUntil = now + seconds;
            Time.timeScale = 0f;
        }

        private void EndCriticalStopIfDue(double now)
        {
            if (_criticalStopUntil == 0 || now < _criticalStopUntil) return;
            _criticalStopUntil = 0;
            if (Time.timeScale == 0f) Time.timeScale = _scaleBeforeCritical;
        }

        private string PresentTowerCritical(CoreActor target, CoreActor source)
        {
            BeginHitstop(Time.unscaledTimeAsDouble, IsBoss(target) ? 0.055 : 0.042);
            PlayRetailSound(RetailSfx.Critical, at: TowerActorPosition(target));
            Haptics.Pulse(45);
            int slot = target == _playerActor ? 0 : target == _familiarActor ? 1 : target == _blueCollarAlly?.Actor ? 2 : -1;
            if (slot >= 0)
            {
                _criticalBarActors[slot] = target;
                _criticalBarUntil[slot] = Time.unscaledTime + .32f;
            }
            _criticalFlashStarted = Time.unscaledTime;
            // Owner's rule: red only when an enemy lands it; Koh, his familiars and egg allies flash white.
            _criticalFlashRed = source != _playerActor && source != _familiarActor &&
                source != _blueCollarAlly?.Actor && ThrownEggOf(source) == null;
            PresentBossCriticalIrritation(target);
            return T("Critical hit!", "Golpe crítico!");
        }

        private GameObject TowerViewOf(CoreActor actor)
        {
            if (actor == null) return null;
            if (actor == _playerActor) return _player;
            if (actor == _familiarActor) return _familiar;
            if (actor == _blueCollarAlly?.Actor) return _blueCollarAlly.View;
            int enemy = CreatureIndexOf(actor);
            return enemy >= 0 ? _creatures[enemy].View : ThrownEggOf(actor)?.View;
        }

        private static bool IsBeneficialStatus(sbyte status) =>
            status is StatusId.SPEED or StatusId.FIRE_PROTECT or StatusId.WATER_PROTECT or StatusId.WIND_PROTECT
                or StatusId.DAMAGE_GUARD or StatusId.PLAYER_SIDE;

        /// <summary>Reimagined: green sprite flash on a unit that was healed or helped (hits flash red).</summary>
        private void BenefitFlash(CoreActor actor)
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower) return;
            var view = TowerViewOf(actor);
            if (view) ActorSpriteDepth.Flash(view, ActorSpriteDepth.BenefitFlash);
        }

        /// <summary>The type-212 full-screen flash: 4 frames at 30 Hz, intensity 192, 144, 96, 48 (additive on PS1; red there, white here for the party).</summary>
        private void DrawCriticalFlash()
        {
            if (!_criticalFlashesEnabled || ReduceMotionEnabled) return;
            float elapsed = Time.unscaledTime - _criticalFlashStarted;
            if (elapsed < 0f || elapsed >= 4f / 30f || _area != Area.Tower) return;
            int framesLeft = 4 - Mathf.FloorToInt(elapsed * 30f);
            float intensity = 48f * framesLeft / 255f;
            if (!_criticalFlashTexture)
            {
                _criticalFlashTexture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                _criticalFlashTexture.SetPixel(0, 0, Color.white);
                _criticalFlashTexture.Apply();
            }
            var previous = GUI.color;
            // IMGUI has no additive blend: a veil at the same strength stands in for it.
            GUI.color = _criticalFlashRed ? new Color(1f, 0f, 0f, intensity * .55f) : new Color(1f, 1f, 1f, intensity * .55f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _criticalFlashTexture);
            GUI.color = previous;
        }

        private void CriticalJuice(GameObject view, Vector3 attackDirection = default)
        {
            if (!AssetMode.IsReimagined || !view) return;
            ShakeCamera(.13f, .28f);
            if (!SpellParticleMaterial()) return;
            var center = view.transform.position + Vector3.up * .45f;
            attackDirection.y = 0f;
            var rotation = attackDirection.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(attackDirection.normalized, Vector3.up)
                : Quaternion.identity;
            if (ReplayCombatBurst(CriticalBurstKey, center, 1.2f, rotation)) return;
            short critCount = (short)(MobileProfile.Active ? 11 : 18);
            var burst = NewSpellParticles("Critical burst", null, center, critCount);
            burst.transform.rotation = rotation;
            var main = burst.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .12f);
            main.startColor = new Color(1f, .9f, .45f);
            var shape = burst.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 45f;
            shape.radius = .1f;
            var renderer = burst.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .1f;
            var emission = burst.emission;
            SetSingleBurst(emission, critCount);
            Fade(burst, new Color(1f, .95f, .6f), new Color(1f, .45f, .1f));
            PlayCombatBurst(CriticalBurstKey, burst, 1.2f);
        }

        /// <summary>Koh's own evasion hop (KohSpriteView.DodgeHop.cs), with its original sound.</summary>
        private void PresentKohDodge(CoreActor attacker)
        {
            PlayRetailSound(RetailSfx.DodgeHop, at: _player.transform.position);
            var toAttacker = new Vector2(attacker.TileX - _playerCell.x, attacker.TileY - _playerCell.y);
            if (toAttacker.sqrMagnitude < .01f) toAttacker = _towerFacing;
            // The original always takes the same side, even into a wall; here the free side is preferred.
            var aside = KohSpriteView.DodgeSide(toAttacker.normalized);
            var step = new Vector2Int(Mathf.RoundToInt(aside.x), Mathf.RoundToInt(aside.z));
            float floor = TowerGroundY(_playerCell) + .3f;
            _kohSprite.PresentDodge(toAttacker, TowerGroundY(_playerCell + step) > floor && TowerGroundY(_playerCell - step) <= floor);
        }

        private void DodgeJuice(GameObject view, CoreActor attacker, CoreActor target)
        {
            if (!view) return;
            PlayRetailSound(RetailSfx.CycloneDash, at: view.transform.position);
            SpawnFx(_fxDust, view.transform.position);
            var attack = attacker == null ? Vector3.forward :
                new Vector3(target.TileX - attacker.TileX, 0f, target.TileY - attacker.TileY);
            if (attack.sqrMagnitude < .01f) attack = Vector3.forward;
            var aside = Vector3.Cross(Vector3.up, attack.normalized);
            DodgeAfterImage(view, aside);
        }

        private DodgeAfterImageEntry AcquireDodgeAfterImage(SpriteRenderer source)
        {
            int limit = MobileProfile.Active ? 6 : DodgeAfterImagePoolLimit;
            DodgeAfterImageEntry entry = null;
            for (int i = 0; i < _dodgeAfterImages.Count; i++)
            {
                if (!_dodgeAfterImages[i].Root) continue;
                if (_dodgeAfterImages[i].Root.activeSelf) continue;
                entry = _dodgeAfterImages[i];
                break;
            }
            if (entry == null && _dodgeAfterImages.Count < limit)
            {
                var root = new GameObject("Dodge after-image");
                root.transform.SetParent(transform, false);
                var renderer = root.AddComponent<SpriteRenderer>();
                entry = new DodgeAfterImageEntry { Root = root, Renderer = renderer, DefaultMaterial = renderer.sharedMaterial };
                _dodgeAfterImages.Add(entry);
                _generated.Add(root);
            }
            if (entry == null) return null;

            var ghost = entry.Root.transform;
            ghost.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            ghost.localScale = source.transform.lossyScale;
            entry.Renderer.enabled = true;
            entry.Renderer.sprite = source.sprite;
            MonsterTurnSpriteView.CopyPalette(source, entry.Renderer, _dodgePalette ??= new MaterialPropertyBlock());
            entry.Renderer.flipX = source.flipX;
            entry.Renderer.sortingLayerID = source.sortingLayerID;
            entry.Renderer.sortingOrder = source.sortingOrder - 1;
            entry.Renderer.color = new Color(.6f, .85f, 1f, .6f);
            ghost.gameObject.SetActive(true);
            _activeDodgeAfterImages++;
            return entry;
        }

        private void ReleaseDodgeAfterImage(DodgeAfterImageEntry entry)
        {
            if (entry == null || !entry.Root) return;
            if (entry.Root.activeSelf && _activeDodgeAfterImages > 0) _activeDodgeAfterImages--;
            entry.Renderer.enabled = false;
            entry.Renderer.sprite = null;
            entry.Renderer.sharedMaterial = entry.DefaultMaterial;
            entry.Renderer.SetPropertyBlock(null);
            entry.Root.SetActive(false);
        }

        private readonly List<SpriteRenderer> _dodgeSources = new();
        private MaterialPropertyBlock _dodgePalette;

        private void DodgeAfterImage(GameObject view, Vector3 aside)
        {
            view.GetComponentsInChildren(false, _dodgeSources);
            foreach (var source in _dodgeSources)
            {
                if (!source.enabled || !source.sprite) continue;
                var ghost = AcquireDodgeAfterImage(source);
                if (ghost == null) break;
                ghost.Elapsed = 0f;
                ghost.Duration = .3f;
                ghost.Aside = aside;
                ghost.From = ghost.Root.transform.position;
            }
            _dodgeSources.Clear();
            _dodgePalette?.Clear();
        }

        private void TickDodgeAfterImages()
        {
            if (_activeDodgeAfterImages <= 0) return;
            int live = 0;
            for (int i = 0; i < _dodgeAfterImages.Count; i++)
            {
                var ghost = _dodgeAfterImages[i];
                if (!ghost.Root || !ghost.Root.activeSelf) continue;
                ghost.Elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(ghost.Elapsed / ghost.Duration);
                float omt = 1f - k;
                ghost.Root.transform.position = ghost.From + ghost.Aside * (.4f * (1f - omt * omt));
                ghost.Renderer.color = new Color(.6f, .85f, 1f, .6f * omt);
                if (k >= 1f) ReleaseDodgeAfterImage(ghost);
                else live++;
            }
            _activeDodgeAfterImages = live;
        }
    }
}
