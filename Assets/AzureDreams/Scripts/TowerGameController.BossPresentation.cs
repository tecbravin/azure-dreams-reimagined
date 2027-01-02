using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined-only boss presentation: progressive HP visual phases, critical-hit
    /// irritation, special-skill windup pose and familiar victory celebration.
    /// Classic mode is untouched.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private readonly Dictionary<ActorRecord, int> _bossPhaseLevels = new();
        private readonly HashSet<ActorRecord> _bossVictoryCelebrated = new();
        private readonly HashSet<ActorRecord> _bossEntrancePlayed = new();

        private void ResetBossPresentation()
        {
            _bossPhaseLevels.Clear();
            _bossVictoryCelebrated.Clear();
            _bossEntrancePlayed.Clear();
        }

        private void PresentBossHealthPhase(GameObject view, ActorRecord actor, int currentHealth, bool pulseDue)
        {
            if (!AssetMode.IsReimagined || actor == null || !IsBoss(actor)) return;

            if (currentHealth <= 0)
            {
                if (_bossPhaseLevels.Remove(actor) && _bossVictoryCelebrated.Add(actor))
                {
                    BeginHitstop(Time.unscaledTimeAsDouble, 0.055);
                    PresentFamiliarBossVictory();
                }
                return;
            }

            if (!view || !view.activeInHierarchy || IsSubmerged(actor)) return;

            int maxHp = Mathf.Max(1, MonsterMaxHealth(actor));
            float ratio = currentHealth / (float)maxHp;
            int phase = ratio < 0.30f ? 2 : ratio < 0.60f ? 1 : 0;

            _bossPhaseLevels.TryGetValue(actor, out int previousPhase);
            _bossPhaseLevels[actor] = phase;

            var spriteView = view.GetComponentInChildren<MonsterTurnSpriteView>();
            if (spriteView) spriteView.SetBossEnrageLevel(phase);

            // Exclusive boss entrance flourish the first time the boss is visible on the floor.
            if (_bossEntrancePlayed.Add(actor) && spriteView && spriteView.StrikeVisible)
            {
                spriteView.TriggerBossEnragePulse(strong: true);
                ActorSpriteDepth.Flash(view, new Color(1f, 0.72f, 0.28f));
                if (!ReduceMotionEnabled) ShakeCamera(0.055f, 0.16f);
                SpawnFx(_fxMagic, view.transform.position + Vector3.up * 0.35f);
                if (isActiveAndEnabled)
                    StartCoroutine(SpellLightFlash(view.transform.position + Vector3.up * 0.5f, new Color(1f, 0.65f, 0.24f), 2.1f));
            }

            if (phase > previousPhase)
            {
                if (spriteView) spriteView.TriggerBossEnragePulse(strong: phase >= 2);
                ActorSpriteDepth.Flash(view, phase >= 2 ? new Color(1f, 0.2f, 0.08f) : new Color(1f, 0.55f, 0.16f));
                ShakeCamera(phase >= 2 ? 0.07f : 0.045f, phase >= 2 ? 0.18f : 0.12f);
                Vector3 pos = view.transform.position;
                bool heavy = actor.Species is (byte)MonsterSpecies.GOLEM or (byte)MonsterSpecies.MAXIMUM
                    or (byte)MonsterSpecies.TROLL or (byte)MonsterSpecies.TYRANT or (byte)MonsterSpecies.GLACIER;
                SpawnFx(heavy ? _fxDust : _fxMagic, pos + Vector3.up * 0.25f);
            }

            if (phase == 0) return;

            float t = Time.unscaledTime;
            if (phase == 1)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4.2f);
                ActorSpriteDepth.SoftGlow(view, new Color(1f, 0.48f, 0.14f), 0.08f + 0.07f * pulse);
                if (pulseDue)
                    SpawnFx(_fxDust, view.transform.position + Vector3.up * 0.15f);
            }
            else
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 7.2f);
                ActorSpriteDepth.SoftGlow(view, new Color(1f, 0.20f, 0.08f), 0.13f + 0.10f * pulse);
                if (pulseDue)
                {
                    Vector3 pos = view.transform.position + Vector3.up * 0.2f;
                    bool heavy = actor.Species is (byte)MonsterSpecies.GOLEM or (byte)MonsterSpecies.MAXIMUM
                        or (byte)MonsterSpecies.TROLL or (byte)MonsterSpecies.TYRANT or (byte)MonsterSpecies.GLACIER;
                    SpawnFx(heavy ? _fxDust : _fxMagic, pos);
                }
            }
        }

        private void PresentBossCriticalIrritation(ActorRecord target)
        {
            if (!AssetMode.IsReimagined || target == null || !IsBoss(target)) return;
            var view = TowerViewOf(target);
            if (!view || !view.activeInHierarchy) return;
            var spriteView = view.GetComponentInChildren<MonsterTurnSpriteView>();
            if (spriteView) spriteView.TriggerBossEnragePulse(strong: true);
            ActorSpriteDepth.Flash(view, new Color(1f, 0.22f, 0.08f));
            if (isActiveAndEnabled)
                StartCoroutine(SpellLightFlash(view.transform.position + Vector3.up * 0.4f, new Color(1f, 0.3f, 0.1f), 1.8f));
        }

        private void PresentBossSkillWindup(ActorRecord actor, GameObject view, Color tint)
        {
            if (!AssetMode.IsReimagined || actor == null || !view || !view.activeInHierarchy) return;
            var spriteView = view.GetComponentInChildren<MonsterTurnSpriteView>();
            if (spriteView) spriteView.TriggerBossEnragePulse(strong: false);
            ActorSpriteDepth.Flash(view, tint);
            SpawnFx(_fxMagic, view.transform.position + Vector3.up * 0.3f);
            PlayRetailSound(RetailSfx.SandSparkle, gain: 0.52f, at: view.transform.position);
            if (isActiveAndEnabled)
                StartCoroutine(SpellLightFlash(view.transform.position + Vector3.up * 0.45f, tint, 1.9f));
        }

        private void PresentFamiliarBossVictory()
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower) return;
            CelebrateFamiliarView(_familiar, _familiarActor);
            if (_blueCollarAlly != null)
                CelebrateFamiliarView(_blueCollarAlly.View, _blueCollarAlly.Actor);
        }

        private void CelebrateFamiliarView(GameObject view, ActorRecord actor)
        {
            if (!view || !view.activeInHierarchy || actor == null || actor.Hp == 0) return;
            if (Combat.HasStatus(actor, StatusId.SLEEP) || Combat.HasStatus(actor, StatusId.PARALYSIS)) return;
            var kewne = view.GetComponent<KewneSpriteView>();
            if (kewne) kewne.TriggerVictoryHop();
            var monster = view.GetComponentInChildren<MonsterTurnSpriteView>();
            if (monster) monster.TriggerVictoryHop();
            BenefitFlash(actor);
            SpawnFx(_fxMagic, view.transform.position + Vector3.up * 0.35f);
        }
    }
}
