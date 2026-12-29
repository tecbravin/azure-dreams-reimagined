using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// A tree on the lawn of the old north-west building lot grows with Koh's record (user request, not in the
    /// original): sprout at the 8th floor, small at the 18th, adult at the 28th, giant, with a hole the size of a door
    /// between its roots, at the 10th floor of the second tower. The first time Koh comes close to each stage with
    /// Kewne beside him, Kewne comments on it. The hole leads nowhere yet.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string TowerTreeSeenKey = "town.tower_tree.seen"; // last stage Kewne has commented on
        private const int TowerTreeTopic = 20;                          // tutorial window topics 21-24
        private static readonly Vector2 TowerTreeCentre = new(32.5f, 34f);
        private int _towerTreeStage;

        internal static int TowerTreeStage(int floor, int secondTowerFloor) =>
            secondTowerFloor >= 10 ? 4 : floor >= 28 ? 3 : floor >= 18 ? 2 : floor >= 8 ? 1 : 0;

        private void BuildTowerTree()
        {
            _towerTreeStage = TowerTreeStage(TownSaveVariables.GetInt(TownReputation.HighestFloorKey),
                TownSaveVariables.GetInt(TownReputation.HighestSecondTowerFloorKey));
            if (_towerTreeStage == 0) return;
            var at = new Vector3(TowerTreeCentre.x, 0f, TowerTreeCentre.y);
            at.y = TownTerrainHeight(at);
            if (!CreateTowerTree(_towerTreeStage, at)) _towerTreeStage = 0;
        }

        private GameObject CreateTowerTree(int stage, Vector3 at)
        {
            bool native = !AssetMode.IsReimagined;
            var materials = native ? NativeTowerTreeMaterials() : PaintedTowerTreeMaterials(stage == 4);
            if (materials == null) return null;
            var mesh = TowerTreeMesh.Build(stage, native);
            var tree = new GameObject("Tower tree, stage " + stage);
            tree.transform.SetParent(transform, false);
            tree.transform.position = at;
            tree.AddComponent<MeshFilter>().sharedMesh = mesh;
            tree.AddComponent<MeshRenderer>().sharedMaterials = materials;
            if (!native)
                BuildCanopyShadows(tree.transform, new() { (Vector3.zero, mesh.GetSubMesh(1).bounds.extents) });
            _generated.Add(tree);
            return tree;
        }

        private Material[] PaintedTowerTreeMaterials(bool giant)
        {
            var bark = NewTownSurface("Tower tree bark", 0, Color.white, true);
            var leaves = NewTownSurface("Tower tree leaves", 1, Color.white, true);
            var hollow = NewTownSurface("Tower tree hollow", 0, Color.white, true);
            if (!bark || !leaves || !hollow) return null;
            var barkArt = AssetMode.Load<Texture2D>("Town/Vegetation/TreeBark");
            var leafArt = AssetMode.Load<Texture2D>("Town/Vegetation/TreeLeaves");
            if (barkArt)
            {
                bark.mainTexture = barkArt;
                bark.SetFloat("_UsePaintedTexture", 1f);
            }
            if (leafArt)
            {
                leaves.mainTexture = leafArt;
                leaves.SetFloat("_UsePaintedTexture", 1f);
                leaves.SetFloat("_TreeProjection", 1f);
            }
            if (giant)
            {
                bark.SetFloat("_PaintedVertexShade", 1f);
                leaves.SetFloat("_PaintedVertexShade", 1f);
                leaves.SetFloat("_ProjectionScale", .17f);
            }
            return new[] { bark, leaves, hollow };
        }

        // The captured page and palettes of the town's own trees.
        private Material[] NativeTowerTreeMaterials()
        {
            Material bark = null, leaves = null;
            if (_retailTownMaterials != null)
                foreach (var material in _retailTownMaterials)
                {
                    string texture = material && material.mainTexture ? material.mainTexture.name : "";
                    if (texture == "page_12_clut_32389") bark = material;
                    else if (texture == "page_12_clut_32388") leaves = material;
                }
            var hollow = NewTownSurface("Tower tree hollow", 0, Color.white, true);
            return bark && leaves && hollow ? new[] { bark, leaves, hollow } : null;
        }

        private static float TowerTreeBlockRadius(int stage) => stage switch { 2 => .12f, 3 => .37f, 4 => TowerTreeMesh.GiantRadius, _ => 0f };

        // Trunk only: Koh steps over the outer roots and can stand on the threshold of the hole.
        private bool TowerTreeBlocks(Vector3 position, float radius)
        {
            float trunk = TowerTreeBlockRadius(_towerTreeStage);
            if (trunk <= 0f || _interior || _area != Area.Town) return false;
            float reach = trunk + radius;
            return (new Vector2(position.x, position.z) - TowerTreeCentre).sqrMagnitude < reach * reach;
        }

        /// <summary>1 beside the giant tree, 0 from 15 units away: the camera steps back so it fits on screen.</summary>
        private float GiantTreeFraming()
        {
            if (_towerTreeStage != 4 || _interior || _area != Area.Town || !_player || HomecomingPlaying || InRaceCourse) return 0f;
            var koh = _player.transform.position;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(15f, 7f, (new Vector2(koh.x, koh.z) - TowerTreeCentre).magnitude));
        }

        private bool TowerTreeTalkOpen => _tutorialDialogue > TowerTreeTopic;

        private bool TryTowerTreeTalk()
        {
            if (_towerTreeStage == 0 || _area != Area.Town || _interior || !_townKewne || !_player || _ridingAuraBike ||
                _inventoryOpen || _inventoryMenu != InventoryMenu.Closed || _tutorialDialogue != 0) return false;
            var koh = _player.transform.position;
            float near = TowerTreeBlockRadius(_towerTreeStage) + 3f;
            if ((new Vector2(koh.x, koh.z) - TowerTreeCentre).sqrMagnitude > near * near ||
                TownSaveVariables.GetInt(TowerTreeSeenKey) >= _towerTreeStage) return false;
            TownSaveVariables.SetInt(TowerTreeSeenKey, _towerTreeStage);
            _tutorialDialogue = TowerTreeTopic + _towerTreeStage;
            _tutorialHintPage = 0;
            _tutorialDialogueStarted = Time.unscaledTime;
            return true;
        }

        private static string TowerTreeLine(int stage) => stage switch
        {
            1 => T("I've heard of this plant. Its roots can stretch for miles until they find an oasis like the one that gave birth to this city. It's a good sign of prosperity.",
                "Já ouvi falar nessa planta, a raiz dela pode se estender por quilômetros até achar um oásis como o que gerou essa cidade. É um bom sinal de prosperidade."),
            2 => T("Look how cute! It's so much bigger already!", "Olha que bonitinha, ela já está bem maior!"),
            3 => T("It seems to be feeding on the tower's energy... I wonder what's going to happen to it?",
                "Ela parece estar se alimentando da energia da torre... o que será que vai acontecer com ela?"),
            _ => T("How curious. I can smell lots of interesting things coming from inside. It looks like an adventure!",
                "Que curioso. Sinto muitos cheiros interessantes vindo lá de dentro. Parece uma aventura!")
        };
    }
}
