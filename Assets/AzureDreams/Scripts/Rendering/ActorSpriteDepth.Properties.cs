using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace AzureDreamsReimagined.Rendering
{
    public sealed partial class ActorSpriteDepth
    {
        private struct DepthProperties
        {
            internal Vector3 anchor, normal;
            internal Vector4 face;
            internal Color flashColor;
            internal float flash, water, breath, finish, volume, ignoreCloud;
            internal int revision;
            internal Sprite frame;
            internal Material material;
            internal bool Same(in DepthProperties other) => anchor.Equals(other.anchor) && normal.Equals(other.normal) &&
                revision == other.revision && face.Equals(other.face) && flashColor.Equals(other.flashColor) && flash == other.flash &&
                water == other.water && breath == other.breath && finish == other.finish && volume == other.volume &&
                ignoreCloud == other.ignoreCloud && frame == other.frame && material == other.material;
        }
        private sealed class PropertyStamp { internal int revision, owners; }
        private static readonly Dictionary<Renderer, PropertyStamp> PropertyStamps = new();
        private readonly Dictionary<SpriteRenderer, DepthProperties> _depthProperties = new();
        private readonly List<SpriteRenderer> _propertyRenderers = new();
        private static int _propertyRegistrationEpoch;
        private int _registeredPropertyEpoch;
        private static readonly ProfilerMarker PropertyUploadMarker = new("Azure.Actors.DepthProperties");
        internal int PropertyUploads { get; private set; }
        internal int PropertyUploadsSkipped { get; private set; }

        // Runtime writers use this instead of Renderer.SetPropertyBlock. A texture,
        // palette or pool writer can replace the entire block, even with an unchanged
        // sprite. Invalidate exactly that renderer; never replay an old whole block.
        internal static void SetExternalPropertyBlock(Renderer renderer, MaterialPropertyBlock properties)
        {
            renderer.SetPropertyBlock(properties);
            if (PropertyStamps.TryGetValue(renderer, out var stamp)) stamp.revision++;
        }

        private void RefreshPropertyOwners()
        {
            if (_registeredPropertyEpoch != _propertyRegistrationEpoch)
            {
                _propertyRenderers.Clear();
                _depthProperties.Clear();
                _registeredPropertyEpoch = _propertyRegistrationEpoch;
            }
            foreach (var old in _propertyRenderers)
                if (!_sprites.Contains(old))
                {
                    ReleasePropertyStamp(old);
                    _depthProperties.Remove(old);
                }
            foreach (var sprite in _sprites)
                if (sprite && !_propertyRenderers.Contains(sprite))
                {
                    if (!PropertyStamps.TryGetValue(sprite, out var stamp))
                        PropertyStamps.Add(sprite, stamp = new PropertyStamp());
                    stamp.owners++;
                    _depthProperties.Remove(sprite);
                }
            _propertyRenderers.Clear();
            foreach (var sprite in _sprites) if (sprite) _propertyRenderers.Add(sprite);
        }

        private static void ReleasePropertyStamp(Renderer renderer)
        {
            if (PropertyStamps.TryGetValue(renderer, out var stamp) && --stamp.owners <= 0)
                PropertyStamps.Remove(renderer);
        }

        private void OnDestroy()
        {
            if (_registeredPropertyEpoch == _propertyRegistrationEpoch)
                foreach (var sprite in _propertyRenderers) ReleasePropertyStamp(sprite);
            _propertyRenderers.Clear();
            _depthProperties.Clear();
        }
    }
}
