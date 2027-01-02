using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private ReturnMagicShow _waterShow;
        private Coroutine _waterRoutine;

        private void PlayWaterCrystal()
        {
            ReleaseWaterCrystal();
            var slots = new List<(GameObject View, int Element)>(2);
            if (_familiar && _familiar.activeInHierarchy) slots.Add((_familiar, 0));
            if (_blueCollarAlly?.View && _blueCollarAlly.View.activeInHierarchy)
                slots.Add((_blueCollarAlly.View, 0));
            _waterShow = new ReturnMagicShow(CellPosition(_playerCell) - Vector3.up * ReturnMagicShow.FeetOffset,
                null, slots, water: true);
            _waterRoutine = StartCoroutine(AnimateCircleTail(_waterShow, 0));
        }

        private IEnumerator AnimateCircleTail(ReturnMagicShow show, int tick)
        {
            float clock = 0;
            while (tick < ReturnMagicShow.WaterEnd)
            {
                yield return null;
                clock += Mathf.Min(Time.deltaTime, .1f) * RetailFrameRate;
                while (clock >= 1f && tick < ReturnMagicShow.WaterEnd)
                {
                    clock--;
                    if (++tick == ReturnMagicShow.CircleCompleteTick) PlayRetailSound(RetailSfx.ReturnBeam);
                    show.TickWater(tick);
                }
            }
            if (show == _oleemTail)
            {
                _oleemTailRoutine = null;
                ReleaseOleemTail();
            }
            else
            {
                _waterRoutine = null;
                ReleaseWaterCrystal();
            }
        }

        private void ReleaseWaterCrystal()
        {
            if (_waterRoutine != null) StopCoroutine(_waterRoutine);
            _waterRoutine = null;
            _waterShow?.Release();
            _waterShow = null;
        }

        // 800C15B4 uses the Wind Crystal's five-point drawing, with a different
        // animation, blue light and callback 800C152C instead of departure.
        private sealed partial class ReturnMagicShow
        {
            internal const int WaterEnd = CircleLastTick + 16;
            private bool _water;
            private Material _waterHd;
            private GameObject[] _recoveryCircles;
            private Mesh _pulseMesh;
            private Color[] _pulseColors;
            private static readonly int WaterTickId = Shader.PropertyToID("_Tick");

            private Material FivePointSurface(bool water)
            {
                _water = water;
                if (water) _shaftColor = new Color32(0x20, 0x20, 0x80, 0xff);
                if (!AssetMode.IsClassic && _glow != null)
                {
                    var shader = AssetMode.Load<Shader>("Shaders/WaterCrystal");
                    if (shader && shader.isSupported)
                    {
                        var texture = Own(new Texture2D(64, 64, TextureFormat.RGBA32, false)
                            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp });
                        // D_800DF514: TPAGE 0x3C CLUT 0x7E01, UV (192,0), delta (2,2) every two ticks.
                        texture.LoadRawTextureData(_glow);
                        texture.Apply(false, true);
                        _waterHd = Own(new Material(shader) { mainTexture = texture, renderQueue = 3100 });
                        if (!water) _waterHd.SetFloat("_Oleem", 1f);
                        return _waterHd;
                    }
                }
                return NewMaterial(_circleTexture, true);
            }

            private void PrepareRecoveryCircles(Mesh mesh, Material surface)
            {
                _recoveryCircles = new GameObject[_familiars.Count];
                if (_familiars.Count == 0) return;
                _pulseMesh = Own(Object.Instantiate(mesh));
                _pulseColors = _pulseMesh.colors;
                for (int i = 0; i < _familiars.Count; i++)
                {
                    var view = MeshView("Familiar recovery", _pulseMesh, surface);
                    view.SetActive(false);
                    _recoveryCircles[i] = view;
                }
            }

            internal void TickWater(int tick)
            {
                _lightTick = tick;
                if (tick < CircleLastTick)
                {
                    if (_waterHd) _waterHd.SetFloat(WaterTickId, tick);
                    else DrawCircle(Mathf.Min(tick - 1, 31), tick);
                }
                else if (tick == CircleLastTick) _circle.SetActive(false);
                TickShafts();
                if (tick >= CircleCompleteTick && tick <= CircleLastTick)
                {
                    EmitShafts(tick);
                    RecoveryPulse(tick - CircleCompleteTick);
                }
                if (tick >= CircleCompleteTick) BuildShaftMesh();
            }

            // 800C1718 / 800C1A44: 8 ticks to grow, 8 to raise the beams, 4 to fade.
            private void RecoveryPulse(int age)
            {
                if (!_water || age > 20 || !_pulseMesh) return;
                if (age >= 16)
                {
                    var fade = Color.white * ((20 - age) * .25f);
                    fade.a = 1f;
                    for (int j = 0; j < 4; j++) _pulseColors[j] = fade;
                    _pulseMesh.colors = _pulseColors;
                }
                for (int i = 0; i < _recoveryCircles.Length; i++)
                {
                    var view = _recoveryCircles[i];
                    var actor = _familiars[i].View;
                    if (age == 0)
                    {
                        if (!actor || !actor.activeInHierarchy) continue;
                        view.transform.position = actor.transform.position + Vector3.up * (.04f - FeetOffset);
                        view.SetActive(true);
                    }
                    if (!view.activeSelf) continue;
                    if (age == 20) { view.SetActive(false); continue; }
                    view.transform.localScale = Vector3.one * (.5f * Mathf.Clamp01(age / 8f));
                    if (age < 8) continue;
                    float strength = age < 16 ? (age - 7) / 8f : (19 - age) / 4f;
                    for (int j = 1; j <= 4; j++)
                        _shafts.Add(new Shaft { Offset = view.transform.position - _circle.transform.position,
                            Angle = ((age - 8) * 4 + j) * 0x100, Delta = 7,
                            Height = strength * 0xc0 * Unit, Target = new Color32(32, 32, 128, 255) });
                }
            }
        }
    }
}
