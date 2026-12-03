using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        internal event System.Action InteriorObjectStyleRefreshed;
        private Texture2D[] _interiorObjectBaseTextures;
        private Shader[] _interiorObjectBaseShaders;
        private string[][] _interiorObjectBaseTexturePropertyNames;
        private Texture[][] _interiorObjectBaseTexturePropertyValues;
        private string _activeHomeWallpaperId;
        private static Shader _interiorObjectHdShader;

        /// <summary>Resolve a Redesigned replacement while retaining the captured texture as the Classic fallback.</summary>
        private Texture2D ResolveInteriorObjectTexture(Texture2D native)
        {
            if (!native || string.IsNullOrEmpty(interiorId)) return native;
            return AssetMode.Load<Texture2D>($"Town/InteriorObjects/{interiorId}/{native.name}") ?? native;
        }

        // A streamed object texture of this interior finished downloading: swap only the surfaces using it.
        private void OnStreamedTextureReady(string path)
        {
            if (!AssetMode.IsReimagined || _runtimeMaterials == null || _interiorObjectBaseTextures == null ||
                string.IsNullOrEmpty(interiorId)) return;
            string prefix = $"Town/InteriorObjects/{interiorId}/";
            if (!path.StartsWith(prefix, System.StringComparison.Ordinal)) return;
            string textureName = path.Substring(prefix.Length);
            bool changed = false;
            for (int i = 0; i < _runtimeMaterials.Length && i < _interiorObjectBaseTextures.Length; i++)
            {
                if (!_interiorObjectBaseTextures[i] || _interiorObjectBaseTextures[i].name != textureName) continue;
                ApplyInteriorObjectSurface(i);
                changed = true;
            }
            // Wallpaper is an authored room choice and must keep overriding the base wall crops.
            if (changed && !string.IsNullOrEmpty(_activeHomeWallpaperId)) ApplyHomeWallpaper(_activeHomeWallpaperId);
            if (changed) InteriorObjectStyleRefreshed?.Invoke();
        }

        /// <summary>Returns the captured/base source for a runtime material, even while it displays streamed HD art.</summary>
        internal bool TryGetNativeSurfaceTexture(Material runtimeMaterial, out Texture2D native)
        {
            native = null;
            if (!runtimeMaterial || _runtimeMaterials == null || _interiorObjectBaseTextures == null) return false;
            for (int i = 0; i < _runtimeMaterials.Length && i < _interiorObjectBaseTextures.Length; i++)
            {
                if (_runtimeMaterials[i] != runtimeMaterial || !_interiorObjectBaseTextures[i]) continue;
                native = _interiorObjectBaseTextures[i];
                return true;
            }
            return false;
        }

        private void RefreshInteriorObjectStyle()
        {
            if (_runtimeMaterials == null || _interiorObjectBaseTextures == null) return;
            for (int i = 0; i < _runtimeMaterials.Length; i++)
                ApplyInteriorObjectSurface(i);

            // Wallpaper is an authored room choice and must continue to override the base wall crops.
            if (!string.IsNullOrEmpty(_activeHomeWallpaperId)) ApplyHomeWallpaper(_activeHomeWallpaperId);
            InteriorObjectStyleRefreshed?.Invoke();
        }

        private void CacheInteriorObjectTextureProperties(int index, Material material)
        {
            if (material == null || _interiorObjectBaseTexturePropertyNames == null ||
                index < 0 || index >= _interiorObjectBaseTexturePropertyNames.Length) return;
            var names = material.GetTexturePropertyNames();
            var values = new Texture[names.Length];
            for (int i = 0; i < names.Length; i++) values[i] = material.GetTexture(names[i]);
            _interiorObjectBaseTexturePropertyNames[index] = names;
            _interiorObjectBaseTexturePropertyValues[index] = values;
        }

        private void SetInteriorObjectNativeShader(int index)
        {
            if (_runtimeMaterials == null || _interiorObjectBaseShaders == null ||
                index < 0 || index >= _runtimeMaterials.Length) return;
            var material = _runtimeMaterials[index];
            var shader = _interiorObjectBaseShaders[index];
            if (material && shader && material.shader != shader) material.shader = shader;
            RestoreInteriorObjectTextureProperties(index, material);
        }

        private void RestoreInteriorObjectTextureProperties(int index, Material material)
        {
            if (!material || _interiorObjectBaseTexturePropertyNames == null ||
                _interiorObjectBaseTexturePropertyValues == null || index < 0 ||
                index >= _interiorObjectBaseTexturePropertyNames.Length) return;
            var names = _interiorObjectBaseTexturePropertyNames[index];
            var values = _interiorObjectBaseTexturePropertyValues[index];
            if (names == null || values == null) return;
            for (int i = 0; i < names.Length && i < values.Length; i++)
                if (material.HasProperty(names[i])) material.SetTexture(names[i], values[i]);
        }

        private void ApplyInteriorObjectSurface(int index)
        {
            if (_runtimeMaterials == null || _interiorObjectBaseTextures == null ||
                index < 0 || index >= _runtimeMaterials.Length || index >= _interiorObjectBaseTextures.Length) return;
            var material = _runtimeMaterials[index];
            var native = _interiorObjectBaseTextures[index];
            if (!material || !native) return;
            var selected = ResolveInteriorObjectTexture(native);
            bool hasHdReplacement = selected && selected != native;
            Shader targetShader = _interiorObjectBaseShaders != null && index < _interiorObjectBaseShaders.Length
                ? _interiorObjectBaseShaders[index] : null;
            if (hasHdReplacement)
            {
                if (!_interiorObjectHdShader) _interiorObjectHdShader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
                if (_interiorObjectHdShader && _interiorObjectHdShader.isSupported) targetShader = _interiorObjectHdShader;
            }
            if (targetShader && material.shader != targetShader) material.shader = targetShader;
            RestoreInteriorObjectTextureProperties(index, material);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", selected);
            else if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", selected);
        }
    }
}
