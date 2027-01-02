using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int RainCost = 8, RainCooldown = 4, RainCount = 8;
        private readonly List<Vector2Int> _rainCandidates = new();
        private readonly HashSet<Vector2Int> _rainVisited = new();
        private readonly Dictionary<Vector2Int, SpriteRenderer> _rainMarks = new();
        private readonly Dictionary<Vector2Int, SpriteRenderer> _rainLava = new();
        private ActorRecord _rainCaster;
        private int _rainTurn = -RainCooldown, _rainLevel;
        private Sprite _rainSquare, _lavaSprite;

        private void ClearRainFire()
        {
            // ClearGenerated owns the tile objects. Only the two runtime sprites belong here.
            _rainMarks.Clear();
            _rainLava.Clear();
            _rainCandidates.Clear();
            _rainVisited.Clear();
            _rainCaster = null;
            _rainTurn = -RainCooldown;
            if (_rainSquare) Destroy(_rainSquare);
            if (_lavaSprite) Destroy(_lavaSprite);
        }

        private void CollectRainCells(Vector2Int origin)
        {
            _rainCandidates.Clear();
            _rainVisited.Clear();
            int index = ActorRoomAt(origin);
            if (index >= 0)
            {
                var room = _towerFloorLayout.Dungeon.Rooms[index];
                for (int y = room.Y; y < room.Y + room.Height; y++)
                for (int x = room.X; x < room.X + room.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (IsFloorAt(cell) && !_npcCells.Contains(cell)) _rainCandidates.Add(cell);
                }
                return;
            }
            // Only connected corridor cells, stopping at rooms and closed doors.
            _rainVisited.Add(origin);
            _rainCandidates.Add(origin);
            for (int i = 0; i < _rainCandidates.Count; i++)
            for (int d = 0; d < 4; d++)
            {
                var step = d switch { 0 => Vector2Int.left, 1 => Vector2Int.right,
                    2 => Vector2Int.up, _ => Vector2Int.down };
                var cell = _rainCandidates[i] + step;
                if (HasTowerPassage(_rainCandidates[i], step) && ActorRoomAt(cell) < 0 &&
                    _rainVisited.Add(cell)) _rainCandidates.Add(cell);
            }
        }

        private bool TryRainFire(CreatureState boss, Vector2Int koh)
        {
            var actor = boss.Actor;
            if (_completedTowerTurns - _rainTurn < RainCooldown || _rainMarks.Count != 0 ||
                !CanCastMagic(actor) || actor.MpRaw < RainCost * 256) return false;
            CollectRainCells(boss.Cell);
            if (!_rainCandidates.Remove(koh)) return false;
            var direction = HeadingStep(RoundedHeading(boss.Cell, koh).Heading);
            if (!QueueSpeciesAbility(actor, boss.View, direction, RainCost, 0x80C, true, null)) return false;
            _rainCaster = actor;
            _rainLevel = actor.Level;
            _rainTurn = _completedTowerTurns;
            _rainMarks.Add(koh, RainMarker(koh));
            // Partial Fisher-Yates without replacement. Small rooms use every legal tile.
            int n = _rainCandidates.Count;
            while (_rainMarks.Count < RainCount && n > 0)
            {
                int pick = RollActorRange(n);
                var cell = _rainCandidates[pick];
                _rainCandidates[pick] = _rainCandidates[--n];
                _rainMarks.Add(cell, RainMarker(cell));
            }
            AddSpeciesMessage(T("Ifrit cast Rain Fire! Leave the red tiles!",
                "Ifrit lançou Chuva de Fogo! Saia das casas vermelhas!"));
            return true;
        }

        private static Sprite RainTileSprite(Texture2D texture) =>
            Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                Vector2.one * .5f, texture.width, 0, SpriteMeshType.FullRect);

        private SpriteRenderer RainMarker(Vector2Int cell)
        {
            if (!_rainSquare)
            {
                var warning = AssetMode.Load<Texture2D>("Tower/Retail/Obstacles/RainFireMarker");
                _rainSquare = RainTileSprite(warning ? warning : Texture2D.whiteTexture);
            }
            var go = new GameObject("Rain Fire");
            _generated.Add(go);
            go.transform.SetPositionAndRotation(new Vector3(cell.x, TowerGroundY(cell) + .045f, cell.y),
                Quaternion.Euler(90, 0, 0));
            go.transform.localScale = Vector3.one * .94f;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = _rainSquare;
            renderer.color = _rainSquare.texture == Texture2D.whiteTexture
                ? new Color(1f, .015f, .02f, .78f)
                : new Color(1f, .58f, .52f, .92f);
            renderer.sortingOrder = 1;
            SpellGlow.Attach(go, new Color(1f, .16f, .08f), .22f, 1.8f, .15f, .2f);
            return renderer;
        }

        private bool RainFireDue => _rainCaster != null && _rainMarks.Count > 0 && _completedTowerTurns > _rainTurn;

        private void QueueRainFireCues()
        {
            if (!RainFireDue) return;
            int index = 0;
            foreach (var cell in _rainMarks.Keys)
            {
                var landing = new Vector3(cell.x, TowerGroundY(cell) + .12f, cell.y);
                _spellCues.Add(new SpellCue
                {
                    From = landing + Vector3.up * 3.2f,
                    To = landing,
                    Family = SpellFamily(BallSpellIds[4]),
                    Element = Element.Fire,
                    Color = new Color(1f, .36f, .045f),
                    Impact = "FX_Fire",
                    Sound = 10, // LaRise: the power Rain Fire borrows
                    FallingDrop = true,
                    Delay = index++ * .025f,
                    Travel = .48f
                });
            }
        }

        private void ResolveRainFire()
        {
            if (_rainCaster == null) return;
            bool impact = RainFireDue;
            RainHit(_playerActor, _playerCell, impact);
            if (_familiar) RainHit(_familiarActor, _familiarCell, impact);
            if (_blueCollarAlly?.View) RainHit(_blueCollarAlly.Actor, _blueCollarAlly.Cell, impact);
            foreach (var ally in _thrownEggs)
                if (ally.View && ally.Turns > 0) RainHit(ally.Actor, ally.Cell, impact);
            for (int i = _creatures.Count - 1; i >= 0; i--)
                RainHit(_creatures[i].Actor, _creatures[i].Cell, impact);
            if (!impact) return;

            if (!_lavaSprite)
            {
                var lava = AssetMode.Load<Texture2D>("Tower/Retail/Obstacles/RainFireLavaTile") ??
                    AssetMode.Load<Texture2D>("Tower/Retail/Obstacles/VolcanoLavaTile");
                _lavaSprite = RainTileSprite(lava ? lava : Texture2D.whiteTexture);
            }
            foreach (var pair in _rainMarks)
            {
                var cell = pair.Key;
                // Keep the strike damage, but never cover a lift with persistent lava.
                if (IsProtectedLiftCell(cell))
                {
                    RemoveGenerated(pair.Value.gameObject);
                    continue;
                }
                if (_rainLava.ContainsKey(cell)) { RemoveGenerated(pair.Value.gameObject); continue; }
                var tile = pair.Value;
                tile.transform.localScale = Vector3.one;
                tile.transform.position = new Vector3(cell.x, TowerGroundY(cell) + .018f, cell.y);
                tile.sortingOrder = 0;
                tile.color = Color.white;
                tile.sprite = _lavaSprite;
                SpellGlow.Attach(tile.gameObject, new Color(1f, .42f, .08f), .48f, 2.6f, .2f, .1f);
                _rainLava.Add(cell, tile);
            }
            _rainMarks.Clear();
        }

        private void RainHit(ActorRecord victim, Vector2Int cell, bool impact)
        {
            if (victim == null || victim.Hp == 0 || victim.Species == RockSpecies) return;
            if (_rainLava.ContainsKey(cell) && victim != _rainCaster)
                QueueFireHazardDamage(_rainCaster, victim, SecondTowerFloorNumber / 2);
            if (impact && _rainMarks.ContainsKey(cell))
            {
                // Pillar Ball (inventory_text, kind 4 id 4) uses Rise at the boss's cast level.
                int damage = SpellOrImpactDamage(victim, DirectSpellPower(BallSpellIds[4]),
                    _rainLevel, Element.Fire, _rainCaster);
                QueueFireHazardDamage(_rainCaster, victim, damage);
            }
        }
    }
}
