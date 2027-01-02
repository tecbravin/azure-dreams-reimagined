using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Feeds the mirror on the water (Shaders/AzureWaterReflection.hlsl, Reimagined only): what the empty sky looks like
    /// here, and the pictures of Koh and Kewne, which are not in the scenery copy the shader reads.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly int WaterReflectId = Shader.PropertyToID("_AzureWaterReflect"), WaterSkyId = Shader.PropertyToID("_AzureWaterSky"),
            MirrorFootId = Shader.PropertyToID("_AzureMirrorFoot"), MirrorAxisId = Shader.PropertyToID("_AzureMirrorAxis"),
            MirrorCellId = Shader.PropertyToID("_AzureMirrorCell"), MirrorRectId = Shader.PropertyToID("_AzureMirrorRect"),
            MirrorTex0Id = Shader.PropertyToID("_AzureMirrorTex0"), MirrorTex1Id = Shader.PropertyToID("_AzureMirrorTex1");
        private readonly Vector4[] _mirrorFoot = new Vector4[2], _mirrorAxis = new Vector4[2], _mirrorCell = new Vector4[2], _mirrorRect = new Vector4[2];
        private KewneSpriteView _mirroredKewne;
        private SpriteRenderer _mirroredKewneBody;
        private float _waterReflect = -1f, _floorGloss = -1f;
        private static readonly int FloorGlossId = Shader.PropertyToID("_AzureFloorGloss");

        /// <summary>How much the floor of this tower floor mirrors (AzureFloorMirror.hlsl). Rough stone, soil and carpets: 0.</summary>
        internal static float FloorGloss(string textureSet) => textureSet switch
        {
            CrystalTextureSet => 1f,
            "tiles_t1" or "tiles_t2" or "tiles_v00" or "tiles_v01" => .8f, // chequered marble
            "tiles_v04" or "tiles_v06" or "tiles_v09" or "tiles_v12" or "tiles_v16" or "tiles_v20" => .55f, // glazed tiles
            _ => 0f
        };

        private static readonly int StonePatinaId = Shader.PropertyToID("_AzureStonePatina");
        private string _patinaSet;
        private void UpdateWaterReflection(bool waterInView)
        {
            float level = !waterInView || !AssetMode.IsReimagined ? 0f : MobileProfile.Active ? 1f : 2f;
            if (level != _waterReflect) Shader.SetGlobalFloat(WaterReflectId, _waterReflect = level);
            // Apart from the water's level: that one also asks for a copy of the whole frame, which floors do not need.
            var retail = _area == Area.Tower && !_interior ? _towerFloorLayout?.Retail : null;
            if (_patinaSet != retail?.TextureSet)
            {
                _patinaSet = retail?.TextureSet;
                Shader.SetGlobalVector(StonePatinaId, _patinaSet switch
                {
                    DeepForestTextureSet => new Vector4(.55f, 1.08f, .42f, .85f),
                    VolcanicTextureSet => new Vector4(.95f, .57f, .38f, .72f),
                    CrystalTextureSet => new Vector4(.82f, 1.1f, 1.25f, .78f),
                    _ => new Vector4(.92f, .81f, .7f, .55f)
                });
            }
            float gloss = retail != null && AssetMode.IsReimagined && !MobileProfile.Active ? FloorGloss(retail.TextureSet) : 0f;
            if (gloss != _floorGloss) Shader.SetGlobalFloat(FloorGlossId, _floorGloss = gloss);
            if (level == 0f && gloss == 0f) return;

            Color sky;
            if (_area == Area.Tower) sky = new Color(.10f, .09f, .15f, .35f); // the shaft's dark walls
            else if (_interior) sky = new Color(.72f, .84f, .88f, .3f);
            else
            {
                // Golden towards dusk, like the town's light.
                float dusk = Mathf.SmoothStep(0f, 1f, (_timeOfDaySeconds / 60f - 10f) / 8f);
                sky = Color.Lerp(new Color(.42f, .68f, .96f), new Color(.98f, .74f, .52f), dusk);
                sky.a = .7f;
            }
            Shader.SetGlobalVector(WaterSkyId, sky);

            MirrorActor(0, _kohSprite && !_ridingAuraBike ? _kohSprite.GroundContactSprite : null);
            var kewne = _townKewne;
            if (!kewne && _area == Area.Tower && _familiar) kewne = _mirroredKewne && _mirroredKewne.gameObject == _familiar
                ? _mirroredKewne : _familiar.GetComponent<KewneSpriteView>();
            if (kewne != _mirroredKewne)
            {
                _mirroredKewne = kewne;
                _mirroredKewneBody = kewne ? kewne.GetComponentInChildren<SpriteRenderer>() : null;
            }
            MirrorActor(1, _mirroredKewneBody);
            Shader.SetGlobalVectorArray(MirrorFootId, _mirrorFoot);
            Shader.SetGlobalVectorArray(MirrorAxisId, _mirrorAxis);
            Shader.SetGlobalVectorArray(MirrorCellId, _mirrorCell);
            Shader.SetGlobalVectorArray(MirrorRectId, _mirrorRect);
        }

        private void MirrorActor(int slot, SpriteRenderer body)
        {
            var frame = body && body.enabled && !body.forceRenderingOff && body.gameObject.activeInHierarchy ? body.sprite : null;
            if (!frame || MonsterPalettes.IsSingleChannel(frame.texture)) { _mirrorFoot[slot] = default; return; }
            var texture = frame.texture;
            var at = body.transform;
            var scale = at.lossyScale;
            var right = at.right; right.y = 0f; right.Normalize();
            Rect rect = frame.rect;
            float unit = 1f / frame.pixelsPerUnit, sx = Mathf.Abs(scale.x) * unit, sy = Mathf.Abs(scale.y) * unit;
            bool flip = body.flipX ^ scale.x < 0f;
            var foot = at.position;
            _mirrorFoot[slot] = new Vector4(foot.x, foot.y, foot.z, 1f);
            _mirrorAxis[slot] = new Vector4(right.x, right.z, (flip ? -1f : 1f) / (rect.width * sx), 1f / (rect.height * sy));
            _mirrorCell[slot] = new Vector4(-frame.pivot.x * sx, -frame.pivot.y * sy, 0f, 0f);
            float u = 1f / texture.width, v = 1f / texture.height;
            _mirrorRect[slot] = new Vector4(rect.x * u, rect.y * v, rect.width * u, rect.height * v);
            Shader.SetGlobalTexture(slot == 0 ? MirrorTex0Id : MirrorTex1Id, texture);
        }
    }
}
