using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections.Generic;

namespace AzureDreamsReimagined
{
    // Presentation only: OnScreenButton continues to own the mobile settings input.
    [DisallowMultipleComponent]
    public sealed class SettingsGearVisual : MonoBehaviour, IPointerEnterHandler,
        IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private static Texture2D _icon;
        private static readonly Dictionary<(string Name, bool Reimagined), Sprite> Sprites = new();
        private UnityEngine.UI.Image _image;
        private bool _hovered, _pressed;

        public static Texture2D Icon => _icon ? _icon : _icon = AssetMode.Load<Texture2D>("UI/Hud/gear");

        public static Color Tint(bool hovered, bool pressed) => pressed
            ? new Color(.78f, .72f, .52f, 1f)
            : hovered ? new Color(1f, .94f, .65f, 1f) : Color.white;

        public static Sprite IconSprite(string name)
        {
            // Keyed per art style: some icons exist only in the Redesigned layer (AI coins).
            var key = (name, AssetMode.IsReimagined);
            if (Sprites.TryGetValue(key, out var sprite) && sprite) return sprite;
            string art = AssetMode.IsReimagined ? name switch
            {
                "ai-attack" => "ai-blade",
                "ai-wait" => "ai-pause",
                _ => name
            } : name;
            var texture = art == "gear" ? Icon : AssetMode.Load<Texture2D>("UI/Hud/" + art);
            // The AI coins exist once, in the Redesigned layer, and serve both styles.
            if (!texture && name.StartsWith("ai-", System.StringComparison.Ordinal))
                texture = Resources.Load<Texture2D>("Reimagined/UI/Hud/" + name);
            if (!texture) return null;
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 100f);
            Sprites[key] = sprite;
            return sprite;
        }

        /// <summary>The drawn icon (child of the hit target), for animations.</summary>
        public UnityEngine.UI.Image Visual => _image;

        public void Initialize(string iconName = "gear")
        {
            var hitImage = GetComponent<UnityEngine.UI.Image>();
            var sprite = IconSprite(iconName);
            if (!hitImage || !sprite) return;
            _image = CreateVisualImage(hitImage);
            _image.sprite = sprite;
            _image.overrideSprite = null;
            _image.type = UnityEngine.UI.Image.Type.Simple;
            _image.preserveAspect = true;
            // Remove the old Menu label, leaving the original hit target and layout intact.
            foreach (var label in GetComponentsInChildren<UnityEngine.UI.Text>(true))
                label.gameObject.SetActive(false);
            RefreshTint();
        }

        public void SetIcon(Sprite sprite)
        {
            if (_image && sprite) _image.sprite = sprite;
        }

        public void OnPointerEnter(PointerEventData data) { _hovered = true; RefreshTint(); }
        public void OnPointerExit(PointerEventData data) { _hovered = false; RefreshTint(); }
        public void OnPointerDown(PointerEventData data) { _pressed = true; RefreshTint(); Haptics.Pulse(12); }
        public void OnPointerUp(PointerEventData data)
        {
            _pressed = false;
            // PointerExit clears touch hover when the UI module removes the pointer.
            // Do not infer pointer type from its ID: Input System mouse IDs can be positive.
            RefreshTint();
        }
        // A separate child lets the whole icon depress without shrinking the hit target.
        public static UnityEngine.UI.Image CreateVisualImage(UnityEngine.UI.Image hitImage)
        {
            var child = hitImage.transform.Find("Icon visual");
            UnityEngine.UI.Image image;
            if (child) image = child.GetComponent<UnityEngine.UI.Image>();
            else
            {
                var go = new GameObject("Icon visual", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                go.transform.SetParent(hitImage.transform, false);
                image = go.GetComponent<UnityEngine.UI.Image>();
                var rect = image.rectTransform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            image.raycastTarget = false;
            image.sprite = hitImage.sprite;
            image.preserveAspect = true;
            hitImage.color = Color.clear;
            return image;
        }

        public void ResetPress() { _hovered = _pressed = false; RefreshTint(); }
        private void OnDisable() => ResetPress();
        private void RefreshTint()
        {
            if (!_image) return;
            _image.color = Tint(_hovered, _pressed);
            _image.rectTransform.localScale = Vector3.one * (_pressed ? .90f : 1f);
            _image.rectTransform.anchoredPosition = _pressed ? new Vector2(0f, -3f) : Vector2.zero;
        }
    }
}
