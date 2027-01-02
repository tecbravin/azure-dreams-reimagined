using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int SleepProofTalent = 0x02000000;
        private int _completedTowerTurns;
        private readonly Dictionary<GameObject, MonsterExhaustedView> _exhaustedViews = new();

        private static bool MonsterExhausted(ActorRecord actor) => actor != null && actor.MaxMp > 0 && actor.MpRaw < 256;

        private static void RollMonsterSpawnSleep(ActorRecord actor, RetailRng rng)
        {
            // Native monster factories: normal spawn, 50%; Naplass always asleep; 32..63 ticks.
            if (!HasTalent(actor, SleepProofTalent) &&
                (actor.Species == (byte)MonsterSpecies.NAPLASS || RollTowerRange(rng, 2) == 0))
                ActorStatusEffects.SetOrClear(actor, StatusId.SLEEP, (sbyte)(RollTowerRange(rng, 64) | 0x20));
        }

        // Naplass always wakes when struck (AD_Maths 2.14). A monster woken by Koh or a familiar waits
        // until the next turn before acting (owner, 2026-12-17; _wokenByPartyThisTurn).
        private readonly HashSet<ActorRecord> _wokenByPartyThisTurn = new();

        private bool TryWakeMonsterFromAttack(ActorRecord actor, RetailRng rng)
        {
            if (actor.Hp <= 0 || !Combat.HasStatus(actor, StatusId.SLEEP) ||
                (actor.Species != (byte)MonsterSpecies.NAPLASS && RollTowerRange(rng, 10) >= 3)) return false;
            Status(actor, StatusId.SLEEP, 0);
            return true;
        }

        private bool SpendMonsterMp(ActorRecord actor, int rawCost)
        {
            if (actor == null || actor.MpRaw == 0) return false;
            if (_mpProtection.ContainsKey(actor)) return true;
            // Golem ordinary movement/strike costs 2 MP; explicit ability costs are not doubled.
            // monster/golem callbacks: ordinary 0x200, rocket punch 0x800.
            if (rawCost == 256 && !IsFrog(actor) && (MonsterSpecies)actor.Species is (MonsterSpecies.GOLEM or MonsterSpecies.MAXIMUM))
                rawCost *= 2;
            rawCost = ConservedMpCost(actor, rawCost);
            if (_doubleMpCost.ContainsKey(actor)) rawCost *= 2;
            Leveling.SpendActorMpRaw(actor, rawCost);
            // dungeon/actor/spend_actor_mp.c: mode one keeps Kewne at one whole MP.
            if (!InSecondTower && actor.Species is ((byte)MonsterSpecies.KEWNE) or 0x39 && actor.MpRaw < 256)
                actor.MpRaw += 256;
            return true;
        }

        private void TickTowerVitals()
        {
            _completedTowerTurns++;
            bool recover = _completedTowerTurns % 10 == 0;
            bool drain = _completedTowerTurns % 30 == 0;
            if (!recover && !drain) return;

            if (_health > 0)
            {
                if (recover) _health = Mathf.Min(KohMaxHealth, _health + (KohHasSet(EquipmentSet.Lifeline) ? 3 : 1));
                if (drain) SpendMonsterMp(_playerActor, 256);
                _playerActor.Hp = StatByte(_health);
                _towerRun?.SetHealth(_health);
            }
            if ((_familiar || _carriedFamiliar) && _familiarHealth > 0)
            {
                if (_area == Area.Tower)
                {
                    if (recover) _familiarHealth = Mathf.Min(FamiliarMaxHealth, _familiarHealth + 1);
                    if (drain) SpendMonsterMp(_familiarActor, 256);
                }
                else
                {
                    // Town: keep familiar at full health and MP
                    _familiarHealth = FamiliarMaxHealth;
                    if (_familiarActor.MaxMp > 0)
                        _familiarActor.CurrentMp = _familiarActor.MaxMp;
                }
                _familiarActor.Hp = StatByte(_familiarHealth);
            }
            for (int i = 0; i < _creatures.Count; i++)
            {
                var creature = _creatures[i];
                if (creature.Health <= 0) continue;
                TickMonsterVitals(ref creature, recover, drain);
                _creatures[i] = creature;
            }
            if (_carriedMonster.Actor != null && _carriedMonster.Health > 0)
                TickMonsterVitals(ref _carriedMonster, recover, drain);
            foreach (var ally in _thrownEggs)
            {
                if (ally.Actor.Hp == 0) continue;
                if (recover && ally.Actor.Hp < ally.Actor.MaxHp) ally.Actor.Hp++;
                if (drain) SpendMonsterMp(ally.Actor, 256);
            }
        }

        private void TickMonsterVitals(ref CreatureState creature, bool recover, bool drain)
        {
            if (recover && creature.Health < MonsterMaxHealth(creature.Actor)) creature.Health++;
            if (drain) SpendMonsterMp(creature.Actor, 256);
            creature.Actor.Hp = StatByte(creature.Health);
        }

        private readonly Dictionary<GameObject, (GameObject Frog, Renderer[] Hidden, MonsterTurnSpriteView Sprite)> _frogViews = new();

        private void PresentFrogForm(GameObject view, ActorRecord actor)
        {
            if (!view) return;
            if (_frogViews.TryGetValue(view, out var form))
            {
                if (IsFrog(actor)) return;
                foreach (var renderer in form.Hidden)
                    if (renderer) renderer.forceRenderingOff = false;
                if (form.Frog)
                {
                    form.Frog.SetActive(false);
                    Destroy(form.Frog);
                }
                _frogViews.Remove(view);
                return;
            }
            if (!IsFrog(actor)) return;
            var prefab = RegisteredMonsterPrefab((int)MonsterSpecies.FROG);
            if (!prefab) return;
            var hidden = System.Array.FindAll(view.GetComponentsInChildren<Renderer>(), renderer => !renderer.forceRenderingOff);
            var before = view.GetComponentInChildren<MonsterTurnSpriteView>();
            var frog = Instantiate(prefab, view.transform, false);
            foreach (var renderer in hidden) renderer.forceRenderingOff = true;
            var sprite = frog.GetComponentInChildren<MonsterTurnSpriteView>();
            if (sprite)
            {
                sprite.transform.localScale *= 2f;
                sprite.PlaybackSpeed = TowerAnimationSpeed;
                // The unit's own sprite is hidden: its steps, turns and blows have to reach the frog.
                if (before) sprite.FaceDirection(before.Facing);
                else if (view.TryGetComponent<KewneSpriteView>(out var kewne)) sprite.FaceDirection(kewne.Facing);
                if (view.TryGetComponent<ActorLocomotionView>(out var locomotion)) locomotion.FrogSprite = sprite;
            }
            _frogViews.Add(view, (frog, hidden, sprite));
        }

        private float _nextRecurringStatusPulse;
        private int _recurringStatusPhase;

        private void PresentMonsterExhaustion()
        {
            if (_area != Area.Tower) return;
            DropManoevaFormOfFrogs();
            PresentFrogForm(_player, _playerActor);
            if (_player && _frogViews.TryGetValue(_player, out var form) && form.Sprite)
            {
                form.Sprite.Face(_towerFacing);
                form.Sprite.PresentStatus(false, false, KohIsParalyzed);
            }
            else if (_player && !_kohSprite)
                PresentFallbackMonsterStatus(_player, false, false, KohIsParalyzed);
            bool pulseDue = AssetMode.IsReimagined && Time.time >= _nextRecurringStatusPulse;
            if (pulseDue)
            {
                _nextRecurringStatusPulse = Time.time + 2.4f;
                _recurringStatusPhase++;
            }
            PresentActiveStatusAura(_player, _playerActor);
            if (pulseDue && !KohIsBlind) PulseRecurringActorStatus(_playerActor, _player);
            foreach (var creature in _creatures)
            {
                PresentMonsterExhaustion(creature.View, creature.Actor);
                PresentActiveStatusAura(creature.View, creature.Actor);
                PresentBossHealthPhase(creature.View, creature.Actor, creature.Health, pulseDue);
                if (pulseDue) PulseRecurringActorStatus(creature.Actor, creature.View);
            }
            if (_familiar)
            {
                PresentMonsterExhaustion(_familiar, _familiarActor);
                PresentActiveStatusAura(_familiar, _familiarActor);
                if (pulseDue) PulseRecurringActorStatus(_familiarActor, _familiar);
            }
            if (_carriedFamiliar) PresentMonsterExhaustion(_carriedView, _familiarActor, carried: true);
            else if (_carriedMonster.Actor != null) PresentMonsterExhaustion(_carriedView, _carriedMonster.Actor, carried: true);
            foreach (var ally in _thrownEggs)
            {
                PresentMonsterExhaustion(ally.View, ally.Actor, salamander: ally.SalamanderView);
                PresentActiveStatusAura(ally.View, ally.Actor);
                if (pulseDue) PulseRecurringActorStatus(ally.Actor, ally.View);
            }
            PresentRestingGolem();
        }

        private static readonly sbyte[] RecurringStatusOrder =
        {
            StatusId.SLEEP, StatusId.PARALYSIS, StatusId.CONFUSION, StatusId.BRAINWASH,
            StatusId.POISON, StatusId.MAGIC_BIND, StatusId.BLIND, StatusId.CURSE,
            StatusId.MP_DRAIN, StatusId.ANOREXIA
        };

        private void PulseRecurringActorStatus(ActorRecord actor, GameObject view)
        {
            if (actor == null || actor.Hp == 0 || !view || !view.activeInHierarchy || IsSubmerged(actor)) return;
            int count = 0;
            sbyte chosen = 0;
            int chosenTurns = 1;
            for (int i = 0; i < RecurringStatusOrder.Length; i++)
            {
                sbyte id = RecurringStatusOrder[i];
                if (!Combat.HasStatus(actor, id)) continue;
                if (count == 0) chosen = id;
                count++;
            }
            bool slowed = MovementSpeedTurns(actor) < 0;
            if (slowed)
            {
                if (count == 0) { chosen = StatusId.SPEED; chosenTurns = -1; }
                count++;
            }
            if (count == 0) return;
            if (count > 1)
            {
                int pick = _recurringStatusPhase % count;
                for (int i = 0; i < RecurringStatusOrder.Length; i++)
                {
                    sbyte id = RecurringStatusOrder[i];
                    if (!Combat.HasStatus(actor, id)) continue;
                    if (pick-- == 0) { chosen = id; chosenTurns = 1; break; }
                }
                if (pick == 0 && slowed) { chosen = StatusId.SPEED; chosenTurns = -1; }
            }
            StatusDetail(actor, chosen, chosenTurns);
        }

        private void PresentActiveStatusAura(GameObject view, ActorRecord actor)
        {
            if (!AssetMode.IsReimagined || !view || !view.activeInHierarchy || actor == null || actor.Hp == 0 || IsSubmerged(actor))
                return;
            float t = Time.unscaledTime;
            if (IsBerserk(actor) || Combat.HasStatus(actor, StatusId.ANGER))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5.5f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(1f, 0.28f, 0.08f), 0.14f + 0.10f * pulse);
                return;
            }
            if (Combat.HasStatus(actor, StatusId.DAMAGE_GUARD) || _coveringActors.ContainsKey(actor))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.4f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(0.42f, 0.90f, 1f), 0.12f + 0.08f * pulse);
                return;
            }
            if (SpellMirrorTurns(actor) > 0)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.8f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(0.86f, 0.94f, 1f), 0.12f + 0.08f * pulse);
                return;
            }
            if (Combat.HasStatus(actor, StatusId.FIRE_PROTECT))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.0f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(1f, 0.45f, 0.12f), 0.11f + 0.07f * pulse);
                return;
            }
            if (Combat.HasStatus(actor, StatusId.WATER_PROTECT))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.0f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(0.28f, 0.76f, 1f), 0.11f + 0.07f * pulse);
                return;
            }
            if (Combat.HasStatus(actor, StatusId.WIND_PROTECT))
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.0f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(0.32f, 0.96f, 0.52f), 0.11f + 0.07f * pulse);
                return;
            }
            int speed = MovementSpeedTurns(actor);
            if (speed > 0)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 6.5f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(0.45f, 0.96f, 1f), 0.08f + 0.05f * pulse);
            }
            else if (speed < 0)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * 1.8f);
                Rendering.ActorSpriteDepth.SoftGlow(view, new Color(0.36f, 0.44f, 0.72f), 0.10f + 0.05f * pulse);
            }
        }

        private void PresentMonsterExhaustion(GameObject view, ActorRecord actor, bool carried = false, SalamanderSpriteView salamander = null)
        {
            if (!view) return;
            PresentFrogForm(view, actor);
            bool exhausted = !carried && MonsterExhausted(actor);
            bool sleeping = exhausted || (!carried && actor != null && Combat.HasStatus(actor, StatusId.SLEEP));
            bool paralyzed = actor != null && Combat.HasStatus(actor, StatusId.PARALYSIS);
            if (salamander && !_frogViews.ContainsKey(view))
            {
                salamander.Sleeping = sleeping;
                PresentFallbackMonsterStatus(view, false, false, paralyzed);
                return;
            }
            var sprite = _frogViews.TryGetValue(view, out var form)
                ? form.Sprite : StatusSpriteView(view);
            if (sprite?.PresentStatus(sleeping, exhausted, paralyzed) == true ||
                StatusKewneView(view)?.PresentStatus(sleeping, exhausted, paralyzed) == true)
            {
                if (_exhaustedViews.TryGetValue(view, out var fallback)) fallback.Present(false, false, false);
                return;
            }

            PresentFallbackMonsterStatus(view, sleeping, exhausted, paralyzed);
        }

        // PresentMonsterExhaustion runs every frame for every creature; cache the component
        // lookups per view. Only found components are cached (a missing one is looked up again),
        // and a destroyed or deactivated one falls back to a fresh lookup, matching
        // GetComponentInChildren, which skips inactive objects. Cleared with the floor.
        private readonly Dictionary<GameObject, MonsterTurnSpriteView> _statusSpriteViews = new();
        private readonly Dictionary<GameObject, KewneSpriteView> _statusKewneViews = new();

        private MonsterTurnSpriteView StatusSpriteView(GameObject view)
        {
            if (_statusSpriteViews.TryGetValue(view, out var cached) && cached && cached.gameObject.activeInHierarchy)
                return cached;
            var found = view.GetComponentInChildren<MonsterTurnSpriteView>();
            if (found) _statusSpriteViews[view] = found; else _statusSpriteViews.Remove(view);
            return found;
        }

        private KewneSpriteView StatusKewneView(GameObject view)
        {
            if (_statusKewneViews.TryGetValue(view, out var cached) && cached) return cached;
            var found = view.GetComponent<KewneSpriteView>();
            if (found) _statusKewneViews[view] = found; else _statusKewneViews.Remove(view);
            return found;
        }

        private void ClearStatusViewCache()
        {
            _statusSpriteViews.Clear();
            _statusKewneViews.Clear();
        }

        private void PresentFallbackMonsterStatus(GameObject view, bool sleeping, bool exhausted, bool paralyzed)
        {
            if (!_exhaustedViews.TryGetValue(view, out var effect))
            {
                if (!sleeping && !paralyzed) return;
                effect = view.AddComponent<MonsterExhaustedView>();
                _exhaustedViews.Add(view, effect);
            }
            effect.Present(sleeping, exhausted, paralyzed);
        }
    }
}
