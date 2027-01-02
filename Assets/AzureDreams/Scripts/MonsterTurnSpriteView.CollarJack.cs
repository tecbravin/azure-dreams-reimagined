using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Pulunpa's collar-jack leap: animation groups 95-99 of its bank (table 0x80176348), one per view, extracted by
    /// Tools/extract_pulunpa_collar_jack.py. Crouch, leap toward Koh and landing are drawn inside the cels.
    /// Redesigned art is optional: Reimagined/Monsters/NativeEffects/PulunpaCollarJack.png with the same 7 x 5 grid and
    /// any larger square cell (ArtExperiments/PulunpaHD/CollarJack/README.md). Until it exists the HD magic poses hop.
    /// </summary>
    public sealed partial class MonsterTurnSpriteView
    {
        private const int PulunpaSpecies = 21, CollarJackColumns = 7, CollarJackCell = 128, CollarJackFeet = 104, CollarJackHdCell = 512;
        private static readonly (int Cel, int Ticks)[] CollarJackClip =
            { (0, 2), (1, 2), (2, 2), (3, 2), (4, 2), (5, 4), (6, 2), (3, 2), (2, 4) };
        private const int CollarJackTicks = 22, CollarJackLeapTick = 6;
        internal const float CollarJackDuration = CollarJackTicks / 60f;
        /// <summary>The leap sound (0x808) plays when the fourth cel appears.</summary>
        internal const float CollarJackSoundAt = CollarJackLeapTick / (float)CollarJackTicks;

        private bool _collarJackActive, _collarJackPainted;
        private Sprite[] _collarJackFrames;
        private Texture2D _collarJackAtlas, _collarJackRetained;
        private float _collarJackLift;

        /// <summary>Starts the leap on the action just begun; false when this view is not a Pulunpa.</summary>
        internal bool BeginCollarJack(Vector2Int direction)
        {
            if (DefeatSpecies != PulunpaSpecies || _defeated) return false;
            _direction = direction;
            _walking = false;
            _collarJackActive = true;
            PrepareCollarJackFrames();
            _collarJackPainted = _collarJackFrames != null && _hdFrames != null;
            if (_collarJackPainted) SetHdPaletteProperties(true); // the genus mask of the main atlas does not fit this sheet
            return true;
        }

        private void PrepareCollarJackFrames()
        {
            var sheet = AssetMode.Load<Texture2D>("Monsters/NativeEffects/PulunpaCollarJack");
            // Both sheets are packed (Tools/pack_sheets.py); a grid still works.
            var pack = ResidentAtlasPack.Load("Monsters/NativeEffects/PulunpaCollarJack", sheet);
            if (pack != null && pack.Frames.Length != CollarJackColumns * 5) pack = null;
            int cell = pack != null ? pack.Cell : sheet ? sheet.height / 5 : 0;
            bool painted = cell > CollarJackCell;
            // The indexed Classic sheet cannot stand in for the painted body.
            if (cell == 0 || pack == null && (sheet.width != cell * CollarJackColumns || sheet.height != cell * 5) || !painted && _hdFrames != null)
            {
                ReleaseCollarJackFrames();
                return;
            }
            var atlas = painted || _gpuPalette ? sheet : MonsterPalettes.Recolor(sheet, PulunpaSpecies, _paletteVariant, true);
            if (_collarJackAtlas == atlas && _collarJackFrames != null) return;
            ReleaseCollarJackFrames();
            if (!atlas) return;
            _collarJackAtlas = atlas;
            if (!painted) MonsterPalettes.Retain(_collarJackRetained = atlas);
            const float pivot = (CollarJackCell - CollarJackFeet) / (float)CollarJackCell;
            _collarJackFrames = new Sprite[CollarJackColumns * 5];
            for (int i = 0; i < _collarJackFrames.Length; i++)
                _collarJackFrames[i] = ResidentAtlasPack.Cut(atlas, pack, i,
                    new Rect(i % CollarJackColumns * cell, (4 - i / CollarJackColumns) * cell, cell, cell),
                    new Vector2(.5f, pivot), 64f * cell / CollarJackCell);
        }

        private void PresentCollarJack(float progress, int row, int octant)
        {
            if (!_collarJackActive) return;
            if (_defeated || _sleeping || progress >= 1f)
            {
                EndCollarJack();
                return;
            }
            if (_collarJackFrames != null)
            {
                int left = Mathf.Min(CollarJackTicks - 1, (int)(progress * CollarJackTicks)), step = 0;
                while (left >= CollarJackClip[step].Ticks) left -= CollarJackClip[step++].Ticks;
                _renderer.sprite = _collarJackFrames[row * CollarJackColumns + CollarJackClip[step].Cel];
                _renderer.flipX = octant is >= 1 and <= 3;
                return;
            }
            // No painted leap yet: the HD body rises and falls on its own magic poses.
            LiftCollarJack(Mathf.Sin(Mathf.InverseLerp(CollarJackLeapTick, 18f, progress * CollarJackTicks) * Mathf.PI) * .42f);
        }

        private void LiftCollarJack(float lift)
        {
            var position = transform.localPosition;
            position.y += lift - _collarJackLift;
            transform.localPosition = position;
            _collarJackLift = lift;
        }

        internal void EndCollarJack()
        {
            if (!_collarJackActive) return;
            _collarJackActive = false;
            if (_collarJackLift != 0f) LiftCollarJack(0f);
            if (!_collarJackPainted) return;
            _collarJackPainted = false;
            if (_hdFrames != null) SetHdPaletteProperties(true);
        }

        private void ReleaseCollarJackFrames()
        {
            if (_collarJackFrames != null)
                foreach (var sprite in _collarJackFrames)
                {
                    if (!sprite) continue;
                    Rendering.SpriteCells.Remove(sprite);
                    if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite);
                }
            _collarJackFrames = null;
            _collarJackAtlas = null;
            if (_collarJackRetained) MonsterPalettes.Release(_collarJackRetained);
            _collarJackRetained = null;
        }
    }
}
