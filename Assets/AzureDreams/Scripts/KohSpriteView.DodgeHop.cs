using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        // Koh's evasion, player action 0x2A (begin_actor_turn_toward_target + update_actor_hop_and_return, 30 Hz):
        // he turns to the attacker, hops half a tile to his side in 8 ticks (sound 0x701), waits for the attacker to
        // finish, hops back in 8 ticks and gets his previous facing back.
        // Assumption: the wait is a fixed 4 ticks, because the blow is already resolved here when the hop starts.
        internal const int DodgeHopTicks = 8, DodgeWaitTicks = 4, DodgeTicks = DodgeHopTicks * 2 + DodgeWaitTicks;
        private const float DodgeDistance = 0.5f; // 8 ticks x 4 of the tile's 64 units
        private const float DodgeHeight = 0.25f;  // rsin(tick << 8) >> 8: 16 units at the top
        private const int HopCels = 2;            // Tower/KohHopPose.png: airborne, landing (Tools/extract_koh_hop_pose.py)

        private Sprite[] _hopFrames;
        private float _dodgeStartedAt = float.NegativeInfinity, _dodgeWeight;
        private Vector2 _dodgeFacing;
        private Vector3 _dodgeAside;
        private int _hopCel; // 0 = none, 1 = airborne, 2 = landing

        // No HD drawing exists for these two poses: the bent-knee and the standing-leg running cels are the closest.
        private static readonly int[] HdHopColumns = { 9, 12 };

        // Same format as TowerGloves, for the two running cels above.
        private static readonly Vector4[,] HopGloves =
        {
            { new(82, 102, 115, 96), new(79, 110, 119, 112) },
            { new(74, 97, 121, 107), new(77, 102, 116, 112) },
            { new(78, 87, 127, 107), new(87, 100, 102, 102) },
            { new(76, 85, 105, 111), new(112, 91, 76, 109) },
            { new(114, 87, 81, 107), new(120, 110, 75, 110) },
        };

        // Classic: how far the weapon (xy) and the shield (zw) move from the standing cel, from the equipment parts
        // of each native cel, in 64px cell pixels (y up); the raised cels are taller, so their weapons are set by the glove.
        private static readonly Vector4[,] HopEquipmentShift =
        {
            { new(-4, 12, 0, 3), new(3, -4, -3, -1) },
            { new(-8, 14, 1, 7), new(-1, -3, 3, 2) },
            { new(-3, 12, 3, 3), new(-8, -2, 5, 0) },
            { new(-3, 11, -2, 3), new(-8, 9, -3, -2) },
            { new(4, 13, 0, 3), new(-2, 11, -1, -3) },
        };

        /// <summary>Starts the evasion hop; <paramref name="toAttacker"/> is where the attacker stands.</summary>
        internal void PresentDodge(Vector2 toAttacker, bool otherSide)
        {
            if (toAttacker.sqrMagnitude < 0.0001f) toAttacker = _facing;
            _dodgeFacing = toAttacker.normalized;
            _dodgeAside = DodgeSide(_dodgeFacing) * (otherSide ? -1f : 1f);
            _dodgeStartedAt = Time.time;
            _dodgeWeight = 1f;
        }

        /// <summary>facing + 0x400 (a quarter turn) in the original's tile axes, which are the tower's x and z.</summary>
        internal static Vector3 DodgeSide(Vector2 facing) => new(-facing.y, 0f, facing.x);

        /// <summary>Distance to the side (0..1 of half a tile), height (0..1) and cel at a 30 Hz tick.</summary>
        internal static (float Side, float Height, int Cel) DodgeAt(float tick)
        {
            if (tick < 0f || tick >= DodgeTicks) return (0f, 0f, 0);
            if (tick < DodgeHopTicks)
            {
                float u = tick / DodgeHopTicks;
                float side = AssetMode.IsReimagined ? Mathf.Sin(u * Mathf.PI * 0.5f) : u;
                return (side, Mathf.Sin(u * Mathf.PI), 1);
            }
            tick -= DodgeHopTicks;
            if (tick < DodgeWaitTicks) return (1f, 0f, 2);
            tick -= DodgeWaitTicks;
            {
                float u = tick / DodgeHopTicks;
                float side = AssetMode.IsReimagined ? 1f - Mathf.SmoothStep(0f, 1f, u) : 1f - u;
                return (side, Mathf.Sin(u * Mathf.PI), 1);
            }
        }

        /// <summary>Advances the hop; walking away blends the rest of it out instead of snapping back.</summary>
        private Vector3 TickDodge(bool walking, ref Vector3 facing)
        {
            _hopCel = 0;
            if (_dodgeWeight <= 0f) return Vector3.zero;
            var (side, height, cel) = DodgeAt((Time.time - _dodgeStartedAt) * 30f * PlaybackSpeed);
            if (cel == 0 || _sleeping || _ridingBike || _swimming)
            {
                _dodgeWeight = 0f;
                return Vector3.zero;
            }
            if (walking) _dodgeWeight = Mathf.Max(0f, _dodgeWeight - Time.deltaTime * 10f);
            else
            {
                _hopCel = cel;
                facing = new Vector3(_dodgeFacing.x, 0f, _dodgeFacing.y);
            }
            return (_dodgeAside * (side * DodgeDistance) + Vector3.up * (height * DodgeHeight)) * _dodgeWeight;
        }

        private bool PresentHopFrame(int octant)
        {
            if (_hopCel == 0 || LiftPoseActive || _wearingSwimsuit || _attackProgress >= 0f) return false;
            int row = AtlasRowByOctant[octant];
            _renderer.flipX = octant is >= 1 and <= 3;
            if (UsesReimaginedGait)
            {
                _renderer.sprite = LocomotionFrame(row * AtlasColumns + HdHopColumns[_hopCel - 1], octant);
                return true;
            }
            if (_hopFrames == null)
            {
                var atlas = AssetMode.Load<Texture2D>("Tower/KohHopPose");
                if (!atlas || atlas.width != HopCels * CellSize || atlas.height != AtlasRows * CellSize) return false;
                _hopFrames = new Sprite[HopCels * AtlasRows];
                for (int y = 0; y < AtlasRows; y++)
                for (int x = 0; x < HopCels; x++)
                    _hopFrames[y * HopCels + x] = Sprite.Create(atlas,
                        new Rect(x * CellSize, (AtlasRows - 1 - y) * CellSize, CellSize, CellSize),
                        new Vector2(.5f, 11f / CellSize), RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
            }
            _renderer.sprite = _hopFrames[row * HopCels + _hopCel - 1];
            return true;
        }

        private bool ShowsHdHop(int octant) => _hopCel > 0 && _reimaginedLocomotionFrames != null && _renderer.sprite ==
            _reimaginedLocomotionFrames[_reimaginedLocomotionLayout.rowByOctant[octant] * AtlasColumns + HdHopColumns[_hopCel - 1]];

        private Vector4 HopGlove(int row)
        {
            if (row <= 4) return HopGloves[row, _hopCel - 1];
            // Mirrored views swap the hands.
            var source = HopGloves[8 - row, _hopCel - 1];
            return new Vector4(192f - source.z, source.w, 192f - source.x, source.y);
        }

        private Vector3 HopHandShift(bool shield, int octant)
        {
            if (_hopFrames == null || _hopCel == 0) return Vector3.zero;
            int row = AtlasRowByOctant[octant];
            if (_renderer.sprite != _hopFrames[row * HopCels + _hopCel - 1]) return Vector3.zero;
            var shift = HopEquipmentShift[row, _hopCel - 1];
            var move = shield ? new Vector3(shift.z, shift.w) : new Vector3(shift.x, shift.y);
            if (octant is >= 1 and <= 3) move.x = -move.x;
            return move / RetailPixelsPerUnit;
        }

        private void ReleaseHopFrames()
        {
            if (_hopFrames == null) return;
            foreach (var frame in _hopFrames) if (frame) Destroy(frame);
            _hopFrames = null;
        }
    }
}
