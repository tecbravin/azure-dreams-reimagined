using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The retail horse race, ported tick by tick from the decompiled town minigame
    /// (update_player_minigame_motion, update_path_following_actor, update_keima_minigame,
    /// resolve_actor_zone_collisions, advance_bounded_entry_index). Values stay in the original
    /// units: 16.16 fixed point, 64 units per tile, z negative upwards, 30 ticks per second and
    /// 4096 angle units per turn. Tables come from TOWN.BIN (file 0x8D3000 is loaded at 0x80020000).
    /// The captured course is seen mirrored in Unity, so only the left/right input is swapped to
    /// keep "left" turning left on screen.
    /// </summary>
    internal sealed class NyuelRaceSimulation
    {
        internal const int TicksPerSecond = 30;
        internal const int RacerCount = 4;
        internal const int LapCount = 4;
        /// <summary>Retail initial best lap (0x800135B4).</summary>
        internal const int DefaultBestLapTicks = 0x258;

        private const int ReadyTicks = 0x2D, OrbitTicks = 0x20, GateTicks = 0x10;
        private const int TickLimit = 30000;
        private const int Gravity = 0x20000, JumpVelocity = -0x140000, Drag = 0x10000;
        private const float FixedPerTile = 65536f * 64f;
        private const float DegreesPerAngle = 360f / 4096f;

        internal enum Stage { Ready, Orbit, Gate, Racing }

        internal struct Pad
        {
            public bool Forward, Back, Left, Right;
            public bool ForwardPressed, BackPressed, JumpPressed;
            // Continuous steering (-1 left .. +1 right); when UseImprovedSteering is true,
            // enables analog fine control, smooth ramp-up, sharper max turn rate (0x30/tick),
            // and faster chase-camera follow.
            public float Steer;
            public bool UseImprovedSteering;
        }

        internal sealed class Horse
        {
            public bool Piloted;
            public int X, Y, Z, VelocityX, VelocityY, VelocityZ, ImpulseX, ImpulseY;
            public float SteerVelocity;
            public int Speed, Facing, Zone, Checkpoint, Laps;
            public int Path, Waypoint, PathTicks, TotalTicks, Place;
            public int[] WaypointFlags;
            public readonly int[] LapTimes = new int[LapCount];
            public int PreviousX, PreviousY, PreviousZ, PreviousFacing;
            public float Stride;
            public bool Moving => Mathf.Abs(Speed) > 0xFFFF;
        }

        // D_80024020: x, y, width, height, linked hurdle box, kind (0 vertical, 1 horizontal, 2-5 corners).
        private static readonly int[,] Zones =
        {
            { 3456, 944, 1152, 288, -1, 1 }, { 3120, 944, 400, 400, -1, 2 }, { 3120, 1280, 288, 896, -1, 0 },
            { 3008, 2112, 400, 400, -1, 5 }, { 1920, 2224, 1152, 288, -1, 1 }, { 1584, 2112, 400, 400, -1, 4 },
            { 1584, 1280, 288, 896, -1, 0 }, { 1472, 944, 400, 400, -1, 3 }, { 1280, 944, 256, 288, -1, 1 },
            { 944, 944, 400, 400, -1, 2 }, { 944, 1280, 288, 256, 0, 0 }, { 944, 1472, 400, 400, -1, 4 },
            { 1280, 1584, 3328, 288, 1, 1 }, { 4544, 1472, 400, 400, -1, 5 }, { 4656, 1280, 288, 256, -1, 0 },
            { 4544, 944, 400, 400, -1, 3 }
        };

        // D_800240E0: the two hurdles. A jump higher than 32 units clears them.
        private static readonly int[,] Hurdles = { { 896, 1408, 384, 64 }, { 4032, 1536, 64, 384 } };

        // D_800240F0: the 14 checkpoints of one lap.
        private static readonly int[,] Checkpoints =
        {
            { 3520, 928, 64, 320 }, { 3104, 1664, 320, 64 }, { 2944, 2208, 64, 320 }, { 1984, 2208, 64, 320 },
            { 1568, 1664, 320, 64 }, { 1408, 928, 64, 320 }, { 928, 1280, 320, 64 }, { 1344, 1568, 64, 320 },
            { 2752, 1568, 64, 320 }, { 3904, 1568, 64, 320 }, { 4480, 1568, 64, 320 }, { 4640, 1408, 320, 64 },
            { 4480, 928, 64, 320 }, { 3968, 928, 64, 320 }
        };

        private sealed class Path
        {
            public int EffectPeriod, TurnLimit;
            public int[,] Points; // x, y, heading, flags
        }

        // D_800242D8 and the waypoint lists it points to. Only the first 15 waypoints are visited.
        private static readonly Path[] Paths =
        {
            new() { EffectPeriod = 4, TurnLimit = 32, Points = new[,]
            {
                { 3840, 960, 0x800, 0xB }, { 3456, 1152, 0x500, 0xB }, { 3344, 1856, 0x400, 0x13 },
                { 3072, 2240, 0x800, 0x2B }, { 2304, 2464, 0x800, 0x9 }, { 1792, 1536, 0xC00, 0x3 },
                { 1600, 1344, 0xC00, 0x3 }, { 1376, 1136, 0x800, 0x9 }, { 1144, 1296, 0x400, 0x15 },
                { 1312, 1680, 0x0, 0x19 }, { 3840, 1808, 0x0, 0x1F }, { 4584, 1792, 0x0, 0x19 },
                { 4832, 1408, 0xC00, 0x1 }, { 4544, 1056, 0x800, 0x9 }, { 3968, 1024, 0x800, 0xB }
            } },
            new() { EffectPeriod = 6, TurnLimit = 96, Points = new[,]
            {
                { 3776, 976, 0x800, 0xB }, { 3584, 1152, 0x500, 0x11 }, { 3264, 1824, 0x400, 0x13 },
                { 3168, 2128, 0x600, 0x11 }, { 2368, 2480, 0x800, 0xB }, { 2000, 2336, 0xAFC, 0xB },
                { 1792, 2048, 0xC00, 0x1 }, { 1792, 1792, 0xCC0, 0x3 }, { 1760, 1472, 0xC40, 0x1 },
                { 1376, 1184, 0x640, 0x9 }, { 1200, 1296, 0x320, 0x15 }, { 1312, 1616, 0xF80, 0x19 },
                { 3840, 1808, 0x0, 0x1F }, { 4448, 1744, 0x0, 0x19 }, { 4704, 1408, 0xA00, 0x1 }
            } },
            new() { EffectPeriod = 5, TurnLimit = 64, Points = new[,]
            {
                { 3808, 1152, 0x800, 0xB }, { 3328, 1536, 0x400, 0x11 }, { 3200, 2112, 0x400, 0x11 },
                { 2720, 2432, 0x800, 0x9 }, { 2176, 2464, 0x800, 0xB }, { 1696, 1792, 0xC00, 0x1 },
                { 1600, 1344, 0xC00, 0x1 }, { 1376, 1136, 0x800, 0x9 }, { 1144, 1296, 0x400, 0x15 },
                { 1312, 1680, 0x0, 0x19 }, { 3840, 1808, 0x0, 0x1F }, { 4584, 1733, 0x0, 0x19 },
                { 4832, 1360, 0xC00, 0x1 }, { 4544, 1072, 0x800, 0x9 }, { 3968, 960, 0x800, 0xB }
            } }
        };

        internal readonly Horse[] Horses = new Horse[RacerCount];
        /// <summary>Racer indices in finishing order; the race ends when the second one finishes.</summary>
        internal readonly int[] Places = new int[RacerCount];
        internal Stage Phase { get; private set; } = Stage.Ready;
        internal int FinishedCount { get; private set; }
        internal bool Finished { get; private set; }
        internal int BestLapTicks { get; private set; }
        internal bool NewRecord { get; private set; }
        private int _timer = ReadyTicks;
        private int _camera = 0xC00, _previousCamera = 0xC00;
        private readonly System.Random _random;

        internal NyuelRaceSimulation(bool piloted, int bestLapTicks, System.Random random)
        {
            _random = random;
            BestLapTicks = bestLapTicks > 0 ? bestLapTicks : DefaultBestLapTicks;
            var order = new[] { 0, 1, 2 };
            for (int i = order.Length - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (order[i], order[other]) = (order[other], order[i]);
            }
            for (int i = 0; i < RacerCount; i++)
            {
                var horse = new Horse
                {
                    Piloted = piloted && i == 0,
                    X = 4096 << 16,
                    Y = (992 + i * 64) << 16,
                    Facing = piloted && i == 0 ? 0xC00 : 0x800,
                    // Retail has three computer riders; a watched race borrows a fourth route.
                    Path = i > 0 ? order[i - 1] : random.Next(Paths.Length)
                };
                var points = Paths[horse.Path].Points;
                horse.WaypointFlags = new int[points.GetLength(0)];
                for (int p = 0; p < horse.WaypointFlags.Length; p++) horse.WaypointFlags[p] = points[p, 3];
                Remember(horse);
                Horses[i] = horse;
            }
        }

        /// <summary>Ticks left before the start signal.</summary>
        internal int CountdownTicks => Phase switch
        {
            Stage.Ready => _timer + OrbitTicks + GateTicks,
            Stage.Orbit => _timer + GateTicks,
            Stage.Gate => _timer,
            _ => 0
        };

        internal void Tick(Pad pad)
        {
            if (Finished) return;
            _previousCamera = _camera;
            foreach (var horse in Horses) Remember(horse);
            TickStartSequence();
            foreach (var horse in Horses)
            {
                if (horse.Piloted) TickPiloted(horse, pad);
                else TickComputer(horse);
                if (horse.Moving) horse.Stride += Mathf.Abs(horse.Speed) / FixedPerTile * 0.37f;
            }
            if (Phase != Stage.Racing) return;
            CollideHorses();
            foreach (var horse in Horses)
                if (CollideCourse(horse) != 0) horse.Speed = 0;
            for (int i = 0; i < RacerCount; i++)
            {
                var horse = Horses[i];
                if (horse.Place != 0 || horse.Laps < LapCount) continue;
                Places[FinishedCount] = i;
                horse.Place = ++FinishedCount;
                if (FinishedCount == 2) break;
            }
            if (FinishedCount < 2) return;
            // Retail only scores the first two; the others are listed by how far they got.
            while (FinishedCount < RacerCount)
            {
                int best = -1;
                for (int i = 0; i < RacerCount; i++)
                    if (Horses[i].Place == 0 && (best < 0 || Ahead(i, best))) best = i;
                Places[FinishedCount] = best;
                Horses[best].Place = ++FinishedCount;
            }
            Finished = true;
        }

        private void TickStartSequence()
        {
            switch (Phase)
            {
                case Stage.Ready:
                    if (--_timer > 0) return;
                    Phase = Stage.Orbit;
                    _timer = OrbitTicks;
                    break;
                case Stage.Orbit:
                    if (_timer < 0x10)
                        foreach (var horse in Horses) horse.X += (_timer << 16) - 0x100000;
                    if (--_timer > 0) return;
                    Phase = Stage.Gate;
                    _timer = GateTicks;
                    break;
                case Stage.Gate:
                    foreach (var horse in Horses) horse.X -= 0x100000;
                    if (--_timer > 0) return;
                    Phase = Stage.Racing;
                    foreach (var horse in Horses)
                        if (!horse.Piloted) horse.Speed = 0xC0000;
                    break;
            }
        }

        private static void Remember(Horse horse)
        {
            horse.PreviousX = horse.X;
            horse.PreviousY = horse.Y;
            horse.PreviousZ = horse.Z;
            horse.PreviousFacing = horse.Facing;
        }

        private static void Move(Horse horse)
        {
            horse.X += horse.VelocityX;
            horse.Y += horse.VelocityY;
            horse.Z += horse.VelocityZ;
            horse.X += horse.ImpulseX;
            horse.Y += horse.ImpulseY;
            horse.ImpulseX >>= 1;
            horse.ImpulseY >>= 1;
        }

        private static int Sin(int angle) => (int)Math.Round(Math.Sin(angle * Math.PI / 2048.0) * 4096.0);
        private static int Cos(int angle) => (int)Math.Round(Math.Cos(angle * Math.PI / 2048.0) * 4096.0);
        private static int SetUnits(int value, int units) => (units << 16) | (value & 0xFFFF);

        private static int WrapAngle(int angle)
        {
            while (angle >= 0x801) angle -= 0x1000;
            while (angle < -0x800) angle += 0x1000;
            return angle;
        }

        // Zones 2 and 6 are the two bridges; every other part of the course is flat, so the
        // long straight passes underneath them. Heights match the captured bridge ramps.
        private static int Ground(Horse horse)
        {
            if (horse.Zone != 2 && horse.Zone != 6) return 0;
            int y = horse.Y >> 16;
            float up = Mathf.Clamp01((y - 1344) / 256f);
            float down = 1f - Mathf.Clamp01((y - 1856) / 256f);
            return -(int)(160f * Mathf.Min(up, down));
        }

        private static void Slow(Horse horse)
        {
            if (horse.Speed < -Drag) horse.Speed += Drag;
            else if (horse.Speed > Drag) horse.Speed -= Drag;
            else horse.Speed = 0;
        }

        private void TickPiloted(Horse horse, Pad pad)
        {
            Move(horse);
            int ground = Ground(horse);
            // Taps give a burst (trot faster); holding settles at a slow trot.
            if (pad.ForwardPressed && horse.Speed <= 0x200000) horse.Speed += 0x80000;
            if (pad.BackPressed && horse.Speed >= -0x200000) horse.Speed -= 0x80000;
            if (pad.Forward)
            {
                if (horse.Speed < 0) horse.Speed += 0x20000;
                else if (horse.Speed <= 0xFFFFF) horse.Speed += 0x18000;
            }
            else if (pad.Back)
            {
                if (horse.Speed > 0) horse.Speed -= 0x20000;
                else if (horse.Speed > -0x100000) horse.Speed -= 0x18000;
            }
            Slow(horse);
            bool turning;
            if (pad.UseImprovedSteering)
            {
                float target = Mathf.Clamp(pad.Steer, -1f, 1f);
                // Fast ramp-in for short fine taps, higher max turn rate (0x30 = +50%) for tight corners,
                // instant stop when releasing so the horse never overshoots.
                if (Mathf.Abs(target) > 0.01f)
                {
                    if (horse.SteerVelocity * target < 0f) horse.SteerVelocity = 0f;
                    float ramp = Mathf.Abs(target) * 0.42f;
                    horse.SteerVelocity = Mathf.MoveTowards(horse.SteerVelocity, target, Mathf.Max(0.28f, ramp));
                }
                else horse.SteerVelocity = 0f;

                int turnStep = Mathf.RoundToInt(horse.SteerVelocity * 0x30);
                if (turnStep != 0) horse.Facing = (horse.Facing + turnStep) & 0xFFF;
                turning = turnStep != 0;
            }
            else
            {
                if (pad.Left) horse.Facing = (horse.Facing + 0xFE0) & 0xFFF;
                else if (pad.Right) horse.Facing = (horse.Facing + 0x20) & 0xFFF;
                turning = pad.Left || pad.Right;
            }
            horse.VelocityX = Sin(horse.Facing) * (horse.Speed >> 12);
            horse.VelocityY = Cos(horse.Facing) * (horse.Speed >> 12);

            // Chase camera: lags behind while turning; tighter follow when improved steering is active.
            int delta = WrapAngle(horse.Facing - (_camera - 0x800));
            int camera;
            if (pad.UseImprovedSteering)
            {
                int maxLag = 0x110;
                if (delta < -maxLag) camera = horse.Facing + 0x800 + maxLag;
                else if (delta > maxLag) camera = horse.Facing + 0x800 - maxLag;
                else camera = Math.Abs(delta) >= 4 ? _camera + (delta >> 2) : horse.Facing + 0x800;
            }
            else if (Math.Abs(horse.Speed) > 0x3FFFF && turning)
            {
                if (delta < -0x180) camera = horse.Facing + 0x980;
                else if (delta >= 0x181) camera = horse.Facing + 0x680;
                else if (delta < 0) camera = _camera - 0x10;
                else if (delta > 0) camera = _camera + 0x10;
                else camera = horse.Facing + 0x800;
            }
            else camera = Math.Abs(delta) >= 8 ? _camera + (delta >> 3) : horse.Facing + 0x800;
            _camera = camera & 0xFFF;

            if ((horse.Z >> 16) > ground)
            {
                horse.Z = SetUnits(horse.Z, ground);
                if (horse.VelocityZ >= 0) horse.VelocityZ = 0;
            }
            if (pad.JumpPressed && ground == (horse.Z >> 16)) horse.VelocityZ = JumpVelocity;
            horse.VelocityZ += Gravity;

            if (Phase != Stage.Racing)
            {
                horse.Facing = 0xC00;
                horse.VelocityX = horse.VelocityY = horse.VelocityZ = 0;
                if (Phase == Stage.Ready) { horse.Z = 0; _camera = 0xC00; }
                else if (Phase == Stage.Orbit) _camera = (((OrbitTicks - _timer) << 5) + 0xC00) & 0xFFF;
                else
                {
                    _camera = (GateTicks - _timer) << 5;
                    CountLapTick(horse);
                }
                return;
            }
            int lap = horse.Laps;
            AdvanceCheckpoint(horse);
            if (horse.Laps != lap && lap < LapCount && horse.LapTimes[lap] < BestLapTicks)
            {
                BestLapTicks = horse.LapTimes[lap];
                NewRecord = true;
            }
            CountLapTick(horse);
        }

        private static void CountLapTick(Horse horse)
        {
            if (horse.Laps >= LapCount) return;
            horse.TotalTicks++;
            horse.LapTimes[horse.Laps] = Math.Min(TickLimit, horse.LapTimes[horse.Laps] + 1);
        }

        private void TickComputer(Horse horse)
        {
            var path = Paths[horse.Path];
            int index = horse.Waypoint;
            AdvanceCheckpoint(horse);
            Move(horse);
            if (Phase == Stage.Gate) CountLapTick(horse);
            if (Phase == Stage.Racing)
            {
                CountLapTick(horse);
                horse.PathTicks++;
                int flags = horse.WaypointFlags[index];
                int x = path.Points[index, 0], y = path.Points[index, 1];
                if (horse.Speed <= 0x200000 && (flags & 2) != 0 && horse.PathTicks % path.EffectPeriod == 0)
                    horse.Speed += 0x80000;
                if (horse.Speed <= 0xFFFFF && (flags & 1) != 0) horse.Speed += 0x20000;
                int error = WrapAngle(horse.Facing - path.Points[index, 2]);
                bool alongX = (flags & 8) != 0, increasing = (flags & 0x10) != 0;
                int limit = increasing ? path.TurnLimit : -path.TurnLimit;
                int turn = 0;
                int position = alongX ? horse.X >> 16 : horse.Y >> 16;
                int target = alongX ? x : y;
                bool reached = increasing ? position >= target : position <= target;
                int side = alongX ? horse.Y >> 16 : horse.X >> 16;
                int wanted = alongX ? y : x;
                if (Math.Abs(wanted - side) >= 5)
                {
                    turn = 0x20;
                    bool otherSide = alongX ? side >= wanted : side < wanted;
                    if (otherSide)
                    {
                        if (-limit < error) turn = -0x20;
                    }
                    else if (limit < error) turn = -0x20;
                }
                if (reached && (flags & 4) != 0) horse.VelocityZ = JumpVelocity;
                horse.Facing += turn;
                if (reached)
                {
                    horse.Waypoint++;
                    if ((flags & 0x20) != 0 && horse.Waypoint < horse.WaypointFlags.Length)
                    {
                        if (_random.Next(2) != 0) horse.WaypointFlags[horse.Waypoint] |= 2;
                        else horse.WaypointFlags[horse.Waypoint] &= ~2;
                    }
                }
                if (horse.Waypoint >= 15) { horse.PathTicks = 0; horse.Waypoint = 0; }
            }
            int ground = Ground(horse);
            horse.VelocityX = Cos(horse.Facing) * (horse.Speed >> 12);
            horse.VelocityY = Sin(horse.Facing) * (horse.Speed >> 12);
            if (ground < (horse.Z >> 16))
            {
                horse.Z = SetUnits(horse.Z, ground);
                if (horse.VelocityZ >= 0) horse.VelocityZ = 0;
            }
            Slow(horse);
            horse.VelocityZ += Gravity;
            horse.Facing &= 0xFFF;
        }

        private static bool Inside(int[,] table, int row, int x, int y) =>
            x >= table[row, 0] && y >= table[row, 1] &&
            table[row, 0] + table[row, 2] >= x && table[row, 1] + table[row, 3] >= y;

        private static void AdvanceCheckpoint(Horse horse)
        {
            if (!Inside(Checkpoints, horse.Checkpoint, horse.X >> 16, horse.Y >> 16)) return;
            if (++horse.Checkpoint < Checkpoints.GetLength(0)) return;
            horse.Checkpoint = 0;
            horse.Laps++;
        }

        /// <summary>update_keima_minigame: riders that touch push each other sideways.</summary>
        private void CollideHorses()
        {
            for (int i = 0; i < RacerCount - 1; i++)
            {
                var first = Horses[i];
                for (int j = i + 1; j < RacerCount; j++)
                {
                    var second = Horses[j];
                    if (Math.Abs((first.Z >> 16) - (second.Z >> 16)) >= 0x40 ||
                        Math.Abs((first.X >> 16) - (second.X >> 16)) +
                        Math.Abs((first.Y >> 16) - (second.Y >> 16)) >= 0x38) continue;
                    Nudge(first);
                    Push(first, second);
                    // The rider on the pad is pushed alone, by one neighbour per tick.
                    if (first.Piloted) break;
                    Nudge(second);
                    Push(second, first);
                }
            }
        }

        private static void Nudge(Horse horse)
        {
            if (Math.Abs(horse.VelocityX) + Math.Abs(horse.VelocityY) > 0x3FFFF) return;
            horse.VelocityX = Cos(horse.Facing) << 6;
            horse.VelocityY = Sin(horse.Facing) << 6;
        }

        private static void Push(Horse horse, Horse other)
        {
            int x = horse.X >> 16, y = horse.Y >> 16, otherX = other.X >> 16, otherY = other.Y >> 16;
            int stepX = horse.VelocityX >> 16, stepY = horse.VelocityY >> 16;
            int one = Math.Abs(x + stepY - otherX) + Math.Abs(y - stepX - otherY);
            int two = Math.Abs(x - stepY - otherX) + Math.Abs(y + stepX - otherY);
            bool flip = two < one;
            horse.ImpulseX += flip ? horse.VelocityY : -horse.VelocityY;
            horse.ImpulseY += flip ? -horse.VelocityX : horse.VelocityX;
        }

        /// <summary>resolve_actor_zone_collisions: walls, corner diagonals and the two hurdles.
        /// Non-zero means the horse hit something and stops.</summary>
        private static int CollideCourse(Horse horse)
        {
            int x = horse.X >> 16, y = horse.Y >> 16, z = horse.Z >> 16;
            int current = horse.Zone;
            for (int step = current + 1; step >= current - 1; step--)
            {
                int zone = (step + 16) % 16;
                if (!Inside(Zones, zone, x, y)) continue;
                horse.Zone = zone;
                int box = Zones[zone, 4], kind = Zones[zone, 5];
                if (box >= 0 && z >= -32 && Inside(Hurdles, box, x, y))
                {
                    if (kind == 0)
                    {
                        horse.ImpulseY -= horse.VelocityY;
                        horse.Y = SetUnits(horse.Y, StopAt(y, horse.VelocityY, Hurdles[box, 1], Hurdles[box, 3]));
                    }
                    else
                    {
                        horse.ImpulseX -= horse.VelocityX;
                        horse.X = SetUnits(horse.X, StopAt(x, horse.VelocityX, Hurdles[box, 0], Hurdles[box, 2]));
                    }
                    return 2;
                }
                int left = Zones[zone, 0], top = Zones[zone, 1], width = Zones[zone, 2], height = Zones[zone, 3];
                int localX = x - left, localY = y - top;
                switch (kind)
                {
                    case 2:
                        if (localX + localY - 256 < 0) return Corner(horse, 0x80000, 0x80000);
                        if (localX + localY - width - height + 112 > 0) return Corner(horse, -0x100000, -0x100000);
                        break;
                    case 3:
                        if (localY + (left + width - x) - 256 < 0) return Corner(horse, 0x80000, -0x80000);
                        if (y - top - height - localX + 112 > 0) return Corner(horse, -0x100000, 0x100000);
                        break;
                    case 4:
                        if (y - top - height - localX + 256 > 0) return Corner(horse, -0x100000, 0x100000);
                        if (localY - (x - left - width) - 112 < 0) return Corner(horse, 0x200000, -0x200000);
                        break;
                    case 5:
                        if (x + y - left - top - 2 * width + 256 > 0) return Corner(horse, -0x100000, -0x100000);
                        if (localX + localY - 112 < 0) return Corner(horse, 0x200000, 0x200000);
                        break;
                }
                return 0;
            }

            // Left the track: back inside the last zone and bounce.
            int last = horse.Zone, lastKind = Zones[last, 5];
            if (lastKind != 1)
            {
                if (x < Zones[last, 0]) horse.X = SetUnits(horse.X, Zones[last, 0] + 8);
                else if (Zones[last, 0] + Zones[last, 2] < x) horse.X = SetUnits(horse.X, Zones[last, 0] + Zones[last, 2] - 8);
                horse.ImpulseX -= horse.VelocityX * 3;
            }
            if (lastKind != 0)
            {
                if (y < Zones[last, 1]) horse.Y = SetUnits(horse.Y, Zones[last, 1] + 8);
                else if (Zones[last, 1] + Zones[last, 3] < y) horse.Y = SetUnits(horse.Y, Zones[last, 1] + Zones[last, 3] - 8);
                horse.ImpulseY -= horse.VelocityY * 3;
            }
            x = horse.X >> 16;
            y = horse.Y >> 16;
            for (int step = horse.Zone + 1; step >= horse.Zone - 1; step--)
            {
                int zone = (step + 16) % 16;
                if (Inside(Zones, zone, x, y)) horse.Zone = zone;
            }
            return 2;
        }

        private static int StopAt(int position, int velocity, int start, int size)
        {
            if (velocity > 0) return start;
            if (velocity < 0) return start + size;
            return Math.Abs(position - start) < Math.Abs(start + size - position) ? start : start + size;
        }

        private static int Corner(Horse horse, int pushY, int pushX)
        {
            if (Math.Abs(horse.VelocityY) < Math.Abs(horse.VelocityX)) horse.ImpulseY += pushY;
            else horse.ImpulseX += pushX;
            horse.ImpulseX -= horse.VelocityX * 3;
            horse.ImpulseY -= horse.VelocityY * 3;
            return 1;
        }

        private bool Ahead(int a, int b)
        {
            var first = Horses[a];
            var second = Horses[b];
            int firstProgress = first.Laps * Checkpoints.GetLength(0) + first.Checkpoint;
            int secondProgress = second.Laps * Checkpoints.GetLength(0) + second.Checkpoint;
            if (firstProgress != secondProgress) return firstProgress > secondProgress;
            return ToCheckpoint(first) < ToCheckpoint(second);
        }

        private static float ToCheckpoint(Horse horse)
        {
            int next = horse.Checkpoint;
            float x = Checkpoints[next, 0] + Checkpoints[next, 2] * 0.5f - (horse.X >> 16);
            float y = Checkpoints[next, 1] + Checkpoints[next, 3] * 0.5f - (horse.Y >> 16);
            return x * x + y * y;
        }

        /// <summary>Current race position (1-4) of a racer.</summary>
        internal int Standing(int index)
        {
            if (Horses[index].Place != 0) return Horses[index].Place;
            int standing = 1;
            for (int i = 0; i < RacerCount; i++)
                if (i != index && (Horses[i].Place != 0 || Ahead(i, index))) standing++;
            return standing;
        }

        /// <summary>Unity position (tiles) between the last two ticks; y is the height above the road.</summary>
        internal Vector3 Position(int index, float blend)
        {
            var horse = Horses[index];
            return new Vector3(Mathf.LerpUnclamped(horse.PreviousX, horse.X, blend) / FixedPerTile,
                -Mathf.LerpUnclamped(horse.PreviousZ, horse.Z, blend) / FixedPerTile,
                Mathf.LerpUnclamped(horse.PreviousY, horse.Y, blend) / FixedPerTile);
        }

        internal Vector2 Direction(int index, float blend)
        {
            var horse = Horses[index];
            float angle = Mathf.LerpAngle(horse.PreviousFacing * DegreesPerAngle, horse.Facing * DegreesPerAngle, blend) *
                Mathf.Deg2Rad;
            // The pad rider and the computer riders store their heading in different conventions.
            return horse.Piloted ? new Vector2(Mathf.Sin(angle), Mathf.Cos(angle))
                : new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        internal float CameraYaw(float blend) =>
            Mathf.LerpAngle((_previousCamera - 0x800) * DegreesPerAngle, (_camera - 0x800) * DegreesPerAngle, blend);
    }
}
