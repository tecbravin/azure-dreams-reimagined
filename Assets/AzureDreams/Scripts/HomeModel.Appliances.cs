using UnityEngine;

namespace AzureDreamsReimagined
{
    // Redesigned furniture models for Koh's house. Coordinates are local to the floor,
    // front faces point toward -Z, and all forms are assembled from the shared colored
    // Box/Ball/Rod primitives supplied by HomeModel.
    internal sealed partial class HomeModel
    {
        private void Appliances(int type)
        {
            switch (type)
            {
                case 19: Television(); break;
                case 20: Refrigerator(); break;
                case 21: WashingMachine(); break;
                case 22: Range(); break;
            }
        }

        private void Television()
        {
            int walnut = 0x39271F, edge = 0x75513A, shadow = 0x171D26;
            int glass = active ? 0x183F58 : 0x101923;
            Box(new Vector3(0, .34f, 0), new Vector3(.68f, .53f, .28f), walnut);
            Box(new Vector3(0, .60f, -.005f), new Vector3(.64f, .045f, .27f), edge);
            // Bowed glass and its inner phosphor surface.
            Ball(new Vector3(0, .405f, -.153f), new Vector3(.53f, .37f, .045f), shadow);
            Ball(new Vector3(0, .415f, -.179f), new Vector3(.485f, .325f, .018f), glass);
            Box(new Vector3(0, .19f, -.151f), new Vector3(.60f, .045f, .035f), edge);
            Box(new Vector3(-.22f, .095f, .005f), new Vector3(.055f, .16f, .25f), walnut);
            Box(new Vector3(.22f, .095f, .005f), new Vector3(.055f, .16f, .25f), walnut);
            Ball(new Vector3(.25f, .19f, -.177f), new Vector3(.038f, .038f, .018f), active ? 0x61C7EA : 0xB18D54);
            if (active)
            {
                // Low-contrast phosphor sweep and a small status lamp.
                Box(new Vector3(-.10f, .51f, -.195f), new Vector3(.21f, .012f, .006f), phase % 2 == 0 ? 0x5FC7DD : 0x328AA9);
            }
        }

        private void Refrigerator()
        {
            int enamel = 0xB8C6C8, shade = 0x718188, seam = 0x42535B;
            Box(new Vector3(0, .61f, 0), new Vector3(.58f, 1.18f, .39f), shade);
            Box(new Vector3(0, .615f, -.025f), new Vector3(.535f, 1.14f, .36f), enamel);
            Box(new Vector3(0, .31f, -.214f), new Vector3(.52f, .018f, .012f), seam);
            Box(new Vector3(-.08f, .82f, -.226f), new Vector3(.012f, .34f, .025f), 0xE2E7E3);
            Box(new Vector3(-.08f, .25f, -.226f), new Vector3(.012f, .24f, .025f), 0xE2E7E3);
            // Door opens into a visible side plane during the examined animation.
            if (active)
            {
                float t = Mathf.Clamp01(phase / 9f);
                Box(new Vector3(.30f + .30f * t, .61f, -.12f - .10f * t), new Vector3(.52f, 1.12f, .045f), 0xD5DDDA);
                Box(new Vector3(.08f + .30f * t, .82f, -.16f - .11f * t), new Vector3(.012f, .34f, .02f), 0x586A70);
                if (phase >= 7)
                    Box(new Vector3(-.13f, .77f, -.215f), new Vector3(.27f, .25f, .015f), 0xD9E8E5);
            }
            else
            {
                Box(new Vector3(.10f, .82f, -.226f), new Vector3(.012f, .34f, .025f), 0xE7ECE8);
                Box(new Vector3(.10f, .25f, -.226f), new Vector3(.012f, .24f, .025f), 0xE7ECE8);
            }
            Box(new Vector3(0, .055f, 0), new Vector3(.53f, .11f, .37f), 0x46565B);
        }

        private void WashingMachine()
        {
            Box(new Vector3(0, .42f, 0), new Vector3(.67f, .78f, .43f), 0xB7C3C6);
            Box(new Vector3(0, .79f, -.222f), new Vector3(.62f, .055f, .018f), 0x788A90);
            Box(new Vector3(0, .695f, -.226f), new Vector3(.53f, .12f, .02f), 0xD5DEDE);
            Ball(new Vector3(-.19f, .70f, -.244f), new Vector3(.055f, .055f, .028f), 0x56666D);
            Ball(new Vector3(-.19f, .70f, -.263f), new Vector3(.026f, .026f, .012f), active ? 0x65D9EF : 0xB2C1C1);
            Ball(new Vector3(.18f, .70f, -.244f), new Vector3(.064f, .064f, .03f), 0x617179);
            Ball(new Vector3(.18f, .70f, -.263f), new Vector3(.032f, .032f, .012f), 0xCED7D6);
            // Thick loading-door ring with a dark drum and visible stainless inner lip.
            Ball(new Vector3(0, .345f, -.235f), new Vector3(.43f, .43f, .10f), 0x53636B);
            Ball(new Vector3(0, .345f, -.292f), new Vector3(.355f, .355f, .05f), 0xA6B9BA);
            Ball(new Vector3(0, .345f, -.323f), new Vector3(.292f, .292f, .035f), 0x283944);
            Ball(new Vector3(0, .345f, -.346f), new Vector3(.205f, .205f, .02f), active ? (phase % 2 == 0 ? 0x4B9CA8 : 0x397B91) : 0x51626A);
            Box(new Vector3(-.22f, .045f, -.16f), new Vector3(.12f, .09f, .15f), 0x58676B);
            Box(new Vector3(.22f, .045f, -.16f), new Vector3(.12f, .09f, .15f), 0x58676B);
        }

        private void Range()
        {
            int body = 0xD1D6D3, dark = 0x354148, steel = 0x7D898B;
            Box(new Vector3(0, .39f, 0), new Vector3(.67f, .76f, .49f), body);
            Box(new Vector3(0, .79f, -.01f), new Vector3(.70f, .09f, .53f), steel);
            // Four distinct burners with raised cross supports.
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 2; col++)
            {
                float x = col == 0 ? -.19f : .19f;
                float z = row == 0 ? -.16f : .15f;
                Ball(new Vector3(x, .846f, z), new Vector3(.14f, .025f, .14f), dark);
                Ball(new Vector3(x, .863f, z), new Vector3(.075f, .013f, .075f), active && phase >= 5 && row == 0 && col == 0 ? 0xE58A30 : 0x1C252A);
                Rod(new Vector3(x - .055f, .875f, z), new Vector3(x + .055f, .875f, z), .012f, .012f, 0x9AA2A0);
                Rod(new Vector3(x, .875f, z - .055f), new Vector3(x, .875f, z + .055f), .012f, .012f, 0x9AA2A0);
            }
            Box(new Vector3(0, .65f, -.258f), new Vector3(.58f, .035f, .018f), dark);
            Ball(new Vector3(-.22f, .71f, -.27f), new Vector3(.052f, .052f, .025f), 0x707B7C);
            Ball(new Vector3(-.07f, .71f, -.27f), new Vector3(.052f, .052f, .025f), 0x707B7C);
            Ball(new Vector3(.08f, .71f, -.27f), new Vector3(.052f, .052f, .025f), 0x707B7C);
            Ball(new Vector3(.23f, .71f, -.27f), new Vector3(.052f, .052f, .025f), 0x707B7C);
            Ball(new Vector3(-.22f, .71f, -.288f), new Vector3(.028f, .028f, .012f), 0xD8D0B3);
            Ball(new Vector3(-.07f, .71f, -.288f), new Vector3(.028f, .028f, .012f), 0xD8D0B3);
            Ball(new Vector3(.08f, .71f, -.288f), new Vector3(.028f, .028f, .012f), 0xD8D0B3);
            Ball(new Vector3(.23f, .71f, -.288f), new Vector3(.028f, .028f, .012f), 0xD8D0B3);
            Box(new Vector3(0, .39f, -.254f), new Vector3(.54f, .39f, .025f), 0x5B6768);
            Box(new Vector3(0, .39f, -.272f), new Vector3(.46f, .30f, .015f), active ? 0x39281D : 0x25343A);
            Box(new Vector3(0, .085f, -.286f), new Vector3(.12f, .08f, .02f), steel);
            if (active && phase >= 5)
            {
                // Restrained amber flame inside the oven and a warm top burner.
                Ball(new Vector3(0, .34f, -.292f), new Vector3(.16f, .18f, .01f), phase % 2 == 0 ? 0xE87C25 : 0xF1B44D);
                Box(new Vector3(-.19f, .89f, -.16f), new Vector3(.025f, .06f, .025f), 0xF29A38);
            }
        }
    }
}
