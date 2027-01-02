using System.Globalization;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned rooms: the wall lamps light the floor and the walls round them, and what lies between them is a little
    /// darker (Shaders/AzureLightPools.hlsl, AzureRoomLight). A room has up to 50 lamps, far more than the 8 moving pools,
    /// and none of them moves: their light is worked out once per room into a small map, one half for the floor and one for
    /// the height of the lamps. The places are those of the captured lamps (Validation/Art70/lamptable.py); a room without
    /// lamps keeps its light as it was.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly int RoomLightMapId = Shader.PropertyToID("_AzureRoomLightMap");
        private static readonly int RoomLightAreaId = Shader.PropertyToID("_AzureRoomLightArea");
        private const int RoomLightTexels = 4;      // per square
        private const float RoomLightReach = 4.5f, RoomLightAmbient = .84f, RoomLightFloor = .35f, RoomLightTop = 2.7f;
        private static readonly Color LampColor = new(1f, .80f, .50f), ForgeColor = new(1f, .52f, .20f);

        private Texture2D _roomLightMap;
        private TownInteriorScene _roomLightRoom;
        private bool _roomLightOn;
        private int _roomLightShape;

        /// <summary>Width and depth of the room with its walls, then x,y,z of each lamp; which wall it hangs on follows from its place inside the square (.4 or .6 from it).</summary>
        private static string RoomLamps(string room) => room switch
        {
            "Interior_02_koh_house_2" => "39,22 9.4,3.1,14.5 10.5,3.1,9.4 14.5,3.1,9.4 18.5,3.1,9.4 21.6,3.1,10.5 23.4,3.1,10.5 24.5,3.1,9.4 26.5,3.1,9.4 30.5,3.1,9.4 34.5,3.1,9.4 35.6,3.1,10.5 35.6,3.1,16.5",
            "Interior_03_koh_house_3" => "73,22 9.4,3.9,10.5 9.4,3.9,12.5 9.4,3.9,14.5 9.4,3.9,16.5 10.5,3.9,9.4 14.5,3.9,9.4 16.5,3.9,9.4 18.5,3.9,9.4 20.5,3.9,9.4 21.6,3.9,12.5 21.6,3.9,14.5 21.6,3.9,16.5 23.4,3.9,10.5 23.4,3.9,12.5 23.4,3.9,14.5 23.4,3.9,16.5 24.5,3.9,9.4 28.5,3.9,9.4 30.5,3.9,9.4 32.5,3.9,9.4 34.5,3.9,9.4 35.6,3.9,12.5 35.6,3.9,14.5 35.6,3.9,16.5 37.4,3.9,10.5 37.4,3.9,12.5 37.4,3.9,14.5 37.4,3.9,16.5 38.5,3.9,9.4 40.5,3.9,9.4 46.5,3.9,9.4 52.5,3.9,9.4 54.5,3.9,9.4 55.6,3.9,10.5 55.6,3.9,12.5 55.6,3.9,14.5 55.6,3.9,16.5 57.4,3.9,10.5 57.4,3.9,12.5 57.4,3.9,14.5 57.4,3.9,16.5 58.5,3.9,9.4 60.5,3.9,9.4 62.5,3.9,9.4 64.5,3.9,9.4 66.5,3.9,9.4 68.5,3.9,9.4 69.6,3.9,12.5 69.6,3.9,14.5 69.6,3.9,16.5",
            "Interior_07_library" => "33,22 9.4,3.9,10.5 9.4,3.9,12.5 9.4,3.9,16.5 12.5,3.9,9.4 16.5,3.9,9.4 20.5,3.9,9.4 28.5,3.9,9.4 29.6,3.9,10.5 29.6,3.9,16.5",
            "Interior_0a_racetrack_entrance" => "28,19 18.4,3.1,10.5 18.4,3.1,12.5 19.5,3.1,9.4 25.5,3.1,9.4 26.6,3.1,10.5",
            "Interior_0b_theater" => "35,30 9.4,3.1,16.5 9.4,3.1,18.5 9.4,3.1,20.5 9.4,3.1,24.5 10.5,3.1,15.4 12.5,3.1,15.4 14.5,3.1,15.4",
            "Interior_0e_restaurant" => "37,21 9.4,3.1,12.5 9.4,3.1,14.5 9.4,3.1,16.5 10.5,3.1,9.4 12.5,3.1,9.4 16.5,3.1,9.4 18.5,3.1,9.4 22.5,3.1,9.4 24.5,3.1,9.4 25.6,3.1,14.5 25.6,3.1,16.5 27.4,3.1,14.5 27.4,3.1,16.5 28.5,3.1,9.4 32.5,3.1,9.4 33.6,3.1,10.5 33.6,3.1,12.5 33.6,3.1,14.5 33.6,3.1,16.5",
            "Interior_0f_hospital" => "21,19 9.4,3.1,10.5 9.4,3.1,12.5 10.5,3.1,9.4 12.5,3.1,9.4 16.5,3.1,9.4 17.6,3.1,10.5 17.6,3.1,12.5 9.4,3.1,14.5 17.6,3.1,14.5",
            "Interior_10_hospital_2" => "33,22 9.4,3.9,10.5 9.4,3.9,14.5 10.5,3.9,9.4 14.5,4.1,9.4 16.5,3.9,9.4 18.5,3.9,9.4 22.5,3.9,9.4 24.5,3.9,9.4 28.5,3.9,9.4 29.6,3.9,10.5 29.6,3.9,14.5 9.4,3.9,12.5 29.6,3.9,12.5 9.4,3.9,17.5 29.6,3.9,17.5",
            "Interior_11_temple" => "27,22 9.2,3.2,10.5 9.2,3.2,12.5 9.2,3.2,14.5 9.2,3.2,16.5 10.5,3.2,9.2 14.5,3.2,9.2 19.5,3.2,9.2 23.5,3.2,9.2 24.7,3.2,10.5 24.7,3.2,12.5 24.7,3.2,14.5 24.7,3.2,16.5",
            "Interior_12_temple_2" => "39,32 9.2,3.8,20.5 9.2,3.8,23.5 9.2,3.8,26.5 19.5,4.0,9.2 26.5,4.0,9.2 36.7,3.8,20.5 36.7,3.8,23.5 36.7,3.8,26.5",
            "Interior_13_carpenter" => "23,19 9.4,3.1,12.5 9.4,3.1,14.5 10.5,3.1,9.4 12.5,3.1,9.4 14.5,3.1,9.4 18.5,3.1,9.4 19.6,3.1,12.5 19.6,3.1,14.5",
            "Interior_14_monster_shop" => "25,20 10.5,3.4,9.4 14.5,3.4,9.4 16.5,3.4,9.4 20.5,3.4,9.4 21.6,3.4,15.5",
            "Interior_15_blacksmith" => "23,20 17.5,2.8,9.4",
            "Interior_18_cherrl_house" or "Interior_19_generic_building" or "Interior_1a_generic_building" or "Interior_1b_generic_building" or
                "Interior_1c_generic_building" or "Interior_1d_generic_building" or "Interior_22_nico_house" or "Interior_23_generic_house" or
                "Interior_2c_silver_house" => "25,20 9.4,3.1,10.5 9.4,3.1,14.5 10.5,3.1,9.4 16.5,3.1,9.4 18.5,3.1,9.4 21.6,3.1,10.5 21.6,3.1,12.5 21.6,3.1,14.5",
            "Interior_20_bar" => "29,22 9.4,3.1,10.5 9.4,3.1,14.5 9.4,3.1,16.5 10.5,3.1,9.4 14.5,3.1,9.4 16.5,3.1,9.4 18.5,3.1,9.4 20.5,3.1,9.4 22.5,3.1,9.4 24.5,3.1,9.4 25.6,3.1,10.5",
            "Interior_21_rhodes_house" => "29,22 9.4,3.9,12.5 9.4,3.9,14.5 9.4,3.9,16.5 10.5,3.9,9.4 14.5,3.9,9.4 18.5,3.9,9.4 24.5,3.9,9.4 25.6,3.9,10.5 25.6,3.9,14.5 25.6,3.9,16.5",
            "Interior_24_dr_hal_house" => "19,18 15.6,3.1,14.5",
            "Interior_17_fortune_house" => "25,19 16,4.2,14", // the chandelier, in the middle of the room
            "Interior_2b_casino_1" => "25,21 10.2,1.5,13.4 11.3,1.5,9.9 19.3,1.5,9.9 21.2,1.5,11.8 15,2,13", // the machines
            _ => null
        };

        // The machines of the casino, in the order above, and the big one in the middle.
        private static Color RoomLampColor(string room, int lamp) => room switch
        {
            "Interior_2b_casino_1" => lamp switch
            {
                0 => new Color(1f, .26f, .62f), 1 => new Color(.28f, .75f, 1f), 2 => new Color(1f, .62f, .18f),
                3 => new Color(.62f, .36f, 1f), _ => new Color(1f, .74f, .30f)
            },
            "Interior_15_blacksmith" => ForgeColor,
            _ => LampColor
        };

        private void UpdateRoomLight()
        {
            var room = AssetMode.IsReimagined && _interior ? _interior : null;
            if (room == _roomLightRoom && (!room || room.ShapeVersion == _roomLightShape) && (!_roomLightOn || _roomLightMap)) return;
            ReleaseRoomLight();
            _roomLightRoom = room;
            _roomLightShape = room ? room.ShapeVersion : 0;
            if (room) BuildRoomLight(room);
        }

        private void ReleaseRoomLight()
        {
            if (_roomLightOn) Shader.SetGlobalVector(RoomLightAreaId, Vector4.zero);
            _roomLightOn = false;
            _roomLightRoom = null;
            if (!_roomLightMap) return;
            if (Application.isPlaying) Destroy(_roomLightMap); else DestroyImmediate(_roomLightMap);
            _roomLightMap = null;
        }

        private void BuildRoomLight(TownInteriorScene room)
        {
            string id = room.interiorId, list = RoomLamps(id);
            if (list == null) return;
            var places = list.Split(' ');
            var box = places[0].Split(',');
            var size = new Vector2(Number(box[0]), Number(box[1]));
            var lamps = new Vector3[places.Length - 1];
            for (int i = 0; i < lamps.Length; i++)
            {
                var n = places[i + 1].Split(',');
                lamps[i] = new Vector3(Number(n[0]), Number(n[1]), Number(n[2]));
            }
            int squaresX = Mathf.CeilToInt(size.x) + 2, squaresZ = Mathf.CeilToInt(size.y) + 2;
            int width = squaresX * RoomLightTexels, height = squaresZ * RoomLightTexels;
            var light = new Vector3[width * 2 * height];
            var blocks = BlocksOf(room, width, height);
            for (int i = 0; i < lamps.Length; i++) AddLamp(light, width, height, lamps[i], RoomLampColor(id, i), id, blocks);

            var pixels = new Color32[light.Length];
            float ambient = IsClinicRoom(id) ? 1.04f : id == "Interior_24_dr_hal_house" || id == "Interior_15_blacksmith" ? .93f : RoomLightAmbient; // one lamp for the whole room
            for (int z = 0; z < height; z++)
            for (int x = 0; x < width; x++)
            {
                // Only between the walls: the street in front of the room keeps the light it has.
                float px = (x + .5f) / RoomLightTexels, pz = (z + .5f) / RoomLightTexels;
                float inside = Mathf.Clamp01(1f + 2f * Mathf.Min(Mathf.Min(px - 8.5f, size.x - 1.5f - px), Mathf.Min(pz - 8.5f, size.y - 2f - pz)));
                // Store the high-plane light gradient in the two unused alpha channels.
                // Use the lamp plane so a table shadow cannot reverse the key light.
                int top = z * width * 2 + x + width;
                float dx = x > 0 && x < width - 1 ? light[top+1].x - light[top-1].x : 0f;
                float dz = z > 0 && z < height - 1 ? light[top+2*width].x - light[top-2*width].x : 0f;
                for (int slice = 0; slice < 2; slice++)
                {
                    int at = z * width * 2 + x + slice * width;
                    var l = light[at];
                    pixels[at] = new Color32(Packed(l.x), Packed(l.y), Packed(l.z),
                        (byte)(128 + Mathf.RoundToInt(127f * Mathf.Clamp((slice == 0 ? dx : dz) * 4f, -1f, 1f))));
                    byte Packed(float value)
                    {
                        value = 1.15f * value / (1f + .45f * value); // neighbours do not burn out the wall between them
                        return (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(.5f * Mathf.Lerp(1f, ambient + value, inside)));
                    }
                }
            }
            _roomLightMap = new Texture2D(width * 2, height, TextureFormat.RGBA32, false, true)
                { name = "Room light", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            _roomLightMap.SetPixels32(pixels);
            _roomLightMap.Apply(false, true);
            var origin = room.transform.position;
            Shader.SetGlobalTexture(RoomLightMapId, _roomLightMap);
            Shader.SetGlobalVector(RoomLightAreaId, new Vector4(1f / squaresX, 1f / squaresZ, -origin.x / squaresX, -origin.z / squaresZ));
            _roomLightOn = true;

            static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
        }

        private static bool IsClinicRoom(string id) => id is "Interior_0f_hospital" or "Interior_10_hospital_2";

        private static void AddLamp(Vector3[] light, int width, int height, Vector3 lamp, Color color, string room, RoomBlocks blocks)
        {
            bool machine = room == "Interior_2b_casino_1", middle = room == "Interior_17_fortune_house" || machine;
            // Away from the wall it hangs on: .2 or .4 into the square = the wall is on the low side.
            var facing = Vector2.zero;
            if (!middle)
            {
                float fx = Mathf.Repeat(lamp.x, 1f), fz = Mathf.Repeat(lamp.z, 1f);
                facing = Mathf.Abs(fx - .5f) > .05f ? new Vector2(fx < .5f ? 1f : -1f, 0f) : new Vector2(0f, fz < .5f ? 1f : -1f);
            }
            float reach = middle && !machine ? 8f : RoomLightReach, strength = middle && !machine ? .5f : machine ? 1.3f : .62f;
            if (IsClinicRoom(room)) reach = 6.5f;
            int x0 = Mathf.Max(0, (int)((lamp.x - reach) * RoomLightTexels)), x1 = Mathf.Min(width - 1, (int)((lamp.x + reach) * RoomLightTexels));
            int z0 = Mathf.Max(0, (int)((lamp.z - reach) * RoomLightTexels)), z1 = Mathf.Min(height - 1, (int)((lamp.z + reach) * RoomLightTexels));
            // The light falls from a point a little in front of the wall.
            var from = new Vector2(lamp.x, lamp.z) + facing * .45f;
            bool shaded = blocks != null && SeeLamp(blocks, from, lamp.y, x0, x1, z0, z1);
            for (int slice = 0; slice < 2; slice++)
            {
                float drop = lamp.y - (slice == 0 ? RoomLightFloor : RoomLightTop);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var d = new Vector2((x + .5f) / RoomLightTexels, (z + .5f) / RoomLightTexels) - from;
                    float front = middle ? 1f : Mathf.Clamp01(1f + (Vector2.Dot(d, facing) + .85f) * 3f); // nothing behind the wall
                    if (front <= 0f) continue;
                    float flat = d.magnitude, edge = Mathf.Clamp01(1f - flat / reach);
                    float fall = slice == 0 ? 1f / (1f + .55f * flat * flat) : 1.25f / (1f + 1.1f * flat * flat + .1f * drop * drop);
                    float amount = strength * front * edge * (2f - edge) * fall;
                    if (shaded && slice == 0) amount *= blocks.Seen[z * width + x];
                    light[z * width * 2 + x + slice * width] += new Vector3(color.r, color.g, color.b) * amount;
                }
            }
        }
    }
}
