using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class HomeModel
    {
        private void Head(int type)
        {
            if (type == 9) TigerHead();
            else if (type == 10) DeerHead();
        }

        private void TigerHead()
        {
            const int fur = 0xA85B24, furLight = 0xD58A3E, cream = 0xE9D2A4;
            const int dark = 0x3A211B, mouth = 0x8F3028, goldEye = 0xE8A844;
            // Tiger pelt lies across the rug with its face at the back edge facing Koh (+Z).
            Ball(new Vector3(0,.105f,-.12f),new Vector3(1.18f,.20f,1.28f),fur);
            Ball(new Vector3(0,.19f,.28f),new Vector3(.76f,.34f,.46f),furLight);
            // Rounded ears and cheek ruffs form a readable big-cat silhouette.
            Ball(new Vector3(-.39f,.25f,.48f),new Vector3(.25f,.22f,.19f),fur);
            Ball(new Vector3(.39f,.25f,.48f),new Vector3(.25f,.22f,.19f),fur);
            Ball(new Vector3(-.39f,.27f,.55f),new Vector3(.12f,.11f,.045f),cream);
            Ball(new Vector3(.39f,.27f,.55f),new Vector3(.12f,.11f,.045f),cream);
            Ball(new Vector3(-.31f,.17f,.42f),new Vector3(.32f,.28f,.25f),furLight);
            Ball(new Vector3(.31f,.17f,.42f),new Vector3(.32f,.28f,.25f),furLight);
            // Brow, eyes, nose, open jaw and paired ivory canines.
            Ball(new Vector3(0,.245f,.50f),new Vector3(.48f,.30f,.22f),fur);
            Ball(new Vector3(-.14f,.255f,.604f),new Vector3(.115f,.09f,.035f),dark);
            Ball(new Vector3(.14f,.255f,.604f),new Vector3(.115f,.09f,.035f),dark);
            Ball(new Vector3(-.14f,.26f,.625f),new Vector3(.058f,.054f,.021f),goldEye);
            Ball(new Vector3(.14f,.26f,.625f),new Vector3(.058f,.054f,.021f),goldEye);
            Ball(new Vector3(0,.08f,.59f),new Vector3(.30f,.20f,.14f),dark);
            Ball(new Vector3(0,.17f,.655f),new Vector3(.13f,.09f,.045f),0xB87856);
            Ball(new Vector3(0,.045f,.665f),new Vector3(.22f,.12f,.06f),mouth);
            Rod(new Vector3(-.075f,.105f,.68f),new Vector3(-.045f,.015f,.68f),.043f,.004f,cream);
            Rod(new Vector3(.075f,.105f,.68f),new Vector3(.045f,.015f,.68f),.043f,.004f,cream);
            // Short dark stripes are raised, separated marks across forehead and cheeks.
            foreach(float x in new[]{-.27f,0f,.27f})
                Rod(new Vector3(x,.37f,.54f),new Vector3(x*.88f,.30f,.62f),.025f,.018f,dark);
            foreach(float sign in new[]{-1f,1f})
            {
                Rod(new Vector3(sign*.29f,.19f,.57f),new Vector3(sign*.22f,.13f,.64f),.018f,.012f,dark);
                Rod(new Vector3(sign*.43f,.18f,.48f),new Vector3(sign*.35f,.10f,.58f),.016f,.012f,dark);
            }
        }

        private void DeerHead()
        {
            const int fur=0x9A6238, light=0xC38A50, cream=0xE6C996, dark=0x33211B, horn=0xB88A50;
            // A wall-mounted trophy with a compact neck, face, ears and branching antlers.
            Ball(new Vector3(0,.20f,.10f),new Vector3(.36f,.43f,.19f),fur);
            Ball(new Vector3(0,.51f,.015f),new Vector3(.34f,.43f,.32f),light);
            Ball(new Vector3(-.20f,.53f,-.005f),new Vector3(.20f,.13f,.12f),fur);
            Ball(new Vector3(.20f,.53f,-.005f),new Vector3(.20f,.13f,.12f),fur);
            Ball(new Vector3(-.23f,.56f,-.07f),new Vector3(.13f,.055f,.045f),cream);
            Ball(new Vector3(.23f,.56f,-.07f),new Vector3(.13f,.055f,.045f),cream);
            Ball(new Vector3(-.085f,.53f,-.151f),new Vector3(.060f,.065f,.035f),dark);
            Ball(new Vector3(.085f,.53f,-.151f),new Vector3(.060f,.065f,.035f),dark);
            Ball(new Vector3(-.085f,.54f,-.174f),new Vector3(.027f,.030f,.018f),0xEAD9B7);
            Ball(new Vector3(.085f,.54f,-.174f),new Vector3(.027f,.030f,.018f),0xEAD9B7);
            Ball(new Vector3(0,.36f,-.16f),new Vector3(.17f,.25f,.14f),fur);
            Ball(new Vector3(0,.28f,-.235f),new Vector3(.12f,.07f,.045f),dark);
            Ball(new Vector3(0,.30f,-.264f),new Vector3(.075f,.047f,.027f),0xD2B58C);
            // Antlers rise outward from each temple with unmistakable forked branches.
            foreach(float s in new[]{-1f,1f})
            {
                var root=new Vector3(s*.115f,.68f,.005f);
                var fork=new Vector3(s*.19f,.84f,.015f);
                var crown=new Vector3(s*.24f,.99f,.02f);
                Rod(root,fork,.038f,.032f,horn);
                Rod(fork,crown,.032f,.015f,horn);
                Rod(fork,new Vector3(s*.34f,.91f,.02f),.026f,.014f,horn);
                Rod(new Vector3(s*.34f,.91f,.02f),new Vector3(s*.37f,1.01f,.025f),.016f,.008f,horn);
                Rod(new Vector3(s*.205f,.88f,.01f),new Vector3(s*.115f,.97f,.02f),.024f,.010f,horn);
            }
            // Backing plaque hides the cut base against the wall.
            Box(new Vector3(0,.38f,.205f),new Vector3(.25f,.54f,.035f),0x583522);
        }
    }
}
