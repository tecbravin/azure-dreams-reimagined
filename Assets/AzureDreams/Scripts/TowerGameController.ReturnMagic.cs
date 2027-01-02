using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Return magic of the Wind Crystal as the PS1 plays it, in 30 Hz ticks (src/dungeon):
    /// create_five_point_effect / update_five_point_effect draw a pentagram and circle on the floor under Koh,
    /// filled with an animated glow (D_800DF45C), then throw orbiting light shafts; update_return_magic_ascent
    /// cuts Koh with random vertical streaks and lifts him away; update_orbiting_teleport_effect turns each
    /// familiar into a crystal (TowerGameController.FamiliarCrystal.cs) that circles Koh until the scene changes.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private bool _returnMagicPlaying;
        private Coroutine _returnMagicRoutine;
        private ReturnMagicShow _returnMagicShow;

        private void StartReturnMagic()
        {
            ResetWindCrystalCharge();
            ReleaseReturnMagic();
            _returnMagicPlaying = true;
            HideTowerTransitionControls();
            _returnMagicRoutine = StartCoroutine(PlayReturnMagic());
        }

        private IEnumerator PlayReturnMagic()
        {
            var ground = _player.transform.position;
            ground.y -= ReturnMagicShow.FeetOffset;
            // Native slot order: 0 starts on one side of Koh, 1 on the opposite side.
            var familiars = new List<(GameObject View, int Element)>(2)
            {
                (_familiar && _familiar.activeInHierarchy ? _familiar : null, CrystalElement(_familiarActor)),
                (_blueCollarAlly?.View && _blueCollarAlly.View.activeInHierarchy ? _blueCollarAlly.View : null,
                    CrystalElement(_blueCollarAlly?.Actor)),
            };

            _message = T("The return magic is activated.", "A magia de retorno foi ativada.");
            _returnMagicShow = new ReturnMagicShow(ground, _player, familiars, oleem: _oleemDeparture);
            _oleemDeparture = false;
            PlayRetailSound(RetailSfx.ReturnCircle);

            float clock = 0f;
            int tick = 0;
            while (tick < ReturnMagicShow.EndTick)
            {
                clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * RetailFrameRate;
                while (clock >= 1f && tick < ReturnMagicShow.EndTick)
                {
                    clock -= 1f;
                    tick++;
                    if(tick >= ReturnMagicShow.CircleCompleteTick && _kohSprite)
                        _kohSprite.PresentReturnPose(tick-ReturnMagicShow.CircleCompleteTick);
                    _returnMagicShow.Tick(tick);
                    if (tick != ReturnMagicShow.CircleCompleteTick) continue;
                    PlayRetailSound(RetailSfx.ReturnBeam);
                    if (_returnMagicShow.HasCrystals) PlayRetailSound(RetailSfx.ReturnMagic);
                }
                _returnMagicShow.Follow(tick + clock, _gameCamera);
                float fadeT = Mathf.InverseLerp(ReturnMagicShow.EndTick - 10, ReturnMagicShow.EndTick, tick + clock);
                _fadeToBlack = Mathf.SmoothStep(0f, 1f, fadeT);
                yield return null;
            }

            _returnMagicRoutine = null;
            ReleaseReturnMagic();
            bool homecoming = BeldoHomecomingPending;
            ReturnToTown(true);
            // LoadInterior clears the fade itself; the Beldo homecoming route does not go through it first.
            if (homecoming) _fadeToBlack = 0f;
        }

        /// <summary>Removes the effect and shows Koh and the familiars again (also on floor/area resets).</summary>
        private void ReleaseReturnMagic()
        {
            if (_returnMagicRoutine != null)
            {
                StopCoroutine(_returnMagicRoutine);
                _returnMagicRoutine = null;
                _fadeToBlack = 0f;
            }
            if(_kohSprite) _kohSprite.PresentReturnPose(-1);
            _returnMagicShow?.Release();
            _returnMagicShow = null;
            _returnMagicPlaying = false;
        }

        private sealed partial class ReturnMagicShow
        {
            internal const float FeetOffset = 0.55f;          // player transform above its feet
            private const float Unit = 1f / 64f;              // 64 native units = 1 tile
            internal const int CircleCompleteTick = 31;       // arc/chord length 0..0x1F
            private const int FadeStartTick = 64;             // state 1 lasts 0x21 ticks
            private const int CircleLastTick = 79;            // state 2 lasts 0x10 ticks
            private const int DissolveTicks = 33;             // ascent phase 0 (counter >= 0x21)
            // The ascent ends when Koh's native pose 0x24 finishes; 30 ticks is an estimate (he is already
            // invisible by then).
            internal const int EndTick = CircleCompleteTick + DissolveTicks + 30;
            private const int Size = 68, Rows = 70;           // offscreen rect 0x44 x 0x46, 68 x 68 shown

            private struct Shaft
            {
                public int Angle, Delta, Age;
                public Vector3 Offset;
                public Color Target;
                public float Height;
            }

            private sealed class Ghost
            {
                public SpriteRenderer Source, View;
                public Material Material;
            }

            private readonly Vector3 _ground;
            private readonly List<Object> _owned = new();
            private readonly Shader _shader;
            private readonly Texture2D _circleTexture;
            private readonly Color32[] _circlePixels = new Color32[Size * Size];
            private readonly bool[] _lines = new bool[Size * Rows];
            private readonly byte[] _glow;
            private readonly GameObject _circle;
            private readonly Mesh _shaftMesh;
            private readonly List<Shaft> _shafts = new();
            private readonly List<Vector3> _vertices = new();
            private readonly List<Color> _colors = new();
            private readonly List<int> _triangles = new();
            private readonly List<FamiliarCrystal> _crystals = new();
            private readonly List<Ghost> _ghosts = new();
            private readonly List<(Renderer Renderer, bool WasHidden)> _hidden = new();
            private readonly GameObject _player;
            private readonly List<(GameObject View, int Element)> _familiars;
            private readonly Texture2D _streakTexture;
            private readonly Color32[] _streakPixels = new Color32[64 * 64];

            private int _shaftAngle, _shaftDelta;
            private Color _shaftColor = new Color32(0x20, 0x80, 0x20, 0xFF);
            private float _shaftHeight = 0x120 * Unit;
            private float _kohRise, _kohSpeed, _kohWidth = 1f, _kohLight = 1f, _crystalTime = CircleCompleteTick;

            internal bool HasCrystals => _crystals.Count > 0;

            internal ReturnMagicShow(Vector3 ground, GameObject player, List<(GameObject View, int Element)> familiars, bool water = false, bool oleem = false)
            {
                _ground = ground;
                _player = player;
                _familiars = familiars;
                _shader = AssetMode.Load<Shader>("Shaders/ReturnMagic");
                if (!_shader) _shader = Shader.Find("AzureDreams/ReturnMagic");
                var glow = AssetMode.Load<TextAsset>(water ? "Tower/Retail/WaterCrystalGlow" : "Tower/Retail/ReturnMagicGlow");
                _glow = glow ? glow.bytes : null;

                _circleTexture = Own(new Texture2D(Size, Size, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
                if (!water) _streakTexture = Own(new Texture2D(64, 64, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });

                // Flat on the floor: the retail sprite has no rotation, 68 px drawn at 2 units per pixel.
                float half = Size * Unit;
                var circleMesh = Own(new Mesh { name = "Return magic circle" });
                circleMesh.vertices = new[] { new Vector3(-half, 0, -half), new Vector3(-half, 0, half),
                    new Vector3(half, 0, half), new Vector3(half, 0, -half) };
                circleMesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                circleMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                circleMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                var surface = water || oleem ? FivePointSurface(water) : NewMaterial(_circleTexture, true);
                _circle = MeshView(water ? "Water crystal" : "Return magic circle", circleMesh, surface);
                if (water) PrepareRecoveryCircles(circleMesh, surface);
                _circle.transform.position = ground + Vector3.up * 0.04f;
                if (!_waterHd) DrawCircle(0, 0);

                _shaftMesh = Own(new Mesh { name = "Return magic shafts" });
                _shaftMesh.MarkDynamic();
                MeshView("Return magic shafts", _shaftMesh, NewMaterial(Texture2D.whiteTexture, true));
            }

            private T Own<T>(T item) where T : Object
            {
                _owned.Add(item);
                return item;
            }

            private Material NewMaterial(Texture texture, bool additive)
            {
                var material = Own(new Material(_shader) { name = "Return magic" });
                material.mainTexture = texture;
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One
                    : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                material.renderQueue = 3100;
                return material;
            }

            private GameObject MeshView(string name, Mesh mesh, Material material)
            {
                var view = Own(new GameObject(name));
                view.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = view.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return view;
            }

            internal void Tick(int tick)
            {
                _lightTick = tick;
                if (_circle.activeSelf && tick < CircleLastTick)
                {
                    if (_waterHd) _waterHd.SetFloat(WaterTickId, tick);
                    else DrawCircle(Mathf.Min(tick - 1, 31), tick);
                }
                if (tick == CircleCompleteTick) BeginDeparture();

                TickShafts();
                if (tick >= CircleCompleteTick && tick <= CircleLastTick) EmitShafts(tick);
                if (tick == CircleLastTick) _circle.SetActive(false);
                BuildShaftMesh();

                if (tick >= CircleCompleteTick) TickKoh(tick - CircleCompleteTick + 1);
            }

            // ---------------------------------------------------------- pentagram and circle
            private static Vector2 CirclePoint(int angle)
            {
                float radians = angle * Mathf.PI * 2f / 4096f;
                return new Vector2(34f + Mathf.Cos(radians) * 32f, 34f + Mathf.Sin(radians) * 32f);
            }

            private void Line(Vector2 from, Vector2 to)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y))));
                for (int i = 0; i <= steps; i++)
                {
                    var point = Vector2.Lerp(from, to, i / (float)steps);
                    int x = Mathf.RoundToInt(point.x), y = Mathf.RoundToInt(point.y);
                    if (x >= 0 && x < Size && y >= 0 && y < Rows) _lines[y * Size + x] = true;
                }
            }

            /// <summary>The line drawing is a window onto the glow sprite (31x31 frame scaled 2.5x).</summary>
            private void DrawCircle(int length, int tick)
            {
                System.Array.Clear(_lines, 0, _lines.Length);
                if (length > 0)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        var start = CirclePoint(-0x400 + i * 0x999);
                        var direction = (CirclePoint(-0x400 + (i + 1) * 0x999) - start).normalized;
                        Line(start, start + direction * (length * 2));
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        int angle = -0x400 + i * 0x333;
                        for (int segment = 0; segment < length; segment++, angle += 0x19)
                            Line(CirclePoint(angle), CirclePoint(angle + 0x19));
                    }
                }

                int frame = (tick / 2 % 8) * (_water ? 2 : 4);
                for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var pixel = new Color32(0, 0, 0, 0);
                    int u = Mathf.FloorToInt((x + 6) / 2.5f), v = Mathf.FloorToInt((y + 10) / 2.5f);
                    if (_lines[y * Size + x] && _glow != null && u >= 0 && u < 31 && v >= 0 && v < 31)
                    {
                        int at = ((frame + v) * 64 + frame + u) * 4;
                        pixel = new Color32(_glow[at], _glow[at + 1], _glow[at + 2], _glow[at + 3]);
                    }
                    _circlePixels[y * Size + x] = pixel;
                }
                _circleTexture.SetPixels32(_circlePixels);
                _circleTexture.Apply(false);
            }

            // ---------------------------------------------------------- orbiting light shafts
            private void EmitShafts(int tick)
            {
                _shaftAngle += 0x100;
                for (int i = 0; i < 4; i++)
                {
                    _shaftAngle += 0x400;
                    _shafts.Add(new Shaft { Angle = _shaftAngle, Delta = _shaftDelta, Target = _shaftColor, Height = _shaftHeight });
                }
                if (_shaftDelta < 0x20) _shaftDelta++;
                if (tick < FadeStartTick) return;
                int left = CircleLastTick + 1 - tick;
                _shaftColor *= 1f - 1f / left;
                _shaftHeight -= _shaftHeight / left;
            }

            private void TickShafts()
            {
                for (int i = _shafts.Count - 1; i >= 0; i--)
                {
                    var shaft = _shafts[i];
                    shaft.Angle += shaft.Delta;
                    if (++shaft.Age >= 16) _shafts.RemoveAt(i);
                    else _shafts[i] = shaft;
                }
            }

            private void BuildShaftMesh()
            {
                _vertices.Clear();
                _colors.Clear();
                bool topologyChanged = _triangles.Count != _shafts.Count * 6;
                if (topologyChanged) _triangles.Clear();
                else if (_shafts.Count == 0) return;
                foreach (var shaft in _shafts)
                {
                    // Fade in over 4 ticks, hold 8, fade out 4.
                    float light = shaft.Age < 4 ? (shaft.Age + 1) / 4f : shaft.Age < 12 ? 1f : (16 - shaft.Age) / 4f;
                    float radians = shaft.Angle * Mathf.PI * 2f / 4096f;
                    var around = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians));
                    var along = new Vector3(-around.z, 0f, around.x) * (16f * Unit);
                    var foot = _ground + shaft.Offset + around;
                    var color = shaft.Target * light;
                    color.a = 1f;
                    int first = _vertices.Count;
                    _vertices.Add(foot);
                    _vertices.Add(foot + along);
                    _vertices.Add(foot + Vector3.up * shaft.Height);
                    _vertices.Add(foot + along + Vector3.up * shaft.Height);
                    var dim = color * 0.25f;
                    dim.a = 1f;
                    _colors.Add(color);
                    _colors.Add(dim);
                    _colors.Add(Color.black);
                    _colors.Add(Color.black);
                    if (!topologyChanged) continue;
                    _triangles.Add(first); _triangles.Add(first + 2); _triangles.Add(first + 1);
                    _triangles.Add(first + 1); _triangles.Add(first + 2); _triangles.Add(first + 3);
                }
                if (topologyChanged) _shaftMesh.Clear();
                _shaftMesh.SetVertices(_vertices);
                _shaftMesh.SetColors(_colors);
                // The shaft material samples a solid white texture at every UV.
                if (topologyChanged) _shaftMesh.SetTriangles(_triangles, 0);
                else _shaftMesh.RecalculateBounds();
            }

            // ---------------------------------------------------------- Koh and the familiars
            private void BeginDeparture()
            {
                if (_player)
                {
                    // Body first, then the weapon and shield parented to it; ground shadows live outside.
                    var visual = _player.transform.Find("Koh Sprite");
                    var sprites = (visual ? visual.gameObject : _player).GetComponentsInChildren<SpriteRenderer>(false);
                    foreach (var source in sprites)
                    {
                        if (!source.enabled || !source.sprite || source.forceRenderingOff) continue;
                        var view = Own(new GameObject("Return magic Koh")).AddComponent<SpriteRenderer>();
                        var material = NewMaterial(source.sprite.texture, true);
                        material.SetFloat("_UseStreaks", 1f);
                        material.SetTexture("_Streaks", _streakTexture);
                        view.sharedMaterial = material;
                        view.sortingLayerID = source.sortingLayerID;
                        view.sortingOrder = source.sortingOrder;
                        _ghosts.Add(new Ghost { Source = source, View = view, Material = material });
                    }
                    foreach (var renderer in _player.GetComponentsInChildren<Renderer>(true)) Hide(renderer);
                }
                for (int slot = 0; slot < _familiars.Count; slot++)
                {
                    var (familiar, element) = _familiars[slot];
                    if (familiar) _crystals.Add(new FamiliarCrystal(familiar, slot, element));
                }
            }

            private void Hide(Renderer renderer)
            {
                _hidden.Add((renderer, renderer.forceRenderingOff));
                renderer.forceRenderingOff = true;
            }

            private void TickKoh(int frame)
            {
                // Black one-pixel lines, one more every tick (up to 96), re-rolled each frame. Each starts
                // above the cell and so covers rows 0..63-offset counted from the top.
                var white = new Color32(255, 255, 255, 255);
                var black = new Color32(0, 0, 0, 255);
                for (int i = 0; i < _streakPixels.Length; i++) _streakPixels[i] = white;
                for (int line = Mathf.Min(frame - 1, 0x60); line > 0; line--)
                {
                    int column = Random.Range(0, 64), offset = Random.Range(0, 64);
                    for (int row = offset; row < 64; row++) _streakPixels[row * 64 + column] = black;
                }
                _streakTexture.SetPixels32(_streakPixels);
                _streakTexture.Apply(false);

                if (frame <= DissolveTicks) return;
                _kohLight -= _kohLight / 8f;
                _kohWidth += (0.25f - _kohWidth) / 4f;
                _kohRise += _kohSpeed;
                _kohSpeed += 4f * Unit;
            }

            /// <summary>
            /// Per frame: the crystals move, and the copy of Koh follows his current sprite and the
            /// camera-facing rotation.
            /// </summary>
            internal void Follow(float time, Camera view3D)
            {
                if (time > _crystalTime)
                {
                    foreach (var crystal in _crystals) crystal.Advance(time - _crystalTime, _ground, view3D);
                    _crystalTime = time;
                }
                SpriteRenderer body = _ghosts.Count > 0 ? _ghosts[0].Source : null;
                var camera = view3D ? view3D : Camera.main;
                foreach (var ghost in _ghosts)
                {
                    var source = ghost.Source;
                    var view = ghost.View;
                    if (!source || !view) continue;
                    view.enabled = source.enabled && source.sprite && source.gameObject.activeInHierarchy;
                    if (!view.enabled) continue;
                    view.sprite = source.sprite;
                    view.flipX = source.flipX;
                    view.flipY = source.flipY;
                    var light = source.color * _kohLight;
                    light.a = source.color.a;
                    view.color = light;
                    var texture = source.sprite.texture;
                    var cell = Rendering.SpriteCells.Texels(source.sprite);
                    ghost.Material.SetVector("_Cell", new Vector4(cell.x / texture.width, cell.y / texture.height,
                        cell.width / texture.width, cell.height / texture.height));
                    var position = source.transform.position;
                    if (body && camera && source != body)
                    {
                        var right = camera.transform.right;
                        position -= right * (Vector3.Dot(position - body.transform.position, right) * (1f - _kohWidth));
                    }
                    view.transform.SetPositionAndRotation(position + Vector3.up * _kohRise, source.transform.rotation);
                    var scale = source.transform.lossyScale;
                    scale.x *= _kohWidth;
                    view.transform.localScale = scale;
                }
            }

            internal void Release()
            {
                foreach (var crystal in _crystals) crystal.Release();
                _crystals.Clear();
                for (int i = _hidden.Count - 1; i >= 0; i--)
                    if (_hidden[i].Renderer) _hidden[i].Renderer.forceRenderingOff = _hidden[i].WasHidden;
                _hidden.Clear();
                foreach (var item in _owned)
                {
                    if (!item) continue;
                    if (item is GameObject view) view.SetActive(false);
                    if (Application.isPlaying) Object.Destroy(item);
                    else Object.DestroyImmediate(item);
                }
                _owned.Clear();
            }
        }
    }
}
