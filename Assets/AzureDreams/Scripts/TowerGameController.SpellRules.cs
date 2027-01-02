using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Retail rules of the directly cast spells (decomp: dungeon/effect overlays, system/util.c get_random_scaled_value,
    /// effect/screen/change.c; numbers cross-checked with Documentation/References/AD_Maths.docx). Spell ids run in
    /// threes: fire, water, wind.
    /// </summary>
    public sealed partial class TowerGameController
    {
        /// <summary>Spell level of a thrown ball. Retail marks it 0xFF: level 30 for effects, four times Koh's level for damage.</summary>
        private const int BallCastLevel = 255;

        private static int SpellVariant(int spell) => (spell - 1) % 3; // 0 fire, 1 water, 2 wind
        private static int SpellEffectLevel(int level) => level == BallCastLevel ? 30 : level;
        // get_random_scaled_value: level / 4 + 0..3
        private int SpellRoll(int level) => SpellEffectLevel(level) / 4 + RollActorRange(4);

        private int SpellDamageLevel(ActorRecord caster, int level) => level == BallCastLevel
            ? Mathf.Clamp(4 * _playerActor.Level, 0, 99) : EffectiveSpellLevel(caster, level);

        /// <summary>Every hit roll is "random % target luck &lt; chance"; a thrown ball never misses.</summary>
        private bool SpellHits(ActorRecord target, int chance) =>
            chance >= BallCastLevel || TargetLuck(target) <= 0 || RollActorRange(TargetLuck(target)) < chance;

        /// <summary>apply_attack_power_and_element_effects: the matching wall quarters the power and cancels the affinity.</summary>
        private static int SpellDamage(ActorRecord target, int power, int spellLevel, int element, int targetElements)
        {
            int total = 2 * (power + spellLevel), affinity = 0;
            for (int bit = 1; bit <= 4; bit <<= 1)
            {
                if ((element & bit) == 0) continue;
                if (Combat.HasStatus(target, Elements.ProtectingStatusId(bit))) total >>= 2;
                else affinity += Elements.AffinitySpell(bit, targetElements);
            }
            int adjust = total * affinity;
            if (adjust < 0) adjust = -((-adjust) / 4);
            return Mathf.Max(1, (total + adjust - Combat.EffectiveDefense(target)) / 2);
        }

        // ----- DeWall / DeMirror -------------------------------------------------------------

        /// <summary>The first ally straight ahead receives the ward; with nobody there, whoever casts it keeps it.</summary>
        private ActorRecord WardRecipient(ActorRecord caster, Vector2Int from, Vector2Int direction, out Vector2Int cell)
        {
            cell = from;
            for (int step = 1; step <= 16; step++)
            {
                var next = from + direction * step;
                if (!FamiliarHasSight(from + direction * (step - 1), next) || CreatureAt(next) >= 0) break;
                ActorRecord ally = next == _playerCell ? _playerActor : _familiar && next == _familiarCell ? _familiarActor :
                    _blueCollarAlly?.View && _blueCollarAlly.Cell == next ? _blueCollarAlly.Actor : null;
                if (ally == null || ally == caster) continue;
                cell = next;
                return ally;
            }
            return caster;
        }

        private void ApplyWall(ActorRecord target, int spell, int level) =>
            Status(target, WallProtectionStatus(spell), (sbyte)((SpellVariant(spell) == 1 ? 4 : 2) + SpellRoll(level)));

        private void ApplyMirror(ActorRecord target, int spell, int level)
        {
            int turns = (SpellVariant(spell) == 1 ? 4 : 2) + level / 4;
            // DeMirror returns everything, DeaMirror only wind spells, DeoMirror only water spells.
            int elements = SpellVariant(spell) switch { 0 => Element.Wind, 2 => Element.Water, _ => 7 };
            if (target == _playerActor) (_reflectionTurns, _reflectionElements) = (turns, elements);
            else _monsterMirrors[target] = (turns, elements);
            BenefitFlash(target);
            if (AssetMode.IsReimagined && _area == Area.Tower && target != null && !IsSubmerged(target) &&
                TowerViewOf(target) is { } view && view.activeInHierarchy)
            {
                var mirrorColor = elements == Element.Wind ? new Color(0.45f, 1f, 0.68f)
                    : elements == Element.Water ? new Color(0.45f, 0.88f, 1f)
                    : new Color(0.86f, 0.94f, 1f);
                AddDetail(view.transform.position + Vector3.up * 0.5f, Detail.Mirror, mirrorColor, 0.65f);
                PulseGlow(view.transform.position, mirrorColor, .5f);
            }
        }

        private int SpellMirrorTurns(ActorRecord actor) => actor == null ? 0 : actor == _playerActor ? _reflectionTurns :
            _monsterMirrors.TryGetValue(actor, out var mirror) ? mirror.Turns : 0;

        private bool SpellMirrorActive(ActorRecord actor, int element)
        {
            if (SpellMirrorTurns(actor) <= 0) return false;
            int elements = actor == _playerActor ? _reflectionElements : _monsterMirrors[actor].Elements;
            return (elements & element) != 0;
        }

        // ----- DeRock ------------------------------------------------------------------------

        /// <summary>Rock HP; it loses one every turn and can be broken by Koh's weapon.</summary>
        private int SpellRockHealth(int level) => Mathf.Min(255, 16 + level * 5 / 2 + RollActorRange(4));

        private bool CanTowerReachRock(Vector2Int cell) => TileDistance(_playerCell, cell) == 1 &&
            IceBlockIndexAt(cell) >= 0;

        private void StrikeSpellRock(Vector2Int cell, int damage)
        {
            int index = IceBlockIndexAt(cell);
            if (index < 0) return;
            var block = _iceBlocks[index];
            if (block.turns > damage)
            {
                _iceBlocks[index] = (block.cell, block.view, block.turns - damage);
                if (AssetMode.IsReimagined && block.view)
                {
                    var pos = block.view.transform.position + Vector3.up * 0.45f;
                    AddDetail(pos, Detail.Stone, new Color(0.72f, 0.86f, 0.96f), 0.36f);
                    if (ParticlesEnabled) SpawnFx(_fxDust, CellPosition(cell) + Vector3.up * 0.25f);
                    AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(block.view);
                    if (isActiveAndEnabled) StartCoroutine(ShakeSpellRock(block.view));
                }
            }
            else RemoveIceBlock(cell);
            PlayRetailSound(RetailSfx.Hit);
        }

        private static System.Collections.IEnumerator ShakeSpellRock(GameObject view)
        {
            if (!view) yield break;
            var origin = view.transform.position;
            const float duration = 0.14f;
            for (float t = 0f; t < duration && view; t += Time.deltaTime)
            {
                float decay = 1f - t / duration;
                float offset = Mathf.Sin(t * 70f) * 0.06f * decay;
                view.transform.position = origin + new Vector3(offset, 0f, -offset * 0.5f);
                yield return null;
            }
            if (view) view.transform.position = origin;
        }

        // ----- DeHeal / DeForth --------------------------------------------------------------

        private static bool IsCureSpell(int spell) => SpellFamily(spell) is 8 or 9;
        private static bool IsCureOrb(DungeonItemEntry item) => item?.Kind == ItemSystem.Kind.Ball && item.Subtype < BallSpellIds.Length &&
            IsCureSpell(BallSpellIds[item.Subtype]);
        private bool CommandCanTargetSelf => _selectedManualOrder == ManualOrder.Magic && IsCureSpell(_selectedCommandSpell);
        private bool _cureOrbOnSelf; // "Use on oneself": the next orb cast ignores whoever is in front

        private int SpellHealing(int spell, int level, int health)
        {
            int variant = SpellVariant(spell);
            if (SpellFamily(spell) == 9)
            {
                if (variant == 1) return 200;
                int strong = (variant == 0 ? 8 : 16) + SpellRoll(level);
                return (health & 1) == 0 ? strong : variant == 0 ? strong * 2 : strong + strong / 2;
            }
            int amount = (variant == 0 ? 4 : variant == 1 ? 16 : 8) + SpellRoll(level);
            // Retail adds a bonus read from the bits of the current HP.
            return variant switch
            {
                0 => (health & 1) != 0 ? amount + amount / 2 : amount,
                1 => (health & 2) != 0 ? amount + amount / 8 : amount,
                _ => (health & 4) != 0 ? amount + amount / 4 : amount
            };
        }

        // ----- LaDown / LeDown / LoDown ------------------------------------------------------

        private void ApplyDown(ActorRecord caster, ActorRecord target, int spell, int level)
        {
            if (ResistsDebuff(target)) return;
            int variant = SpellVariant(spell);
            bool hits = level == BallCastLevel || (variant == 2
                ? TargetLuck(target) <= 16 || RollActorRange(TargetLuck(target) - 16) < level - 1
                : SpellHits(target, level * 32));
            bool seen = !IsUnseenMonsterFight(caster, target);
            string name = TowerCombatName(target);
            if (!hits)
            {
                if (seen) { GuardFeedback(target, false); AddSpeciesMessage(SpellResisted(name)); }
                return;
            }
            if (variant == 2)
            {
                int before = target.Level;
                ChangeActorLevel(target, -1);
                if (seen && target.Level < before)
                {
                    PresentDownEffect(target, T("LV ↓", "NV ↓"));
                    AddSpeciesMessage(T($"{name} drops to level {target.Level}.", $"{name} caiu para o nível {target.Level}."));
                }
                return;
            }
            if (variant == 0) target.CurrentAttack = (byte)Mathf.Max(1, target.CurrentAttack / 2);
            else target.CurrentDefense = (byte)Mathf.Max(1, target.CurrentDefense / 2);
            if (seen)
            {
                PresentDownEffect(target, variant == 0 ? T("ATK ↓", "ATQ ↓") : "DEF ↓");
                AddSpeciesMessage(variant == 0
                    ? T($"{name}'s attack was cut in half.", $"O ataque de {name} caiu pela metade.")
                    : T($"{name}'s defense was cut in half.", $"A defesa de {name} caiu pela metade."));
            }
        }

        private void PresentDownEffect(ActorRecord target, string label)
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower || target == null || IsSubmerged(target)) return;
            var view = TowerViewOf(target);
            if (!view || !view.activeInHierarchy) return;
            var debuffColor = new Color(1f, 0.42f, 0.24f);
            AddDetail(view.transform.position + Vector3.up * 0.62f, Detail.Debuff, debuffColor, 0.72f);
            PulseGlow(view.transform.position, debuffColor, .5f);
            ShowCombatPopup(view, label, debuffColor, 0.9f);
        }

        private string SpellResisted(string name) => T($"The spell had no effect on {name}.", $"A magia não teve efeito em {name}.");

        // ----- Poison / LoBlind / LoBind / LoSleep -------------------------------------------

        private void ApplyDirectSpellStatus(ActorRecord caster, ActorRecord target, Vector2Int cell, int spell, int level, bool spread)
        {
            sbyte status = DirectSpellStatus(spell);
            if (target != null) Afflict(target);
            if (!spread || status != StatusId.POISON) return;
            int room = BellRoomAt(cell);
            if (room < 0) return;

            void InRoom(ActorRecord actor, Vector2Int position)
            {
                if (actor != target && BellRoomAt(position) == room) Afflict(actor);
            }

            if (_creatures.Exists(creature => creature.Actor == caster))
            {
                InRoom(_playerActor, _playerCell);
                if (_familiar) InRoom(_familiarActor, _familiarCell);
                foreach (var ally in _thrownEggs)
                    if (ally.View && ally.Turns > 0) InRoom(ally.Actor, ally.Cell);
            }
            else
                foreach (var creature in _creatures) InRoom(creature.Actor, creature.Cell);

            void Afflict(ActorRecord actor)
            {
                if (actor.Hp == 0 || IsSubmerged(actor)) return;
                int variant = SpellVariant(spell);
                int chance = level == BallCastLevel ? BallCastLevel : status switch
                {
                    StatusId.POISON => variant == 0 ? 32 : 16,
                    StatusId.SLEEP => 8, // roll_chance_and_run_action halves the 16 it receives
                    _ => 16
                };
                // LaBind only holds wind creatures and LeBind only fire ones.
                bool immune = status == StatusId.PARALYSIS && variant != 2 &&
                    (UnitElement(actor) & (variant == 0 ? Element.Wind : Element.Fire)) == 0;
                if (immune || !SpellHits(actor, chance))
                {
                    if (!IsUnseenMonsterFight(caster, actor)) { GuardFeedback(actor, false); AddSpeciesMessage(SpellResisted(TowerCombatName(actor))); }
                    return;
                }
                int turns = status switch
                {
                    StatusId.PARALYSIS => variant == 2 ? 4 : 2,
                    StatusId.POISON => 16 + SpellRoll(level),
                    _ => (variant == 2 ? 4 : 2) + SpellRoll(level)
                };
                Status(actor, status, (sbyte)turns, exactTurns: true);
            }
        }
    }
}
