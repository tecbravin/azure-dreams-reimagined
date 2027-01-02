using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class HomeModel
    {
        private void Rug(int type, Bounds b)
        {
            float x = Mathf.Max(0.3f, b.extents.x);
            float z = Mathf.Max(0.25f, b.extents.z);
            float y = b.center.y + .024f;
            float edge = Mathf.Clamp(Mathf.Min(x, z) * 0.075f, 0.025f, 0.065f);
            int under = type == 7 ? 0x30241F : 0x493020;
            int trim = type == 8 ? 0xC39349 : type == 7 ? 0x8B5937 : 0x70432A;
            int inset = type == 8 ? 0xE2C77F : 0xB17A43;

            // Narrow raised edging follows the original rug footprint and leaves its artwork exposed.
            Box(new Vector3(b.center.x, y - 0.012f, b.center.z),
                new Vector3(x * 2f, 0.018f, z * 2f), under);
            Box(new Vector3(b.center.x, y, b.min.z + edge * .5f),
                new Vector3(x * 2f, .022f, edge), trim);
            Box(new Vector3(b.center.x, y, b.max.z - edge * .5f),
                new Vector3(x * 2f, .022f, edge), trim);
            Box(new Vector3(b.min.x + edge * .5f, y, b.center.z),
                new Vector3(edge, .022f, z * 2f), trim);
            Box(new Vector3(b.max.x - edge * .5f, y, b.center.z),
                new Vector3(edge, .022f, z * 2f), trim);

            if (type == 6)
            {
                // Small end tassels, spaced along both short ends.
                int count = Mathf.Clamp(Mathf.RoundToInt(x * 5f), 4, 12);
                for (int i = 0; i < count; i++)
                {
                    float px = Mathf.Lerp(b.min.x + edge, b.max.x - edge, (i + .5f) / count);
                    Rod(new Vector3(px, y - .005f, b.min.z + .01f),
                        new Vector3(px, y - .018f, b.min.z - .055f), .012f, .009f, inset);
                    Rod(new Vector3(px, y - .005f, b.max.z - .01f),
                        new Vector3(px, y - .018f, b.max.z + .055f), .012f, .009f, inset);
                }
            }
            else if (type == 7)
            {
                // Plush piping and rounded pile tufts are only on the boundary.
                int count = Mathf.Clamp(Mathf.RoundToInt(x * 7f), 5, 14);
                for (int i = 0; i < count; i++)
                {
                    float px = Mathf.Lerp(b.min.x + edge, b.max.x - edge, (i + .5f) / count);
                    Ball(new Vector3(px, y + .008f, b.min.z + edge),
                        new Vector3(.055f, .032f, .045f), inset);
                    Ball(new Vector3(px, y + .008f, b.max.z - edge),
                        new Vector3(.055f, .032f, .045f), inset);
                }
            }
            else
            {
                // Repeated shallow stitch bars form a restrained geometric embroidery.
                int count = Mathf.Clamp(Mathf.RoundToInt(x * 8f), 6, 18);
                for (int i = 0; i < count; i++)
                {
                    float px = Mathf.Lerp(b.min.x + edge * 1.8f, b.max.x - edge * 1.8f, (i + .5f) / count);
                    Box(new Vector3(px, y + .013f, b.min.z + edge * 1.45f),
                        new Vector3(.032f, .009f, .025f), inset);
                    Box(new Vector3(px, y + .013f, b.max.z - edge * 1.45f),
                        new Vector3(.032f, .009f, .025f), inset);
                }
                for (int i = 0; i < 3; i++)
                {
                    float pz = Mathf.Lerp(b.min.z + edge * 2.1f, b.max.z - edge * 2.1f, (i + 1f) / 4f);
                    Box(new Vector3(b.min.x + edge * 1.45f, y + .013f, pz),
                        new Vector3(.025f, .009f, .032f), inset);
                    Box(new Vector3(b.max.x - edge * 1.45f, y + .013f, pz),
                        new Vector3(.025f, .009f, .032f), inset);
                }
            }
        }
    }
}
