using UnityEngine;
namespace AzureDreamsReimagined
{
    /// <summary>Refresh native minigame mesh textures or fixed-world-size coin sprites after art/stream changes.</summary>
    public sealed class MinigameTextureBinding : MonoBehaviour
    {
        private string _resource;private Renderer _renderer;private SpriteRenderer _spriteRenderer;private Sprite _sprite;private bool _subscribed;
        public void Configure(Renderer renderer,string resource){_renderer=renderer;_spriteRenderer=renderer as SpriteRenderer;_resource=resource;Refresh();}
        private void OnEnable(){if(_subscribed)return;AssetMode.Changed+=Refresh;StreamedTextures.Ready+=Ready;_subscribed=true;}
        private void OnDisable(){AssetMode.Changed-=Refresh;StreamedTextures.Ready-=Ready;_subscribed=false;}
        private void Ready(string path){if(path==_resource)Refresh();}
        private void Refresh()
        {
            if(!_renderer||string.IsNullOrEmpty(_resource))return;var texture=AssetMode.Load<Texture2D>(_resource);if(!texture)return;
            if(_spriteRenderer)
            {
                if(_sprite&&_sprite.texture==texture)return;
                ReleaseSprite();_sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),texture.width,0,SpriteMeshType.FullRect);
                _spriteRenderer.sprite=_sprite;
            }
            else if(_renderer.sharedMaterial)_renderer.sharedMaterial.mainTexture=texture;
        }
        private void ReleaseSprite(){if(!_sprite)return;if(Application.isPlaying)Destroy(_sprite);else DestroyImmediate(_sprite);_sprite=null;}
        private void OnDestroy(){OnDisable();ReleaseSprite();}
    }
}
