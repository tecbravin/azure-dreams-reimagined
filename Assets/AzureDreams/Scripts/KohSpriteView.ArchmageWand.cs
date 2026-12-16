using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private bool _archmageWandEquipped, _archmageTintApplied;
        private SpriteRenderer _archmageTintRenderer;
        private MaterialPropertyBlock _archmageGemProperties;
        private static readonly int ArchmageRuby = Shader.PropertyToID("_ArchmageRuby");

        private void PresentArchmageGemTint()
        {
            if (!_rightWeapon || (_archmageTintRenderer == _rightWeapon &&
                _archmageTintApplied == _archmageWandEquipped)) return;
            // Unity native objects cannot be allocated in MonoBehaviour field initializers.
            _archmageGemProperties ??= new MaterialPropertyBlock();
            _rightWeapon.GetPropertyBlock(_archmageGemProperties);
            _archmageGemProperties.SetFloat(ArchmageRuby, _archmageWandEquipped ? 1f : 0f);
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_rightWeapon, _archmageGemProperties);
            _archmageTintRenderer = _rightWeapon;
            _archmageTintApplied = _archmageWandEquipped;
        }
    }
}
