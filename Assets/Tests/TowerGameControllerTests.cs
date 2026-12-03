using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AzureDreamsReimagined;

public class TowerGameControllerTests
{
    private GameObject _go;
    private TowerGameController _ctrl;
    private GameObject _playerPrefab;
    private GameObject _creaturePrefab;
    private GameObject _npcPrefab;
    private ActorDefinition _playerDef;
    private ActorDefinition _creatureDef;
    private ActorDefinition _npcDef;
    private Material _groundMat;
    private Material _wallMat;
    private Material _accentMat;
    private Camera _camera;

    [SetUp]
    public void SetUp()
    {
        _go = new GameObject("GameController");
        _ctrl = _go.AddComponent<TowerGameController>();

        _playerPrefab = new GameObject("PlayerPrefab");
        _creaturePrefab = new GameObject("CreaturePrefab");
        _npcPrefab = new GameObject("NPCPrefab");

        _playerDef = ScriptableObject.CreateInstance<ActorDefinition>();
        _playerDef.Configure("Player", ActorKind.Player, 20, 3, 0.16f, Color.white, null);
        _creatureDef = ScriptableObject.CreateInstance<ActorDefinition>();
        _creatureDef.Configure("Creature", ActorKind.TowerCreature, 10, 2, 0.16f, Color.white, null);
        _npcDef = ScriptableObject.CreateInstance<ActorDefinition>();
        _npcDef.Configure("NPC", ActorKind.Townsperson, 10, 0, 0.16f, Color.white, null);

        _groundMat = new Material(Shader.Find("Standard"));
        _wallMat = new Material(Shader.Find("Standard"));
        _accentMat = new Material(Shader.Find("Standard"));

        _camera = new GameObject("Camera").AddComponent<Camera>();

        _ctrl.Configure(_playerPrefab, _creaturePrefab, _npcPrefab,
            _playerDef, _creatureDef, _npcDef,
            _groundMat, _wallMat, _accentMat, _camera);
    }

    [TearDown]
    public void TearDown()
    {
        Object.Destroy(_go);
        Object.Destroy(_playerPrefab);
        Object.Destroy(_creaturePrefab);
        Object.Destroy(_npcPrefab);
        Object.Destroy(_playerDef);
        Object.Destroy(_creatureDef);
        Object.Destroy(_npcDef);
        Object.Destroy(_groundMat);
        Object.Destroy(_wallMat);
        Object.Destroy(_accentMat);
        Object.Destroy(_camera.gameObject);
    }

    [Test]
    public void Start_EntersTown()
    {
        // Start is called by Unity, but here we test logic directly via reflection
        var enterTownMethod = typeof(TowerGameController).GetMethod("EnterTown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        enterTownMethod.Invoke(_ctrl, null);

        var areaField = typeof(TowerGameController).GetField("_area", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var area = (int)areaField.GetValue(_ctrl);
        Assert.AreEqual(0, area); // Area.Town = 0
    }

    [UnityTest]
    public IEnumerator RedesignedPortraitLoadsOnDemandAndSharesTheGalleryTexture()
    {
        _ctrl.enabled = false;
        var previous = AssetMode.Current;
        var controllerType = typeof(TowerGameController);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var streamImage = controllerType.GetMethod("StreamImage", flags);
        var requests = (IDictionary)controllerType.GetField("_portraitRequests", flags).GetValue(_ctrl);
        var textures = (IDictionary)controllerType.GetField("_streamedPortraits", flags).GetValue(_ctrl);
        const string dialoguePath = "Portraits/Dialogue/CherrlRetail_variant0_frame0.png";
        const string galleryPath = "Reimagined/Portraits/Dialogue/Cherrl_variant0_frame0.png";
        Texture2D Load(string path, bool exact) => (Texture2D)streamImage.Invoke(_ctrl, new object[] { path, exact });
        try
        {
            AssetMode.Select(ArtStyle.Reimagined, save: false);
            Assert.That(textures.Count, Is.Zero);
            Assert.That(requests.Count, Is.Zero);
            Assert.That(Load(dialoguePath, false), Is.Null);
            Assert.That(Load(galleryPath, true), Is.Null);
            Assert.That(requests.Count, Is.EqualTo(1));

            Texture2D portrait = null;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!(portrait = Load(dialoguePath, false)) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(portrait, Is.Not.Null);
            Assert.That(portrait.width, Is.GreaterThan(512));
            Assert.That(Load(galleryPath, true), Is.SameAs(portrait));
            Assert.That(textures.Count, Is.EqualTo(1));
        }
        finally
        {
            AssetMode.Select(previous, save: false);
        }
    }

    [UnityTest]
    public IEnumerator GroundItemsStreamRedesignedIconAfterSpawnAndRestoreOriginalInClassic()
    {
        _ctrl.enabled = false;
        var previous = AssetMode.Current;
        var type = typeof(TowerGameController);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var icons = (IDictionary)type.GetField("_groundItemIcons", flags).GetValue(_ctrl);
        var request = type.GetField("_groundItemIconRequest", flags);
        var createView = type.GetMethod("CreateGroundItemView", flags);
        var refreshStyle = type.GetMethod("RefreshGroundItemIconStyle", flags);
        var herb = new AzureDreams.Core.DungeonItemEntry(1, AzureDreams.Core.ItemSystem.Kind.Herb, 0, 0);
        SpriteRenderer Spawn(Vector2Int cell) =>
            ((GameObject)createView.Invoke(_ctrl, new object[] { cell, herb })).GetComponent<SpriteRenderer>();
        try
        {
            AssetMode.Select(ArtStyle.Classic, save: false);
            Assert.That(icons.Count, Is.Zero);
            var first = Spawn(Vector2Int.zero);
            var original = first.sprite;
            Assert.That(original, Is.Not.Null);
            Assert.That(request.GetValue(_ctrl), Is.Null);
            float originalWidth = first.bounds.size.x;

            AssetMode.Select(ArtStyle.Reimagined, save: false);
            refreshStyle.Invoke(_ctrl, null);
            var second = Spawn(Vector2Int.right);
            Assert.That(icons.Count, Is.EqualTo(1));
            Assert.That(first.sprite, Is.SameAs(original));
            float deadline = Time.realtimeSinceStartup + 10f;
            while (first.sprite == original && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(first.sprite, Is.Not.SameAs(original));
            Assert.That(first.sprite.texture.width, Is.EqualTo(1254));
            Assert.That(second.sprite, Is.SameAs(first.sprite));
            Assert.That(first.bounds.size.x, Is.EqualTo(originalWidth).Within(0.01f));

            AssetMode.Select(ArtStyle.Classic, save: false);
            refreshStyle.Invoke(_ctrl, null);
            Assert.That(first.sprite, Is.SameAs(original));
            Assert.That(second.sprite, Is.SameAs(original));
            Assert.That(request.GetValue(_ctrl), Is.Null);
        }
        finally
        {
            AssetMode.Select(previous, save: false);
        }
    }

    [Test]
    public void EnterTower_SetsFloorToOne()
    {
        var enterTowerMethod = typeof(TowerGameController).GetMethod("EnterTower", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        enterTowerMethod.Invoke(_ctrl, null);

        var floorField = typeof(TowerGameController).GetField("_floor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.AreEqual(1, (int)floorField.GetValue(_ctrl));
    }

    [Test]
    public void ReturnToTown_Survived_BanksLoot()
    {
        var enterTowerMethod = typeof(TowerGameController).GetMethod("EnterTower", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        enterTowerMethod.Invoke(_ctrl, null);

        // Loot now belongs to the run manager; preserve the same banking assertion.
        var runField = typeof(TowerGameController).GetField("_towerRun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        ((TowerRunManager)runField.GetValue(_ctrl)).AddLoot(25);

        var returnMethod = typeof(TowerGameController).GetMethod("ReturnToTown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        returnMethod.Invoke(_ctrl, new object[] { true });

        var goldField = typeof(TowerGameController).GetField("_gold", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.AreEqual(25, (int)goldField.GetValue(_ctrl));
    }

    [Test]
    public void ReturnToTown_Defeated_KeepsHalfLoot()
    {
        var enterTowerMethod = typeof(TowerGameController).GetMethod("EnterTower", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        enterTowerMethod.Invoke(_ctrl, null);

        // Exercise the canonical run state rather than the obsolete HUD mirror.
        var runField = typeof(TowerGameController).GetField("_towerRun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        ((TowerRunManager)runField.GetValue(_ctrl)).AddLoot(10);

        var returnMethod = typeof(TowerGameController).GetMethod("ReturnToTown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        returnMethod.Invoke(_ctrl, new object[] { false });

        var goldField = typeof(TowerGameController).GetField("_gold", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.AreEqual(5, (int)goldField.GetValue(_ctrl));
    }
}
