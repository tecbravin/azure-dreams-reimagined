using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class HomeModel
    {
        private void Props(int type)
        {
            switch (type)
            {
                case 3: Table(); break;
                case 4: Bonsai(); break;
                case 5: PottedPlant(); break;
                case 23: Lamp(); break;
                case 30: RotaryPhone(); break;
                case 31: Trophy(); break;
            }
        }

        private void Table()
        {
            const int dark = 0x392015, wood = 0x754326, mid = 0xA66A38, light = 0xD49A58;
            // Four sturdy legs and a deep apron make the table read as a solid piece of furniture.
            Box(new Vector3(-.39f,.27f,-.25f),new Vector3(.095f,.54f,.095f),dark);
            Box(new Vector3(.39f,.27f,-.25f),new Vector3(.095f,.54f,.095f),dark);
            Box(new Vector3(-.39f,.27f,.25f),new Vector3(.095f,.54f,.095f),wood);
            Box(new Vector3(.39f,.27f,.25f),new Vector3(.095f,.54f,.095f),wood);
            Box(new Vector3(0,.43f,-.25f),new Vector3(.72f,.18f,.055f),wood);
            Box(new Vector3(0,.43f,.25f),new Vector3(.72f,.18f,.055f),dark);
            Box(new Vector3(-.39f,.43f,0),new Vector3(.055f,.18f,.45f),mid);
            Box(new Vector3(.39f,.43f,0),new Vector3(.055f,.18f,.45f),wood);
            // Layered plank top, edge band and shallow carved inlays.
            Box(new Vector3(0,.55f,0),new Vector3(1f,.075f,.68f),dark);
            Box(new Vector3(0,.59f,0),new Vector3(.96f,.075f,.64f),mid);
            Box(new Vector3(0,.63f,0),new Vector3(.88f,.018f,.56f),light);
            for(int z=-1;z<=1;z++)
            {
                float zz=z*.17f;
                Box(new Vector3(0,.642f,zz),new Vector3(.78f,.012f,.012f),wood);
                for(int side=-1;side<=1;side+=2)
                {
                    Ball(new Vector3(side*.43f,.646f,zz),new Vector3(.025f,.012f,.025f),dark);
                    Box(new Vector3(side*.34f,.646f,zz),new Vector3(.045f,.01f,.018f),light);
                }
            }
            // Corner rosettes and small turned leg collars supply the requested carved detail.
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
            {
                Ball(new Vector3(x*.39f,.47f,z*.25f),new Vector3(.055f,.05f,.055f),light);
                Box(new Vector3(x*.39f,.17f,z*.25f),new Vector3(.11f,.035f,.11f),mid);
                Box(new Vector3(x*.39f,.31f,z*.25f),new Vector3(.105f,.025f,.105f),mid);
            }
        }

        private void Bonsai()
        {
            const int pot = 0x7A3326, rim = 0xD18B48, soil = 0x39261D, bark = 0x60402A, leaf = 0x38672E, leafLight = 0x75A94B;
            // Rounded, tapered planter, thick lip, visible soil, and a curved trunk with layered foliage pads.
            Ball(new Vector3(0,.12f,0),new Vector3(.68f,.26f,.48f),pot);
            Ball(new Vector3(0,.24f,0),new Vector3(.72f,.12f,.51f),rim);
            Ball(new Vector3(0,.285f,0),new Vector3(.59f,.045f,.40f),soil);
            Rod(new Vector3(0,.29f,0),new Vector3(.02f,.56f,0),.09f,.065f,bark);
            Rod(new Vector3(.02f,.5f,0),new Vector3(-.19f,.69f,0),.065f,.045f,bark);
            Rod(new Vector3(.04f,.53f,0),new Vector3(.22f,.72f,.01f),.06f,.04f,bark);
            Rod(new Vector3(-.13f,.64f,0),new Vector3(-.25f,.76f,.02f),.04f,.024f,bark);
            Rod(new Vector3(.17f,.68f,.01f),new Vector3(.29f,.78f,-.02f),.038f,.022f,bark);
            Ball(new Vector3(-.25f,.78f,.02f),new Vector3(.36f,.22f,.29f),leaf);
            Ball(new Vector3(.05f,.83f,0),new Vector3(.38f,.25f,.31f),leafLight);
            Ball(new Vector3(.29f,.8f,-.02f),new Vector3(.3f,.21f,.27f),leaf);
            Ball(new Vector3(-.08f,.94f,0),new Vector3(.28f,.18f,.25f),leaf);
            // Individual leaf highlights keep the canopy readable as overlapping foliage, not a single blob.
            for(int i=0;i<5;i++)
            {
                float a=(i*1.2566f)-1.2f;
                Ball(new Vector3(Mathf.Cos(a)*.25f,.84f+Mathf.Sin(a)*.075f,-.17f),new Vector3(.14f,.065f,.055f),leafLight);
            }
        }

        private void PottedPlant()
        {
            const int ceramic = 0xB66B3F, lip = 0xE0A96A, soil = 0x3A291D, green = 0x39733A, greenLight = 0x83B84C;
            Ball(new Vector3(0,.12f,0),new Vector3(.46f,.24f,.4f),ceramic);
            Ball(new Vector3(0,.23f,0),new Vector3(.5f,.09f,.43f),lip);
            Ball(new Vector3(0,.27f,0),new Vector3(.38f,.035f,.32f),soil);
            Rod(new Vector3(0,.28f,0),new Vector3(0,.53f,0),.035f,.028f,green);
            // Eight separate leaves fan out from the crown at varied heights and angles.
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI*.25f;
                float x=Mathf.Cos(a), z=Mathf.Sin(a);
                var basePoint=new Vector3(x*.025f,.36f,z*.025f);
                var tip=new Vector3(x*(.26f+(i%2)*.045f),.48f+(i%3)*.055f,z*(.2f+(i%2)*.035f));
                Rod(basePoint,tip,.035f,.012f,green);
                Ball((basePoint+tip)*.5f,new Vector3(.13f,.045f,.075f),i%3==0?greenLight:green);
            }
            Ball(new Vector3(0,.57f,0),new Vector3(.11f,.12f,.11f),greenLight);
        }

        private void Lamp()
        {
            const int bronze = 0x66401F, gold = 0xD39A43, glow = 0xFFF0BC;
            int shade = active ? 0xFFF4AE : 0xCA884A;
            Ball(new Vector3(0,.06f,0),new Vector3(.42f,.12f,.34f),bronze);
            Ball(new Vector3(0,.13f,0),new Vector3(.34f,.075f,.27f),gold);
            Rod(new Vector3(0,.17f,0),new Vector3(0,.7f,0),.045f,.032f,bronze);
            Ball(new Vector3(0,.72f,0),new Vector3(.16f,.11f,.14f),gold);
            // Bell-shaped shade is layered as a flared canopy with a bright inset diffuser.
            Ball(new Vector3(0,.78f,0),new Vector3(.42f,.16f,.36f),shade);
            Ball(new Vector3(0,.7f,0),new Vector3(.29f,.065f,.25f),glow);
            Ball(new Vector3(0,.66f,0),new Vector3(.12f,.045f,.1f),0xFFF9DB);
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f;
                Rod(new Vector3(Mathf.Cos(a)*.12f,.68f,Mathf.Sin(a)*.1f),new Vector3(Mathf.Cos(a)*.34f,.77f,Mathf.Sin(a)*.29f),.018f,.012f,gold);
            }
        }

        private void RotaryPhone()
        {
            const int dark = 0x20252A, caseColor = 0x343B40, edge = 0x79828A, metal = 0xB9C2C7;
            // Weighted base, raised dial bezel, numbered holes and separate receiver/cradle.
            Box(new Vector3(0,.11f,0),new Vector3(.68f,.2f,.48f),dark);
            Box(new Vector3(0,.22f,0),new Vector3(.62f,.08f,.43f),caseColor);
            Ball(new Vector3(0,.28f,.055f),new Vector3(.34f,.07f,.34f),edge);
            Ball(new Vector3(0,.32f,.055f),new Vector3(.27f,.045f,.27f),metal);
            Ball(new Vector3(0,.35f,.055f),new Vector3(.2f,.025f,.2f),caseColor);
            for(int i=0;i<10;i++)
            {
                float a=i*Mathf.PI*.2f;
                Ball(new Vector3(Mathf.Cos(a)*.125f,.37f,.055f+Mathf.Sin(a)*.125f),new Vector3(.045f,.022f,.045f),0xDDE2E3);
                Ball(new Vector3(Mathf.Cos(a)*.125f,.385f,.055f+Mathf.Sin(a)*.125f),new Vector3(.018f,.009f,.018f),dark);
            }
            Rod(new Vector3(-.25f,.3f,-.12f),new Vector3(-.3f,.53f,-.2f),.028f,.025f,edge);
            Rod(new Vector3(.25f,.3f,-.12f),new Vector3(.3f,.53f,-.2f),.028f,.025f,edge);
            Rod(new Vector3(-.34f,.54f,-.22f),new Vector3(.34f,.54f,-.22f),.07f,.07f,dark);
            Ball(new Vector3(-.36f,.53f,-.22f),new Vector3(.14f,.11f,.12f),caseColor);
            Ball(new Vector3(.36f,.53f,-.22f),new Vector3(.14f,.11f,.12f),caseColor);
            // Coiled cord loops visibly from the receiver down to the side of the base.
            for(int i=0;i<5;i++)
            {
                float y=.47f-i*.055f;
                Rod(new Vector3(.24f,y,-.23f),new Vector3(.32f,y-.018f,-.18f),.009f,.009f,metal);
            }
        }

        private void Trophy()
        {
            const int shadow = 0x4A2C0C, gold = 0xC58B22, bright = 0xF5D45E, dark = 0x8A5A12;
            // Broad stepped foot, narrow stem, flared cup and curling handles.
            Box(new Vector3(0,.06f,0),new Vector3(.48f,.12f,.34f),shadow);
            Box(new Vector3(0,.14f,0),new Vector3(.42f,.08f,.3f),gold);
            Rod(new Vector3(0,.18f,0),new Vector3(0,.43f,0),.055f,.045f,dark);
            Ball(new Vector3(0,.22f,0),new Vector3(.23f,.07f,.18f),bright);
            Ball(new Vector3(0,.45f,0),new Vector3(.2f,.06f,.16f),bright);
            Ball(new Vector3(0,.61f,0),new Vector3(.4f,.38f,.31f),gold);
            Ball(new Vector3(0,.75f,0),new Vector3(.34f,.08f,.27f),bright);
            Ball(new Vector3(0,.49f,0),new Vector3(.31f,.08f,.25f),dark);
            for(int side=-1;side<=1;side+=2)
            {
                Rod(new Vector3(side*.14f,.68f,0),new Vector3(side*.34f,.58f,0),.045f,.035f,bright);
                Rod(new Vector3(side*.34f,.58f,0),new Vector3(side*.28f,.42f,0),.035f,.024f,gold);
                Ball(new Vector3(side*.28f,.4f,0),new Vector3(.08f,.08f,.08f),bright);
            }
            Box(new Vector3(0,.29f,-.005f),new Vector3(.22f,.055f,.21f),gold);
        }
    }
}
