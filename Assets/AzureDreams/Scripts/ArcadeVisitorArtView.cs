using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Shows the redesigned arcade visitor while retaining the captured humanoid in Classic mode.</summary>
    [DisallowMultipleComponent]
    public sealed class ArcadeVisitorArtView : MonoBehaviour
    {
        private const string ResidentArtPath = "Town/Residents/ArcadeVisitor";

        private Renderer[] _originalRenderers;
        private bool[] _originalRendererEnabled;
        private ActorLocomotionView _locomotion;
        private TownHumanoidView _humanoid;
        private bool _originalHumanoidEnabled;
        private RetailTownResidentSpriteView _residentView;
        private Transform _artRoot;
        private bool _configured, _subscribed;

        /// <summary>Capture the Classic presentation once; repeated calls are safe.</summary>
        public void Configure()
        {
            if (!_configured)
            {
                _originalRenderers = GetComponentsInChildren<Renderer>(true);
                _originalRendererEnabled = new bool[_originalRenderers.Length];
                for (int i = 0; i < _originalRenderers.Length; i++)
                    _originalRendererEnabled[i] = _originalRenderers[i] && _originalRenderers[i].enabled;

                _locomotion = GetComponent<ActorLocomotionView>();
                _humanoid = GetComponent<TownHumanoidView>();
                _originalHumanoidEnabled = !_humanoid || _humanoid.enabled;
                _configured = true;
            }

            if (isActiveAndEnabled) Subscribe();
            ApplyStyle();
        }

        private void OnEnable()
        {
            if (!_configured) return;
            Subscribe();
            ApplyStyle();
        }

        private void OnDisable()
        {
            if (!_configured) return;
            if (_subscribed)
            {
                AssetMode.ArtChanged -= ApplyStyle;
                StreamedTextures.Ready -= OnTextureReady;
                _subscribed = false;
            }
            RestoreClassic();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            AssetMode.ArtChanged += ApplyStyle;
            StreamedTextures.Ready += OnTextureReady;
            _subscribed = true;
        }
        private void OnTextureReady(string path) { if (path == ResidentArtPath) ApplyStyle(); }

        private void ApplyStyle()
        {
            if (!_configured) return;
            if (!AssetMode.IsReimagined)
            {
                RestoreClassic();
                return;
            }

            EnsureResidentRoot();
            var atlas = AssetMode.LoadForOwner<Texture2D>(ResidentArtPath, _residentView);
            var animations = AssetMode.LoadForOwner<TextAsset>(ResidentArtPath, _residentView);
            // Keep the captured model visible if generation/import has not supplied both files.
            if (!atlas || !animations)
            {
                RestoreClassic();
                return;
            }

            if (_residentView && _residentView.UsesAtlas(atlas) && _artRoot && _artRoot.gameObject.activeSelf) return; // already showing it
            EnsureResidentView(atlas, animations);
            if (!_residentView) return;

            for (int i = 0; i < _originalRenderers.Length; i++)
                if (_originalRenderers[i]) _originalRenderers[i].enabled = false;
            if (_humanoid) _humanoid.enabled = false;
            if (_locomotion) _locomotion.UseRetailTownSprite(_residentView);
            _artRoot.gameObject.SetActive(true);
        }

        private void EnsureResidentRoot()
        {
            if (!_artRoot)
            {
                _artRoot = new GameObject("Arcade visitor HD art").transform;
                _artRoot.SetParent(transform, false);
                _artRoot.localPosition = Vector3.zero;
                _artRoot.localRotation = Quaternion.identity;
                _artRoot.localScale = Vector3.one;
                _residentView = _artRoot.gameObject.AddComponent<RetailTownResidentSpriteView>();
            }

        }

        private void EnsureResidentView(Texture2D atlas, TextAsset animations)
        {
            EnsureResidentRoot();
            _artRoot.gameObject.SetActive(false);
            _residentView.ConfigureArt(atlas, animations, RetailTownResidentSpriteView.TownPixelsPerUnit, ResidentArtPath);
        }

        private void RestoreClassic()
        {
            if (_artRoot) _artRoot.gameObject.SetActive(false);
            if (_locomotion) _locomotion.UseRetailTownSprite(null);
            if (_humanoid) _humanoid.enabled = _originalHumanoidEnabled;
            if (_originalRenderers == null) return;
            for (int i = 0; i < _originalRenderers.Length; i++)
                if (_originalRenderers[i]) _originalRenderers[i].enabled = _originalRendererEnabled[i];
        }
    }
}
