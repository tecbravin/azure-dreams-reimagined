using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Track individuals, including two familiars with the same name and species.
        // Resolve roster positions only at the save boundary.
        private const string EntryRedKey = "tower.entry.red";
        private const string EntryBlueKey = "tower.entry.blue";
        private ActorRecord _entryRed, _entryBlue;
        private bool _entryChosen;

        private int EntrySlot(ActorRecord actor)
        {
            if (actor == null) return 0;
            if (_familiarDefinition && actor == _familiarActor) return 1;
            for (int i = 0; i < _bagFamiliars.Count; i++)
                if (_bagFamiliars[i].Actor == actor) return i + 2;
            return 0;
        }

        private ActorRecord EntryActor(int slot) => slot == 1 && _familiarDefinition ? _familiarActor :
            slot >= 2 && slot - 2 < _bagFamiliars.Count ? _bagFamiliars[slot - 2].Actor : null;

        private void ReadEntryCollars()
        {
            _entryChosen = TownSaveVariables.HasValue(EntryRedKey);
            _entryRed = EntryActor(TownSaveVariables.GetInt(EntryRedKey));
            _entryBlue = EntryActor(TownSaveVariables.GetInt(EntryBlueKey));
        }

        private void SaveEntryCollars()
        {
            if (!_entryChosen) return;
            TownSaveVariables.SetInt(EntryRedKey, EntrySlot(_entryRed));
            TownSaveVariables.SetInt(EntryBlueKey, EntrySlot(_entryBlue));
        }

        private void EntryPair(out ActorRecord red, out ActorRecord blue)
        {
            if (_entryChosen)
            {
                red = EntrySlot(_entryRed) > 0 ? _entryRed : null;
                blue = HasBlueCollar && EntrySlot(_entryBlue) > 0 && _entryBlue != red ? _entryBlue : null;
                return;
            }

            // Preserve the original Kewne preference until the player picks a collar.
            red = _familiarDefinition ? _familiarActor : null;
            if (red == null || !IsKewneRecord(_familiarDefinition, red))
                foreach (var reserve in _bagFamiliars)
                    if (!reserve.Temporary && !reserve.Defeated && reserve.Actor.Hp > 0 &&
                        IsKewneRecord(reserve.Definition, reserve.Actor))
                    {
                        red = reserve.Actor;
                        break;
                    }
            blue = null;
            if (!HasBlueCollar) return;
            foreach (var reserve in _bagFamiliars)
                if (reserve.Actor != red) { blue = reserve.Actor; return; }
            if (red != _familiarActor && _familiarDefinition) blue = _familiarActor;
        }

        private int TownCollarIcon(BagFamiliar reserve)
        {
            EntryPair(out var red, out var blue);
            var actor = reserve?.Actor ?? _familiarActor;
            return actor == red ? RedCollarIconSlot : actor == blue ? BlueCollarIconSlot : 0;
        }

        private void ToggleEntryCollar(ActorRecord actor, bool blue)
        {
            if (_area != Area.Town || EntrySlot(actor) == 0 || (blue && !HasBlueCollar)) return;
            EntryPair(out var redActor, out var blueActor);
            var current = blue ? blueActor : redActor;
            var other = blue ? redActor : blueActor;
            if (actor == other) other = current;
            current = actor == current ? null : actor;
            _entryRed = blue ? other : current;
            _entryBlue = blue ? current : other;
            _entryChosen = true;
        }

        private void PrepareEntryCollars()
        {
            EntryPair(out var red, out var blue);
            if (red != null && red != _familiarActor)
                ActivateBagFamiliar(_bagFamiliars.Find(f => f.Actor == red));
            else if (blue != null && blue == _familiarActor)
            {
                // The blue slot uses a reserve even if Koh takes only one familiar.
                _bagFamiliars.Add(new BagFamiliar { Definition = _familiarDefinition, Actor = blue,
                    Species = _hatchedSpecies, Nickname = TownSaveVariables.GetString(FamiliarNicknameKey) });
                _familiarDefinition = null;
                _familiarActor = new ActorRecord();
                _hatchedSpecies = _familiarHealth = 0;
                TownSaveVariables.SetString(FamiliarNicknameKey, "");
            }
            _blueCollarFamiliar = blue == null ? null : _bagFamiliars.Find(f => f.Actor == blue);
            _familiarInBag = _familiarDefinition && red == null;
        }
    }
}
