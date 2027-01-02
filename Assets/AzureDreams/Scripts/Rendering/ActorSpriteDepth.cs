using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>Depth-correct billboards without changing their screen proportions or collisions.</summary>
    [DefaultExecutionOrder(10000), DisallowMultipleComponent]
    public sealed partial class ActorSpriteDepth : MonoBehaviour
    {
        private static readonly int ZWrite=Shader.PropertyToID("_ActorZWrite");
        private static readonly int Anchor=Shader.PropertyToID("_ActorDepthAnchor");
        private static readonly int DepthNormal=Shader.PropertyToID("_ActorDepthNormal");
        private static readonly int FlashId=Shader.PropertyToID("_Flash");
        private static readonly int FlashColorId=Shader.PropertyToID("_FlashColor");
        /// <summary>Flash tints: red when hit, green when healed or helped.</summary>
        internal static readonly Color HitFlash=new(1f,.16f,.12f), BenefitFlash=new(.3f,1f,.38f);
        private Color _flashColor=HitFlash;
        private static readonly int BreathId=Shader.PropertyToID("_Breath");
        private static readonly int HdVolumeRectId = Shader.PropertyToID("_HdVolumeRect");
        private static readonly int FinishId=Shader.PropertyToID("_ActorFinish");
        private static readonly int HdVolumeId=Shader.PropertyToID("_HdVolume");
        private static readonly int WaterClipId=Shader.PropertyToID("_WaterClip");
        private float _waterClip=-10000f;
        private static readonly Dictionary<GameObject, ActorSpriteDepth> Lookup = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLookup() => Lookup.Clear();

        // Destroyed actors stay as keys; a long session creates thousands of them.
        private static void ForgetDestroyedActors()
        {
            var gone = new List<GameObject>();
            foreach (var entry in Lookup) if (!entry.Key || !entry.Value) gone.Add(entry.Key);
            foreach (var key in gone) Lookup.Remove(key);
        }

        private static ActorSpriteDepth FindFor(GameObject view)
        {
            if (!view) return null;
            if (Lookup.TryGetValue(view, out var cached))
            {
                if (cached) return cached;
                Lookup.Remove(view);
            }
            var depth = view.GetComponentInParent<ActorSpriteDepth>();
            if (!depth) depth = view.GetComponentInChildren<ActorSpriteDepth>();
            if (depth) Lookup[view] = depth;
            return depth;
        }

        /// <summary>Hide the actor below a water surface (world height); NaN turns it off.</summary>
        internal static void SetWaterClip(GameObject view,float height)
        {
            var depth=FindFor(view);
            if(depth) depth._waterClip=float.IsNaN(height) ? -10000f : height;
        }
        // Reimagined combat juice: red flash when hit, green when healed or helped; monsters breathe (vertical stretch from the feet).
        private float _flash, _scorchUntil;

        internal static void Scorch(GameObject view)
        {
            var depth = FindFor(view);
            if (depth) depth._scorchUntil = Time.time + .51f;
        }

        private bool _glowSet; // Glow asked for an exact amount this frame: shown before it fades
        private bool _monster, _volume;
        internal static void Flash(GameObject view) => Flash(view,HitFlash);
        internal static void Flash(GameObject view,Color color)
        {
            var depth=FindFor(view);
            if(depth) { depth._flash=1f; depth._flashColor=color; }
        }
        /// <summary>Partial tint for this frame (it fades like a flash); call every frame while it should last.</summary>
        internal static void Glow(GameObject view,Color color,float amount)
        {
            var depth=FindFor(view);
            if(depth) { depth._flash=Mathf.Clamp01(amount); depth._flashColor=color; depth._glowSet=true; }
        }
        /// <summary>Subtle continuous aura glow that never overwrites a stronger active hit/benefit flash.</summary>
        internal static void SoftGlow(GameObject view,Color color,float amount)
        {
            if(amount<=0f) return;
            var depth=FindFor(view);
            if(!depth) return;
            float clamped=Mathf.Clamp01(amount);
            if(depth._flash>clamped && !depth._glowSet) return;
            depth._flash=clamped;
            depth._flashColor=color;
            depth._glowSet=true;
        }
        private static readonly Dictionary<Material,Material> Materials=new();
        private static readonly Dictionary<Material,Material> LayeredMaterials=new();
        // Koh's body: colour still layered (no depth write) but a depth-only pass puts him in the depth
        // buffer, so AO/fog/DOF stop painting the scenery behind him over his body.
        private static readonly Dictionary<Material,Material> LayeredBodyMaterials=new();
        // Generated material -> the renderer's original material (the body/part variant can change).
        private static readonly Dictionary<Material,Material> GeneratedSource=new();
        private static readonly int DepthPassId=Shader.PropertyToID("_ActorDepthPass");
        private static readonly int DepthBiasId=Shader.PropertyToID("_ActorDepthBias");
        private KohSpriteView _koh;
        private bool _layeredActor;
        internal int HierarchyRefreshes { get; private set; }
        // Object.name allocates a new string on every read; LateUpdate runs per sprite, per frame.
        private static readonly Dictionary<Shader,string> ShaderNames=new();
        private static string ShaderName(Shader shader)
        {
            if(!ShaderNames.TryGetValue(shader,out var name)) ShaderNames[shader]=name=shader.name;
            return name;
        }
        private const float HierarchyRecoveryInterval=10f;
        private static Shader s_actorDepthShader;
        private static int s_viewerAheadFrame = -1;
        private static Camera s_viewerAheadCamera;
        private static Vector3 s_viewerAheadFlat;
        internal int VisibleFrame { get; private set; } = -1;
        private readonly List<SpriteRenderer> _sprites=new();
        private int _scannedHierarchyCount=-1;
        private bool _hierarchyDirty=true;
        private float _nextHierarchyRecovery;
        private static int s_staggerSeed;
        private readonly int _stagger=s_staggerSeed++&3;
        // Two actors on the same row of the screen share one depth plane, and where a long one reaches into the
        // other's tile the pixels flickered between them. Each stands a hair nearer the camera, Koh nearest.
        private const float KohDepthLead=.06f, DepthStep=.006f;
        private static int s_depthSlot;
        private readonly int _depthSlot=s_depthSlot++&7;
        internal float DepthLead => _layeredActor ? KohDepthLead : _depthSlot*DepthStep;
        private MaterialPropertyBlock _properties;
        private TownInteriorScene _interior;
        private Vector3 _facadeNormal;
        private float? _lyingSurfaceHeight;
        private bool _seated;
        private Vector3 _seatDepthOffset;
        private bool _furnitureCached;
        private Vector3 _furnitureInput, _furnitureOutput, _furnitureForward, _furnitureSide;
        private float _furnitureWidth;
        private TownInteriorScene _cachedInterior;
        private TownInteriorScene.FurnitureSurface[] _cachedAuthored;
        private int _cachedCapturedCount;
        private int _cachedFurnitureVersion;
        internal int FurnitureAnchorRebuilds { get; private set; }
        private Rect _cachedLayout;
        internal void SetSeated(bool seated,Vector3 depthOffset) { _seated=seated;_seatDepthOffset=depthOffset; }
        internal void SetInterior(TownInteriorScene interior) { _interior=interior; _furnitureCached=false; }
        // Window actors belong to the facade plane, even while their artwork
        // faces the camera. Ordinary actors keep their usual upright depth.
        internal void SetFacadeNormal(Vector3 normal) => _facadeNormal=normal.normalized;
        internal void SetLyingSurface(float? height) => _lyingSurfaceHeight = height;
        internal bool IsSeated => _seated;
        internal bool OnFacade => _facadeNormal!=Vector3.zero;
        internal bool IgnoreCloudShadow { get; set; }
        internal bool SoftenFaceShadows { get; set; }
        // Where the shader finds the face: a height inside the whole art cell, also when the sheet is packed.
        internal bool StrongFaceFill { get; set; }
        private Vector4 FaceBand(Sprite frame)
        {
            var cell = SpriteCells.Texels(frame);
            return new Vector4(cell.y / frame.texture.height, frame.texture.height / cell.height, StrongFaceFill ? 1.55f : 1f, 0f);
        }

        private static readonly int FaceFillId = Shader.PropertyToID("_FaceFill");
        private static readonly int IgnoreCloudShadowId = Shader.PropertyToID("_IgnoreCloudShadow");

        // Every depth-corrected actor (Koh, familiars, monsters, residents) also gets its ground shadow.
        private void OnEnable()
        {
            if (Lookup.Count >= 512) ForgetDestroyedActors();
            Lookup[gameObject] = this;
            _hierarchyDirty=true;
            _depthProperties.Clear();
            _nextHierarchyRecovery=Time.unscaledTime+1f+_stagger*.2f;
            // Koh's hands/equipment and the separate bike/rider cards intentionally overlap.
            // Their sortingOrder composes the artwork; equal-depth writes would fight that order.
            _koh=GetComponentInChildren<KohSpriteView>(true);
            _layeredActor=_koh || GetComponent<AuraBikeSpriteView>();
        }

        private void Awake()
        {
            if(!TryGetComponent<ActorGroundShadow>(out _)) gameObject.AddComponent<ActorGroundShadow>();
        }

        private void OnTransformChildrenChanged() => _hierarchyDirty=true;

        internal void MarkHierarchyDirty() => _hierarchyDirty=true;

        private void RefreshHierarchy()
        {
            GetComponentsInChildren(true,_sprites);
            _monster=GetComponentInChildren<MonsterTurnSpriteView>(true);
            _volume=_monster || GetComponentInChildren<KewneSpriteView>(true);
            // These classifiers affect depth writing; refresh them with the visual cache so
            // equipment or a bike component attached after OnEnable gets the right depth path.
            _koh=GetComponentInChildren<KohSpriteView>(true);
            _layeredActor=_koh || GetComponent<AuraBikeSpriteView>();
            _scannedHierarchyCount=transform.hierarchyCount;
            HierarchyRefreshes++;
            _nextHierarchyRecovery=Time.unscaledTime+HierarchyRecoveryInterval+_stagger*.2f;

            // Existing sprite objects can be toggled by animation banks without changing
            // hierarchyCount. A tiny relay turns those state changes into an immediate refresh.
            // Component additions on an existing Transform are still caught by the recovery scan.
            foreach(var sprite in _sprites)
            {
                if(!sprite) continue;
                if(!sprite.TryGetComponent<ActorHierarchyDirtyRelay>(out _))
                    sprite.gameObject.AddComponent<ActorHierarchyDirtyRelay>();
            }
            // Adding a relay invokes OnEnable synchronously; that invalidation is covered by
            // this scan, so clear it after relays are installed to avoid a duplicate scan next frame.
            RefreshPropertyOwners();
            _hierarchyDirty=false;
        }

        private Vector3 FurnitureDepthAnchor(Vector3 anchor)
        {
            if(!_interior) return anchor;
            var camera=ActorVisualBudget.Camera;
            if(!camera) return anchor;
            var forward=camera.transform.forward;forward.y=0f;
            if(forward.sqrMagnitude<.001f) return anchor;
            forward.Normalize();
            var side=camera.transform.right;side.y=0f;side.Normalize();
            float halfWidth=.25f;
            foreach(var sprite in _sprites)
                if(sprite && sprite.enabled && sprite.sprite)
                    halfWidth=Mathf.Max(halfWidth,SpriteCells.Of(sprite.sprite).extents.x*Mathf.Abs(sprite.transform.lossyScale.x));
            halfWidth=Mathf.Min(halfWidth,1.2f);
            var authored=_interior.AuthoredFurnitureSurfaces;
            int capturedCount=_interior.CapturedFurnitureSurfaces.Count;
            var layout=_interior.MapLayoutFootprint(new Rect(0f,0f,1f,1f));
            if(_furnitureCached && _cachedInterior==_interior && _cachedAuthored==authored &&
                _cachedCapturedCount==capturedCount && _cachedFurnitureVersion==_interior.FurnitureDepthVersion && _cachedLayout==layout &&
                _furnitureInput==anchor && _furnitureWidth==halfWidth &&
                _furnitureForward==forward && _furnitureSide==side) return _furnitureOutput;
            _furnitureCached=true; _cachedInterior=_interior; _cachedAuthored=authored;
            FurnitureAnchorRebuilds++;
            _cachedCapturedCount=capturedCount; _cachedLayout=layout;
            _cachedFurnitureVersion=_interior.FurnitureDepthVersion;
            _furnitureInput=anchor; _furnitureWidth=halfWidth; _furnitureForward=forward; _furnitureSide=side;
            float clearance=0f;
            var point=new Vector2(anchor.x,anchor.z);
            var ahead=new Vector2(forward.x,forward.z);
            var right=new Vector2(side.x,side.z);
            // Two plain loops: the yield-based FurnitureSurfaces() allocated per actor, per frame.
            if(authored!=null)
                foreach(var surface in authored)
                    clearance=FurnitureClearance(surface,anchor,point,ahead,right,halfWidth,clearance);
            foreach(var surface in _interior.CapturedFurnitureSurfaces)
                clearance=FurnitureClearance(surface,anchor,point,ahead,right,halfWidth,clearance);
            return _furnitureOutput=anchor-forward*clearance;
        }

        private float FurnitureClearance(TownInteriorScene.FurnitureSurface surface,Vector3 anchor,Vector2 point,
            Vector2 ahead,Vector2 right,float halfWidth,float clearance)
        {
            {
                if(surface.top<=anchor.y+.1f) return clearance; // Standing on top of furniture.
                var rect=_interior.MapLayoutFootprint(surface.footprint);
                // Preserve occlusion when Koh is behind the table. Only protect
                // the near side of nearby furniture, never walls/whole scenery.
                if(rect.Contains(point) || Vector2.Dot(rect.center-point,ahead)<=0f) return clearance;
                var nearest=new Vector2(Mathf.Clamp(point.x,rect.xMin,rect.xMax),Mathf.Clamp(point.y,rect.yMin,rect.yMax));
                if((nearest-point).sqrMagnitude>(halfWidth+.15f)*(halfWidth+.15f)) return clearance;
                float minimum=float.PositiveInfinity;
                var previous=new Vector2(rect.xMin,rect.yMax)-point;
                for(int edge=0;edge<4;edge++)
                {
                    var current=new Vector2(edge==0 || edge==3 ? rect.xMin : rect.xMax,edge<2 ? rect.yMin : rect.yMax)-point;
                    float a=Vector2.Dot(previous,right),b=Vector2.Dot(current,right);
                    if(Mathf.Abs(b)<=halfWidth) minimum=Mathf.Min(minimum,Vector2.Dot(current,ahead));
                    if(Mathf.Abs(b-a)>.0001f)
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            float t=(sign*halfWidth-a)/(b-a);
                            if(t>=0f && t<=1f) minimum=Mathf.Min(minimum,Vector2.Dot(Vector2.Lerp(previous,current,t),ahead));
                        }
                    previous=current;
                }
                if(!float.IsPositiveInfinity(minimum)) clearance=Mathf.Max(clearance,Mathf.Clamp(.025f-minimum,0f,.75f));
            }
            return clearance;
        }

        private void LateUpdate()
        {
            if(_glowSet) _glowSet=false; else if(_flash>0f) _flash=Mathf.Max(0f,_flash-Time.deltaTime*7f);
            if(!ActorVisualBudget.IsVisible(new Bounds(transform.position,Vector3.one*6f))) return;
            VisibleFrame = Time.frameCount;
            float flash = _flash;
            Color flashColor = _flashColor;
            if (_scorchUntil > 0f)
            {
                float remaining = _scorchUntil - Time.time;
                float soot = .78f * Mathf.Clamp01(remaining * 2.6f);
                if (remaining <= 0f) _scorchUntil = 0f;
                else if (soot > flash)
                {
                    flash = soot;
                    flashColor = Color.Lerp(new Color(.064f,.024f,.016f), new Color(1f,.31f,.035f),
                        (remaining - .42f) * 12f);
                }
            }
            // Keep the cheap structural count check so new/removed child objects are picked
            // up immediately. Component changes on an existing Transform use a rare recovery
            // scan (2s) plus relays on sprite objects for enable/disable and reparent events.
            int hierarchyCount=transform.hierarchyCount;
            if(_hierarchyDirty || hierarchyCount!=_scannedHierarchyCount || Time.unscaledTime>=_nextHierarchyRecovery)
                RefreshHierarchy();
            _properties ??= new MaterialPropertyBlock();
            // All body pieces share one physical depth plane. A separate head
            // origin would leave its entire card behind nearby furniture.
            var anchor=transform.position;
            foreach(var part in _sprites)
                if(part && part.enabled && part.sprite)
                    anchor.y=Mathf.Min(anchor.y,part.transform.position.y);
            anchor=_seated ? transform.position+_seatDepthOffset : FurnitureDepthAnchor(anchor);
            if(!_seated && _facadeNormal==Vector3.zero && ActorVisualBudget.Camera is { } viewer && viewer)
            {
                int frame = Time.frameCount;
                if (frame != s_viewerAheadFrame || viewer != s_viewerAheadCamera)
                {
                    s_viewerAheadFrame = frame;
                    s_viewerAheadCamera = viewer;
                    var ahead = viewer.transform.forward; ahead.y = 0f;
                    s_viewerAheadFlat = ahead.sqrMagnitude > .001f ? ahead.normalized : Vector3.zero;
                }
                if (s_viewerAheadFlat != Vector3.zero) anchor -= s_viewerAheadFlat * DepthLead;
            }
            Vector3 depthNormal = _facadeNormal;
            if (_lyingSurfaceHeight is float surfaceHeight)
            {
                anchor.y = surfaceHeight;
                depthNormal = Vector3.up;
            }
            if (!s_actorDepthShader) s_actorDepthShader = Resources.Load<Shader>("Shaders/ActorSpriteDepth");
            foreach(var sprite in _sprites)
            {
                if(!sprite || !sprite.enabled || !sprite.sprite) continue;
                var source=sprite.sharedMaterial;
                if(!source || !source.shader) continue;
                if(_layeredActor || source.shader != s_actorDepthShader)
                {
                    if(GeneratedSource.TryGetValue(source,out var original) && original) source=original;
                    string shaderName=ShaderName(source.shader);
                    bool body=_koh && sprite==_koh.BodyRenderer && !_koh.RidingBike;
                    if(shaderName!="AzureDreams/ActorSpriteDepth" || _layeredActor)
                    {
                        // A SpriteRenderer created at runtime gets the pipeline's default sprite material:
                        // Sprites/Default in Built-in, the 2D Sprite-Unlit/Lit-Default shaders in URP.
                        if(shaderName!="AzureDreams/ActorSpriteDepth" && shaderName!="Sprites/Default" && shaderName!="AzureDreams/KohColorKey" &&
                           !shaderName.StartsWith("Universal Render Pipeline/2D/Sprite-",System.StringComparison.Ordinal)) continue;
                        var cache=!_layeredActor ? Materials : body ? LayeredBodyMaterials : LayeredMaterials;
                        if(!cache.TryGetValue(source,out var material) || !material)
                        {
                            var shader=s_actorDepthShader;
                            if(!shader) continue;
                            material=new Material(shader){name=source.name+" (upright depth)",hideFlags=HideFlags.HideAndDontSave};
                            if(source.HasProperty("_Color")) material.SetColor("_Color",source.GetColor("_Color"));
                            material.SetFloat("_ColorKey",shaderName=="AzureDreams/KohColorKey" ? 1f :
                                source.HasProperty("_ColorKey") ? source.GetFloat("_ColorKey") : 0f);
                            material.SetFloat(ZWrite,_layeredActor ? 0f : 1f);
                            material.SetFloat(DepthPassId,body ? 1f : 0f);
                            material.SetShaderPassEnabled("SRPDefaultUnlit",body);
                            // Layered parts test against the body's depth on the same plane: a tiny bias
                            // keeps the shield/weapon/bike in front of it from z-fighting.
                            material.SetFloat(DepthBiasId,_layeredActor && !body ? -1f : 0f);
                            cache[source]=material;
                            GeneratedSource[material]=source;
                        }
                        if(sprite.sharedMaterial!=material) sprite.sharedMaterial=material;
                    }
                }
                var frame = sprite.sprite;
                PropertyStamps.TryGetValue(sprite, out var stamp);
                var inputs = new DepthProperties
                {
                    anchor = anchor, normal = depthNormal, flash = flash, flashColor = flashColor,
                    water = _waterClip, ignoreCloud = IgnoreCloudShadow ? 1f : 0f,
                    breath = _monster && AssetMode.IsReimagined ? .03f : 0f,
                    finish = _koh && AssetMode.IsReimagined ? _koh.SurfaceFinish(sprite) : 0f,
                    volume = _volume && !IgnoreCloudShadow && AssetMode.IsReimagined && !MobileProfile.Active ? 1f : 0f,
                    frame = frame, material = sprite.sharedMaterial, revision = stamp != null ? stamp.revision : 0,
                    face = SoftenFaceShadows ? FaceBand(frame) : Vector4.zero
                };
                if (_depthProperties.TryGetValue(sprite, out var previous) && previous.Same(in inputs))
                { PropertyUploadsSkipped++; continue; }
                using var uploadMarker = PropertyUploadMarker.Auto();
                sprite.GetPropertyBlock(_properties);
                _properties.SetVector(Anchor, inputs.anchor);
                _properties.SetVector(DepthNormal, inputs.normal);
                _properties.SetFloat(FlashId, inputs.flash);
                _properties.SetFloat(IgnoreCloudShadowId, inputs.ignoreCloud);
                _properties.SetVector(FaceFillId, inputs.face);
                _properties.SetColor(FlashColorId, inputs.flashColor);
                _properties.SetFloat(WaterClipId, inputs.water);
                _properties.SetFloat(BreathId, inputs.breath);
                _properties.SetFloat(FinishId, inputs.finish);
                _properties.SetFloat(HdVolumeId, inputs.volume);
                if (frame && AssetMode.IsReimagined && !MobileProfile.Active)
                {
                    var boundsPx = frame.rect;
                    _properties.SetVector(HdVolumeRectId, new Vector4(boundsPx.xMin + .5f, boundsPx.yMin + .5f,
                        boundsPx.xMax - .5f, boundsPx.yMax - .5f));
                }
                sprite.SetPropertyBlock(_properties);
                if (stamp != null) inputs.revision = ++stamp.revision;
                _depthProperties[sprite] = inputs;
                PropertyUploads++;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearMaterials()
        {
            foreach(var material in Materials.Values) if(material) Destroy(material);
            Materials.Clear();
            foreach(var material in LayeredMaterials.Values) if(material) Destroy(material);
            LayeredMaterials.Clear();
            foreach(var material in LayeredBodyMaterials.Values) if(material) Destroy(material);
            LayeredBodyMaterials.Clear();
            PropertyStamps.Clear();
            _propertyRegistrationEpoch++;
            GeneratedSource.Clear();
            ShaderNames.Clear();
        }
    }
}
