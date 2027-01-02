using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Vector2Int _soulStrikeFacing;
        private int _soulStrikeTurn;
        private GameObject _soulCharge;
        private RetailTownResidentSpriteView _soulChargeResident;
        private readonly List<SpriteRenderer> _soulStrikeMarks = new();
        private Sprite _soulStrikeSquare;

        private bool TryChargeSoulStrike(CreatureState guy)
        {
            // Leave the seventh turn free for Guy's retreat.
            if (_guyTurns >= GuyRetreatEvery - 1 || !CanCastMagic(guy.Actor)) return false;
            foreach (var foe in FoesAround(guy.Actor, guy.Cell, 1))
            {
                if (!CanStrike(guy.Cell, foe.Cell)) continue;
                if (RollActorRange(GuySpellOdds) != 0) return false;
                _soulStrikeFacing = foe.Cell - guy.Cell;
                _soulStrikeTurn = _completedTowerTurns;
                SpawnSoulStrikeMarkers(guy.Cell, _soulStrikeFacing);
                PresentBossSkillWindup(guy.Actor, guy.View, new Color(0.32f, 0.84f, 1f));
                AddSpeciesMessage(T("Guy is charging SoulStrike!", "Guy está carregando SoulStrike!"));
                if (AssetMode.IsReimagined && guy.View &&
                    PresentGuySwordPose(guy.View, _soulStrikeFacing, casting: false, fixedColumn: 0, hold: true))
                {
                    _soulChargeResident = guy.View.GetComponent<RetailTownResidentSpriteView>();
                    PlayRetailSound(RetailSfx.Spell, at: guy.View.transform.position);
                }
                else
                {
                    QueueMonsterSpriteAction(guy.View, _soulStrikeFacing, casting: true);
                }
                if (guy.View && isActiveAndEnabled)
                    StartCoroutine(GatherSoulEnergy(guy.View.transform));
                return true;
            }
            return false;
        }

        private void ReleaseSoulStrike(CreatureState guy)
        {
            var facing = _soulStrikeFacing;
            if (AssetMode.IsReimagined) PresentSoulStrikeRelease(guy.Cell, facing);
            ClearSoulStrike();
            QueueMonsterSpriteAction(guy.View, facing);
            AddSpeciesMessage(T("Guy unleashed SoulStrike!", "Guy desferiu SoulStrike!"));
            // Of the eight neighbours only the front three have positive projection.
            foreach (var foe in FoesAround(guy.Actor, guy.Cell, 1))
            {
                var step = foe.Cell - guy.Cell;
                if (step.x * facing.x + step.y * facing.y <= 0 || !CanStrike(guy.Cell, foe.Cell)) continue;
                var target = foe.Actor;
                int damage = 2 * WithItemCombatEffects(guy.Actor, guy.Actor.CurrentAttack, target, guy.Cell, foe.Cell);
                if (target == _playerActor) _pendingPlayerDamage += damage;
                else if (target == _familiarActor) _pendingFamiliarDamage += damage;
                else if (target == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += damage;
                else if (ThrownEggOf(target) is { } egg)
                {
                    target.Hp = StatByte(target.Hp - damage);
                    if (target.Hp == 0) egg.Turns = 0;
                }
                RecordTowerHit(guy.Actor, target, damage, needsActiveFamiliar: target == _familiarActor);
                QueueKrakenShock(guy.Actor, target, damage);
                QueueViperAttackDown(guy.Actor, target, damage);
            }
        }

        private void PresentSoulStrikeRelease(Vector2Int origin, Vector2Int facing)
        {
            var cyan = new Color(0.32f, 0.84f, 1f);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                if (dx * facing.x + dy * facing.y <= 0) continue;
                var cell = origin + new Vector2Int(dx, dy);
                if (!InsideMap(cell) || !IsFloorAt(cell) || !CanStrike(origin, cell)) continue;
                SpellImpactVfx(CellPosition(cell) + Vector3.up * 0.45f, 2, AzureDreams.Core.Element.Water, cyan, mix: true, sword: true);
            }
            var frontCell = origin + facing;
            if (isActiveAndEnabled && InsideMap(frontCell))
                StartCoroutine(SpellLightFlash(CellPosition(frontCell) + Vector3.up * 0.55f, cyan, 2.4f));
            ShakeCamera(0.11f, 0.24f);
        }

        private void SpawnSoulStrikeMarkers(Vector2Int origin, Vector2Int facing)
        {
            ClearSoulStrikeMarkers();
            if (!_soulStrikeSquare)
            {
                var warning = AssetMode.Load<Texture2D>("Tower/Retail/Obstacles/RainFireMarker");
                _soulStrikeSquare = RainTileSprite(warning ? warning : Texture2D.whiteTexture);
            }
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                if (dx * facing.x + dy * facing.y <= 0) continue;
                var cell = origin + new Vector2Int(dx, dy);
                if (!InsideMap(cell) || !IsFloorAt(cell) || !CanStrike(origin, cell)) continue;
                var go = new GameObject("SoulStrike Area");
                _generated.Add(go);
                go.transform.SetPositionAndRotation(new Vector3(cell.x, TowerGroundY(cell) + .048f, cell.y),
                    Quaternion.Euler(90, 0, 0));
                go.transform.localScale = Vector3.one * .94f;
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = _soulStrikeSquare;
                renderer.color = _soulStrikeSquare.texture == Texture2D.whiteTexture
                    ? new Color(.22f, .76f, 1f, .72f)
                    : new Color(.32f, .82f, 1f, .88f);
                renderer.sortingOrder = 1;
                _soulStrikeMarks.Add(renderer);
            }
        }

        private void ClearSoulStrikeMarkers()
        {
            for (int i = 0; i < _soulStrikeMarks.Count; i++)
                if (_soulStrikeMarks[i]) DestroyGenerated(_soulStrikeMarks[i].gameObject);
            _soulStrikeMarks.Clear();
        }

        private void ClearSoulStrike()
        {
            _soulStrikeFacing = Vector2Int.zero;
            ClearSoulStrikeMarkers();
            if (_soulChargeResident)
            {
                _guyActionToken++;
                _soulChargeResident.ResumeLocomotion();
                _soulChargeResident = null;
            }
            if (_soulCharge) Destroy(_soulCharge);
            _soulCharge = null;
        }

        private IEnumerator GatherSoulEnergy(Transform guy)
        {
            var glow = EntranceGlowSprite();
            if (!glow) yield break;
            var root = _soulCharge = new GameObject("SoulStrike");
            root.transform.SetParent(guy, true);
            SpellGlow.Attach(root, new Color(.36f, .78f, 1f), .9f, 3.8f, 0f, .15f);
            var lights = new SpriteRenderer[ParticlesEnabled ? 17 : 5];
            for (int i = 0; i < lights.Length; i++)
            {
                var light = new GameObject("Soul spark").AddComponent<SpriteRenderer>();
                light.transform.SetParent(root.transform, false);
                light.sprite = glow;
                light.sortingOrder = 40;
                lights[i] = light;
            }
            var size = 1f / glow.bounds.size.x;
            for (float t = 0; root && root == _soulCharge && guy; t += Time.deltaTime)
            {
                if (_gameCamera) root.transform.rotation = _gameCamera.transform.rotation;
                root.transform.position = guy.position + Vector3.up * .8f - root.transform.forward * .22f;
                lights[0].transform.localScale = Vector3.one * (size * (.66f + .13f * Mathf.Sin(t * 10f)));
                lights[0].color = new Color(.36f, .78f, 1f, .7f);
                float markPulse = .64f + .26f * Mathf.Sin(t * 7f);
                for (int m = 0; m < _soulStrikeMarks.Count; m++)
                {
                    var mark = _soulStrikeMarks[m];
                    if (!mark) continue;
                    var mc = mark.color;
                    mc.a = markPulse;
                    mark.color = mc;
                }
                for (int i = 1; i < lights.Length; i++)
                {
                    float u = Mathf.Repeat(t * 1.6f + i * .381966f, 1f);
                    float angle = i * 2.4f + t * .8f + u * .65f;
                    float radius = (1f - u) * 1.45f;
                    var spark = lights[i];
                    spark.transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * .75f, 0) * radius;
                    spark.transform.localRotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.forward);
                    spark.transform.localScale = new Vector3(.42f, .105f, 1f) * size;
                    spark.color = new Color(.45f + .55f * u, .85f, 1f, Mathf.Sin(Mathf.PI * u));
                }
                yield return null;
            }
        }
    }
}
