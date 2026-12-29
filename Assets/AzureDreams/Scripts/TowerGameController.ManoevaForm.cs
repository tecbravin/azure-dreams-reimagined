using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // What a disguised Manoeva looks like: the copied monster (its colours and equipment included) or item stands
        // in its place until RevertManoevaDisguise / RevertManoevaCopy. The Manoeva's own renderers are only switched off meanwhile.
        private readonly Dictionary<ActorRecord, (GameObject Form, Renderer[] Hidden)> _manoevaForms = new();
        private readonly Dictionary<GameObject, (MonsterTurnSpriteView Sprite, KewneSpriteView Kewne)> _manoevaSprites = new();

        private const int ManoevaCopyMp = 4;

        private sealed class ManoevaCopiedForm
        {
            internal int Species;
            internal bool HasLearnedSkill;
            internal readonly List<(int Spell, int Level)> Spells = new();
        }

        // Familiar Manoeva's Copy (4 MP): stays transformed and grants the copied monster's species ability,
        // learned skill and spells without changing Manoeva's stats, until Revert Form (0 MP) is used.
        private readonly Dictionary<ActorRecord, ManoevaCopiedForm> _manoevaCopied = new();

        private bool IsManoevaCopied(ActorRecord actor) => actor != null && _manoevaCopied.ContainsKey(actor);

        private int EffectiveSpecies(ActorRecord actor) =>
            actor != null && _manoevaCopied.TryGetValue(actor, out var copied) ? copied.Species : actor?.Species ?? 0;

        private ActorRecord ManoevaCopyTarget(ActorRecord manoeva, Vector2Int from, Vector2Int direction)
        {
            var front = from + direction;
            if (!TryActorAt(front, manoeva, out var target) || CreatureIndexOf(target) < 0 ||
                !CanStrike(from, front) || IsSubmerged(target) || IsObstacle(target) ||
                !IsTowerMonster(target.Species) || target.Species == (byte)MonsterSpecies.MANOEVA)
                return null;
            return target;
        }

        private bool QueueManoevaCopy(ActorRecord actor, GameObject view, Vector2Int from, Vector2Int direction)
        {
            var target = ManoevaCopyTarget(actor, from, direction);
            if (target == null) return false;
            return QueueSpeciesAbility(actor, view, direction, ManoevaCopyMp, (int)RetailSfx.Spell, true, () =>
            {
                if (actor.Hp == 0 || target.Hp == 0) return;
                RemoveManoevaForm(actor);
                var form = new ManoevaCopiedForm
                {
                    Species = target.Species,
                    HasLearnedSkill = HasLearnedSkill(target)
                };
                var copiedSpells = new List<(int Spell, int Level)>(MaxFamiliarSpells);
                FillFamiliarSpellList(target, copiedSpells);
                form.Spells.AddRange(copiedSpells);
                _manoevaCopied[actor] = form;
                ShowManoevaAsMonster(actor, target);
                var copiedName = TowerCombatName(target);
                AddSpeciesMessage(T($"{TowerCombatName(actor)} copied {copiedName}!",
                    $"{TowerCombatName(actor)} copiou {copiedName}!"));
            });
        }

        private bool RevertManoevaCopy(ActorRecord actor)
        {
            if (actor == null || !_manoevaCopied.Remove(actor)) return false;
            _pendingFamiliarSpells.Remove(actor);
            RemoveManoevaForm(actor);
            var name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} returned to its original form!", $"{name} voltou à forma original!"));
            return true;
        }

        private void ShowManoevaAsMonster(ActorRecord actor, ActorRecord copied)
        {
            var view = TowerViewOf(actor);
            if (!view) return;
            var species = (MonsterSpecies)copied.Species;
            // Wild monsters usually keep the enemy colours, so the colour comes from the copied view.
            var model = TowerViewOf(copied);
            var source = model ? model.GetComponentInChildren<MonsterTurnSpriteView>(true) : null;
            var form = SpawnActor(MonsterPrefab(species), new Vector2Int(actor.TileX, actor.TileY), $"Manoeva as {species}",
                species: (int)species, palette: source ? source.PaletteVariant : MonsterPaletteVariant.Enemy, actionAtlas: EnemyTrollActionAtlas(copied));
            if (!form) return;
            foreach (var collider in form.GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (form.TryGetComponent<ActorLocomotionView>(out var formLocomotion)) formLocomotion.enabled = false;
            var facing = view.GetComponentInChildren<MonsterTurnSpriteView>(true);
            var sprite = form.GetComponentInChildren<MonsterTurnSpriteView>(true);
            var kewne = form.GetComponent<KewneSpriteView>();
            if (sprite)
            {
                if (facing) { sprite.PlaybackSpeed = facing.PlaybackSpeed; sprite.FaceDirection(facing.Facing); }
                if (view.TryGetComponent<ActorLocomotionView>(out var viewLocomotion))
                {
                    sprite.BindLocomotion(viewLocomotion);
                    viewLocomotion.CopiedSprite = sprite;
                    viewLocomotion.CopiedKewne = null;
                }
            }
            else if (kewne)
            {
                if (facing) kewne.Face(facing.Facing);
                if (view.TryGetComponent<ActorLocomotionView>(out var viewLocomotion))
                {
                    viewLocomotion.CopiedSprite = null;
                    viewLocomotion.CopiedKewne = kewne;
                }
            }
            if (sprite || kewne) _manoevaSprites[view] = (sprite, kewne);
            WearManoevaForm(actor, view, form);
        }

        private void ShowManoevaAsItem(ActorRecord actor, DungeonItemEntry item)
        {
            var view = TowerViewOf(actor);
            if (!view) return;
            var form = CreateGroundItemView(new Vector2Int(actor.TileX, actor.TileY), item);
            if (!form) return;
            foreach (var collider in form.GetComponentsInChildren<Collider>()) collider.enabled = false;
            WearManoevaForm(actor, view, form);
        }

        private void WearManoevaForm(ActorRecord actor, GameObject view, GameObject form)
        {
            var hidden = System.Array.FindAll(view.GetComponentsInChildren<Renderer>(), renderer => !renderer.forceRenderingOff);
            foreach (var renderer in hidden) renderer.forceRenderingOff = true;
            form.transform.SetParent(view.transform, false);
            form.transform.localPosition = Vector3.zero;
            form.transform.localRotation = Quaternion.identity;
            _manoevaForms[actor] = (form, hidden);
            if (Application.isPlaying) SpawnFx(_fxMagic, view.transform.position);
        }

        private void RemoveManoevaForm(ActorRecord actor)
        {
            if (!_manoevaForms.Remove(actor, out var worn)) return;
            var view = TowerViewOf(actor);
            if (view)
            {
                _manoevaSprites.Remove(view);
                if (view.TryGetComponent<ActorLocomotionView>(out var locomotion))
                {
                    locomotion.CopiedSprite = null;
                    locomotion.CopiedKewne = null;
                }
            }
            foreach (var renderer in worn.Hidden)
                if (renderer) renderer.forceRenderingOff = false;
            if (!worn.Form) return;
            if (Application.isPlaying) SpawnFx(_fxMagic, worn.Form.transform.position);
            worn.Form.SetActive(false);
            RemoveGenerated(worn.Form);
        }

        /// <summary>The frog form replaces whatever the unit was showing.</summary>
        private void DropManoevaFormOfFrogs()
        {
            foreach (var actor in _manoevaForms.Keys)
                if (IsFrog(actor))
                {
                    if (!RevertManoevaCopy(actor)) RevertManoevaDisguise(actor);
                    return; // the collection changed; another one waits for the next frame
                }
        }
    }
}
