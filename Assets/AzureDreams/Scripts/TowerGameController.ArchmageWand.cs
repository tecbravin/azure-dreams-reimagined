using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Remake item requested by the owner;10 is already Fire Staff.
        internal const byte ArchmageWandSubtype = 11;
        private static readonly int[] ArchmageSpells = {7, 1, 17, 45}; // Brid, Breath, DeWall, LoGrave
        private Sprite _archmageWandIcon;
        private bool _archmageWandIconMissing; // it has no art of its own today: do not look for it at every draw

        private static bool IsArchmageWand(DungeonItemEntry item) =>
            item?.Kind == ItemSystem.Kind.Wand && item.Subtype == ArchmageWandSubtype;

        private Sprite ArchmageWandIcon()
        {
            if (_archmageWandIcon) return _archmageWandIcon;
            if (_archmageWandIconMissing) return null;
            var texture = AssetMode.Load<Texture2D>("Tower/ArchmageWandIcon");
            if (!texture) { _archmageWandIconMissing = true; return null; }
            return _archmageWandIcon = Sprite.Create(texture, new Rect(0,0,texture.width,texture.height),
                Vector2.one * .5f, texture.width, 0, SpriteMeshType.FullRect);
        }

        private void TryQueueArchmageSpell(Vector2Int direction)
        {
            if (!IsArchmageWand(CombatGear(_playerActor, false)) || !CanCastMagic(_playerActor) ||
                _playerActor.Hp == 0 || IsSubmerged(_playerActor) || _towerRun?.Rng == null ||
                !RollCombatItemEffect(10)) return;
            QueueArchmageSpell(ArchmageSpells[RollSpawnRange(ArchmageSpells.Length)], direction);
        }

        private void QueueArchmageSpell(int spell, Vector2Int direction)
        {
            var origin = _playerCell;
            var end = origin;
            ActorRecord target = null;
            bool self = SpellFamily(spell) == 5;
            int element = 1 << ((spell - 1) % 3);
            if (self) target = _playerActor;
            else
                for (int step = 1; step <= 8; step++)
                {
                    var next = origin + direction * step;
                    if (!InsideMap(next) || !FamiliarHasSight(end, next)) break;
                    end = next;
                    int enemy = CreatureAt(end);
                    if (enemy >= 0 && !IsSubmerged(_creatures[enemy].Actor))
                    { target = _creatures[enemy].Actor; break; }
                    if (_familiar && end == _familiarCell && !IsSubmerged(_familiarActor))
                    { target = _familiarActor; break; }
                    if (_blueCollarAlly?.Cell == end && !IsSubmerged(_blueCollarAlly.Actor))
                    { target = _blueCollarAlly.Actor; break; }
                    if (BellCellOccupied(end)) break;
                }
            int level = ClampActorLevel(_playerActor.Level);
            QueueSpellCue(spell, element, origin, end);
            _spellImpactAction += () =>
            {
                if (target != null && target.Hp == 0) return;
                ResolveCrystalBall(spell, element, _playerActor, target, origin, end, direction, origin, level);
            };
            AddSpeciesMessage(T($"The Archmage Wand casts {CommandSpellName(spell)} (Lv. {level})!",
                $"A Varinha do Arquimago lança {CommandSpellName(spell)} (Nív. {level})!"));
        }
    }
}
