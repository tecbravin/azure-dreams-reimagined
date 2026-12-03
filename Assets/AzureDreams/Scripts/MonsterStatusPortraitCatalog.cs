using UnityEngine;
using System.Collections.Generic;

namespace AzureDreamsReimagined
{
    [CreateAssetMenu(fileName = "MonsterStatusPortraitCatalog", menuName = "Azure Dreams/Monster Status Portrait Catalog")]
    public sealed class MonsterStatusPortraitCatalog : ScriptableObject
    {
        [SerializeField] private Texture2D[] portraits;
        [SerializeField] private string sourceFolder;
        private Dictionary<int, Texture2D> _reimaginedPortraits;

        internal Texture2D Get(byte species, int genusColumn)
        {
            int index = species * 3 + Mathf.Clamp(genusColumn, 0, 2);
            if (portraits == null || index < 0 || index >= portraits.Length) return null;
            Texture2D native = portraits[index];
            if (!native || AssetMode.IsClassic) return native;
            if (_reimaginedPortraits == null) _reimaginedPortraits = new Dictionary<int, Texture2D>();
            if (!_reimaginedPortraits.TryGetValue(index, out var resolved))
            {
                resolved = AssetMode.Load<Texture2D>("Tower/StatusPortraits/" + native.name) ?? native;
                _reimaginedPortraits[index] = resolved;
            }
            return resolved;
        }
    }
}
