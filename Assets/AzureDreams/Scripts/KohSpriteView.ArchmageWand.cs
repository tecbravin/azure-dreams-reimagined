using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private bool _archmageWandEquipped, _archmageTintApplied;
        private SpriteRenderer _archmageTintRenderer;
        private readonly MaterialPropertyBlock _archmageGemProperties = new();
        private static readonly int ArchmageRuby = Shader.PropertyToID("_ArchmageRuby");

        private void PresentArchmageGemTint()
        {
            if (!_rightWeapon || (_archmageTintRenderer == _rightWeapon &&
                _archmageTintApplied == _archmageWandEquipped)) return;
            _rightWeapon.GetPropertyBlock(_archmageGemProperties);
            _archmageGemProperties.SetFloat(ArchmageRuby, _archmageWandEquipped ? 1f : 0f);
            _rightWeapon.SetPropertyBlock(_archmageGemProperties);
            _archmageTintRenderer = _rightWeapon;
            _archmageTintApplied = _archmageWandEquipped;
        }
    }
}
