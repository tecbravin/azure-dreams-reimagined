using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Beldo's floors (31 vision, 40 fight) used to load their art, voices and shader on arrival.
        // Boarding the elevator on floor 30 / 39 now loads them ahead, one asset per frame.
        private readonly List<Object> _beldoPrewarmHold = new();
        private int _beldoPrewarmedFloor;

        private void PrewarmBeldoFloorAssets(int destinationFloor)
        {
            if (_area != Area.Tower || _beldoPrewarmedFloor == destinationFloor) return;
            if (destinationFloor != 31 && destinationFloor != TowerFloorRules.BeldoFloor) return;
            _beldoPrewarmedFloor = destinationFloor;
            StartCoroutine(PrewarmBeldoFloorRoutine(destinationFloor));
        }

        private IEnumerator PrewarmBeldoFloorRoutine(int destinationFloor)
        {
            void Hold(Object asset) { if (asset) _beldoPrewarmHold.Add(asset); }
            yield return null;
            Hold(MonsterPrefab(BeldoBossSpecies));
            if (AssetMode.IsReimagined)
            {
                yield return null;
                Hold(AssetMode.Load<Texture2D>("Monsters/HD/Beldo"));
                Hold(AssetMode.Load<TextAsset>("Monsters/HD/Beldo"));
            }
            yield return null;
            Hold(AssetMode.Load<Texture2D>(BeldoResources + "Boss"));
            yield return null;
            Hold(AssetMode.Load<TextAsset>(BeldoResources + "Boss"));
            if (destinationFloor == TowerFloorRules.BeldoFloor)
            {
                if (AssetMode.IsReimagined)
                {
                    yield return null;
                    Hold(AssetMode.Load<Texture2D>(BeldoResources + "BossHD"));
                    yield return null;
                    Hold(AssetMode.Load<TextAsset>(BeldoResources + "BossHD"));
                }
                yield return null;
                Hold(AssetMode.Load<Texture2D>(BeldoResources + "Symbol"));
                yield return null;
                Hold(Resources.Load<Shader>("Shaders/FusionGlow"));
                yield return null;
                Hold(AssetMode.Load<AudioClip>($"Sfx/Retail/{(int)RetailSfx.TerrainShift:X3}"));
            }
            for (int number = 1; number <= 6; number++)
            {
                yield return null;
                var voice = AssetMode.Load<AudioClip>(BeldoResources + "Voice" + number);
                if (voice) { voice.LoadAudioData(); Hold(voice); }
            }
            for (int index = 0; index <= 17; index++)
            {
                yield return null;
                var picture = AssetMode.Load<Texture2D>($"{BeldoResources}Scene{index:00}");
                if (picture) { picture.filterMode = AssetMode.IsReimagined ? FilterMode.Bilinear : FilterMode.Point; Hold(picture); }
            }
        }
    }
}
