using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Solid walls and cabinets of the captured interiors. The retail height grid is flat inside and around
    // these rooms, so without them Koh walks through the wall meshes and the furniture standing against them.
    // Coordinates were measured on each room's captured geometry (Interior_*/geometry.json), in interior X/Z.
    // "floor" is the area inside the walls; everything around it is solid.
    public sealed partial class TowerGameController
    {
        private readonly struct InteriorSolids
        {
            public readonly Rect Floor;
            public readonly Rect[] Furniture;
            public readonly Rect[] BedDecks;
            public InteriorSolids(Rect floor, Rect[] furniture, Rect[] bedDecks = null)
            { Floor = floor; Furniture = furniture; BedDecks = bedDecks; }
        }

        // Same captured layout: generic buildings, Nico's, the aunt's and Silver's house.
        // Declared before the room table: static initialisers run in source order and the table uses it.
        private static readonly Rect BarCounterCollider = Rect.MinMaxRect(13.1f, 11.45f, 21.9f, 12.05f);

        private static readonly Rect[] FamilyHouseFurniture = new[]
        {
            Rect.MinMaxRect(11f, 9f, 13f, 9.5f),
            Rect.MinMaxRect(18f, 9f, 20f, 9.5f),
            Rect.MinMaxRect(14f, 11f, 16f, 11.69f),
            Rect.MinMaxRect(21f, 11f, 22f, 13f),
            Rect.MinMaxRect(21.25f, 12.25f, 21.94f, 12.75f),
            Rect.MinMaxRect(21.44f, 15f, 22f, 17f),
            Rect.MinMaxRect(9f, 14.25f, 9.75f, 14.75f),
            Rect.MinMaxRect(18.12f, 13.44f, 18.88f, 13.88f),
            Rect.MinMaxRect(9.12f, 16.44f, 9.88f, 16.88f),
        };

        private static readonly Dictionary<string, InteriorSolids> InteriorColliderRooms = new(StringComparer.Ordinal)
        {
            ["Interior_07_library"] = new(Rect.MinMaxRect(9f, 9f, 30f, 19f), new[]
            {
                Rect.MinMaxRect(13f, 9f, 16f, 9.5f),
                Rect.MinMaxRect(21f, 9f, 26f, 9.5f),
                Rect.MinMaxRect(9f, 12f, 9.5f, 18.06f),
                Rect.MinMaxRect(29.5f, 12f, 30f, 17.06f),
                Rect.MinMaxRect(11f, 11f, 12f, 17f),
                Rect.MinMaxRect(27f, 11f, 28f, 17f),
                Rect.MinMaxRect(16f, 14f, 17f, 18f),
                Rect.MinMaxRect(22f, 14f, 23f, 18f),
                Rect.MinMaxRect(17.12f, 11.19f, 17.88f, 11.88f),
                Rect.MinMaxRect(21.12f, 11.19f, 21.88f, 11.88f),
            }),
            // Racetrack lobby. The doorway to the horse yard stays closed (owner request).
            [RaceLobby] = new(Rect.MinMaxRect(18f, 9f, 27f, 17f), new[]
            {
                Rect.MinMaxRect(21f, 11f, 24f, 12f), // ticket desk
            }),
            ["Interior_08_gym"] = new(Rect.MinMaxRect(9f, 9f, 19f, 18f), Array.Empty<Rect>()),
            ["Interior_09_arcade_1"] = new(Rect.MinMaxRect(9f, 9f, 16f, 18f), new[]
            {
                Rect.MinMaxRect(9f, 9f, 16f, 13f),
            }),
            ["Interior_2a_arcade_2"] = new(Rect.MinMaxRect(9f, 9f, 28f, 23f), new[]
            {
                Rect.MinMaxRect(14f, 9f, 16f, 9.5f),
                Rect.MinMaxRect(11.12f, 11.44f, 11.88f, 11.88f),
                Rect.MinMaxRect(17.12f, 11.44f, 17.88f, 11.88f),
                Rect.MinMaxRect(14.5f, 13.9f, 18.5f, 19.1f),
                Rect.MinMaxRect(14.9f, 13.5f, 18.1f, 19.5f),
                Rect.MinMaxRect(20.88f, 12.5f, 23.12f, 12.75f),
                Rect.MinMaxRect(20.62f, 12.75f, 23.38f, 13f),
                Rect.MinMaxRect(20.38f, 13f, 23.62f, 13.25f),
                Rect.MinMaxRect(20.12f, 13.25f, 23.88f, 13.5f),
                Rect.MinMaxRect(19.88f, 13.5f, 24.12f, 13.75f),
                Rect.MinMaxRect(19.62f, 13.75f, 24.38f, 14f),
                Rect.MinMaxRect(19.5f, 14f, 24.62f, 14.25f),
                Rect.MinMaxRect(19.5f, 14.25f, 24.88f, 14.5f),
                Rect.MinMaxRect(19.5f, 14.5f, 28f, 18.5f),
                Rect.MinMaxRect(19.5f, 18.5f, 24.88f, 18.75f),
                Rect.MinMaxRect(19.5f, 18.75f, 24.62f, 19f),
                Rect.MinMaxRect(19.62f, 19f, 24.38f, 19.25f),
                Rect.MinMaxRect(19.88f, 19.25f, 24.12f, 19.5f),
                Rect.MinMaxRect(20.12f, 19.5f, 23.88f, 19.75f),
                Rect.MinMaxRect(20.38f, 19.75f, 23.62f, 20f),
                Rect.MinMaxRect(20.62f, 20f, 23.38f, 20.25f),
                Rect.MinMaxRect(20.88f, 20.25f, 23.12f, 20.5f),
            }),
            ["Interior_11_temple"] = new(Rect.MinMaxRect(9f, 9f, 25f, 19f), Array.Empty<Rect>()),
            ["Interior_13_carpenter"] = new(Rect.MinMaxRect(9f, 9f, 20f, 16f), new[]
            {
                Rect.MinMaxRect(12f, 9f, 14f, 10f),
                Rect.MinMaxRect(19.5f, 10f, 20f, 15f),
                Rect.MinMaxRect(9f, 14f, 11f, 16f),
            }),
            ["Interior_14_monster_shop"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), new[]
            {
                Rect.MinMaxRect(11f, 9f, 13f, 10f),
                Rect.MinMaxRect(17f, 9f, 20f, 9.5f),
                Rect.MinMaxRect(19f, 10f, 21f, 12f),
                Rect.MinMaxRect(9f, 11f, 10f, 14f),
                Rect.MinMaxRect(21.5f, 11f, 22f, 14f),
                Rect.MinMaxRect(12.12f, 11.44f, 12.88f, 11.88f),
                Rect.MinMaxRect(20.12f, 12.44f, 20.88f, 12.88f),
                Rect.MinMaxRect(10f, 15f, 12f, 17f),
            }),
            ["Interior_15_blacksmith"] = new(Rect.MinMaxRect(10f, 9f, 21f, 17f), new[]
            {
                Rect.MinMaxRect(14f, 9f, 16f, 9.5f),
                Rect.MinMaxRect(17f, 9f, 20f, 9.81f),
                Rect.MinMaxRect(10f, 11f, 10.5f, 14f),
                Rect.MinMaxRect(20f, 11f, 21f, 14f),
                Rect.MinMaxRect(20.5f, 14f, 21f, 16f),
            }),
            ["Interior_16_general_store"] = new(Rect.MinMaxRect(9f, 9f, 18f, 16f), new[]
            {
                Rect.MinMaxRect(10f, 9f, 16f, 9.5f),
                Rect.MinMaxRect(11f, 9f, 12f, 10f),
                Rect.MinMaxRect(12f, 9f, 12.65f, 10f),
                Rect.MinMaxRect(16f, 9f, 17f, 10f),
                Rect.MinMaxRect(9f, 10f, 9.5f, 12f),
                Rect.MinMaxRect(9f, 13f, 10f, 15f),
                Rect.MinMaxRect(17f, 11f, 18f, 12f),
                Rect.MinMaxRect(17.44f, 12f, 18f, 15f),
                Rect.MinMaxRect(16f, 12f, 17f, 13f),
            }),
            ["Interior_21_rhodes_house"] = new(Rect.MinMaxRect(9f, 9f, 26f, 19f), new[]
            {
                Rect.MinMaxRect(17f, 9f, 19f, 9.5f),
                Rect.MinMaxRect(22f, 9f, 25f, 9.5f),
                Rect.MinMaxRect(9f, 12f, 9.5f, 14f),
                Rect.MinMaxRect(11f, 11f, 12f, 12f),
                Rect.MinMaxRect(23f, 11f, 24f, 12f),
                Rect.MinMaxRect(13.12f, 15.19f, 13.88f, 15.88f),
                Rect.MinMaxRect(21.12f, 15.19f, 21.88f, 15.88f),
                Rect.MinMaxRect(9f, 17f, 11f, 18f),
            }),
            ["Interior_24_dr_hal_house"] = new(Rect.MinMaxRect(9f, 9f, 16f, 15f), new[]
            {
                Rect.MinMaxRect(9f, 10f, 9.5f, 14f),
                Rect.MinMaxRect(15.5f, 10f, 16f, 14f),
            }),
            // Monster Hut levels (rooms 25-29): walkable floor between the side walls and under the back wall; the
            // doorway gap in the back wall is outside the rect on purpose (its mat is at z 9.5). Measured from the
            // captured geometry (horizontal wall tops at y 4): side walls one cell thick, back wall at z 8..9.
            ["Interior_25_monster_hut_2x2"] = new(Rect.MinMaxRect(21f, 9f, 28f, 17f), Array.Empty<Rect>()),
            ["Interior_26_monster_hut_3x3"] = new(Rect.MinMaxRect(18f, 9f, 28f, 20f), Array.Empty<Rect>()),
            ["Interior_27_monster_hut_4x4"] = new(Rect.MinMaxRect(15f, 9f, 28f, 23f), Array.Empty<Rect>()),
            ["Interior_28_monster_hut_6x6"] = new(Rect.MinMaxRect(12f, 9f, 31f, 29f), Array.Empty<Rect>()),
            ["Interior_29_monster_hut_8x8"] = new(Rect.MinMaxRect(9f, 9f, 34f, 35f), Array.Empty<Rect>()),
            ["Interior_2d_monster_hut_9x9"] = new(Rect.MinMaxRect(6f, 9f, 34f, 38f), Array.Empty<Rect>()),
            ["Interior_0f_hospital"] = new(Rect.MinMaxRect(9f, 9f, 18f, 17.5f), new[]
            {
                // Captured geometry.json: beds (surface27), planter19 and stools26.
                // Do not include the empty tiles beside/at the foot of the beds.
                Rect.MinMaxRect(10f, 10f, 11f, 11f),
                Rect.MinMaxRect(11.125f, 12.125f, 11.875f, 12.875f),
            }, bedDecks: new[]
            {
                Rect.MinMaxRect(9f, 13f, 11f, 16f),
                Rect.MinMaxRect(16f, 12f, 18f, 15f),
            }),
            ["Interior_10_hospital_2"] = new(Rect.MinMaxRect(9f, 9f, 30f, 20f), new[]
            {
                // Central table surface33 and its chair.
                Rect.MinMaxRect(18f, 12f, 21f, 14f),
                Rect.MinMaxRect(19f, 11f, 20f, 12f),
            }, bedDecks: new[]
            {
                // Eight separate decks on captured surface24.
                Rect.MinMaxRect(9f, 11f, 11f, 14f),
                Rect.MinMaxRect(9f, 15f, 11f, 18f),
                Rect.MinMaxRect(13f, 12f, 15f, 14f),
                Rect.MinMaxRect(13f, 15f, 15f, 17f),
                Rect.MinMaxRect(24f, 12f, 26f, 14f),
                Rect.MinMaxRect(24f, 15f, 26f, 17f),
                Rect.MinMaxRect(28f, 11f, 30f, 14f),
                Rect.MinMaxRect(28f, 15f, 30f, 18f),
            }),
            ["Interior_18_cherrl_house"] = new(Rect.MinMaxRect(9f, 9f, 21f, 18.5f), new[]
            {
                // Interior_18 geometry.json: tabletop surfaces33/34, cabinet24/25;
                // planter bases38/39. Keep the blocked footprint on the actual mesh.
                Rect.MinMaxRect(14f, 11f, 16f, 12f),
                Rect.MinMaxRect(15f, 13f, 18f, 15f),
                Rect.MinMaxRect(18.140608f, 13.140608f, 18.859392f, 13.859392f),
                Rect.MinMaxRect(9.140608f, 16.140608f, 9.859392f, 16.859392f),
                Rect.MinMaxRect(12f, 17f, 13.5f, 18.5f),
            }, bedDecks: new[]
            {
                // Mattress (surface 30) and lower bedside cabinet (24) share a .5 top.
                Rect.MinMaxRect(9f, 13f, 11f, 15f),
                Rect.MinMaxRect(10f, 12f, 11f, 13f),
            }),
            ["Interior_20_bar"] = new(Rect.MinMaxRect(9f, 9f, 26f, 20f), new[]
            {
                // Rects fitted to the captured bar mesh (Interior_20_bar geometry.json): counter x13-22 / z11.5-12.0
                // (the old x15-24 rect was shifted 2 tiles), back shelf x19-22 at the wall, bench x25-26 / z14-17,
                // and the two 1.5 m crates at z18-19 that had no collider.
                BarCounterCollider,
                Rect.MinMaxRect(19f, 9.5f, 22f, 10.1f),
                Rect.MinMaxRect(15.1f, 18f, 15.9f, 18.8f),
                Rect.MinMaxRect(19.1f, 18f, 19.9f, 18.8f),
                // The tables (x10-14 / x20-24, z14-17, top 0.8) are already solid in the captured height grid.
                // The two rects that stood here (x13-16.5 and x18-21.5, z13-16.5) cut the walkable blue
                // platform (x15-19, z13-16) in the middle of the bar and blocked the passage.
                Rect.MinMaxRect(25f, 14f, 26f, 17f),
            }),
            ["Interior_0c_alley"] = new(Rect.MinMaxRect(9f, 9f, 31f, 22f), new[]
            {
                Rect.MinMaxRect(11f, 14f, 12f, 18f),
                Rect.MinMaxRect(12f, 13f, 12.5f, 19f),
                Rect.MinMaxRect(28f, 15f, 30.5f, 17.5f),
            }),
            ["Interior_19_generic_building"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_1a_generic_building"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_1b_generic_building"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_1c_generic_building"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_1d_generic_building"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_22_nico_house"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_23_generic_house"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
            ["Interior_2c_silver_house"] = new(Rect.MinMaxRect(9f, 9f, 22f, 17f), FamilyHouseFurniture),
        };

        // Dr. Hal's extra bookcases on the back wall (TowerGameController.DrHalClutter.cs).
        private static readonly Rect HalExtraBookcases = Rect.MinMaxRect(10.5f, 9f, 14.5f, 9.5f);

        // Rooms whose walls already come from the captured height grid: only extra solid objects.
        private static readonly Dictionary<string, Rect[]> InteriorExtraSolids = new(StringComparer.Ordinal)
        {
            // Slot machine (body x14-19.5, z10-13) plus the low reel screens in front of it (z13-13.75).
            // The strip stays clear of the switch/lever squares at x17.5, z13.5.
            // Koh's house, level 1 (mirrored frame, bed at x20-22 / z10-14): the wall the bed rests against
            // (captured wall x22-25) was only tested at Koh's centre, so he walked into it beside the bed.
            ["Interior_01_koh_house_1"] = new[]
            {
                Rect.MinMaxRect(22f, 9.5f, 25f, 14.5f),
            },
            ["Interior_2b_casino_1"] = new[]
            {
                Rect.MinMaxRect(14f, 9.5f, 19.5f, 13.3f),
                Rect.MinMaxRect(19f, 13f, 20f, 13.75f),
            },
        };


        private void AddInteriorColliders(TownInteriorScene room)
        {
            AddRoomSolids(room);
            if (!room || room.PlanterTiles.Count == 0) return;
            // Replace overlapping authored walls with the solid pot body only.
            _townBuildings.RemoveAll(piece => room.IsPlanterPiece(room.MapLayoutFootprint(piece)));
            _townBuildingIndexDirty = true;
            foreach (var tile in room.PlanterTiles)
            {
                var center = room.MapLayoutFootprint(tile).center;
                _townPlanters.Add(new Rect(center.x - .375f, center.y - .375f, .75f, .75f));
            }
        }

        private Rect[] _townBedDecks;
        private const float BedDeckHeight = .5f;

        private void AddRoomSolids(TownInteriorScene room)
        {
            if (room && InteriorExtraSolids.TryGetValue(room.interiorId, out var extra)) AddTownBuildings(extra);
            if (!room || !InteriorColliderRooms.TryGetValue(room.interiorId, out var solids)) return;
            const float depth = 6f;
            var floor = solids.Floor;
            AddTownBuilding(Rect.MinMaxRect(floor.xMin - depth, floor.yMin - depth, floor.xMax + depth, floor.yMin));
            AddTownBuilding(Rect.MinMaxRect(floor.xMin - depth, floor.yMax, floor.xMax + depth, floor.yMax + depth));
            AddTownBuilding(Rect.MinMaxRect(floor.xMin - depth, floor.yMin, floor.xMin, floor.yMax));
            AddTownBuilding(Rect.MinMaxRect(floor.xMax, floor.yMin, floor.xMax + depth, floor.yMax));
            AddTownBuildings(solids.Furniture);
            _townBedDecks = solids.BedDecks;
            if (_townBedDecks != null)
            {
                AddTownBuildings(_townBedDecks);
                foreach (var deck in _townBedDecks) _townLowColliders[deck] = BedDeckHeight;
            }
            // The bar counter is waist high: Koh can jump over it (the other bar solids stay full height).
            if (room.interiorId == BarRoom) _townLowColliders[BarCounterCollider] = 1f;
            // Sample the remaining clinic furniture separately from the beds.
            if (room.interiorId is "Interior_0f_hospital" or "Interior_10_hospital_2")
                foreach (var piece in solids.Furniture)
                {
                    var middle = new Vector3(piece.center.x, 0f, piece.center.y);
                    // The height grid already carries the bed decks and the desk; smaller pieces come from the mesh.
                    float top = Mathf.Max(TownTerrainHeight(middle), room.FurnitureTop(middle, .05f));
                    if (top is > .1f and < 1f) _townLowColliders[piece] = top;
                }
            if (room.interiorId == CherrlHouse)
                _townLowColliders[Rect.MinMaxRect(15f, 13f, 18f, 15f)] = .7500032f;
            if (room.interiorId == DrHalHouse && !StoryBuilding("library")) AddTownBuilding(HalExtraBookcases);
        }
    }
}
