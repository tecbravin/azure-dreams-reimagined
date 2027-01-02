using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Frame-time stability: shader warm-up during the title, ahead-of-time decoding of
    /// tower-only art, pooled one-shot FX and a cap on per-frame animation time.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // ------------------------------------------------------------------ delta cap
        // Unity also caps Time.deltaTime with this value. After a hitch (GC, asset load)
        // presentation code used to advance up to 1/3 s in one frame, so walks, spells and
        // FX visibly skipped. The retail game ran on fixed 30 Hz ticks: a 0.1 s cap is at
        // most 3 ticks. Below 10 fps the game slows down instead of jumping. Unscaled time
        // (UI, music, save timers) is not affected.
        private const float MaxPresentationDeltaTime = 0.1f;

        private void ApplyFramePacing()
        {
            Time.maximumDeltaTime = MaxPresentationDeltaTime;
            ApplyMobileProfile();
        }

        // ------------------------------------------------------------------ shader warm-up
        // There is no recorded ShaderVariantCollection (m_PreloadedShaders is empty), so on
        // WebGL every shader/variant was compiled and linked the first time it was drawn:
        // the first spell, the first FX, the fusion glow, a new tower tileset... Drawing each
        // one once into a tiny off-screen target forces that work during the title instead.
        private const int WarmUpDrawsPerFrame = 6;
        private const double WarmUpFrameBudget = 0.002;

        // Shaders that are created from code (Shader.Find / Resources) and so are not
        // necessarily referenced by any material loaded at startup.
        private static readonly string[] WarmUpShaderNames =
        {
            "AzureDreams/ActorSpriteDepth", "AzureDreams/ArcadeCreature", "AzureDreams/AuraBikeDust",
            "AzureDreams/FusionGlow", "AzureDreams/KohColorKey", "AzureDreams/KohForegroundWall",
            "AzureDreams/PSX Indexed CLUT", "AzureDreams/PSX Vertex Lit", "AzureDreams/PoolBasin",
            "AzureDreams/PoolResident", "AzureDreams/RetailTowerBackdrop", "AzureDreams/RetailTowerTile",
            "AzureDreams/RetailTowerTranslucent", "AzureDreams/TownCaptured", "AzureDreams/TownInteriorUnlit",
            "AzureDreams/TownWater", "AzureDreams/ActorGroundShadow", "AzureDreams/TowerBrazierParticle",
            "AzureDreams/TowerNaturalFoliage", "AzureDreams/TowerObstacleSurface", "AzureDreams/NativeAdditiveSprite", "AzureDreams/TownNaturalSurface", "Sprites/Default", "Unlit/Texture",
            "Universal Render Pipeline/2D/Sprite-Unlit-Default", "Universal Render Pipeline/Particles/Unlit",
            "Universal Render Pipeline/Unlit", "AzureDreams/TowerEntrancePortal", "AzureDreams/StoredFamiliarAura",
        };

        private static readonly string[] WarmUpShaderResources =
        {
            "Shaders/ActorSpriteDepth", "Shaders/AuraBikeDust", "Shaders/FusionGlow", "Shaders/KohForegroundWall",
            "Shaders/PoolBasin", "Shaders/PoolResident", "Shaders/RetailTowerBackdrop", "Shaders/RetailTowerTile",
            "Shaders/RetailTowerTranslucent", "Town/Arcade/Creature", "Shaders/ActorGroundShadow",
            "Shaders/TowerBrazierParticle", "Shaders/TowerNaturalFoliage", "Shaders/TownNaturalSurface", "Shaders/TownDetail", "Shaders/StoredFamiliarPad", "Shaders/DustMote", "Shaders/ScreenDissolve",
            "Shaders/ReturnMagic", "Shaders/TowerObstacleSurface", "Shaders/NativeAdditiveSprite", "Shaders/ParticlePuff", "Shaders/RareGlow",
            "Shaders/TownLeaf", "Shaders/BellTint", "Shaders/DeathVortex", "Shaders/ElementalWall", "Shaders/FlameFireHD",
            "Shaders/HolyBeam", "Shaders/IfritAsh", "Shaders/InteriorObjectSurface", "Shaders/NyuelTongue",
            "Shaders/SnowmanPuddle", "Shaders/Steam", "Shaders/SceneryMaps", "Shaders/TownCanopyShadow", "Shaders/UBoatSubmerged",
            "Shaders/WaterCrystal", "Town/Arcade/SoilclawSprite", "Shaders/SpellFire", "Shaders/SpellField", "Shaders/SpellEnchantment",
            "Shaders/VolcanicLava", "Shaders/SapphireIce", "Shaders/TowerMist",
        };

        private static readonly string[] FxPrefabNames =
            { "FX_Dust", "FX_Fire", "FX_Lightning", "FX_Magic", "FX_Smoke", "FX_Water" };

        private bool _renderingWarmedUp;

        private IEnumerator WarmUpRendering()
        {
            if (_renderingWarmedUp) yield break;
            _renderingWarmedUp = true;
            // Let the title draw its first frame before doing any extra GPU work.
            yield return null;

            var materials = new List<Material>();
            var temporary = new List<Material>();
            var seen = new HashSet<string>();
            var key = new StringBuilder();

            void Consider(Material material)
            {
                if (!material || !material.shader || !material.shader.isSupported) return;
                // Editor-internal / runtime-only helper materials (and their HideAndDontSave
                // copies) are not game content; their shaders come from the lists below.
                if ((material.hideFlags & HideFlags.DontSave) != 0 && !temporary.Contains(material)) return;
                // A dynamic font has a 0x0 atlas until its first glyph; drawing it logs "NULL or empty texture".
                if (material.HasProperty("_MainTex") && material.mainTexture is { } main && main.width <= 0) return;
                key.Clear().Append(material.shader.name);
                foreach (var keyword in material.shaderKeywords) key.Append('|').Append(keyword);
                if (!seen.Add(key.ToString())) return;
                materials.Add(material);
                WarmedShaders.Add(material.shader);
            }

            void ConsiderShader(Shader shader)
            {
                if (!shader || !shader.isSupported || seen.Contains(shader.name)) return;
                var material = new Material(shader) { name = "Warm-up " + shader.name, hideFlags = HideFlags.HideAndDontSave };
                temporary.Add(material);
                Consider(material);
            }

            // Every material already loaded (scene, serialized prefabs: tower tiles, NPCs...),
            // one per shader + keyword combination; then the code-created shaders and FX.
            // The scan builds a keyword string per material: spread it over frames so the title does not hitch.
            double deadline = Time.realtimeSinceStartupAsDouble + WarmUpFrameBudget;
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                Consider(material);
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    yield return null;
                    deadline = Time.realtimeSinceStartupAsDouble + WarmUpFrameBudget;
                }
            }
            foreach (var path in WarmUpShaderResources) ConsiderShader(AssetMode.Load<Shader>(path));
            foreach (var shaderName in WarmUpShaderNames) ConsiderShader(Shader.Find(shaderName));
            foreach (var fxName in FxPrefabNames)
            {
                // The six general FX are built in code by ParticleFxLibrary using ParticlePuff/DustMote,
                // which are already warmed up via WarmUpShaderResources; skip loading legacy prefab renderers.
                if (fxName is "FX_Dust" or "FX_Fire" or "FX_Lightning" or "FX_Magic" or "FX_Smoke" or "FX_Water") continue;
                var prefab = AssetMode.Load<GameObject>("FX/" + fxName);
                if (!prefab) continue;
                foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials) Consider(material);
            }

            var mesh = new Mesh { name = "Warm-up quad", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(new List<Vector3> { new(-.5f, -.5f, 0f), new(.5f, -.5f, 0f), new(.5f, .5f, 0f), new(-.5f, .5f, 0f) });
            mesh.SetUVs(0, new List<Vector2> { new(0f, 0f), new(1f, 0f), new(1f, 1f), new(0f, 1f) });
            mesh.SetColors(new List<Color32> { Color.white, Color.white, Color.white, Color.white });
            mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            var target = RenderTexture.GetTemporary(4, 4, 16, RenderTextureFormat.ARGB32);
            var commands = new CommandBuffer { name = "Azure Dreams shader warm-up" };
            try
            {
                int index = 0;
                while (index < materials.Count)
                {
                    double drawDeadline = Time.realtimeSinceStartupAsDouble + WarmUpFrameBudget;
                    int drawn = 0;
                    do
                    {
                        var material = materials[index++];
                        if (!material) continue;
                        commands.Clear();
                        commands.SetRenderTarget(target);
                        commands.ClearRenderTarget(true, true, Color.clear);
                        commands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
                        commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, -1);
                        try { Graphics.ExecuteCommandBuffer(commands); }
                        catch (System.Exception error) { Debug.LogWarning($"Shader warm-up skipped a material: {error.Message}"); }
                        drawn++;
                    }
                    while (index < materials.Count && drawn < WarmUpDrawsPerFrame &&
                        Time.realtimeSinceStartupAsDouble < drawDeadline);
                    yield return null;
                }
            }
            finally
            {
                commands.Release();
                RenderTexture.ReleaseTemporary(target);
                Destroy(mesh);
                foreach (var material in temporary) if (material) Destroy(material);
            }
        }

        // ------------------------------------------------------------------ tower prewarm
        /// <summary>
        /// Builds what used to be created the first time it was needed mid-fight: Koh's hit,
        /// collapse and egg-warming banks (PNG decodes), the sword-mixture atlas, the fusion
        /// glow and one pooled instance of every FX prefab. Runs while entering the tower,
        /// which is already behind a transition.
        /// </summary>
        private void PrewarmTowerPresentation()
        {
            PreloadRoomEchoes();
            PrepareAmbientSound(Area.Tower);
            if (_kohSprite) _kohSprite.PrewarmTowerFrames();
            BuildSwordMixtureSprites();
            EnsureFusionGlowAssets();
            if (ParticlesEnabled) // off: do not even load them
                foreach (var fxName in FxPrefabNames) PrewarmFx(AssetMode.Load<GameObject>("FX/" + fxName));
            // Floor 2 visitors (Ghosh / Selfi) load their HD atlas + clip JSON when the floor is built; do it ahead.
            if (_floor == 1 && !_floorTwoArtPrewarmed) StartCoroutine(PrewarmFloorTwoVisitorArt());
        }

        private bool _floorTwoArtPrewarmed;
        private readonly List<Object> _floorTwoArtHold = new();

        private System.Collections.IEnumerator PrewarmFloorTwoVisitorArt()
        {
            _floorTwoArtPrewarmed = true;
            foreach (var bank in new[] { "gosh", "selfy_equipped" })
            {
                yield return null;
                var atlas = AssetMode.Load<Texture2D>(RetailResidentBanks.Folder + bank);
                if (atlas) _floorTwoArtHold.Add(atlas); // keep referenced so it is not unloaded before floor 2
                yield return null;
                var data = AssetMode.Load<TextAsset>(RetailResidentBanks.Folder + bank);
                if (data) _floorTwoArtHold.Add(data);
            }
        }

        // ------------------------------------------------------------------ FX pool
        // SpawnFx used to Instantiate + Destroy one particle prefab per hit or spell.
        private struct PooledFxItem
        {
            public readonly GameObject Instance;
            public readonly ParticleSystem[] Systems;
            public float LastSpeed;
            public PooledFxItem(GameObject instance, ParticleSystem[] systems)
            { Instance = instance; Systems = systems; LastSpeed = float.NaN; }
        }

        private sealed class FxPool
        {
            public readonly Stack<PooledFxItem> Idle = new();
            public bool Decorative;
            public float Lifetime;
            public float BaseSimulationSpeed = 1f;
        }

        private readonly struct ActiveFx
        {
            public readonly PooledFxItem Item;
            public readonly FxPool Pool;
            public readonly float ReleaseAt;
            public readonly int Frame;
            public ActiveFx(PooledFxItem item, FxPool pool, float releaseAt)
            { Item = item; Pool = pool; ReleaseAt = releaseAt; Frame = Time.frameCount; }
        }

        private readonly Dictionary<GameObject, FxPool> _fxPools = new();
        private readonly List<ActiveFx> _activeFx = new();
        private int _idleFxCount;
        private static int IdleFxLimit => MobileProfile.Active ? 16 : 32;
        // The bomb trap covers up to 33 tiles, more than the usual limit: extra room while it burns.
        private int _blastFxRoom;
        private float _blastFxUntil;

        private void ReserveBlastFx(int tiles)
        {
            _blastFxRoom = tiles;
            _blastFxUntil = Time.time + 3f;
        }
        private Transform _fxPoolRoot;

        private Transform FxPoolRoot
        {
            get
            {
                if (_fxPoolRoot) return _fxPoolRoot;
                // Inactive parent: pooled instances neither render nor run Awake/playOnAwake.
                var root = new GameObject("FX pool");
                root.SetActive(false);
                root.transform.SetParent(transform, false);
                _fxPoolRoot = root.transform;
                return _fxPoolRoot;
            }
        }

        private FxPool PoolFor(GameObject prefab)
        {
            if (_fxPools.TryGetValue(prefab, out var pool)) return pool;
            pool = new FxPool { Decorative = prefab == _fxDust };
            var system = prefab.GetComponentInChildren<ParticleSystem>(true);
            if (system) pool.BaseSimulationSpeed = system.main.simulationSpeed;
            _fxPools[prefab] = pool;
            return pool;
        }

        private void PrewarmFx(GameObject prefab)
        {
            if (!prefab || !ParticlesEnabled) return;
            var pool = PoolFor(prefab);
            if (pool.Idle.Count == 0 && _idleFxCount < IdleFxLimit)
            {
                pool.Idle.Push(CreatePooledFx(prefab));
                _idleFxCount++;
            }
        }

        private PooledFxItem CreatePooledFx(GameObject prefab)
        {
            // The six general effects are built in code (ParticleFxLibrary.cs); anything else is its prefab.
            var instance = ParticleFxLibrary.Build(prefab.name);
            if (instance) instance.transform.SetParent(FxPoolRoot, false);
            else instance = Instantiate(prefab, FxPoolRoot, false);
            instance.SetActive(false);
            // Only stage creation under the inactive root. Keep the same parent on reuse.
            instance.transform.SetParent(transform, false);
            var systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            var pool = PoolFor(prefab);
            foreach (var system in systems)
            {
                var main = system.main;
                main.loop = false;
                main.cullingMode = ParticleSystemCullingMode.Pause;
                if (pool.Decorative) main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                pool.Lifetime = Mathf.Max(pool.Lifetime, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
            }
            return new PooledFxItem(instance, systems);
        }

        private void ReturnPooledFx(in ActiveFx fx)
        {
            if (!fx.Item.Instance) return;
            if (fx.Item.Systems != null && fx.Item.Systems.Length > 0 && fx.Item.Systems[0])
                fx.Item.Systems[0].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            fx.Item.Instance.SetActive(false);
            if (_idleFxCount >= IdleFxLimit)
            {
                DestroyGenerated(fx.Item.Instance);
                return;
            }
            _idleFxCount++;
            fx.Pool.Idle.Push(fx.Item);
        }

        private void SpawnPooledFx(GameObject prefab, Vector3 position, float? animationSpeed, float dustScale = 1f)
        {
            if (!ParticlesEnabled) return;
            int maxActive = MobileProfile.Active ? 12 : 28;
            if (Time.time < _blastFxUntil) maxActive += _blastFxRoom;
            if (_activeFx.Count >= maxActive)
            {
                int victim = 0;
                while (victim < _activeFx.Count && !_activeFx[victim].Pool.Decorative) victim++;
                if (victim == _activeFx.Count)
                {
                    // The oldest effect was born this very frame: removing it would mean it is never seen.
                    if (prefab == _fxDust || _activeFx[0].Frame == Time.frameCount) return;
                    victim = 0;
                }
                var oldest = _activeFx[victim];
                _activeFx.RemoveAt(victim);
                ReturnPooledFx(oldest);
            }
            var pool = PoolFor(prefab);
            PooledFxItem item = default;
            while (pool.Idle.Count > 0 && !item.Instance)
            {
                item = pool.Idle.Pop();
                _idleFxCount--;
            }
            if (!item.Instance) item = CreatePooledFx(prefab);
            var instance = item.Instance;
            instance.transform.localScale = prefab == _fxDust ? Vector3.one * dustScale : Vector3.one;
            instance.transform.SetPositionAndRotation(position, Quaternion.identity);
            instance.SetActive(true);

            var systems = item.Systems;
            float lifetime = 2f;
            if (systems != null && systems.Length > 0)
            {
                // Reset from the prefab value: a reused instance keeps the previous speed.
                float speed = pool.BaseSimulationSpeed *
                    (animationSpeed ?? (_area == Area.Tower ? TowerAnimationSpeed : 1f));
                lifetime = pool.Lifetime / Mathf.Max(.01f, speed) + .1f;
                if (item.LastSpeed != speed)
                {
                    for (int i = 0; i < systems.Length; i++)
                    {
                        var main = systems[i].main;
                        main.simulationSpeed = speed;
                    }
                    item.LastSpeed = speed;
                }
                if (systems[0])
                {
                    systems[0].Clear(true);
                    systems[0].Play(true);
                }
            }
            _activeFx.Add(new ActiveFx(item, pool, Time.time + lifetime));
        }

        private void TickFxPool()
        {
            float now = Time.time;
            bool particlesOn = ParticlesEnabled;
            TickCombatBursts(now);
            TickTrails(particlesOn);
            TickImpactDetails();
            TickDodgeAfterImages();
            ParticleFxLibrary.TickStench(particlesOn, now);
            for (int i = _activeFx.Count - 1; i >= 0; i--)
            {
                var fx = _activeFx[i];
                if (particlesOn && fx.Item.Instance && now < fx.ReleaseAt &&
                    (now < fx.ReleaseAt - 0.15f || fx.Item.Systems.Length == 0 || fx.Item.Systems[0].IsAlive(true))) continue;
                _activeFx.RemoveAt(i);
                ReturnPooledFx(fx);
            }
        }
    }
}
