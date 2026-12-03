using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using AzureDreamsReimagined;

namespace AzureDreams.Reimagined.EditorTests
{
    public sealed class BeldoHomecomingTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] Homes =
        {
            "Interior_01_koh_house_1", "Interior_02_koh_house_2", "Interior_03_koh_house_3"
        };

        private readonly List<Scene> _previewScenes = new();
        private GameObject _stubObject;
        private TowerGameController _controller;
        private GameObject _player;

        [TearDown]
        public void TearDown()
        {
            if (_controller)
            {
                var generated = (List<GameObject>)GetField("_generated").GetValue(_controller);
                generated.Clear();
                Set("_homecomingCast", null);
                Set("_player", null);
                Set("_interior", null);
                Set("_beldoCreditsPlayer", null);
                Set("_beldoCreditsTexture", null);
            }

            if (_stubObject) UnityEngine.Object.DestroyImmediate(_stubObject);
            _stubObject = null;
            _controller = null;
            _player = null;

            for (int i = _previewScenes.Count - 1; i >= 0; i--)
                if (_previewScenes[i].IsValid()) EditorSceneManager.ClosePreviewScene(_previewScenes[i]);
            _previewScenes.Clear();
        }

        [TestCaseSource(nameof(HomeCases))]
        public void StageHomecomingCastPlacesFourteenUniqueGuestsOnSafeFloor(string homeScenePath)
        {
            var demoScene = OpenPreview("Assets/AzureDreams/Scenes/ReimaginedDemo.unity");
            var source = FindComponent<TowerGameController>(demoScene);
            Assert.That(source, Is.Not.Null, "Demo scene must provide the serialized controller configuration.");

            var roomScene = OpenPreview(homeScenePath);
            var room = FindComponent<TownInteriorScene>(roomScene);
            Assert.That(room, Is.Not.Null, "Home scene must contain its authored interior data.");

            _stubObject = new GameObject("Beldo Homecoming EditMode Stub");
            _stubObject.SetActive(false);
            SceneManager.MoveGameObjectToScene(_stubObject, roomScene);
            _controller = _stubObject.AddComponent<TowerGameController>();
            _controller.enabled = false;
            CopyField(source, "_storyResidents");
            CopyField(source, "_prologuePriest");
            CopyField(source, "_kewnePrefab");
            Set("_interior", room);
            Set("_townHeights", room.heights.bytes);
            Set("_player", _player = new GameObject("Homecoming test player"));
            _player.transform.SetParent(_stubObject.transform, false);

            var buildings = (List<Rect>)GetField("_townBuildings").GetValue(_controller);
            var footprints = typeof(TownInteriorScene).GetMethod("CollisionFootprints", PrivateInstance);
            buildings.AddRange((IEnumerable<Rect>)footprints.Invoke(room, null));

            Invoke("StageHomecomingCast");
            var cast = (GameObject)GetField("_homecomingCast").GetValue(_controller);
            Assert.That(cast, Is.Not.Null);
            var guests = cast.transform.Cast<Transform>().Where(child => child.name.StartsWith("Homecoming - ", StringComparison.Ordinal)).ToArray();
            Assert.That(guests, Has.Length.EqualTo(14), "The thirteen named guests and Kewne should all be staged.");

            var positions = guests.Select(guest => guest.position).ToArray();
            for (int i = 0; i < guests.Length; i++)
            {
                var point = positions[i];
                Assert.That(Mathf.Abs(point.y), Is.LessThanOrEqualTo(.001f), guests[i].name + " must use the ground floor.");
                Assert.That((bool)typeof(TowerGameController).GetMethod("TownPositionOpen", PrivateInstance)
                    .Invoke(_controller, new object[] { point, 0f, null, .2f }), Is.True,
                    guests[i].name + " must not intersect furniture or walls.");
                for (int j = 0; j < i; j++)
                    Assert.That((point - positions[j]).sqrMagnitude, Is.GreaterThanOrEqualTo(.64f),
                        $"{guests[i].name} collides with {guests[j].name}.");

                var cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.z));
                var houseIndex = Array.IndexOf(Homes, room.interiorId);
                var bedroom = typeof(TowerGameController).GetMethod("IsInHomeBedroom", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That((bool)bedroom.Invoke(null, new object[] { houseIndex, cell }), Is.False,
                    guests[i].name + " must not be placed in a bedroom.");
            }

            var landing = (Vector3)GetField("_homecomingLanding").GetValue(_controller);
            foreach (var point in positions)
                Assert.That(Mathf.Abs(point.x - landing.x), Is.GreaterThanOrEqualTo(.8f),
                    "The guest placement must leave the door-to-player arrival aisle open.");
        }

        [Test]
        public void OnlyAnUnseenVictoryResumesTheHomecoming()
        {
            const string victoryKey = "ad_town_tower.beldo_defeated";
            const string seenKey = "ad_town_tower.beldo_homecoming_seen";
            bool hadVictory = PlayerPrefs.HasKey(victoryKey), hadSeen = PlayerPrefs.HasKey(seenKey);
            int victory = PlayerPrefs.GetInt(victoryKey), seen = PlayerPrefs.GetInt(seenKey);
            try
            {
                var pending = typeof(TowerGameController).GetProperty("BeldoHomecomingPending", BindingFlags.Static | BindingFlags.NonPublic);
                foreach (var state in new[] { (0, 0, false), (0, 1, false), (1, 0, true), (1, 1, false) })
                {
                    // Use the existing persisted keys directly, without touching the tracked-key registry or saving.
                    PlayerPrefs.SetInt(victoryKey, state.Item1);
                    PlayerPrefs.SetInt(seenKey, state.Item2);
                    Assert.That((bool)pending.GetValue(null), Is.EqualTo(state.Item3));
                }
            }
            finally
            {
                if (hadVictory) PlayerPrefs.SetInt(victoryKey, victory); else PlayerPrefs.DeleteKey(victoryKey);
                if (hadSeen) PlayerPrefs.SetInt(seenKey, seen); else PlayerPrefs.DeleteKey(seenKey);
            }
        }

        [Test]
        public void SceneCleanupRestoresResidentsAndKoh()
        {
            _stubObject = new GameObject("Beldo Homecoming Cleanup Stub");
            _stubObject.SetActive(false);
            _controller = _stubObject.AddComponent<TowerGameController>();
            var resident = new GameObject("Hidden home resident");
            resident.transform.SetParent(_stubObject.transform);
            resident.SetActive(false);
            ((List<GameObject>)GetField("_homecomingHiddenResidents").GetValue(_controller)).Add(resident);
            _player = new GameObject("Hidden Koh");
            _player.transform.SetParent(_stubObject.transform);
            _player.SetActive(false);
            Set("_player", _player);
            Invoke("ClearHomecomingCast");
            Assert.That(resident.activeSelf, Is.True);
            Assert.That(_player.activeSelf, Is.True);
            Assert.That((List<GameObject>)GetField("_homecomingHiddenResidents").GetValue(_controller), Is.Empty);
        }

        [Test]
        public void DialogueWaitsForFadeThenAdvancesWaitingAndReunionToTheirTransitions()
        {
            _stubObject = new GameObject("Beldo Homecoming Dialogue Stub");
            _stubObject.SetActive(false);
            _controller = _stubObject.AddComponent<TowerGameController>();
            _controller.enabled = false;

            var sceneField = GetField("_homecomingScene");
            var sceneType = sceneField.FieldType;
            var lineField = GetField("_homecomingLine");
            Set("_homecomingBlack", .1f);
            sceneField.SetValue(_controller, Enum.Parse(sceneType, "Waiting"));
            Invoke("AdvanceHomecoming");
            Assert.That((int)lineField.GetValue(_controller), Is.Zero, "Dialogue must not advance during a fade.");

            Set("_homecomingBlack", 0f);
            for (int i = 0; i < 4; i++) Invoke("AdvanceHomecoming");
            Assert.That(sceneField.GetValue(_controller).ToString(), Is.EqualTo("Arrival"));

            sceneField.SetValue(_controller, Enum.Parse(sceneType, "Reunion"));
            lineField.SetValue(_controller, 0);
            for (int i = 0; i < 16; i++) Invoke("AdvanceHomecoming");
            Assert.That(sceneField.GetValue(_controller).ToString(), Is.EqualTo("Closing"));
        }

        [Test]
        public void SkipBeldoCreditsOnlyFinishesDuringCreditsAndWorksWithoutVideoPlayer()
        {
            CreateInactiveController();
            var sceneField = GetField("_homecomingScene");
            var sceneType = sceneField.FieldType;
            var finished = GetField("_beldoCreditsFinished");

            sceneField.SetValue(_controller, Enum.Parse(sceneType, "Waiting"));
            Invoke("SkipBeldoCredits");
            Assert.That((bool)finished.GetValue(_controller), Is.False);
            Assert.That(sceneField.GetValue(_controller).ToString(), Is.EqualTo("Waiting"));

            sceneField.SetValue(_controller, Enum.Parse(sceneType, "Credits"));
            Assert.That(GetField("_beldoCreditsPlayer").GetValue(_controller), Is.Null);
            Assert.DoesNotThrow(() => Invoke("SkipBeldoCredits"));
            Assert.That((bool)finished.GetValue(_controller), Is.True);
            Assert.That(sceneField.GetValue(_controller).ToString(), Is.EqualTo("Credits"));
        }

        [Test]
        public void CreditsCompletionCallbackIgnoresOtherPlayersAndAcceptsCurrentPlayer()
        {
            CreateInactiveController();
            var currentObject = new GameObject("Current credits player");
            currentObject.transform.SetParent(_stubObject.transform, false);
            var unrelatedObject = new GameObject("Unrelated video player");
            unrelatedObject.transform.SetParent(_stubObject.transform, false);
            var current = currentObject.AddComponent<VideoPlayer>();
            var unrelated = unrelatedObject.AddComponent<VideoPlayer>();
            Set("_beldoCreditsPlayer", current);

            InvokeWithArgument("OnBeldoCreditsEnded", unrelated);
            Assert.That((bool)GetField("_beldoCreditsFinished").GetValue(_controller), Is.False);

            InvokeWithArgument("OnBeldoCreditsEnded", current);
            Assert.That((bool)GetField("_beldoCreditsFinished").GetValue(_controller), Is.True);
        }

        [Test]
        public void EndingCreditsMovieIsPackagedInStreamingAssets()
        {
            var moviePath = Path.Combine(Application.dataPath, "StreamingAssets", "Media", "Ending", "Credits.mp4");
            Assert.That(File.Exists(moviePath), Is.True, "The ending movie must be included in StreamingAssets.");
            Assert.That(new FileInfo(moviePath).Length, Is.GreaterThan(0));
        }

        private void CreateInactiveController()
        {
            _stubObject = new GameObject("Beldo Credits EditMode Stub");
            _stubObject.SetActive(false);
            _controller = _stubObject.AddComponent<TowerGameController>();
            _controller.enabled = false;
        }

        private static IEnumerable<TestCaseData> HomeCases()
        {
            foreach (var home in Homes)
                yield return new TestCaseData("Assets/AzureDreams/Scenes/Interiors/" + home + ".unity").SetName("StageHomecomingCast_" + home);
        }

        private Scene OpenPreview(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            _previewScenes.Add(scene);
            return scene;
        }

        private static T FindComponent<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var result = root.GetComponentInChildren<T>(true);
                if (result) return result;
            }
            return null;
        }

        private FieldInfo GetField(string name) => typeof(TowerGameController).GetField(name, PrivateInstance);
        private void Set(string name, object value) => GetField(name).SetValue(_controller, value);
        private void Invoke(string name) => typeof(TowerGameController).GetMethod(name, PrivateInstance).Invoke(_controller, null);

        private void InvokeWithArgument(string name, object argument) =>
            typeof(TowerGameController).GetMethod(name, PrivateInstance).Invoke(_controller, new[] { argument });

        private void CopyField(TowerGameController source, string name) =>
            Set(name, GetField(name).GetValue(source));
    }
}
