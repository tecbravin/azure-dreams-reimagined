using System;
using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;
using Random = UnityEngine.Random;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// A cat stalking the birds that peck under a town tree. Art: the original "Cat &amp; Bird" sheet
    /// (Resources/Town/Critters/CatBird.png, keyed from the Spriters Resource rip). The cat creeps up, crouches and pounces;
    /// the birds flutter up into the crown, then drift back down and the cat tries again. Presentation only: no colliders,
    /// not an NPC, not saved. Everything is created by TowerGameController.CreateTreeCatAndBirds and owned by _generated.
    /// </summary>
    public sealed class TownCatAndBirds : MonoBehaviour
    {
        private const string Texture = "Town/Critters/CatBird";
        // The extracted atlas is 147x150. Reimagined replaces it with a uniformly 8x sheet.
        private const int NativeAtlasWidth = 147;
        private const int NativeAtlasHeight = 150;
        // Frame boxes in the PNG, top-left origin, inclusive (x0, y0, x1, y1). Every frame faces left.
        private static readonly int[][] CatBoxes =
        {
            new[] { 5, 27, 35, 48 }, new[] { 5, 51, 34, 73 }, new[] { 5, 75, 34, 98 }, // 0..2 creeping walk
            new[] { 6, 99, 34, 122 },                                                  // 3 crouch
            new[] { 5, 3, 34, 24 },                                                    // 4 leap
        };
        private static readonly int[][] BirdBoxes =
        {
            new[] { 77, 7, 91, 17 }, new[] { 94, 6, 106, 16 }, new[] { 113, 6, 122, 16 }, new[] { 128, 6, 138, 16 }, // 0..3 on the ground
            new[] { 80, 24, 91, 32 }, new[] { 95, 22, 106, 33 }, new[] { 110, 21, 124, 33 }, new[] { 128, 21, 138, 33 }, // 4..7 flying
        };

        private enum CatState { Wait, Stalk, Crouch, Pounce, Sit, Retreat }

        private sealed class Bird
        {
            public Transform root; public SpriteRenderer renderer; public CameraFacingSprite facing;
            public Vector3 home; public Vector3 target; public float height, hopUntil, nextAction, perchUntil;
            public bool flying, perched;
        }

        private Func<Vector3, float> _ground;
        private Vector3 _tree;
        private Sprite[] _catFrames, _birdFrames;
        private Transform _cat; private SpriteRenderer _catRenderer; private CameraFacingSprite _catFacing;
        private readonly List<Bird> _birds = new();
        private CatState _state = CatState.Wait;
        private float _stateUntil, _pounceT;
        private Vector3 _pounceFrom, _pounceTo, _retreatTo;
        private Bird _prey;
        private Transform _player;
        private const float NoticeDistance = 6f, ForgetDistance = 9f;
        private Action<string, Vector3> _sound; // clip in Sfx/Critters, where it happens
        private bool _noticed;
        private float _nextMeow, _nextWings;

        private void OnEnable()
        {
            AssetMode.Changed += RefreshFrames;
            if (_catFrames != null) RefreshFrames();
        }

        private void OnDisable()
        {
            EndPet();
            AssetMode.Changed -= RefreshFrames;
        }

        private Sprite[] _petFrames;
        private KohSpriteView _petter;
        private Vector3 _petStart, _petHands;
        private float _petTime;
        internal bool Petting { get; private set; }

        private bool PreparePetFrames()
        {
            var sheet = AssetMode.Load<Texture2D>("Town/Critters/KohCat");
            if (!sheet || sheet.width * 2 != sheet.height * 3) return false;
            if (_petFrames != null && _petFrames[0].texture == sheet) return true;
            DestroyFrames(_petFrames);
            // Boot centres in the 512px source cells. The first pose reaches far to the left.
            int[] centres = { 318, 270, 239, 276, 259, 239 };
            int cell = sheet.width / 3;
            _petFrames = new Sprite[6];
            for (int i = 0; i < 6; i++)
            {
                var rect = new Rect(i % 3 * cell, (1 - i / 3) * cell, cell, cell);
                var pivot = new Vector2(centres[i], i < 3 ? 43 : 42) / 512f;
                _petFrames[i] = Sprite.Create(sheet, rect, pivot, cell, 0, SpriteMeshType.FullRect);
            }
            return true;
        }

        internal bool TryPet(KohSpriteView koh, Vector3 player, Vector2 facing, Vector3 right)
        {
            if (Petting || !koh || !_cat || _state == CatState.Pounce) return false;
            Vector3 delta = Flat(_cat.position - player);
            if (delta.sqrMagnitude > 1.5f * 1.5f ||
                Mathf.Abs(player.y - TowerGameController.TownActorFootOffset - _cat.position.y) > .45f ||
                Vector2.Dot(facing, new Vector2(delta.x, delta.z)) < -.12f || !PreparePetFrames()) return false;

            _petStart = _cat.position;
            _petter = koh;
            koh.CatFacingRight = Vector3.Dot(delta, right) > 0;
            _petHands = Ground(player + Flat(right).normalized * (koh.CatFacingRight ? .64f : -.64f));
            _state = CatState.Sit;
            _prey = null;
            _petTime = 0;
            Petting = true;
            Face(player - _petHands);
            return true;
        }

        internal bool TickPet(float dt)
        {
            _petTime += dt;
            if (!_petter || !_cat || _petTime >= 2.65f)
            {
                EndPet();
                return false;
            }
            if (_petTime < .24f || _petTime >= 2.41f)
            {
                _petter.CatPose = null;
                if (!_cat.gameObject.activeSelf) Face(_petStart - _petHands);
                _cat.gameObject.SetActive(true);
                float t = Mathf.Min(_petTime, 2.65f - _petTime) / .24f;
                _cat.position = Vector3.Lerp(_petStart, _petHands, Mathf.SmoothStep(0, 1, t));
                _catRenderer.sprite = _catFrames[(int)(t * 3) % 3];
                return true;
            }
            if (_cat.gameObject.activeSelf)
            {
                _cat.gameObject.SetActive(false);
                _sound?.Invoke("Meow1", _petStart);
            }
            float edge = Mathf.Min(_petTime, 2.65f - _petTime) - .24f;
            int frame = edge < .42f ? (int)(edge / .14f)
                : 3 + Mathf.RoundToInt(Mathf.PingPong((_petTime - .66f) * 9f, 2f));
            _petter.CatPose = _petFrames[frame];
            return true;
        }

        internal void EndPet()
        {
            if (!Petting) return;
            Petting = false;
            if (_petter) _petter.CatPose = null;
            _petter = null;
            if (!_cat) return;
            _cat.position = _petStart;
            _catRenderer.sprite = _catFrames[3];
            _cat.gameObject.SetActive(true);
            _stateUntil = Time.time + 1.4f;
            _nextMeow = Time.time + 12f;
        }

        public static TownCatAndBirds Create(Transform parent, Vector3 tree, Func<Vector3, float> ground, Transform player,
            Action<string, Vector3> sound = null)
        {
            var go = new GameObject("Town cat and birds");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<TownCatAndBirds>();
            view._tree = tree; view._ground = ground; view._player = player; view._sound = sound;
            return view.Build() ? view : null;
        }

        private bool Build()
        {
            var texture = AssetMode.Load<Texture2D>(Texture);
            if (!texture) { Destroy(gameObject); return false; }
            CreateFrames(texture, out _catFrames, out _birdFrames);
            _cat = NewActor("Cat", out _catRenderer, out _catFacing);
            _cat.position = Ground(_tree + new Vector3(5f, 0f, 3.5f));
            _catRenderer.sprite = _catFrames[3];
            float[] angles = { 200f, 265f, 320f };
            for (int i = 0; i < angles.Length; i++)
            {
                var bird = new Bird();
                bird.root = NewActor("Bird " + (i + 1), out bird.renderer, out bird.facing);
                float angle = angles[i] * Mathf.Deg2Rad, radius = 1.5f + .45f * i;
                bird.home = _tree + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                bird.root.position = Ground(bird.home);
                bird.renderer.sprite = _birdFrames[0];
                bird.nextAction = Time.time + Random.Range(.2f, 1.2f);
                _birds.Add(bird);
            }
            _stateUntil = Time.time + 2f;
            return true;
        }

        private static void CreateFrames(Texture2D texture, out Sprite[] catFrames, out Sprite[] birdFrames)
        {
            // A packed sheet (Tools/pack_sheets.py: these 5 cat boxes, then the 8 birds) keeps its scale in the cell field.
            var pack = ResidentAtlasPack.Load(Texture, texture);
            float scaleX = pack != null ? pack.Cell : (float)texture.width / NativeAtlasWidth;
            float scaleY = pack != null ? pack.Cell : (float)texture.height / NativeAtlasHeight;
            float scale = (scaleX + scaleY) * 0.5f;
            float ppu = RetailTownResidentSpriteView.TownPixelsPerUnit * scale;
            // The actor roots are already on the sampled terrain. A raised pivot sinks paws, feet and the
            // lowered wing tips (hop/flap frames near the ground) below it.
            catFrames = Array.ConvertAll(CatBoxes, box => CreateFrame(texture, pack, Array.IndexOf(CatBoxes, box), box, new Vector2(0.5f, 0f), scaleX, scaleY, ppu));
            birdFrames = Array.ConvertAll(BirdBoxes, box => CreateFrame(texture, pack, CatBoxes.Length + Array.IndexOf(BirdBoxes, box), box, new Vector2(0.5f, 0f), scaleX, scaleY, ppu));
        }

        private static Sprite CreateFrame(Texture2D texture, ResidentAtlasPack pack, int index, int[] box, Vector2 pivot, float scaleX, float scaleY, float ppu)
        {
            var rect = new Rect(
                box[0] * scaleX,
                (NativeAtlasHeight - 1 - box[3]) * scaleY,
                (box[2] - box[0] + 1) * scaleX,
                (box[3] - box[1] + 1) * scaleY);
            return ResidentAtlasPack.Cut(texture, pack, index, rect, pivot, ppu);
        }

        private static int FrameIndex(Sprite[] frames, Sprite sprite)
        {
            if (frames == null || !sprite) return 0;
            for (int i = 0; i < frames.Length; i++) if (frames[i] == sprite) return i;
            return 0;
        }

        private void RefreshFrames()
        {
            if (!this || !isActiveAndEnabled || !_catRenderer) return;
            var texture = AssetMode.Load<Texture2D>(Texture);
            if (!texture) return;

            int catIndex = FrameIndex(_catFrames, _catRenderer.sprite);
            var oldCatFrames = _catFrames;
            var oldBirdFrames = _birdFrames;
            CreateFrames(texture, out var newCatFrames, out var newBirdFrames);
            _catFrames = newCatFrames;
            _birdFrames = newBirdFrames;
            _catRenderer.sprite = _catFrames[catIndex];
            foreach (var bird in _birds)
            {
                int index = FrameIndex(oldBirdFrames, bird.renderer.sprite);
                bird.renderer.sprite = _birdFrames[index];
            }
            DestroyFrames(oldCatFrames);
            DestroyFrames(oldBirdFrames);
        }

        private static void DestroyFrames(Sprite[] frames)
        {
            if (frames == null) return;
            foreach (var frame in frames)
            {
                if (!frame) continue;
                Rendering.SpriteCells.Remove(frame);
                if (Application.isPlaying) Destroy(frame);
                else DestroyImmediate(frame);
            }
        }

        private Transform NewActor(string label, out SpriteRenderer renderer, out CameraFacingSprite facing)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            renderer = go.AddComponent<SpriteRenderer>();
            facing = go.AddComponent<CameraFacingSprite>();
            go.AddComponent<ActorSpriteDepth>();
            return go.transform;
        }

        private Vector3 Ground(Vector3 point) { point.y = _ground != null ? _ground(point) : 0f; return point; }
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private void OnDestroy()
        {
            AssetMode.Changed -= RefreshFrames;
            DestroyFrames(_catFrames);
            DestroyFrames(_petFrames);
            DestroyFrames(_birdFrames);
        }

        private void Update()
        {
            if (!Petting && !ActorVisualBudget.IsVisible(new Bounds(_tree, Vector3.one * 10f))) return;
            for (int i = 0; i < _birds.Count; i++) TickBird(_birds[i]);
            if (Petting) return;
            TickCat();
            NoticeKoh();
        }

        /// <summary>One meow when Koh walks up to the cat; again only after he has gone away and come back.</summary>
        private void NoticeKoh()
        {
            if (!_player) return;
            float distSq = Flat(_player.position - _cat.position).sqrMagnitude;
            if (distSq > ForgetDistance * ForgetDistance) _noticed = false;
            if (_noticed || distSq > NoticeDistance * NoticeDistance || Time.time < _nextMeow || _state == CatState.Pounce) return;
            _noticed = true;
            _nextMeow = Time.time + 12f;
            _sound?.Invoke("Meow" + Random.Range(1, 4), _cat.position);
        }

        private bool Scared(Bird bird)
        {
            var from = bird.root.position;
            if (_cat && _state is CatState.Pounce or CatState.Stalk or CatState.Crouch &&
                Flat(_cat.position - from).sqrMagnitude < (_state == CatState.Pounce ? 2.6f : 1.1f)) return true;
            return _player && Flat(_player.position - from).sqrMagnitude < 2.2f * 2.2f;
        }

        private void TickBird(Bird bird)
        {
            float now = Time.time;
            var position = bird.root.position;
            if (!bird.flying)
            {
                if (Scared(bird))
                {
                    bird.flying = true; bird.perched = false;
                    if (now >= _nextWings) { _nextWings = now + .5f; _sound?.Invoke("Wings", position); } // one for the whole flock
                    bird.perchUntil = now + Random.Range(5f, 8f);
                    var away = Flat(position - (_cat ? _cat.position : _tree));
                    if (away.sqrMagnitude < .01f) away = Vector3.right;
                    bird.target = _tree + away.normalized * 1.2f + new Vector3(Random.Range(-.6f, .6f), 0f, Random.Range(-.6f, .6f));
                    bird.height = Random.Range(2.7f, 3.4f);
                    return;
                }
                bird.renderer.sprite = _birdFrames[now < bird.hopUntil ? 1 + (int)(now * 12f) % 3 : (now * 2.5f % 2f < 1.4f ? 0 : 1)];
                if (now >= bird.nextAction)
                {
                    bird.nextAction = now + Random.Range(.5f, 1.6f);
                    bird.hopUntil = now + .22f;
                    var step = new Vector3(Random.Range(-.35f, .35f), 0f, Random.Range(-.35f, .35f));
                    var next = bird.root.position + step;
                    if (Flat(next - bird.home).magnitude < .9f) { bird.facing.FaceMonster(step); bird.root.position = Ground(next); }
                }
                return;
            }
            // Flying: climb to the crown, perch there a while, then glide back to the foot of the tree.
            float flap = (int)(now * 14f) % 4;
            bird.renderer.sprite = _birdFrames[4 + (int)flap];
            Vector3 goal = bird.perched || now < bird.perchUntil
                ? new Vector3(bird.target.x, bird.height, bird.target.z)
                : Ground(bird.home);
            if (now >= bird.perchUntil && bird.perched) bird.perched = false;
            Vector3 pos = bird.root.position;
            var delta = goal - pos;
            float speed = now < bird.perchUntil ? 3.2f : 2.4f;
            if (delta.magnitude < .12f)
            {
                if (now < bird.perchUntil) { bird.perched = true; bird.root.position = goal + Vector3.up * Mathf.Sin(now * 9f) * .02f; return; }
                bird.root.position = Ground(bird.home); bird.flying = false; bird.nextAction = now + .8f; return;
            }
            bird.facing.FaceMonster(Flat(delta).sqrMagnitude > .0004f ? Flat(delta) : Vector3.right);
            bird.root.position = pos + delta.normalized * speed * Time.deltaTime;
            if (now >= bird.perchUntil) { var p = bird.root.position; p.y = Mathf.Max(p.y, Ground(p).y); bird.root.position = p; }
        }

        private bool BirdsOnGround(int count)
        {
            int n = 0; foreach (var bird in _birds) if (!bird.flying) n++;
            return n >= count;
        }

        private Bird PickPrey()
        {
            var ground = _birds.FindAll(b => !b.flying);
            return ground.Count == 0 ? null : ground[Random.Range(0, ground.Count)];
        }

        private void Face(Vector3 direction) { if (direction.sqrMagnitude > .0001f) _catFacing.FaceMonster(Flat(direction)); }

        private void TickCat()
        {
            float now = Time.time, dt = Time.deltaTime;
            var position = _cat.position;
            switch (_state)
            {
                case CatState.Wait:
                    _catRenderer.sprite = _catFrames[3];
                    if (now >= _stateUntil && BirdsOnGround(2)) { _prey = PickPrey(); if (_prey != null) _state = CatState.Stalk; }
                    break;
                case CatState.Stalk:
                    if (_prey == null || _prey.flying) { _state = CatState.Retreat; _retreatTo = Ground(_tree + new Vector3(4.5f, 0f, 3.2f)); break; }
                    var toPrey = Flat(_prey.root.position - position);
                    Face(toPrey);
                    if (toPrey.magnitude < 2.1f) { _state = CatState.Crouch; _stateUntil = now + Random.Range(.9f, 1.5f);
                        _sound?.Invoke("Growl", position); break; }
                    _catRenderer.sprite = _catFrames[(int)(now * 4.5f) % 3];
                    _cat.position = Ground(position + toPrey.normalized * .75f * dt);
                    break;
                case CatState.Crouch:
                    _catRenderer.sprite = _catFrames[3];
                    if (_prey != null) Face(_prey.root.position - position);
                    if (AssetMode.IsReimagined)
                    {
                        float anticipate = 1f - 0.06f * (0.5f + 0.5f * Mathf.Sin(now * 14f));
                        _cat.localScale = new Vector3(1f / Mathf.Sqrt(anticipate), anticipate, 1f);
                    }
                    if (now >= _stateUntil && _prey != null && !_prey.flying)
                    {
                        _cat.localScale = Vector3.one;
                        _state = CatState.Pounce; _pounceT = 0f;
                        _sound?.Invoke("Pounce", position);
                        _pounceFrom = position; _pounceTo = Ground(_prey.root.position);
                    }
                    else if (_prey == null || _prey.flying) { _cat.localScale = Vector3.one; _state = CatState.Sit; _stateUntil = now + 1f; }
                    break;
                case CatState.Pounce:
                    _pounceT += dt / .38f;
                    _catRenderer.sprite = _catFrames[4];
                    float pounceU = Mathf.Clamp01(_pounceT);
                    float pounceHoriz = AssetMode.IsReimagined ? 1f - (1f - pounceU) * (1f - pounceU) : pounceU;
                    var p = Vector3.Lerp(_pounceFrom, _pounceTo, pounceHoriz);
                    p.y = Ground(p).y + Mathf.Sin(pounceU * Mathf.PI) * .55f;
                    _cat.position = p;
                    if (_pounceT >= 1f) { _state = CatState.Sit; _stateUntil = now + 1.4f; _cat.position = Ground(_cat.position); }
                    break;
                case CatState.Sit:
                    _catRenderer.sprite = _catFrames[3];
                    if (now >= _stateUntil)
                    {
                        _state = CatState.Retreat;
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        _retreatTo = Ground(_tree + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(4.2f, 5.2f));
                    }
                    break;
                case CatState.Retreat:
                    var back = Flat(_retreatTo - position);
                    if (back.magnitude < .15f) { _state = CatState.Wait; _stateUntil = now + Random.Range(2f, 4f); break; }
                    Face(back);
                    _catRenderer.sprite = _catFrames[(int)(now * 6f) % 3];
                    _cat.position = Ground(position + back.normalized * 1.2f * dt);
                    break;
            }
        }
    }
}
