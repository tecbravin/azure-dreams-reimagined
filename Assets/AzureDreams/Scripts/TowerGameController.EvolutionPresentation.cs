using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// A familiar evolving, as in the original (Kid's advance_actor_replacement_sequence, blend_effect_channels_to_gray,
    /// create_randomly_rotated_offset_effect, animate_effect_colors; art and CD recording by Tools/extract_evolution_effect.py):
    /// it turns to the camera, which closes in; the world dims to a quarter in 16 ticks, keeping only the colour of its genus;
    /// the recording starts, seven spinning stars burn over it and the monster whitens, grows as a silhouette and comes out
    /// as the new form in 20 cels; the light returns in 16 ticks. The original has a drawn animation of Kid, Arachne and the
    /// others changing: here the same steps are made with the two monsters' own sprites, in both styles.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float EvolutionTick = 1f / 30f, EvolutionCel = 4f / 60f; // game ticks; drawn cels hold 4 frames
        private const int EvolutionTurnTicks = 4, EvolutionDimTicks = 16, EvolutionCels = 20, EvolutionStarTicks = 65;
        // Cels of the drawn animation: 0-4 whitening, 5-13 plain silhouette (9 is pure white), 14-18 the colours return.
        private const float EvolutionSilhouette = 5f, EvolutionSwap = 9f, EvolutionReveal = 14f, EvolutionShown = 19f;
        private const float EvolutionCameraDistance = 0.75f; // select_nearby_target_and_initialize_slot(.., 8, 0x300)
        private const int EvolutionVeilOrder = 400;

        private int _familiarEvolutionsPlaying, _familiarEvolutionVersion;
        private GameObject _evolvingView; // on stage: the camera frames it and a second evolution waits

        /// <summary>View tint of the genus: actor_effect_color_targets 0x20 / 0x80 over a neutral 0x80.</summary>
        private static Color EvolutionDim(int element) => new(
            element == AzureDreams.Core.Element.Fire ? 1f : .25f, element == AzureDreams.Core.Element.Wind ? 1f : .25f,
            element == AzureDreams.Core.Element.Water ? 1f : .25f);

        /// <summary>How plain the monster is at this cel: 0 its own colours, 1 a silhouette.</summary>
        private static float EvolutionWhiteness(float cel) => cel < EvolutionReveal
            ? Mathf.Clamp01(cel / EvolutionSilhouette)
            : 1f - Mathf.Clamp01((cel - EvolutionReveal) / (EvolutionShown - EvolutionReveal));

        /// <summary>Silhouette colour: a light tone of the genus that turns pure white at the change.</summary>
        private static Color EvolutionLight(int element, float cel)
        {
            var tone = element == AzureDreams.Core.Element.Fire ? new Color(.93f, .93f, .42f) :
                element == AzureDreams.Core.Element.Water ? new Color(1f, .7f, 1f) :
                element == AzureDreams.Core.Element.Wind ? new Color(.75f, 1f, .75f) : new Color(.9f, .9f, .9f);
            return Color.Lerp(Color.white, tone, Mathf.Clamp01(Mathf.Abs(cel - EvolutionSwap) / 4f));
        }

        /// <summary>Red, green (= blue) of a star at a tick of its life.</summary>
        private static Vector2 EvolutionStarColor(float tick)
        {
            const float red = 0x70 / 128f, low = 0x10 / 128f;
            float left = EvolutionStarTicks - tick;
            if (left >= 51f) { float rise = Mathf.Clamp01(tick / 14f); return new Vector2(red * rise, low * rise); }
            float white = Mathf.Lerp(low, red, Mathf.Clamp01((25f - left) / 9f));
            return new Vector2(red, white) * Mathf.Clamp01((left - 8f) / 8f);
        }

        private Vector3 FrameEvolution(Vector3 target) =>
            _evolvingView ? _evolvingView.transform.position - Vector3.up * TownActorFootOffset : target;

        private float EvolutionZoom => _evolvingView ? EvolutionCameraDistance : 1f;

        private IEnumerator PresentFamiliarEvolution(GameObject previous, GameObject evolved, int element)
        {
            if (!previous || !evolved) yield break;
            int version = _familiarEvolutionVersion;
            _familiarEvolutionsPlaying++;
            var newRenderers = evolved.GetComponentsInChildren<Renderer>(true);
            var newHidden = System.Array.ConvertAll(newRenderers, renderer => renderer.forceRenderingOff);
            Vector3 newPosition = evolved.transform.position, newScale = evolved.transform.localScale;
            Vector3 oldPosition = previous.transform.position, oldScale = previous.transform.localScale;
            var facing = EvolvingFacing(previous);
            FaceEvolving(evolved, facing);
            var orders = new List<(SpriteRenderer Sprite, int Order)>();
            var owned = new List<Object>();
            bool onStage = false;
            bool Alive() => previous && evolved && version == _familiarEvolutionVersion;
            foreach (var renderer in newRenderers) renderer.forceRenderingOff = true;
            try
            {
                while (_evolvingView) // two familiars reached the level in the same turn
                {
                    if (!Alive()) yield break;
                    yield return null;
                }
                _evolvingView = evolved;
                onStage = true;
                previous.GetComponent<ActorLocomotionView>()?.Present(Vector3.zero, 0f, false);
                evolved.GetComponent<ActorLocomotionView>()?.Present(Vector3.zero, 0f, false);
                var front = _gameCamera ? -_gameCamera.transform.forward : Vector3.back;
                front.y = 0f;
                FaceEvolving(previous, front.normalized);
                FaceEvolving(evolved, front.normalized);
                foreach (var view in new[] { previous, evolved })
                    foreach (var sprite in view.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        orders.Add((sprite, sprite.sortingOrder));
                        sprite.sortingOrder += EvolutionVeilOrder + 20; // stays lit over the dimmed world, in front of the stars
                    }
                var sound = AssetMode.Load<AudioClip>("Tower/Retail/Evolution/Sound");
                if (sound && sound.loadState == AudioDataLoadState.Unloaded) sound.LoadAudioData();
                var veil = CreateEvolutionVeil(owned);

                for (float t = 0f; t < EvolutionTurnTicks * EvolutionTick; t += Time.unscaledDeltaTime)
                {
                    if (!Alive()) yield break;
                    yield return null;
                }
                var dim = EvolutionDim(element);
                for (float t = 0f; t < EvolutionDimTicks * EvolutionTick; t += Time.unscaledDeltaTime)
                {
                    if (!Alive()) yield break;
                    TintEvolutionVeil(veil, Color.Lerp(Color.white, dim, Mathf.SmoothStep(0f, 1f, t / (EvolutionDimTicks * EvolutionTick))));
                    yield return null;
                }

                if (sound) PlayRetailClip(sound, 0.65f);
                var stars = CreateEvolutionStars(evolved, owned);
                if (AssetMode.IsReimagined && stars.Length > 0)
                    StartCoroutine(SpellLightFlash(stars[0].transform.position, new Color(1f, .65f, .27f), 1.6f));
                float growth = Mathf.Clamp(EvolutionHeight(evolved) / Mathf.Max(.1f, EvolutionHeight(previous)), .6f, 1.7f);
                float change = EvolutionCels * EvolutionCel, end = Mathf.Max(EvolutionStarTicks * EvolutionTick, change + EvolutionDimTicks * EvolutionTick);
                for (float t = 0f; t < end; t += Time.unscaledDeltaTime)
                {
                    if (!Alive()) yield break;
                    float cel = Mathf.Min(t / EvolutionCel, EvolutionCels - 1f);
                    bool changed = cel >= EvolutionSwap;
                    // The silhouette grows from one size to the other; the swap happens halfway, when both are plain white.
                    float grown = Mathf.Pow(growth, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(EvolutionSilhouette, EvolutionReveal - 1f, cel)));
                    ScaleEvolving(previous, oldPosition, oldScale, grown);
                    ScaleEvolving(evolved, newPosition, newScale, grown / growth);
                    foreach (var renderer in previous.GetComponentsInChildren<Renderer>()) renderer.forceRenderingOff = changed;
                    for (int i = 0; i < newRenderers.Length; i++)
                        if (newRenderers[i]) newRenderers[i].forceRenderingOff = !changed || newHidden[i];
                    float white = EvolutionWhiteness(cel);
                    if (white > 0f) Rendering.ActorSpriteDepth.Glow(changed ? evolved : previous, EvolutionLight(element, cel), white);
                    PresentEvolutionStars(stars, t / EvolutionTick);
                    TintEvolutionVeil(veil, Color.Lerp(dim, Color.white, Mathf.SmoothStep(0f, 1f, (t - change) / (EvolutionDimTicks * EvolutionTick))));
                    yield return null;
                }
            }
            finally
            {
                foreach (var item in owned) if (item) Destroy(item);
                foreach (var (sprite, order) in orders) if (sprite) sprite.sortingOrder = order;
                for (int i = 0; i < newRenderers.Length; i++)
                    if (newRenderers[i]) newRenderers[i].forceRenderingOff = newHidden[i];
                if (evolved)
                {
                    evolved.transform.localScale = newScale;
                    if (onStage) { evolved.transform.position = newPosition; FaceEvolving(evolved, facing); }
                }
                if (previous) { previous.SetActive(false); RemoveGenerated(previous); }
                if (onStage && (_evolvingView == evolved || !_evolvingView)) _evolvingView = null;
                if (version == _familiarEvolutionVersion)
                    _familiarEvolutionsPlaying = Mathf.Max(0, _familiarEvolutionsPlaying - 1);
            }
        }

        private static void FaceEvolving(GameObject view, Vector3 direction)
        {
            if (!view || direction.sqrMagnitude < .01f) return;
            var sprite = view.GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (sprite) sprite.FaceDirection(new Vector2(direction.x, direction.z));
            else if (view.TryGetComponent<KewneSpriteView>(out var kewne)) kewne.Face(new Vector2(direction.x, direction.z));
            else view.GetComponent<ActorLocomotionView>()?.FaceMonster(direction);
        }

        private static Vector3 EvolvingFacing(GameObject view)
        {
            var sprite = view.GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (sprite) return new Vector3(sprite.Facing.x, 0f, sprite.Facing.y);
            return view && view.TryGetComponent<KewneSpriteView>(out var kewne)
                ? new Vector3(kewne.Facing.x, 0f, kewne.Facing.y) : Vector3.zero;
        }

        // The actor's root is above its feet: the feet stay where they are.
        private static void ScaleEvolving(GameObject view, Vector3 position, Vector3 scale, float size)
        {
            view.transform.localScale = scale * size;
            view.transform.position = position + Vector3.up * (TownActorFootOffset * (size - 1f));
        }

        private static float EvolutionHeight(GameObject view)
        {
            float height = 0f;
            foreach (var sprite in view.GetComponentsInChildren<SpriteRenderer>(true))
                if (sprite.sprite && sprite.enabled) height = Mathf.Max(height, Rendering.SpriteCells.Of(sprite.sprite).size.y * Mathf.Abs(sprite.transform.lossyScale.y));
            return height > 0f ? height : 1f;
        }

        // Multiplies everything drawn before it (the whole world) by the tint; what is sorted after it keeps its light.
        private Material CreateEvolutionVeil(List<Object> owned)
        {
            var shader = AssetMode.Load<Shader>("Shaders/BellTint");
            if (!shader || !_gameCamera) return null;
            var material = new Material(shader) { hideFlags = HideFlags.DontSave, renderQueue = 3000 };
            var mesh = new Mesh { hideFlags = HideFlags.DontSave, name = "Evolution veil" };
            mesh.SetVertices(new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            var veil = new GameObject("Evolution veil") { hideFlags = HideFlags.DontSave };
            veil.transform.SetParent(_gameCamera.transform, false);
            float depth = _gameCamera.nearClipPlane * 1.5f + .05f;
            veil.transform.localPosition = Vector3.forward * depth;
            veil.transform.localScale = Vector3.one * (depth * Mathf.Tan(_gameCamera.fieldOfView * .5f * Mathf.Deg2Rad) * Mathf.Max(1f, _gameCamera.aspect) * 1.5f);
            veil.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = veil.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = EvolutionVeilOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            owned.Add(veil); owned.Add(mesh); owned.Add(material);
            TintEvolutionVeil(material, Color.white);
            return material;
        }

        private static void TintEvolutionVeil(Material veil, Color tint) { if (veil) veil.SetVector("_Gain", tint); }

        // Seven stars of 1/4 to 7/4 size, 40 units above the feet, blended at a quarter (PS1 mode 3).
        private SpriteRenderer[] CreateEvolutionStars(GameObject evolved, List<Object> owned)
        {
            var texture = AssetMode.Load<Texture2D>("Tower/Retail/Evolution/Star");
            if (!texture) return System.Array.Empty<SpriteRenderer>();
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 64f * texture.width / 62f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;
            owned.Add(sprite);
            var shader = AssetMode.Load<Shader>("Shaders/NativeAdditiveSprite");
            if (!shader) return System.Array.Empty<SpriteRenderer>();
            var material = new Material(shader) { hideFlags = HideFlags.DontSave };
            owned.Add(material);
            var stars = new SpriteRenderer[7];
            for (int i = 0; i < stars.Length; i++)
            {
                var star = new GameObject("Evolution star") { hideFlags = HideFlags.DontSave };
                star.transform.position = evolved.transform.position + Vector3.up * (40f / 64f - TownActorFootOffset);
                star.transform.localScale = Vector3.one * ((i + 1) * .25f);
                stars[i] = star.AddComponent<SpriteRenderer>();
                stars[i].sprite = sprite;
                stars[i].sharedMaterial = material;
                stars[i].sortingOrder = EvolutionVeilOrder + 1 + i;
                owned.Add(star);
            }
            PresentEvolutionStars(stars, 0f);
            return stars;
        }

        private void PresentEvolutionStars(SpriteRenderer[] stars, float tick)
        {
            var light = EvolutionStarColor(tick) * .25f;
            for (int i = 0; i < stars.Length; i++)
            {
                if (!stars[i]) continue;
                // 0x320 of a 0x1000 turn per tick, each from its own angle.
                float angle = i * 137.5f + (AssetMode.IsReimagined
                    ? tick * (5f + i * .86f)
                    : Mathf.Floor(tick) * 70.3125f);
                stars[i].transform.rotation = (_gameCamera ? _gameCamera.transform.rotation : Quaternion.identity) * Quaternion.Euler(0f, 0f, angle);
                if (i == 0) stars[i].sharedMaterial.SetColor("_Tint", new Color(light.x, light.y, light.y, 1f)); // a SpriteRenderer colour does not reach this shader
                stars[i].enabled = light.x > .001f;
            }
        }
    }
}
