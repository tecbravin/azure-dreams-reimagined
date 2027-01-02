using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Golem rocket punch, Tyrant berserk, Killer psyched-up strike and Stealth invisibility.
    // Odds, costs and conditions come from the decomp (Documentation/MonsterTraitsAndAbilities.md).
    // Stealth invisibility (stealth/start_actor_reaction_step.c, update_entity_callbacks_and_floor.c): lasts until the
    // floor's monsters are revealed (Monster Loupe / Star Glasses); attacking or damage do not reveal it.
    // Rocket-punch effect: native animation entry0x3F, rendered by GolemRocketPunchView.
    public sealed partial class TowerGameController
    {
        private const int BerserkNum = 1, BerserkDen = 1;
        private const int PsychedNum = 1, PsychedDen = 1;
        private const int GolemPunchRange = 8;
        private const int BerserkMp = 8, PsychedMp = 16, GolemPunchMp = 8, VanishMp = 8;
        private readonly HashSet<ActorRecord> _invisibleActors = new();
        // Tyrant berserk form (tyrant/run_the_actor_s_eight_step_sink_animation...: action flag 0x8000). Entered once
        // as its own action (two hops, sound 0x51C, "went berserk"); afterwards every strike uses the berserk
        // wind-up and costs 8 MP instead of 1 (advance_a_timed_actor_animation_applies_completion_effects.c).
        // The native strike damage is not multiplied.
        // It wears off after 8..15 turns (status 0x1A).
        private readonly Dictionary<ActorRecord, int> _berserkActors = new();

        private bool IsBerserk(ActorRecord actor) => actor != null && _berserkActors.ContainsKey(actor);

        private bool BeginTyrantBerserk(ActorRecord actor, GameObject view, Vector2Int direction)
        {
            if (actor == null || IsBerserk(actor)) return false;
            RevertManoevaDisguise(actor);
            QueueMonsterSpriteAction(view, direction, casting: true, sound: (RetailSfx)0x51C);
            _berserkActors[actor] = 8 + RollActorRange(8);
            if (AssetMode.IsReimagined && _area == Area.Tower && view)
            {
                var crimson = new Color(1f, 0.26f, 0.08f);
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(view, crimson);
                AddDetail(view.transform.position + Vector3.up * 0.5f, Detail.Fire, crimson, 0.65f);
                PulseGlow(view.transform.position, crimson, .7f, .8f);
                ShakeCamera(0.06f, 0.16f);
            }
            AddSpeciesMessage(T($"{TowerCombatName(actor)} went berserk!", $"{TowerCombatName(actor)} ficou furioso!"));
            return true;
        }

        private bool IsInvisible(ActorRecord actor) => actor != null && _invisibleActors.Contains(actor);

        private GameObject ActorView(ActorRecord actor)
        {
            int enemy = CreatureIndexOf(actor);
            if (enemy >= 0) return _creatures[enemy].View;
            if (_familiar && actor == _familiarActor) return _familiar;
            return _blueCollarAlly?.Actor == actor ? _blueCollarAlly.View : null;
        }

        private void SetInvisible(ActorRecord actor, bool invisible)
        {
            if (actor == null) return;
            if (invisible) _invisibleActors.Add(actor); else _invisibleActors.Remove(actor);
            var view = ActorView(actor);
            if (view && view.GetComponentInChildren<MonsterTurnSpriteView>() is { } sprite)
                sprite.SetGhost(invisible ? 0.3f : 1f);
        }

        private void RevealActor(ActorRecord actor)
        {
            if (!IsInvisible(actor)) return;
            SetInvisible(actor, false);
            if (AssetMode.IsReimagined && _area == Area.Tower && ActorView(actor) is { } view && view.activeInHierarchy)
            {
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(view, new Color(0.75f, 0.92f, 1f));
                if (ParticlesEnabled) SpawnFx(_fxMagic, view.transform.position + Vector3.up * 0.35f);
            }
        }

        private void MaybeSpawnInvisible(CreatureState creature)
        {
            // stealth spawn factories: mode (rng&3)==0 starts invisible; a floor whose monsters are revealed
            // fades it back in at once (update_entity_callbacks_and_floor.c, dungeon_floor_flags & 4).
            if ((MonsterSpecies)creature.Actor.Species == MonsterSpecies.STEALTH && RollSpawnRange(4) == 0 && !_seeMonsters)
                SetInvisible(creature.Actor, true);
        }

        // Native Stealth invisibility only ends when the floor's monsters are revealed (Monster Loupe / Star Glasses:
        // FLOOR_MONSTERS_VISIBLE). Attacking or taking damage does not reveal it (effect/screen/change.c treats an
        // invisible Stealth as a normal attacker).
        private void RevealAllInvisible()
        {
            if (_invisibleActors.Count == 0) return;
            foreach (var actor in new List<ActorRecord>(_invisibleActors)) RevealActor(actor);
        }

        private bool TryVanish(ActorRecord actor, GameObject view, Vector2Int direction)
        {
            if (IsInvisible(actor) || !SpendMonsterMp(actor, VanishMp * 256)) return false;
            RevertManoevaDisguise(actor);
            QueueMonsterSpriteAction(view, direction, casting: true);
            SetInvisible(actor, true);
            if (AssetMode.IsReimagined && _area == Area.Tower && view && ParticlesEnabled)
                SpawnFx(AssetMode.Load<GameObject>("FX/FX_Smoke"), view.transform.position + Vector3.up * 0.25f);
            AddSpeciesMessage(T($"{TowerCombatName(actor)} vanished!", $"{TowerCombatName(actor)} sumiu de vista!"));
            return true;
        }

        // Wild attack: one-time species unlock, Tyrant 1/32 (8 MP), Killer 1/64 (16 MP), otherwise 1 MP.
        // A Stealth that strikes is revealed. Returns the damage ratio, MP and sound for this strike.
        private (int Num, int Den, int Mp, int Sound) PrepareWildStrike(CreatureState creature, bool aware, bool confused, bool basicOnly = false)
        {
            var actor = creature.Actor;
            string name = TowerCombatName(actor);
            if (!basicOnly && !confused && actor.MpRaw > 0)
            {
                switch ((MonsterSpecies)actor.Species)
                {
                    case MonsterSpecies.TYRANT when IsBerserk(actor):
                        return (BerserkNum, BerserkDen, BerserkMp * 256, 0x809);
                    case MonsterSpecies.KILLER when RollSpeciesAiOnce(actor, 64):
                        AddSpeciesMessage(T($"{name} is psyched up!", $"{name} está empolgado!"));
                        AddSpeciesMessage(T($"{name} revealed its true power!", $"{name} revelou seu verdadeiro poder!"));
                        return (PsychedNum, PsychedDen, PsychedMp * 256, 0x606);
                }
            }
            if (IsInvisible(actor))
                AddSpeciesMessage(T($"{name} struck from the shadows!", $"{name} atacou das sombras!"));
            return (1, 1, 256, 0);
        }

        // ----- Golem rocket punch -------------------------------------------------------------

        private bool GolemPunchPathClear(Vector2Int from, Vector2Int to)
        {
            if (Mathf.Abs(TowerTileHeight(to) - TowerTileHeight(from)) > HeightRiseLimit) return false;
            var direction = new Vector2Int(Math.Sign(to.x - from.x), Math.Sign(to.y - from.y));
            for (var cell = from; cell != to; cell += direction)
            {
                var next = cell + direction;
                if (!HasTowerPassage(cell, direction) || (next != to && BellCellOccupied(next))) return false;
            }
            return true;
        }

        private bool QueueGolemPunch(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction)
        {
            direction = new Vector2Int(Math.Sign(direction.x), Math.Sign(direction.y));
            if (direction == Vector2Int.zero || !HasTowerPassage(from, direction)) return false;
            bool wild = CreatureIndexOf(caster) >= 0;
            ActorRecord victim = null;
            Vector2Int hitCell = from;
            for (int i = 0; i < GolemPunchRange && HasTowerPassage(hitCell, direction); i++)
            {
                hitCell += direction;
                if (!TryActorAt(hitCell, caster, out var candidate)) continue;
                if ((CreatureIndexOf(candidate) < 0) == wild && !IsSubmerged(candidate) && !(wild && IsSacredTile(hitCell)))
                    victim = candidate;
                break;
            }
            if (!QueueSpeciesAbility(caster, view, direction, GolemPunchMp, 0x808, true, () =>
                {
                    if (victim != null && !IsSubmerged(victim))
                        PlayRetailSound((RetailSfx)0x80B, at: CellPosition(hitCell));
                })) return false;
            string name = TowerCombatName(caster);
            AddSpeciesMessage(T($"{name} fired a rocket punch.", $"{name} disparou um soco à distância."));
            if (victim != null)
            {
                // golem/advance_multi_stage_actor_effect.c: normal physical attack resolution.
                // The thrown fist counts as weapon power 8 (AD_Maths 2.21), 4 more than Golem's ordinary punch.
                int damage = WithItemCombatEffects(caster, caster.CurrentAttack + 4,
                    victim, hitCell - direction, hitCell);
                QueueAbilityDamage(caster, victim, damage, UnitElement(caster));
            }
            BeginGolemPresentation(view, from, direction);
            return true;
        }
    }
}
