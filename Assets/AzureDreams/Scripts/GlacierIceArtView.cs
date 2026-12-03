using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Keep the registered retail ice actor in Classic and give its HD form real volume.</summary>
    public sealed class GlacierIceArtView : MonoBehaviour
    {
        private Renderer[] _nativeRenderers;
        private bool[] _nativeEnabled;
        private GameObject _ice;

        internal void Configure()
        {
            if (_ice) return;
            _nativeRenderers = GetComponentsInChildren<Renderer>(true);
            _nativeEnabled = new bool[_nativeRenderers.Length];
            for (int i = 0; i < _nativeRenderers.Length; i++) _nativeEnabled[i] = _nativeRenderers[i].enabled;
            _ice = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ice.name = "Glacier HD ice boulder";
            var collider = _ice.GetComponent<Collider>();
            collider.enabled = false;
            if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
            _ice.transform.SetParent(transform, false);
            // Spawn() places actors at CellPosition (.55 above the floor), matching the fallback's base.
            _ice.transform.localPosition = Vector3.down * .10f;
            _ice.transform.localScale = new Vector3(.82f, .90f, .76f);
            _ice.AddComponent<TowerObstacleArtView>().Initialize(true);
            Refresh();
        }

        private void OnEnable() { AssetMode.Changed += Refresh; Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; Restore(); if (_ice) _ice.SetActive(false); }
        private void Restore()
        {
            if (_nativeRenderers == null) return;
            for (int i = 0; i < _nativeRenderers.Length; i++)
                if (_nativeRenderers[i]) _nativeRenderers[i].enabled = _nativeEnabled[i];
        }
        private void Refresh()
        {
            if (!_ice || _nativeRenderers == null) return;
            bool hd = AssetMode.IsReimagined;
            _ice.SetActive(hd);
            for (int i = 0; i < _nativeRenderers.Length; i++)
                if (_nativeRenderers[i]) _nativeRenderers[i].enabled = !hd && _nativeEnabled[i];
        }
    }
}
