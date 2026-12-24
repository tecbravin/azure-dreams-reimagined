using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // What a disguised Manoeva looks like: the copied monster (its colours and equipment included) or item stands
        // in its place until RevertManoevaDisguise. The Manoeva's own renderers are only switched off meanwhile.
        private readonly Dictionary<ActorRecord, (GameObject Form, Renderer[] Hidden)> _manoevaForms = new();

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
            form.transform.position = view.transform.position;
            var facing = view.GetComponentInChildren<MonsterTurnSpriteView>(true);
            var sprite = form.GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (facing && sprite) sprite.FaceDirection(facing.Facing);
            else if (facing && form.TryGetComponent<KewneSpriteView>(out var kewne)) kewne.Face(facing.Facing);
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
            form.transform.SetParent(view.transform, true);
            _manoevaForms[actor] = (form, hidden);
            if (Application.isPlaying) SpawnFx(_fxMagic, view.transform.position);
        }

        private void RemoveManoevaForm(ActorRecord actor)
        {
            if (!_manoevaForms.Remove(actor, out var worn)) return;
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
                    RevertManoevaDisguise(actor);
                    return; // the collection changed; another one waits for the next frame
                }
        }
    }
}
