using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Light pools (Shaders/AzureLightPools.hlsl): the scenery shaders are unlit, so the scene's point and
    /// spot lights (tower braziers, theatre spotlights, any light placed later) never lit the floor and
    /// walls around them. Every frame the 8 enabled lights nearest to the camera focus are sent as pools
    /// of warm light; the lights' own intensity animation (brazier flicker) carries over.
    /// A spot light's pool sits where its cone meets the area below it.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int MaxLightPools = 8;
        private const float LightPoolStrength = 0.35f;
        private static readonly int LightPosId = Shader.PropertyToID("_AzureLightPos");
        private static readonly int LightColorId = Shader.PropertyToID("_AzureLightColor");
        private static readonly int LightCountId = Shader.PropertyToID("_AzureLightCount");
        private static readonly int CloudShadowId = Shader.PropertyToID("_AzureCloudShadow");
        private float _cloudShadow;
        private static readonly int ActorLightId = Shader.PropertyToID("_AzureActorLight");
        private static readonly int SharpPixelsId = Shader.PropertyToID("_AzureSharpPixels");

        private readonly List<Light> _poolLights = new();
        private readonly Vector4[] _lightPoolPositions = new Vector4[MaxLightPools];
        private readonly Vector4[] _lightPoolColors = new Vector4[MaxLightPools];
        private readonly List<(float Distance, int Index)> _lightPoolOrder = new();
        private int _lightPoolScanCount = -1;
        private Area _lightPoolScanArea;
        private Object _lightPoolScanInterior;
        private int _lightPoolRescan;

        private void UpdateLightPools()
        {
            bool rescan = _generated.Count != _lightPoolScanCount || _lightPoolScanArea != _area ||
                _lightPoolScanInterior != (Object)_interior || --_lightPoolRescan <= 0;
            if (rescan)
            {
                _lightPoolScanCount = _generated.Count;
                _lightPoolScanArea = _area;
                _lightPoolScanInterior = _interior;
                _lightPoolRescan = 300;
                _poolLights.Clear();
                foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                    if (light.type is LightType.Point or LightType.Spot) _poolLights.Add(light);
            }

            var focus = _player ? _player.transform.position : _gameCamera ? _gameCamera.transform.position : Vector3.zero;
            _lightPoolOrder.Clear();
            for (int i = 0; i < _poolLights.Count; i++)
            {
                var light = _poolLights[i];
                if (!light || !light.isActiveAndEnabled || light.intensity <= 0.01f) continue;
                _lightPoolOrder.Add(((light.transform.position - focus).sqrMagnitude, i));
            }
            _lightPoolOrder.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            int count = Mathf.Min(MaxLightPools, _lightPoolOrder.Count);
            for (int k = 0; k < MaxLightPools; k++)
            {
                if (k >= count) { _lightPoolPositions[k] = _lightPoolColors[k] = Vector4.zero; continue; }
                var light = _poolLights[_lightPoolOrder[k].Index];
                var transform = light.transform;
                Vector3 centre = transform.position;
                float radius = light.range;
                if (light.type == LightType.Spot)
                {
                    // The lit spot: part way along the cone, as wide as the cone is there.
                    float reach = light.range * 0.6f;
                    centre += transform.forward * reach;
                    radius = Mathf.Max(0.5f, reach * Mathf.Tan(light.spotAngle * 0.5f * Mathf.Deg2Rad) * 1.4f);
                }
                var color = light.color * Mathf.Min(light.intensity, 4f) * LightPoolStrength;
                _lightPoolPositions[k] = new Vector4(centre.x, centre.y, centre.z, radius);
                _lightPoolColors[k] = new Vector4(color.r, color.g, color.b, 0f);
            }
            Shader.SetGlobalVectorArray(LightPosId, _lightPoolPositions);
            Shader.SetGlobalVectorArray(LightColorId, _lightPoolColors);
            Shader.SetGlobalFloat(LightCountId, count);
            // Cloud shadows over the open town (Reimagined only), faded in and out.
            float cloudTarget = AssetMode.IsReimagined && !MobileProfile.Active && _area == Area.Town && !_interior ? 1f : 0f;
            _cloudShadow = Mathf.MoveTowards(_cloudShadow, cloudTarget, Time.unscaledDeltaTime * 2f);
            Shader.SetGlobalFloat(CloudShadowId, _cloudShadow);
            // Reimagined: characters lit by the same pools/clouds; smooth texel seams on close zoom.
            Shader.SetGlobalFloat(ActorLightId, AssetMode.IsReimagined ? 1f : 0f);
            Shader.SetGlobalFloat(SharpPixelsId, AssetMode.IsReimagined ? 1f : 0f);
        }
    }
}
