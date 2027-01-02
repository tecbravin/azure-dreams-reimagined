using System;
using UnityEngine;
using AzureDreamsReimagined.Rendering;
using Random = UnityEngine.Random;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// One purchased furnishing in Koh's house (TowerGameController.HomeGoods.cs). Plays the original
    /// animation records, reacts to being examined like the original object callbacks
    /// (initialize_record_visual_state, copy_record_state_to_destination, update_record_output_grid,
    /// advance_actor_animation_pose), keeps the billboard clear of the floor and owns its runtime meshes.
    /// </summary>
    [DefaultExecutionOrder(6)] // after CameraFacingSprite (5), before ActorSpriteDepth (10000)
    public sealed partial class KohHomeGoodsView : MonoBehaviour
    {
        /// <summary>One animation record list: frame indices, durations in 60 Hz ticks, loop flag.</summary>
        [Serializable] public sealed class Clip { public int[] frames; public int[] ticks; public bool loop; public int bobStart; }

        // Catalog types with their own reaction.
        private const int Something = 18, Washer = 21, Light = 23;
        // "Something" hovers for 220 ticks: a 22-tick cosine, 16 original units (a quarter cell) high.
        private const float BobTicks = 220f, BobPeriod = 22f, BobHeight = 0.25f;

        private SpriteRenderer _renderer;
        private ActorSpriteDepth _depth;
        private Sprite[] _frames;
        private Clip[] _clips;
        private MeshFilter _filter;
        private Mesh[] _meshes;
        private Vector3 _base;
        private float _below, _tick, _elapsed;
        private int _clip, _next = -1, _frame;
        private bool _toggled;

        /// <param name="below">How far (world units) the artwork reaches under its pivot.</param>
        internal void ShowSprite(SpriteRenderer spriteRenderer, Sprite[] frames, Clip[] clips, float below)
        {
            _renderer = spriteRenderer;
            _depth = GetComponent<ActorSpriteDepth>();
            _frames = frames;
            _clips = clips;
            _below = below;
            _base = transform.position;
            Play(0);
        }

        /// <summary>Mesh furnishing; a second mesh is the look it switches to when examined (the painting).</summary>
        internal void ShowMeshes(MeshFilter filter, Mesh[] meshes)
        {
            _filter = filter;
            _meshes = meshes;
            filter.sharedMesh = meshes[0];
        }

        /// <summary>Swaps an atlas while keeping the active clip, frame index, and elapsed tick untouched.</summary>
        internal void RefreshSpriteFrames(Sprite[] frames)
        {
            if (!_renderer || frames == null || frames.Length == 0) return;
            _frames = frames;
            var clip = _clips != null && _clip >= 0 && _clip < _clips.Length ? _clips[_clip] : null;
            if (clip?.frames == null || clip.frames.Length == 0) return;
            _frame = Mathf.Clamp(_frame, 0, clip.frames.Length - 1);
            ShowFrame();
        }

        internal void Examine(int type)
        {
            if (_filter)
            {
                if (_meshes.Length < 2) return;
                _toggled = !_toggled;
                _filter.sharedMesh = _meshes[_toggled ? 1 : 0];
                return;
            }
            if (_clips == null || _clips.Length < 2) return;
            if (type == Something)
            {
                int reaction = Random.Range(0, Mathf.Min(8, _clips.Length));
                Play(reaction, reaction == 0 ? -1 : 0);
                return;
            }
            _toggled = !_toggled;
            // Washer and light: starting animation, then the running one until examined again.
            if (_toggled && (type == Washer || type == Light) && _clips.Length > 2) Play(1, 2);
            else Play(_toggled ? 1 : 0);
        }

        private void Play(int clip, int next = -1)
        {
            if (_clips == null || clip < 0 || clip >= _clips.Length) return;
            _clip = clip;
            _next = next;
            _frame = 0;
            _tick = _elapsed = 0f;
            ShowFrame();
        }

        private void ShowFrame()
        {
            var clip = _clips[_clip];
            UpdateModel();
            if (_renderer && clip.frames != null && _frame < clip.frames.Length) _renderer.sprite = _frames[clip.frames[_frame]];
            SyncCreature();
        }

        private void Update()
        {
            if (!_renderer || _clips == null || _clips.Length == 0) return;
            var clip = _clips[_clip];
            float ticks = Time.deltaTime * 60f;
            _tick += ticks;
            _elapsed += ticks;
            int prevFrame = _frame;
            while (_tick >= clip.ticks[_frame])
            {
                if (_frame + 1 < clip.frames.Length) { _tick -= clip.ticks[_frame]; _frame++; }
                else if (_next >= 0) { Play(_next); return; }
                else if (clip.loop) { _tick -= clip.ticks[_frame]; _frame = 0; }
                else { _tick = clip.ticks[_frame]; break; }
            }
            if (_frame != prevFrame) ShowFrame();
            float hover = _elapsed - clip.bobStart;
            float lift = clip.bobStart > 0 && hover >= 0f && hover < BobTicks
                ? -BobHeight * Mathf.Cos(hover / BobPeriod * Mathf.PI * 2f) : 0f;
            var targetPos = _base + Vector3.up * lift;
            if (transform.position != targetPos) transform.position = targetPos;
        }

        private void LateUpdate()
        {
            var camera = Rendering.ActorVisualBudget.Camera;
            if (!camera || !_depth) return;
            // Furniture art reaches under its anchor. Put the upright depth plane at the object's near
            // edge, far enough that the floor does not cut those rows off.
            float down = Mathf.Max(0.35f, -camera.transform.forward.y);
            float reach = Mathf.Min(3f, _below / down) + 0.05f;
            _depth.SetSeated(true, _base - transform.position - Rendering.ActorVisualBudget.ViewerForwardFlat * reach);
        }

        Mesh[] _states;
        int _modelType;
        UnityEngine.Light _bulb;

        internal void InstallModel(int type, Material material)
        {
            _modelType=type;
            var model=new GameObject("Furniture detail");
            model.transform.SetParent(transform,false);
            Sculpture=model.AddComponent<MeshFilter>();
            model.AddComponent<MeshRenderer>().sharedMaterial=material;
            var bounds=_filter ? _filter.sharedMesh.bounds : default;
            _states=new Mesh[type is 19 or 21 or 22 ? 3 : type is 20 or 23 ? 2 : 1];
            for(int i=0;i<_states.Length;i++)
                _states[i]=new HomeModel().Build(type,bounds,i==0 ? 0 : 10-i);
            if(type==10)
            {
                model.transform.localRotation=Quaternion.Euler(0,180,0);
                model.transform.localPosition=new Vector3(0,2.1f,-.28f);
                model.transform.localScale=Vector3.one*1.28f;
            }
            if(type==Light)
            {
                var bulb=new GameObject("Reading light");
                bulb.transform.SetParent(model.transform,false);
                bulb.transform.localPosition=Vector3.up*.72f;
                _bulb=bulb.AddComponent<UnityEngine.Light>();
                _bulb.type=LightType.Point;
                _bulb.color=new Color(1,.73f,.42f);
                _bulb.range=2.8f;
                _bulb.intensity=1.3f;
                _bulb.shadows=LightShadows.None;
            }
            UpdateModel();
        }

        void UpdateModel()
        {
            if(_states==null) return;
            int state=_clip==0 || _states.Length==1 ? 0 : 1+_frame%(_states.Length-1);
            Sculpture.sharedMesh=_states[state];
            if(_bulb) _bulb.enabled=state!=0;
            if(_modelType is 3 or 5 or 21)
            {
                float angle=_clip==0 ? 0 : (_modelType==3 ? 5 : _modelType==5 ? 3 : .8f)*Mathf.Sin(_frame*1.6f);
                Sculpture.transform.localRotation=Quaternion.Euler(0,0,angle);
            }
        }

        internal MeshFilter Sculpture;
        private void OnDestroy()
        {
            ReleaseDetail(_relief);
            ReleasePoses();
            ReleaseDetail(_skin);
            if (Sculpture)
            {
                var material = Sculpture.GetComponent<MeshRenderer>().sharedMaterial;
                if (_states!=null) foreach(var part in _states) { if(Application.isPlaying) Destroy(part); else DestroyImmediate(part); }
                if (Application.isPlaying) { if(_states==null) Destroy(Sculpture.sharedMesh); Destroy(material); }
                else { if(_states==null) DestroyImmediate(Sculpture.sharedMesh); DestroyImmediate(material); }
            }
            if (_meshes == null) return;
            foreach (var mesh in _meshes)
                if (mesh) Destroy(mesh);
        }
    }
}
