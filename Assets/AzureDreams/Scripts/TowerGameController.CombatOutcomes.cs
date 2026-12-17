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

        private bool IsTowerCritical(CoreActor attacker, CoreActor target) =>
            attacker != null && target != null && _turnCriticals.Contains((attacker, target));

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
                    if (AssetMode.IsReimagined) DodgeJuice(view, attacker, target);
                }
                string name = TowerCombatName(target);
                string source = TowerCombatName(attacker);
                report = JoinTowerMessages(report, T($"{name} evaded {source}'s attack!",
                    $"{name} se esquivou do ataque de {source}!"));
            }
            _turnEvasions.Clear();
            return report;
        }

        private string PresentTowerCritical(CoreActor target, CoreActor source)
        {
            PlayRetailSound(RetailSfx.Critical);
            Haptics.Pulse(45);
            _criticalFlashStarted = Time.unscaledTime;
            // Owner's rule: red only when an enemy lands it; Koh, his familiars and egg allies flash white.
            _criticalFlashRed = source != _playerActor && source != _familiarActor &&
                source != _blueCollarAlly?.Actor && ThrownEggOf(source) == null;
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

        private void CriticalJuice(GameObject view)
        {
            if (!AssetMode.IsReimagined || !view) return;
            ActorSpriteDepth.Flash(view);
            ShakeCamera(.13f, .28f);
            if (!SpellParticleMaterial()) return;
            var center = view.transform.position + Vector3.up * .45f;
            var burst = NewSpellParticles("Critical burst", null, center, 40);
            var main = burst.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .12f);
            main.startColor = new Color(1f, .9f, .45f);
            var renderer = burst.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = .1f;
            var emission = burst.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
            Fade(burst, new Color(1f, .95f, .6f), new Color(1f, .45f, .1f));
            burst.Play();
            Destroy(burst.gameObject, 1.2f);
        }

        private void DodgeJuice(GameObject view, CoreActor attacker, CoreActor target)
        {
            if (!view) return;
            PlayRetailSound(RetailSfx.CycloneDash);
            SpawnFx(_fxDust, view.transform.position);
            var attack = attacker == null ? Vector3.forward :
                new Vector3(target.TileX - attacker.TileX, 0f, target.TileY - attacker.TileY);
            if (attack.sqrMagnitude < .01f) attack = Vector3.forward;
            var aside = Vector3.Cross(Vector3.up, attack.normalized);
            StartCoroutine(DodgeAfterImage(view, aside));
        }

        private IEnumerator DodgeAfterImage(GameObject view, Vector3 aside)
        {
            var ghosts = new List<(Transform T, SpriteRenderer R, Vector3 From)>();
            foreach (var source in view.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!source.enabled || !source.sprite) continue;
                var ghost = new GameObject("Dodge after-image");
                ghost.transform.SetParent(transform, false);
                ghost.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                ghost.transform.localScale = source.transform.lossyScale;
                var renderer = ghost.AddComponent<SpriteRenderer>();
                renderer.sprite = source.sprite;
                MonsterTurnSpriteView.CopyPalette(source, renderer);
                renderer.flipX = source.flipX;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder - 1;
                renderer.color = new Color(.6f, .85f, 1f, .6f);
                ghosts.Add((ghost.transform, renderer, ghost.transform.position));
            }
            for (float t = 0f; t < .3f; t += Time.deltaTime)
            {
                float k = t / .3f;
                foreach (var (ghostTransform, renderer, from) in ghosts)
                {
                    if (!ghostTransform) continue;
                    ghostTransform.position = from + aside * (.4f * Mathf.Sin(k * Mathf.PI * .5f));
                    renderer.color = new Color(.6f, .85f, 1f, .6f * (1f - k));
                }
                yield return null;
            }
            foreach (var (ghostTransform, _, _) in ghosts) if (ghostTransform) Destroy(ghostTransform.gameObject);
        }
    }
}
