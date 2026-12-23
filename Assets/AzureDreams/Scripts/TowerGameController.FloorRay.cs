using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Fire, Water and Wind Ray (owner's items, 2026-12-23; not in the original, whose floors have no element): used once, every
    /// ordinary monster of the floor, and those that still appear on it, takes that genus. Familiars, bosses and story monsters do not.
    /// </summary>
    public sealed partial class TowerGameController
    {
        internal const byte FireRaySubtype = 17, WaterRaySubtype = 18, WindRaySubtype = 19; // category 12

        private int _floorGenus, _floorGenusFloor; // Element.Fire/Water/Wind, valid on that floor only

        internal static bool IsRay(DungeonItemEntry item) =>
            item != null && item.Kind == CollarKind && item.Subtype is >= FireRaySubtype and <= WindRaySubtype;

        private static int RayElement(int subtype) => subtype switch
        {
            FireRaySubtype => Element.Fire, WaterRaySubtype => Element.Water, _ => Element.Wind
        };

        private int FloorGenus => _area == Area.Tower && _floorGenusFloor == _floor ? _floorGenus : 0;

        private bool TakesFloorGenus(in CreatureState creature) => creature.Actor != null && creature.Health > 0 &&
            !creature.Boss && !creature.GoldenPicket && !creature.CarriesWaterMedal &&
            (creature.Actor.Species is > 0 and <= (byte)MonsterSpecies.FROG || IsGuestMonster(creature.Actor.Species));

        private void ApplyRay(int subtype)
        {
            int element = RayElement(subtype);
            _floorGenus = element;
            _floorGenusFloor = _floor;
            foreach (var creature in _creatures)
                if (TakesFloorGenus(creature)) ChangeSeedGenus(creature.Actor, element);
            PlayRetailSound(RetailSfx.Spell);
            StartViewTint(new Vector3(element == Element.Fire ? 1.5f : .35f, element == Element.Wind ? 1.5f : .35f,
                element == Element.Water ? 1.6f : .35f), false);
            _message = element switch
            {
                Element.Fire => T("The monsters of this floor are now of Fire!", "Os monstros deste andar agora são do Fogo!"),
                Element.Water => T("The monsters of this floor are now of Water!", "Os monstros deste andar agora são da Água!"),
                _ => T("The monsters of this floor are now of Wind!", "Os monstros deste andar agora são do Vento!")
            };
        }
    }
}
