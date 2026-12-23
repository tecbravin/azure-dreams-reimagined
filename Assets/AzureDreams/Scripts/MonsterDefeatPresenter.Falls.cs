using UnityEngine;

namespace AzureDreamsReimagined
{
    // Redesigned only, asked for by the owner (the original just fades these four): the Dragon drops on its face, the Mandara kneels
    // and loses staff and shield, the Garuda screams and loses its stone fans, the boss Pulunpa leaps and lands on its back.
    // The extra cels come from ArtExperiments/<Name>HD/DefeatV2/pack.py. Every sprite belongs to the shared atlas: never destroy it.
    internal sealed partial class MonsterDefeatPresenter
    {
        private const float DragonTime = 1.3f, MandaraTime = 1.5f, GarudaTime = 1.55f, PulunpaTime = 1.45f, FallFade = .32f;
        private Sprite[] _fallFrames;
        private SpriteRenderer _fallLeft, _fallRight;
        private MaterialPropertyBlock _fallState;
        private float _side;
        private bool _fromBehind;

        private bool BeginFall(MonsterTurnSpriteView monster, string name, int frames)
        {
            _fallFrames = monster.DefeatFrames(name, frames);
            if (_fallFrames == null) return false;
            _side = _renderer.flipX ? -1f : 1f;
            _fromBehind = monster.SeenFromBehind;
            _fallState = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_fallState);
            _fallState.SetFloat("_Flash", 0f);
            _defeatBody = Part(name, _renderer.sprite, 0);
            _renderer.forceRenderingOff = true;
            return true;
        }

        private SpriteRenderer Part(string label, Sprite sprite, int order)
        {
            var part = Layer(label, sprite, _renderer.sharedMaterial, order);
            part.flipX = _renderer.flipX;
            part.SetPropertyBlock(_fallState);
            return part;
        }

        private void PlacePart(SpriteRenderer part, Vector2 at, float angle, Vector2 scale, float alpha, float depth = 0f)
        {
            part.transform.SetLocalPositionAndRotation(new Vector3(at.x * _side, at.y, depth), Quaternion.Euler(0f, 0f, angle * _side));
            part.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var tint = _baseColor;
            tint.a *= alpha;
            part.color = tint;
            part.enabled = alpha > 0f;
        }

        private static float Span(float age, float from, float to) => Mathf.Clamp01((age - from) / (to - from));
        private static float Hop(float t) => 4f * t * (1f - t);

        // Drops from its place to the floor, bounces once and settles on its rim.
        private void DropPart(SpriteRenderer part, Vector2 from, Vector2 half, float drift, float spin, float age, float start, float alpha)
        {
            float time = .1f + .32f * Mathf.Sqrt(Mathf.Max(0f, from.y));
            float fall = Span(age, start, start + time), bounce = Span(age, start + time, start + time + .24f);
            float angle = spin * (.8f * fall + .2f * bounce), rad = angle * Mathf.Deg2Rad;
            float floor = new Vector2(half.x * Mathf.Sin(rad), half.y * Mathf.Cos(rad)).magnitude;
            PlacePart(part, new Vector2(from.x + drift * (.75f * fall + .25f * bounce),
                Mathf.Lerp(from.y, floor, fall * fall) + .09f * Hop(bounce)), angle, Vector2.one, alpha, -.004f);
        }

        private float FallAlpha(float age, float total) => 1f - Mathf.SmoothStep(0f, 1f, Span(age, total - FallFade, total));

        private void PresentDragonFall(float age)
        {
            const float ppu = 258.179f, toes = -.16f, slide = .34f, tip = .5f;
            float alpha = FallAlpha(age, DragonTime);
            if (age < tip)
            {
                // Reels back, then tips over its toes.
                float reel = Mathf.Sin(Mathf.PI * .5f * Span(age, 0f, .14f)), over = Span(age, .16f, tip);
                float angle = -7f * reel * (1f - over) + 84f * over * over, rad = angle * Mathf.Deg2Rad;
                _defeatBody.sprite = _fallFrames[10];
                PlacePart(_defeatBody, new Vector2(toes + slide * over * over - toes * Mathf.Cos(rad), -toes * Mathf.Sin(rad) * (angle > 0 ? 1f : 0f) + .13f * over * over),
                    angle, Vector2.one, alpha);
                return;
            }
            bool tailDown = age >= tip + .13f;
            float bounce = Span(age, tip, tip + .16f), squash = 1f - .1f * Hop(bounce);
            _defeatBody.sprite = _fallFrames[tailDown ? 101 : 100];
            float snout = toes + slide - 214f / ppu;
            PlacePart(_defeatBody, new Vector2(snout + _defeatBody.sprite.rect.width / ppu * .5f, .035f * Hop(Span(age, tip + .05f, tip + .22f))), 0f,
                new Vector2(2f - squash, squash), alpha);
        }

        private bool BeginMandaraFall(MonsterTurnSpriteView monster)
        {
            if (!BeginFall(monster, "Mandara", 86)) return false;
            _fallLeft = Part("Staff", _fallFrames[84], 1);
            _fallRight = Part("Shield", _fallFrames[85], 2);
            PresentMandaraFall(0f);
            return true;
        }

        private void PresentMandaraFall(float age)
        {
            const float staffHalf = .44f;
            float alpha = FallAlpha(age, MandaraTime), away = _fromBehind ? -1f : 1f;
            // The hands open first; the knees give in after that.
            float sink = Span(age, .22f, .44f), land = Span(age, .44f, .62f);
            bool kneeling = sink >= 1f;
            _defeatBody.sprite = _fallFrames[(_fromBehind ? 82 : 80) + (kneeling ? 1 : 0)];
            float low = _fromBehind ? 168f / 194f : 142f / 176f;
            float height = kneeling ? 1f - .09f * Hop(land) : Mathf.Lerp(1f, low, sink * sink);
            float shake = kneeling ? 0f : .012f * Mathf.Sin(age * 70f) * (1f - sink);
            PlacePart(_defeatBody, new Vector2((_fromBehind ? .009f : .03f) + shake, 0f), 0f, new Vector2(1f + (1f - height) * (kneeling ? .6f : .15f), height), alpha);

            // The staff topples outwards around its foot and rattles once.
            float topple = Span(age, .1f, .56f), rattle = Span(age, .56f, .76f);
            float lean = 88f * topple * topple - 7f * Hop(rattle), rad = lean * Mathf.Deg2Rad, foot = -.206f + .2f * topple;
            PlacePart(_fallLeft, new Vector2((foot - Mathf.Sin(rad) * staffHalf) * away, Mathf.Max(.02f + Mathf.Cos(rad) * staffHalf, .1f * topple)),
                lean * away, Vector2.one, alpha, -.004f);

            // The shield lands on its rim, rolls a little and tips flat.
            float fall = Span(age, .08f, .27f), roll = Span(age, .27f, .74f), flat = Span(age, .74f, .96f);
            float thick = Mathf.Lerp(1f, .3f, flat * flat);
            PlacePart(_fallRight, new Vector2((.295f + .06f * fall + .17f * roll) * away,
                Mathf.Lerp(.27f, .2f, fall * fall) * (flat > 0f ? thick : 1f) + .07f * Hop(Span(age, .27f, .47f))),
                flat > 0f ? 0f : -110f * roll * away, new Vector2(1f + .06f * flat, thick), alpha, -.008f);
        }

        private bool BeginGarudaFall(MonsterTurnSpriteView monster)
        {
            if (!BeginFall(monster, "Garuda", 83)) return false;
            _side = 1f; // always seen from the front, or the scream would be missed
            _defeatBody.flipX = false;
            _defeatBody.sprite = _fallFrames[80];
            _fallLeft = Part("Fan", _fallFrames[81], 1);
            _fallRight = Part("Fan", _fallFrames[82], 1);
            _fallLeft.flipX = _fallRight.flipX = false;
            PresentGarudaFall(0f);
            return true;
        }

        private void PresentGarudaFall(float age)
        {
            float alpha = FallAlpha(age, GarudaTime);
            float shock = Mathf.Sin(Mathf.PI * Span(age, 0f, .3f)), tremble = Mathf.Sin(age * 85f) * (1f - Span(age, .85f, 1.15f));
            PlacePart(_defeatBody, new Vector2(.012f * tremble, 0f), 1.2f * tremble, new Vector2(1f - .04f * shock, 1f + .07f * shock), alpha);
            var half = new Vector2(.17f, .19f);
            // The fans work loose, then come off one after the other.
            float loose = .012f * Mathf.Sin(age * 110f) * Span(age, .1f, .3f);
            DropPart(_fallLeft, new Vector2(-.188f - loose * (age < .3f ? 1f : 0f), .707f), half, -.24f, 98f, age, .3f, alpha);
            DropPart(_fallRight, new Vector2(.198f + loose * (age < .42f ? 1f : 0f), .707f), half, .24f, -98f, age, .42f, alpha);
        }

        // Outline of the curled side cel, in pixels from its top left corner; the horn is the first point.
        private static readonly Vector2[] PulunpaOutline =
            { new(54, 3), new(40, 16), new(4, 38), new(8, 62), new(30, 72), new(70, 79), new(126, 62), new(131, 48), new(115, 30), new(75, 14) };

        private void PresentPulunpaFall(float age)
        {
            const float ppu = 243f, leap = .16f, land = .74f, back = -158f;
            float alpha = FallAlpha(age, PulunpaTime);
            if (age < leap)
            {
                float crouch = Mathf.Sin(Mathf.PI * .5f * age / leap);
                _defeatBody.sprite = _fallFrames[6];
                PlacePart(_defeatBody, Vector2.zero, 0f, new Vector2(1f + .14f * crouch, 1f - .22f * crouch), alpha);
                return;
            }
            var frame = _fallFrames[51];
            _defeatBody.sprite = frame;
            float air = Span(age, leap, land), bounce = Span(age, land, land + .22f), rock = Mathf.Max(0f, age - land - .2f);
            // Backwards over its tail, turning about the middle of the body; on the ground it rocks to a stop.
            float angle = back * Mathf.SmoothStep(0f, 1f, air) + 9f * Mathf.Sin(rock * 17f) * Mathf.Exp(-rock * 6f), rad = angle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad), lowest = float.MaxValue;
            Vector2 middle = new(62f, 46f);
            foreach (var p in PulunpaOutline)
                lowest = Mathf.Min(lowest, (p.x - middle.x) * sin + (middle.y - p.y) * cos);
            Vector2 pivot = new(frame.pivot.x, frame.rect.height - frame.pivot.y);
            Vector2 arm = new Vector2(pivot.x - middle.x, middle.y - pivot.y) / ppu; // from the middle to the pivot
            float height = .95f * Hop(air) + .12f * Hop(bounce);
            Vector2 centre = new(.06f + .22f * air, height - lowest / ppu);
            PlacePart(_defeatBody, centre + new Vector2(arm.x * cos - arm.y * sin, arm.x * sin + arm.y * cos), angle, Vector2.one, alpha);
        }
    }
}
