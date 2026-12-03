using System;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [Serializable] private sealed class NativeInteriorPropCatalog { public NativeInteriorProp[] entries; }
        [Serializable] private sealed class NativeInteriorProp
        { public string room, asset; public Vector3 position; }

        private void SetupNativeInteriorProps()
        {
            if (!_interior) return;
            var source = AssetMode.Load<TextAsset>("Town/InteriorProps/placements");
            if (!source) return;
            var catalog = JsonUtility.FromJson<NativeInteriorPropCatalog>(source.text);
            if (catalog?.entries == null) return;
            foreach (var entry in catalog.entries)
            {
                if (entry.room != _interior.interiorId) continue;
                var texture = AssetMode.Load<Texture2D>("Town/InteriorProps/" + entry.asset);
                if (!texture) { Debug.LogError("Missing original interior prop: " + entry.asset); continue; }
                var root = new GameObject("Original interior prop — " + entry.asset);
                root.transform.SetParent(transform, false);
                root.transform.position = _interior.MapLayoutPosition(entry.position);
                // Native props use a 128-pixel canvas at 48 pixels per tile.
                // HD replacements retain that canvas layout, not its pixel count.
                root.AddComponent<SpriteRenderer>();
                root.AddComponent<TownObjectSpriteView>().Configure("Town/InteriorProps/" + entry.asset,
                    128f, 48f, new Vector2(.5f, .375f));
                root.AddComponent<CameraFacingSprite>();
                _generated.Add(root);
            }
        }
    }
}
