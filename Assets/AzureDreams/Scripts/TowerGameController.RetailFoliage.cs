using System.Collections.Generic;
using AzureDreams.Core;
using PropSurface = AzureDreamsReimagined.TowerNaturalFoliageMesh.Surface;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Vector2Int? _plantToCut;
        private readonly List<Vector2Int> _changedFloorCells = new();
        private Mesh _naturalLeafMesh; // the first block's mesh: tells whether this floor has redesigned plants
        private readonly List<TowerPlantSector> _plantSectors = new();

        private bool CanCutPlant(Vector2Int cell) => CanActorCutPlant(_playerActor, _playerCell, cell);

        private bool CanActorCutPlant(ActorRecord actor, Vector2Int from, Vector2Int cell)
        {
            var retail = _towerFloorLayout?.Retail;
            if (actor == null || retail == null || !InsideMap(cell)) return false;
            int index = retail.Index(cell.x, cell.y);
            if (!retail.HasPlant(index) || !CanStrikeAtHeight(from, cell, retail.PlantBaseValue(index))) return false;
            if (actor == _playerActor)
            {
                var weapon = CarriedInventory?.EquippedItem(PlayerEquipped, false);
                // Troll hammer and bow share the sword equipment category.
                return weapon?.Kind == AzureDreams.Core.ItemSystem.Kind.Sword && weapon.Subtype is not (14 or 15);
            }
            return IsTroll(actor) && actor.Weapon?.Kind == AzureDreams.Core.ItemSystem.Kind.Sword &&
                actor.Weapon.Subtype == TowerEncounterTable.TrollSword;
        }

        private void ResolvePlantCut(Vector2Int cell)
        {
            _plantToCut = null;
            if (!_towerFloorLayout.CutPlant(cell)) return;
            if (AssetMode.IsReimagined && Application.isPlaying)
            {
                string set = _towerFloorLayout.Retail.TextureSet;
                var finish = TowerNaturalFoliageMesh.Finish(set);
                var at = CellPosition(cell);
                PlayPropBreak(at, finish);
                if (ParticlesEnabled && _naturalLeafMesh)
                    StartCoroutine(ScatterPropChips(at, finish, RetailNaturalFoliageMaterial(set), set));
            }
            if (_towerFloorLayout.IsWalkable(cell.x, cell.y)) RemoveTowerWall(cell);
            // Each HD plant has identical topology. Degenerate only its triangles in
            // its block's mesh so a cut doesn't rebuild the floor, water or braziers.
            bool cut = false;
            int index = _towerFloorLayout.Retail.Index(cell.x, cell.y);
            foreach (var sector in _plantSectors)
                if (sector && sector.Cut(index)) { cut = true; break; }
            if (!cut)
            {
                // Classic leaf cards are baked into the collidable floor mesh.
                _changedFloorCells.Clear();
                _changedFloorCells.Add(cell);
                if (!TryRefreshRetailFloor(_changedFloorCells, heights: false)) BuildRetailFloorMeshes(includeBackdrop: false);
            }
        }

        private readonly AudioClip[] _propBreakSounds = new AudioClip[5];

        private void PlayPropBreak(Vector3 at, PropSurface finish)
        {
            if (_sfxVolume <= 0f) return;
            if (finish == PropSurface.Foliage) { PlayPlantCutSound(at); return; }
            ref var clip = ref _propBreakSounds[(int)finish];
            if (!clip) clip = MakePropBreak(finish);
            if (clip) PlayPlacedClip(clip, .32f, at, .94f + .12f * (float)_soundRandom.NextDouble());
        }

        private static AudioClip MakePropBreak(PropSurface finish)
        {
            const int rate = 22050;
            bool resonant = finish is PropSurface.Metal or PropSurface.Crystal;
            float hz = finish switch { PropSurface.Wood => 335, PropSurface.Rock => 122,
                PropSurface.Metal => 856, _ => 1850 };
            var data = new float[resonant ? 8600 : 5200];
            var rng = new System.Random(173);
            float noise = 0;
            for (int i=0; i<data.Length; i++)
            {
                float t = (float)i/rate;
                noise += ((float)rng.NextDouble()*2-1-noise)*(finish==PropSurface.Rock ? .34f : .84f);
                float phase = 2*Mathf.PI*hz*t;
                float ring = Mathf.Sin(phase)+.45f*Mathf.Sin(phase*1.61f)+.23f*Mathf.Sin(phase*2.7f);
                float crack = Mathf.Exp(-40*t)+.62f*Mathf.Exp(-75*Mathf.Abs(t-.039f))+
                              .35f*Mathf.Exp(-63*Mathf.Abs(t-.089f));
                data[i] = Mathf.Clamp(.31f*ring*Mathf.Exp(-(resonant ? 14 : 39)*t)+noise*crack,-1,1);
            }
            var clip = AudioClip.Create("Tower break " + finish,data.Length,1,rate,false);
            clip.SetData(data,0);
            return clip;
        }

        private System.Collections.IEnumerator ScatterPropChips(Vector3 at, PropSurface finish, Material material, string set = null)
        {
            if (!material) yield break;
            const int count = 10;
            var mesh = new Mesh { name = "Tower fragments" };
            var root = new GameObject("Tower fragments");
            root.transform.position = at;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            bool leaf = finish == PropSurface.Foliage;
            bool volcanic = set == VolcanicTextureSet;
            float duration = leaf ? .64f : .43f;
            Destroy(root,duration+.05f);
            Destroy(mesh,duration+.05f);
            var points = new Vector3[count*4];
            var colors = new Color[points.Length];
            var uv = new Vector2[points.Length];
            var indices = new int[count*6];
            Color tint = volcanic ? new Color(.95f, .42f, .12f) : finish switch {
                PropSurface.Wood => new Color(.93f,.57f,.23f), PropSurface.Rock => new Color(.71f,.64f,.54f),
                PropSurface.Crystal => new Color(.55f,.88f,1), PropSurface.Metal => new Color(1,.83f,.39f),
                _ => new Color(.46f,.81f,.18f) };
            for (int i=0;i<count;i++)
            {
                int j=i*4, k=i*6;
                indices[k]=indices[k+3]=j; indices[k+1]=j+1;
                indices[k+2]=indices[k+4]=j+2; indices[k+5]=j+3;
                Color chipTint = volcanic && (i % 2 == 1) ? new Color(.34f, .18f, .15f) : tint;
                for(int c=0;c<4;c++) colors[j+c]=chipTint*(.72f+.14f*c);
                uv[j]=new Vector2(.5f,0); uv[j+1]=new Vector2(0,.5f);
                uv[j+2]=new Vector2(.5f,1); uv[j+3]=new Vector2(1,.5f);
            }
            var floor = _naturalLeafMesh;
            for (float t=0; t<1 && mesh && floor && floor==_naturalLeafMesh; t+=Time.deltaTime/duration)
            {
                for(int i=0;i<count;i++)
                {
                    float a=i*2.4f+(leaf?.34f*Mathf.Sin(7*t+i):0);
                    Vector3 dir=new(Mathf.Cos(a),0,Mathf.Sin(a));
                    Vector3 pos=dir*(.09f+t*(.32f+.12f*(i%4)))+Vector3.up*((1-t)*(.45f+t*(1.25f+.32f*(i%5))));
                    float size=(1-t*t)*.095f;
                    Vector3 axis=(dir*Mathf.Cos(i+9*t)+Vector3.up*Mathf.Sin(i+9*t))*size;
                    Vector3 side=Vector3.Cross(dir,Vector3.up)*size*(finish==PropSurface.Wood?.21f:.59f);
                    int j=i*4;
                    points[j]=pos-axis; points[j+1]=pos+side; points[j+2]=pos+axis;
                    points[j+3]=pos-side+Vector3.up*(size*.24f);
                }
                mesh.vertices=points;
                if(t==0) { mesh.colors=colors; mesh.uv=uv; mesh.triangles=indices; }
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                yield return null;
            }
            if (root) root.SetActive(false);
        }

        private Material RetailNaturalFoliageMaterial(string set)
        {
            if (!AssetMode.IsReimagined || !TowerNaturalFoliageMesh.Supports(set)) return null;
            var finish = TowerNaturalFoliageMesh.Finish(set);
            string key = "#natural tower foliage " + finish;
            if (_retailTileMaterials.TryGetValue(key, out var material) && material) return material;
            var shader = Resources.Load<Shader>("Shaders/TowerNaturalFoliage");
            if (!shader) return null;
            material = new Material(shader) { name = "Redesigned tower foliage" };
            var surface = AssetMode.Load<Texture2D>("Tower/Retail/PropMaterials");
            material.SetFloat("_GroundFinish", (float)finish);
            if (surface) material.SetTexture("_PropMaterials", surface);
            _retailTileMaterials[key] = material;
            return material;
        }

        private void BuildRetailNaturalFoliage(RetailTowerFloor retail, Material material)
        {
            _naturalLeafMesh = null;
            _plantSectors.Clear();
            if (!material) return;
            for (int y = 0; y < retail.SideLength; y += TowerPlantSector.Size)
            for (int x = 0; x < retail.SideLength; x += TowerPlantSector.Size)
                BuildPlantSector(retail, material, x, y);
        }

        private readonly List<Vector3> _sectorPlants = new(), _sectorBowls = new();
        private readonly List<int> _sectorCells = new();

        private void BuildPlantSector(RetailTowerFloor retail, Material material, int left, int top)
        {
            List<Vector3> origins = _sectorPlants, bowls = _sectorBowls;
            origins.Clear(); bowls.Clear(); _sectorCells.Clear();
            for (int y = top; y < Mathf.Min(top + TowerPlantSector.Size, retail.SideLength); y++)
            for (int x = left; x < Mathf.Min(left + TowerPlantSector.Size, retail.SideLength); x++)
            {
                int index = retail.Index(x,y);
                if (retail.TextureSet == "tiles_t2" && retail.Kind[index] == 111)
                    bowls.Add(new Vector3(x, retail.Value[index] * RetailUnit, y));
                if (!retail.HasPlant(index)) continue;
                _sectorCells.Add(index);
                origins.Add(new Vector3(x, retail.PlantBaseValue(index) * RetailUnit, y));
            }
            if (origins.Count == 0 && bowls.Count == 0) return;
            var mesh = TowerNaturalFoliageMesh.Build(origins, retail.TextureSet, bowls, out int indicesPerPlant);
            if (!_naturalLeafMesh) _naturalLeafMesh = mesh;
            _ownedManagedFloorMeshes.Add(mesh);
            var root = new GameObject("Redesigned tower foliage");
            root.transform.SetParent(transform, true);
            var filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(renderer);
            var sector = root.AddComponent<TowerPlantSector>();
            sector.Initialize(filter, _sectorCells, indicesPerPlant, MobileProfile.Active || PostProcessingController.LowEndPlatform);
            _plantSectors.Add(sector);
            _generated.Add(root); _retailSurfaces.Add(root);
        }
    }
}
