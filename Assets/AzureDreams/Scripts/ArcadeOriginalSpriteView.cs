using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Native arcade sprite chains with the disc's frame timing.</summary>
    internal sealed class ArcadeOriginalSpriteView : MonoBehaviour
    {
        [Serializable] private sealed class Clip { public string name; public int[] frames,ticks; public bool loop; [NonSerialized] internal int TotalTicks; }
        [Serializable] private sealed class Bank { public int cellSize,columns,frameCount,originX,originY,ticksPerSecond; public float pixelsPerUnit; public Clip[] clips; }
        private Bank _bank;
        private Clip _clip;
        private Sprite[] _frames;
        // The sixteen bowling pins show the same 29 cels: cut the atlas once and share the sprites.
        // Each pin used to cut its own, with a traced outline (about 0.7 s per pin in Reimagined).
        private sealed class SharedFrames { internal Sprite[] Frames; internal int Users; }
        private static readonly Dictionary<(Texture2D,TextAsset),SharedFrames> Shared=new();
        private (Texture2D,TextAsset) _sharedKey;
        private SpriteRenderer _renderer;
        private Camera _camera;
        private float _ticks;
        private string _resource;
        private float _ink;
        private bool _soilclaw;
        private int _soilclawSlot;
        private Material _soilclawMaterial;
        private Shader _soilclawShader;
        internal void SetSoilclawSlot(int slot) { _soilclawSlot=slot; PresentFrame(); }
        private Clip _soilclawFront, _soilclawBack;

        private void OnEnable() { AssetMode.ArtChanged += RefreshMode; StreamedTextures.Ready += OnTextureReady; RefreshMode(); }
        private void OnDisable() { AssetMode.ArtChanged -= RefreshMode; StreamedTextures.Ready -= OnTextureReady; }
        private void OnTextureReady(string path) { if (path == _resource + "/Sprites") RefreshMode(); }
        private void RefreshMode() { if (!string.IsNullOrEmpty(_resource)) ReloadAssets(); }

        internal bool Configure(string resource)
        {
            _resource=resource;
            _soilclaw=resource.EndsWith("/SoilclawOriginal",StringComparison.Ordinal);
            return ReloadAssets();
        }

        private Texture2D _loadedAtlas;private TextAsset _loadedData;
        private bool ReloadAssets()
        {
            string resource=_resource;
            var atlas=AssetMode.Load<Texture2D>(resource+"/Sprites");
            var data=AssetMode.Load<TextAsset>(resource+"/Animations");
            if(!atlas || !data)return false;
            if(_frames!=null && atlas==_loadedAtlas && data==_loadedData)return true; // ArtChanged also fires for unrelated downloads
            _loadedAtlas=atlas;_loadedData=data;
            var bank=JsonUtility.FromJson<Bank>(data.text);
            if(bank?.clips==null || bank.clips.Length==0 || bank.frameCount<=0 || bank.columns<=0 || bank.cellSize<=0 ||
                bank.columns*bank.cellSize>atlas.width || ((bank.frameCount+bank.columns-1)/bank.columns)*bank.cellSize>atlas.height)return false;
            string clipName=_clip?.name;
            ReleaseFrames();
            _bank=bank;
            _soilclawFront=_soilclawBack=null;
            foreach(var clip in bank.clips)
            {
                int sum=0;
                if(clip.ticks!=null) for(int t=0;t<clip.ticks.Length;t++) sum+=clip.ticks[t];
                clip.TotalTicks=sum;
                // Native TOWN.BIN chains: idle0x800f7dfc front, emerge0x800f7dd4 back;
                // reaction0x800f7d64 raises the head after the hammer strike.
                if(_soilclaw)
                {
                    if(clip.name=="idle")_soilclawFront=clip;
                    else if(clip.name=="emerge")_soilclawBack=clip;
                }
            }
            _sharedKey=(atlas,data);
            if(!Shared.TryGetValue(_sharedKey,out var shared) || Array.Exists(shared.Frames,frame=>!frame))
                Shared[_sharedKey]=shared=new SharedFrames{Frames=CutFrames(atlas)};
            shared.Users++;
            _frames=shared.Frames;
            if(!_renderer){var visual=new GameObject("Original arcade sprite");visual.transform.SetParent(transform,false);_renderer=visual.AddComponent<SpriteRenderer>();}
            if(_soilclaw && !_soilclawMaterial)
            {
                _soilclawShader=AssetMode.Load<Shader>("Town/Arcade/SoilclawSprite");
                _soilclawMaterial=GpuAssetSharing.Acquire(_soilclawShader,null,0,"Shared soilclaw sprite");
            }
            if(_soilclawMaterial)_renderer.sharedMaterial=_soilclawMaterial;
            _camera=Camera.main;_clip=_bank.clips[0];
            foreach(var clip in _bank.clips)if(clip.name==clipName){_clip=clip;break;}
            SetInk(_ink);
            PresentFrame();
            return true;
        }

        internal void Play(string name)
        {
            foreach(var clip in _bank.clips)if(clip.name==name){_clip=clip;_ticks=0;PresentFrame();return;}
        }
        internal void SetInk(float amount) {_ink=Mathf.Clamp01(amount);if(_renderer)_renderer.color=Color.Lerp(Color.white,new Color(.035f,.025f,.045f),_ink);}
        private void LateUpdate()
        {
            if(!_renderer || _clip==null)return;
            if(!Rendering.ActorVisualBudget.IsVisible(_renderer,transform.position))return;
            var cam=Rendering.ActorVisualBudget.Camera;
            if(!cam) cam=_camera;
            if(cam)
            {
                var billboard=Rendering.CameraFacingSprite.Billboard(cam);
                if(_renderer.transform.rotation!=billboard)_renderer.transform.rotation=billboard;
            }
            _ticks+=Time.unscaledDeltaTime*_bank.ticksPerSecond;
            PresentFrame();
        }
        private void PresentFrame()
        {
            if(!_renderer || _clip==null)return;
            var presented=_clip;
            if(_soilclaw)
            {
                // User-requested presentation: blue (0) and pink (2) match yellow (3).
                // In the fixed arcade camera these are top-right, bottom-left and top-left.
                // Keep green (1) mirrored as before; reaction frames still look upward.
                if(_clip.name is "idle" or "emerge")
                    presented=_soilclawFront;
                bool flip=_soilclawSlot==1;
                if(_renderer.flipX!=flip)_renderer.flipX=flip;
            }
            if(presented==null)return;
            int total=presented.TotalTicks;
            if(total<=0)return;
            if(!presented.loop && _ticks>=total){_clip=_bank.clips[0];_ticks=0;PresentFrame();return;}
            float tick=_ticks%total;
            int frame=presented.frames[0];
            for(int i=0;i<presented.frames.Length;i++){frame=presented.frames[i];tick-=presented.ticks[i];if(tick<0)break;}
            if((uint)frame<(uint)_frames.Length)
            {
                var nextSprite=_frames[frame];
                if(_renderer.sprite!=nextSprite)_renderer.sprite=nextSprite;
            }
        }
        private void OnDestroy()
        {
            AssetMode.ArtChanged -= RefreshMode;
            ReleaseFrames();
            if(_soilclawMaterial)GpuAssetSharing.Release(_soilclawShader,null,0);
        }
        private Sprite[] CutFrames(Texture2D atlas)
        {
            var frames=new Sprite[_bank.frameCount];
            for(int i=0;i<frames.Length;i++)
                frames[i]=Sprite.Create(atlas,new Rect(i%_bank.columns*_bank.cellSize,
                    atlas.height-(i/_bank.columns+1)*_bank.cellSize,_bank.cellSize,_bank.cellSize),
                    new Vector2((float)_bank.originX/_bank.cellSize,1f-(float)_bank.originY/_bank.cellSize),
                    _bank.pixelsPerUnit>0f?_bank.pixelsPerUnit:24f,0,SpriteMeshType.FullRect);
            return frames;
        }
        private void ReleaseFrames()
        {
            if(_frames==null)return;
            if(Shared.TryGetValue(_sharedKey,out var shared) && shared.Frames==_frames)
            {
                if(--shared.Users>0){_frames=null;return;}
                Shared.Remove(_sharedKey);
            }
            foreach(var frame in _frames)if(frame){if(Application.isPlaying)Destroy(frame);else DestroyImmediate(frame);}
            _frames=null;
        }
    }
}
