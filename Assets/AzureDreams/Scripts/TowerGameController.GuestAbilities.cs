using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Skills of the guests from Tao's Adventure (DS): Curl Up, Death Vacuum, Capture, Boing-Boing Dance, Bloodsucking,
    // Super-Sticky Goo, Self-Destruct and Gold Storm, plus Poke-Poke Attack, Hack 'n' Slash and Tail Whip for three bosses of the second tower. The DS text has their
    // names and the monsters' descriptions; numbers and exact effects are the remake's.
    public sealed partial class TowerGameController
    {
        private const int GuestSkillOdds = 3; // a wild one uses it one turn in three when it can; the MP limits it
        private readonly List<SpeciesTarget> _guestFoes = new(8);

        /// <summary>Living opponents of the unit within the range that it can see. The list is reused.</summary>
        private List<SpeciesTarget> FoesAround(ActorRecord self, Vector2Int from, int range)
        {
            _guestFoes.Clear();
            void Add(ActorRecord actor, Vector2Int cell)
            {
                if (actor != null && actor.Hp > 0 && actor != self && !IsSubmerged(actor) && !IsObstacle(actor) &&
                    TileDistance(from, cell) <= range && !IsSacredTile(cell) && FamiliarHasSight(from, cell))
                    _guestFoes.Add(new SpeciesTarget(actor, cell));
            }
            if (CreatureIndexOf(self) >= 0)
            {
                Add(_playerActor, _playerCell);
                if (_familiar) Add(_familiarActor, _familiarCell);
                if (_blueCollarAlly?.View) Add(_blueCollarAlly.Actor, _blueCollarAlly.Cell);
                foreach (var ally in _thrownEggs)
                    if (ally.View && ally.Turns > 0) Add(ally.Actor, ally.Cell);
            }
            else
                foreach (var creature in _creatures)
                    if (creature.Health > 0) Add(creature.Actor, creature.Cell);
            return _guestFoes;
        }

        private bool IsObstacle(ActorRecord actor) => IsVine(actor) || (MonsterSpecies)actor.Species is
            MonsterSpecies.WALL_OF_FIRE or MonsterSpecies.WALL_OF_ICE or MonsterSpecies.WALL_OF_STORM or MonsterSpecies.ROCK;

        private bool CanReachWithSkill(SpeciesTarget target) =>
            target.Actor != null && target.Actor.Hp > 0 && !IsSubmerged(target.Actor) && !IsObstacle(target.Actor);

        /// <summary>Enemy of the familiar on the next tile, for the skills used by touch.</summary>
        private SpeciesTarget TouchedEnemy(ActorRecord familiar, Vector2Int from, Vector2Int direction)
        {
            var front = from + direction;
            return TryActorAt(front, familiar, out var enemy) && CreatureIndexOf(enemy) >= 0 && CanStrike(from, front) &&
                CanReachWithSkill(new SpeciesTarget(enemy, front)) ? new SpeciesTarget(enemy, front) : default;
        }

        /// <summary>First enemy of the familiar in the line.</summary>
        private SpeciesTarget EnemyInLine(ActorRecord familiar, Vector2Int from, Vector2Int direction, int range)
        {
            var seen = FirstActorAlong(familiar, from, direction, range);
            return seen.Actor != null && CreatureIndexOf(seen.Actor) >= 0 && CanReachWithSkill(seen) ? seen : default;
        }

        private bool TryWildTouch(CreatureState creature, ActorRecord target, Vector2Int targetCell) =>
            target != null && !IsSacredTile(targetCell) && TileDistance(creature.Cell, targetCell) == 1 &&
            CanStrike(creature.Cell, targetCell) && RollActorRange(GuestSkillOdds) == 0;

        private bool TryWildLine(CreatureState creature, ActorRecord target, Vector2Int targetCell, int range, out Vector2Int direction)
        {
            var from = creature.Cell;
            direction = default;
            if (target == null || IsSacredTile(targetCell) || !IsAligned(from, targetCell) ||
                TileDistance(from, targetCell) > range) return false;
            direction = HeadingStep(RoundedHeading(from, targetCell).Heading);
            return FirstActorAlong(creature.Actor, from, direction, range).Actor == target && RollActorRange(GuestSkillOdds) == 0;
        }

        // Meturtle: "When hiding in its shell, no attacks can hurt it." The same skill, but nothing gets through.
        // ----- Madillon and King Madillon: Curl Up ---------------------------------------------
        // "Can roll into a ball and become hard as stone." Rolled up it takes a quarter of the damage and still moves and fights.

        private static bool IsShelled(ActorRecord actor) => actor.Species == (byte)MonsterSpecies.METURTLE;
        private const int ShellMp = 14, CurlUpTurns = 3, CurlUpMp = 8, CurlUpDivisor = 4, CurlUpBelowPercent = 60;
        private readonly Dictionary<ActorRecord, int> _curledActors = new();

        private bool IsCurled(ActorRecord actor) => actor != null && _curledActors.ContainsKey(actor);

        /// <summary>Inside its shell Meturtle does nothing; a rolled up Madillon acts as usual.</summary>
        private bool IsWithdrawn(ActorRecord actor) => IsCurled(actor) && IsShelled(actor);

        private bool TryWildCurlUp(CreatureState creature, bool aware, Vector2Int kohCell) =>
            aware && !IsCurled(creature.Actor) && TileDistance(creature.Cell, kohCell) <= 3 &&
            creature.Health * 100 < MonsterMaxHealth(creature.Actor) * CurlUpBelowPercent &&
            RollActorRange(GuestSkillOdds) == 0 &&
            QueueCurlUp(creature.Actor, creature.View, HeadingStep(CurrentHeading(creature.Actor)));

        private bool QueueCurlUp(ActorRecord actor, GameObject view, Vector2Int direction)
        {
            if (IsCurled(actor) || !QueueSpeciesAbility(actor, view, direction, IsShelled(actor) ? ShellMp : CurlUpMp, (int)RetailSfx.PutDown, true, null)) return false;
            // Hard from this moment on; the turn being resolved also counts down, hence the extra one.
            _curledActors[actor] = CurlUpTurns + 1;
            SyncCurlPose(actor);
            if (AssetMode.IsReimagined && view)
            {
                bool shelled = IsShelled(actor);
                var curlColor = shelled ? new Color(1f, 0.88f, 0.46f) : new Color(0.82f, 0.62f, 0.42f);
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(view, curlColor);
                AddDetail(view.transform.position + Vector3.up * 0.4f, shelled ? Detail.Immune : Detail.Stone, curlColor, 0.52f);
                if (ParticlesEnabled) SpawnFx(_fxDust, view.transform.position + Vector3.up * 0.15f);
            }
            if (IsShelled(actor))
                AddSpeciesMessage(T($"{TowerCombatName(actor)} hid in its shell! Nothing can hurt it!",
                    $"{TowerCombatName(actor)} se escondeu no casco! Nada pode feri-lo!"));
            else AddSpeciesMessage(T($"{TowerCombatName(actor)} rolled into a ball, hard as stone!",
                $"{TowerCombatName(actor)} se enrolou e ficou duro como pedra!"));
            return true;
        }

        private int CurlGuard(ActorRecord target, int damage)
        {
            if (damage <= 0 || !IsCurled(target)) return damage;
            if (IsShelled(target))
            {
                GuardFeedback(target, true);
                return 0;
            }
            return Mathf.Max(1, damage / CurlUpDivisor);
        }

        private void TickCurl(ActorRecord actor)
        {
            if ((MonsterSpecies)actor.Species is not (MonsterSpecies.MADILLON or MonsterSpecies.KING_MADILLON or MonsterSpecies.METURTLE)) return;
            TickItemTimer(_curledActors, actor);
            SyncCurlPose(actor);
        }

        private void SyncCurlPose(ActorRecord actor)
        {
            var view = ActorView(actor);
            if (view && view.GetComponentInChildren<MonsterTurnSpriteView>() is { } sprite) sprite.Curled = IsCurled(actor);
        }

        // ----- Louie: Death Vacuum --------------------------------------------------------------
        // Drags the first opponent of the line to its feet and hurts it, whatever its element.

        private const int DeathVacuumRange = 4, DeathVacuumMp = 14, DeathVacuumPower = 12;

        private bool TryWildDeathVacuum(CreatureState creature, ActorRecord target, Vector2Int targetCell) =>
            TryWildLine(creature, target, targetCell, DeathVacuumRange, out var direction) &&
            QueueDeathVacuum(creature.Actor, creature.View, creature.Cell, direction, new SpeciesTarget(target, targetCell));

        private bool QueueDeathVacuum(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target,
            string skill = "Death Vacuum", string skillPt = "vácuo da morte", int power = DeathVacuumPower)
        {
            if (target.Actor == null) return false;
            var victim = target.Actor;
            var landing = DraggedCell(victim, target.Cell, from);
            var body = victim == _playerActor ? _player : ThrownEggOf(victim)?.View ?? ActorView(victim);
            if (!QueueSpeciesAbility(caster, view, direction, DeathVacuumMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (landing == target.Cell || victim.Hp == 0) return;
                    bool free = !BellCellOccupied(landing) && !_walls.Contains(landing);
                    PlaceActorAt(victim, free ? landing : target.Cell, snapPlayerCamera: false);
                })) return false;
            string name = TowerCombatName(caster), dragged = TowerCombatName(victim);
            AddSpeciesMessage(landing != target.Cell
                ? T($"{name}'s {skill} drags {dragged} in!", $"O {skillPt} de {name} puxa {dragged}!")
                : T($"{name} used {skill} on {dragged}!", $"{name} usou o {skillPt} em {dragged}!"));
            int damage = power > 0 ? SpellOrImpactDamage(victim, power, caster.Level, 0, caster) : 0;
            if (damage > 0) QueueAbilityDamage(caster, victim, damage, 0);
            if (body && landing != target.Cell)
            {
                if (AssetMode.IsReimagined && ParticlesEnabled)
                {
                    SpawnFx(_fxDust, CellPosition(target.Cell) + Vector3.up * 0.15f);
                    SpawnFx(_fxDust, CellPosition(landing) + Vector3.up * 0.15f);
                }
                _flameRushes.Add(new FlameRushRun
                {
                    Runner = body.transform, From = CellPosition(target.Cell), To = CellPosition(landing), Plain = true
                });
                _specialPresentationDuration = Mathf.Max(_specialPresentationDuration, 0.42f + 0.05f * TileDistance(target.Cell, landing));
            }
            // Dark streams from the victim to the mouth.
            Vector3 mouth = CellPosition(from) + Vector3.up * 0.55f, prey = CellPosition(target.Cell) + Vector3.up * 0.3f;
            if (AssetMode.IsReimagined && isActiveAndEnabled)
                StartCoroutine(SpellLightFlash(mouth, new Color(0.55f, 0.22f, 0.92f), 1.8f));
            for (int i = 0; i < 3; i++)
                _spellCues.Add(new SpellCue
                {
                    From = prey + Vector3.up * (0.25f * i), To = mouth, Family = 17, Color = new Color(0.5f, 0.2f, 0.85f),
                    Travel = 0.3f, Delay = 0.1f * i
                });
            return true;
        }

        /// <summary>Nearest tile to the caster that the victim can be dragged to. Held units and bosses do not move.</summary>
        private Vector2Int DraggedCell(ActorRecord victim, Vector2Int cell, Vector2Int caster)
        {
            if (IsHeldByVine(victim) || IsBoss(victim)) return cell;
            var step = new Vector2Int(System.Math.Sign(caster.x - cell.x), System.Math.Sign(caster.y - cell.y));
            while (cell + step != caster && CanTowerStep(cell, step) && !BellCellOccupied(cell + step) &&
                (victim == _playerActor || cell + step != _stairCell)) cell += step;
            return cell;
        }

        // ----- Gonphanto: Capture ---------------------------------------------------------------
        // Owner's rule: the target cannot move or teleport away; it can still attack and use magic. It lasts while the
        // Gonphanto stays next to it, able to act, for up to four turns.

        private const int CaptureTurns = 4, CaptureMp = 12;

        /// <summary>Held by a trunk: like the Mandara boss's vine, and no teleport either.</summary>
        private bool IsCaptured(ActorRecord actor) => IsHeldByVine(actor) && _vineHolds[actor].Captor != null;

        private bool CaptorHolds(ActorRecord captor, Vector2Int prey) => captor == null ||
            (captor.Hp > 0 && !ItemImmobilized(captor) && !IsFrog(captor) && TryActorCell(captor, out var cell) &&
             TileDistance(cell, prey) == 1);

        private bool CanCapture(SpeciesTarget target) => CanReachWithSkill(target) && !IsHeldByVine(target.Actor) && !IsBoss(target.Actor);

        private bool QueueCapture(ActorRecord captor, GameObject view, Vector2Int direction, SpeciesTarget target)
        {
            if (!CanCapture(target)) return false;
            return QueueSpeciesAbility(captor, view, direction, CaptureMp, (int)RetailSfx.MonsterAttack, true, () =>
            {
                if (target.Actor.Hp == 0 || !TryActorCell(target.Actor, out var cell) || !CaptorHolds(captor, cell)) return;
                if (_vineHolds.Remove(target.Actor, out var old) && old.View) RemoveGenerated(old.View);
                var coil = CreateMarker(cell, "Capture hold", _wallMaterial, PrimitiveType.Cube, 1f, 0f);
                coil.AddComponent<SpineVineView>().Initialize(true, 0, 0f, trunk: true);
                _vineHolds[target.Actor] = new VineHold { Cell = cell, Turns = CaptureTurns + 1, View = coil, Captor = captor };
                AddSpeciesMessage(T($"{TowerCombatName(captor)} captured {TowerCombatName(target.Actor)}!",
                    $"{TowerCombatName(captor)} capturou {TowerCombatName(target.Actor)}!"));
            });
        }

        /// <summary>Koh cannot leave the floor while captured. Nothing is spent.</summary>
        private bool RefuseCapturedExit()
        {
            if (!IsCaptured(_playerActor)) return false;
            PlayRetailSound(RetailSfx.LiftFail);
            _message = T("You are captured! You cannot get away.", "Você está preso! Não dá para fugir.");
            return true;
        }

        private void ReportCaptureHeld(ActorRecord actor) =>
            AddSpeciesMessage(T($"{TowerCombatName(actor)} is captured and cannot get away!",
                $"{TowerCombatName(actor)} está preso e não consegue escapar!"));

        // ----- Demoroid: Boing-Boing Dance ------------------------------------------------------
        // Owner's rule: it only raises evasion, of the dancer and, for a familiar, of Koh next to it. The Boing Orb is
        // the same dance for Koh alone.

        private const int DanceMp = 14, DanceRange = 2, DanceFoeRange = 3;
        private const int BoingEvasionPercent = 20, BoingEvasionTurns = 10;
        private readonly Dictionary<ActorRecord, int> _boingEvasion = new();

        private bool TryWildDance(CreatureState creature) =>
            !_boingEvasion.ContainsKey(creature.Actor) &&
            FoesAround(creature.Actor, creature.Cell, DanceFoeRange).Count > 0 && RollActorRange(GuestSkillOdds) == 0 &&
            QueueDance(creature.Actor, creature.View, creature.Cell, HeadingStep(CurrentHeading(creature.Actor)));

        private bool QueueDance(ActorRecord dancer, GameObject view, Vector2Int from, Vector2Int direction)
        {
            bool withKoh = CreatureIndexOf(dancer) < 0 && dancer != _playerActor && _health > 0 && TileDistance(from, _playerCell) <= DanceRange;
            if (_boingEvasion.ContainsKey(dancer) && (!withKoh || _boingEvasion.ContainsKey(_playerActor))) return false;
            return QueueSpeciesAbility(dancer, view, direction, DanceMp, 0x812, true, () =>
            {
                if (AssetMode.IsReimagined)
                {
                    var dancePos = CellPosition(from) + Vector3.up * 0.45f;
                    if (ParticlesEnabled) SpawnFx(_fxMagic, dancePos);
                    if (isActiveAndEnabled) StartCoroutine(SpellLightFlash(dancePos, new Color(0.45f, 0.94f, 1f), 1.8f));
                }
                AddSpeciesMessage(T($"{TowerCombatName(dancer)} did the Boing-Boing Dance!",
                    $"{TowerCombatName(dancer)} fez a dança do Gingado!"));
                RaiseEvasion(dancer);
                if (withKoh) RaiseEvasion(_playerActor);
            });
        }

        private void RaiseEvasion(ActorRecord actor)
        {
            if (actor.Hp == 0) return;
            _boingEvasion[actor] = BoingEvasionTurns + 1; // the turn being resolved also counts down
            BenefitFlash(actor);
            if (AssetMode.IsReimagined && _area == Area.Tower && !IsSubmerged(actor) &&
                TowerViewOf(actor) is { } boingView && boingView.activeInHierarchy)
            {
                var boingColor = new Color(0.45f, 0.94f, 1f);
                AddDetail(boingView.transform.position + Vector3.up * 0.55f, Detail.Buff, boingColor, 0.68f);
                ShowCombatPopup(boingView, T("EVD ↑", "EVA ↑"), boingColor, 0.9f);
            }
            AddSpeciesMessage(T($"{TowerCombatName(actor)} dodges better for a while!", $"{TowerCombatName(actor)} vai desviar melhor por um tempo!"));
        }

        private void TickBoingEvasion(ActorRecord actor)
        {
            if (!_boingEvasion.ContainsKey(actor)) return;
            TickItemTimer(_boingEvasion, actor);
            if (!_boingEvasion.ContainsKey(actor))
                AddSpeciesMessage(T($"{TowerCombatName(actor)}'s evasion is back to normal.", $"A evasão de {TowerCombatName(actor)} voltou ao normal."));
        }

        // ----- Bloody: Bloodsucking -------------------------------------------------------------
        // A bite that heals what it takes. A magic mirror or the Mirror Shield undoes it: nobody loses or gains HP.

        private const int BloodsuckingMp = 10;

        private bool QueueBloodsucking(ActorRecord bat, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target)
        {
            if (target.Actor == null) return false;
            int stolen = 0;
            bool reflected = false;
            string victim = TowerCombatName(target.Actor);
            if (!QueueSpeciesAbility(bat, view, direction, BloodsuckingMp, (int)RetailSfx.MonsterAttack, false, () =>
                {
                    if (reflected)
                        AddSpeciesMessage(T($"{victim} reflected the Bloodsucking. It had no effect!",
                            $"{victim} refletiu o Sugar sangue. Não teve efeito!"));
                    if (stolen <= 0) return;
                    int before = ItemTargetHealth(bat);
                    AdjustItemHealth(bat, stolen);
                    BenefitFlash(bat);
                    ShowItemRecovery(bat, ItemTargetHealth(bat) - before, 0);
                    AddSpeciesMessage(T($"{TowerCombatName(bat)} sucked {stolen} HP from {victim}!",
                        $"{TowerCombatName(bat)} sugou {stolen} PV de {victim}!"));
                })) return false;
            int element = UnitElement(bat);
            if (reflected = ReflectMonsterSpell(target.Actor, element == 0 ? 7 : element))
            {
                if (AssetMode.IsReimagined && !IsSubmerged(target.Actor) &&
                    TowerViewOf(target.Actor) is { } targetView && targetView.activeInHierarchy)
                    AddDetail(targetView.transform.position + Vector3.up * 0.5f, Detail.Mirror, new Color(0.86f, 0.94f, 1f), 0.6f);
                var bite = CellPosition(from) + Vector3.up * 0.5f;
                _spellCues.Add(new SpellCue
                {
                    From = bite, To = bite, ReflectFrom = CellPosition(target.Cell) + Vector3.up * 0.3f, Family = 17,
                    Color = new Color(0.9f, 0.05f, 0.1f), Travel = 0.4f
                });
                return true;
            }
            int damage = WithItemCombatEffects(bat, bat.CurrentAttack, target.Actor, from, target.Cell);
            stolen = Mathf.Min(damage, ItemTargetHealth(target.Actor));
            QueueAbilityDamage(bat, target.Actor, damage, UnitElement(bat));
            if (stolen > 0)
                _spellCues.Add(new SpellCue
                {
                    From = CellPosition(target.Cell) + Vector3.up * 0.3f, To = CellPosition(from) + Vector3.up * 0.9f, Family = 17,
                    Color = new Color(0.9f, 0.05f, 0.1f), Travel = 0.4f, Delay = 0.25f
                });
            return true;
        }

        // ----- Capran: Super-Sticky Goo ---------------------------------------------------------

        private const int GooRange = 3, GooMp = 10, GooLimit = 32;
        private const sbyte GooTurns = 6;

        private bool TryWildGoo(CreatureState creature, ActorRecord target, Vector2Int targetCell) =>
            target != null && MovementSpeedTurns(target) >= 0 &&
            TryWildLine(creature, target, targetCell, GooRange, out var direction) &&
            QueueGoo(creature.Actor, creature.View, creature.Cell, direction, new SpeciesTarget(target, targetCell));

        private bool QueueGoo(ActorRecord plant, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target)
        {
            if (target.Actor == null) return false;
            var victim = target.Actor;
            if (!QueueSpeciesAbility(plant, view, direction, GooMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (victim.Hp == 0) return;
                    string name = TowerCombatName(victim);
                    int luck = TargetLuck(victim);
                    _statusShruggedOff = false;
                    if (luck <= 0 || RollSpawnRange(luck) < GooLimit) Status(victim, StatusId.SPEED, (sbyte)-GooTurns);
                    if (MovementSpeedTurns(victim) < 0)
                        AddSpeciesMessage(T($"Super-sticky goo slows {name} down!", $"A gosma supergrudenta deixou {name} lento!"));
                    else if (!_statusShruggedOff)
                    {
                        GuardFeedback(victim, false);
                        AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
                    }
                })) return false;
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(from) + Vector3.up * 0.8f, To = CellPosition(target.Cell) + Vector3.up * 0.2f, Family = 17,
                Color = new Color(0.65f, 0.95f, 0.15f), Impact = "FX_Smoke", Travel = 0.3f
            });
            return true;
        }

        // ----- Heelan: Gold Storm ---------------------------------------------------------------
        // Owner's rule: the storm of golden scales only heals its own side, a quarter of the full HP within four tiles.

        private const int GoldStormMp = 18, GoldStormHealRange = 4, GoldStormHealPart = 4;

        private bool TryWildGoldStorm(CreatureState creature) =>
            HurtAlliesAround(creature.Actor, creature.Cell, GoldStormHealRange).Count > 0 && RollActorRange(GuestSkillOdds) == 0 &&
            QueueGoldStorm(creature.Actor, creature.View, creature.Cell);

        private bool QueueGoldStorm(ActorRecord moth, GameObject view, Vector2Int from)
        {
            var hurt = HurtAlliesAround(moth, from, GoldStormHealRange);
            if (hurt.Count == 0 || !QueueSpeciesAbility(moth, view, HeadingStep(CurrentHeading(moth)), GoldStormMp,
                    (int)RetailSfx.Spell, true, () => HealByGoldStorm(moth, from))) return false;
            AddSpeciesMessage(T($"{TowerCombatName(moth)} raised a Gold Storm!", $"{TowerCombatName(moth)} levantou uma tempestade dourada!"));
            QueueGoldStormCues(from, hurt);
            return true;
        }

        /// <summary>The caster and its side within reach that lack HP: other monsters for a wild one, Koh's party otherwise.</summary>
        private List<SpeciesTarget> HurtAlliesAround(ActorRecord self, Vector2Int from, int range)
        {
            var allies = new List<SpeciesTarget>();
            void Add(ActorRecord actor, Vector2Int cell, int health, int full)
            {
                if (actor != null && health > 0 && health < full && !IsSubmerged(actor) && !IsObstacle(actor) &&
                    TileDistance(from, cell) <= range && (cell == from || FamiliarHasSight(from, cell, true)))
                    allies.Add(new SpeciesTarget(actor, cell));
            }
            if (CreatureIndexOf(self) >= 0)
            {
                foreach (var creature in _creatures) Add(creature.Actor, creature.Cell, creature.Health, MonsterMaxHealth(creature.Actor));
                return allies;
            }
            Add(_playerActor, _playerCell, _health, KohMaxHealth);
            if (_familiar) Add(_familiarActor, _familiarCell, _familiarHealth, FamiliarMaxHealth);
            if (_blueCollarAlly?.View) Add(_blueCollarAlly.Actor, _blueCollarAlly.Cell, _blueCollarAlly.Actor.Hp, _blueCollarAlly.Actor.MaxHp);
            foreach (var ally in _thrownEggs)
                if (ally != _blueCollarAlly && ally.View && ally.Turns > 0) Add(ally.Actor, ally.Cell, ally.Actor.Hp, ally.Actor.MaxHp);
            return allies;
        }

        /// <summary>Looked up when it lands: whoever was hurt this turn is healed too, and nobody comes back from zero.</summary>
        private void HealByGoldStorm(ActorRecord caster, Vector2Int from)
        {
            foreach (var ally in HurtAlliesAround(caster, from, GoldStormHealRange))
            {
                int before = ItemTargetHealth(ally.Actor);
                int full = ally.Actor == _playerActor ? KohMaxHealth : ally.Actor == _familiarActor ? FamiliarMaxHealth : ally.Actor.MaxHp;
                AdjustItemHealth(ally.Actor, Mathf.Max(1, full / GoldStormHealPart));
                int healed = ItemTargetHealth(ally.Actor) - before;
                if (healed <= 0) continue;
                BenefitFlash(ally.Actor);
                PulseGlow(CellPosition(ally.Cell), new Color(1f, .85f, .25f), .55f);
                if (AssetMode.IsReimagined && !IsSubmerged(ally.Actor) &&
                    TowerViewOf(ally.Actor) is { } allyView && allyView.activeInHierarchy)
                    AddDetail(allyView.transform.position + Vector3.up * 0.55f, Detail.Cure, new Color(1f, 0.85f, 0.25f), 0.68f);
                ShowItemRecovery(ally.Actor, healed, 0);
                AddSpeciesMessage(T($"The golden scales heal {healed} HP of {TowerCombatName(ally.Actor)}.",
                    $"As escamas douradas curam {healed} PV de {TowerCombatName(ally.Actor)}."));
            }
        }

        private void QueueGoldStormCues(Vector2Int from, IReadOnlyList<SpeciesTarget> foes)
        {
            for (int f = 0; f < foes.Count; f++)
            for (int i = 0; i < 2; i++)
                _spellCues.Add(new SpellCue
                {
                    Direct = true, To = CellPosition(foes[f].Cell) + Vector3.up * (0.25f + 0.3f * i), Family = 17,
                    Color = new Color(1f, 0.8f, 0.15f), Impact = i == 0 ? "FX_Magic" : null, Travel = 0.3f, Delay = 0.12f * i,
                    Sound = i == 0 ? 3 : 0 // the wind spell's
                });
        }

        // ----- Gecola: Self-Destruct ------------------------------------------------------------
        // A fire blast on every opponent around it, at the cost of its own life. Wild ones only below 40% of their health.

        private const int SelfDestructBelowPercent = 40, SelfDestructPower = 30, SelfDestructMp = 1;

        private bool TryWildSelfDestruct(CreatureState creature) =>
            creature.Health * 100 < MonsterMaxHealth(creature.Actor) * SelfDestructBelowPercent && !IsBoss(creature.Actor) &&
            FoesAround(creature.Actor, creature.Cell, 1).Count > 0 && RollActorRange(2) == 0 &&
            QueueSelfDestruct(creature.Actor, creature.View, creature.Cell);

        private bool QueueSelfDestruct(ActorRecord actor, GameObject view, Vector2Int from)
        {
            var foes = FoesAround(actor, from, 1).ToArray();
            if (foes.Length == 0) return false;
            if (!QueueSpeciesAbility(actor, view, foes[0].Cell - from, SelfDestructMp, (int)RetailSfx.MonsterAttack, true, () =>
                {
                    PlayTrapSound("817", CellPosition(from));
                    if (AssetMode.IsReimagined)
                    {
                        var blastPos = CellPosition(from) + Vector3.up * 0.5f;
                        var blastColor = new Color(1f, 0.36f, 0.08f);
                        SpellImpactVfx(blastPos, 0, Element.Fire, blastColor, mix: true);
                        if (isActiveAndEnabled) StartCoroutine(SpellLightFlash(blastPos, blastColor, 2.8f));
                        ShakeCamera(0.14f, 0.28f);
                    }
                    var fire = AssetMode.Load<GameObject>("FX/FX_Fire");
                    for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        var cell = from + new Vector2Int(x, y);
                        if (InsideMap(cell) && !_walls.Contains(cell)) SpawnFx(fire, CellPosition(cell));
                    }
                    if (CreatureIndexOf(actor) >= 0) _revertedActors.Add(actor); // nobody defeated it: no experience
                    AdjustItemHealth(actor, -ItemTargetHealth(actor));
                })) return false;
            AddSpeciesMessage(T($"{TowerCombatName(actor)} blew itself up!", $"{TowerCombatName(actor)} se autodestruiu!"));
            foreach (var foe in foes)
                QueueAbilityDamage(actor, foe.Actor,
                    SpellOrImpactDamage(foe.Actor, SelfDestructPower, actor.Level, Element.Fire, actor), Element.Fire);
            return true;
        }

        // ----- Traits ---------------------------------------------------------------------------
        // Euphoria (Demoroid): attributes and level cannot be lowered. Quick Step (Missure): +5% evasion. Bits no PS1
        // monster uses; as familiars both also cover Koh (owner's rules).

        private const int EuphoriaTalent = 0x00000400, QuickStepTalent = 0x00000800, QuickStepPercent = 5;

        // Loyal Friend (Bowder and its evolutions): the Warp trap and Garuda cannot take it away. Good Boy (Leostar): +5% luck.
        private const int GoodBoyTalent = 0x00001000, LoyalFriendTalent = 0x00002000, GoodBoyPercent = 5;
        // Low Flight (Hootkun and Howhoot, owner's trait): can climb up to 3 terrain height steps instead of 1.
        // Shared with Koh while active as a familiar (HasSharedTalent).
        private const int LowFlightTalent = unchecked((int)0x80000000), LowFlightSteps = 3;
        // Pure Heart (Unigon, owner's trait): every HP or MP recovery received counts double. The slow recovery of each
        // turn is not one. Like the other guest traits, an active Unigon shares it with Koh.
        private const int PureHeartTalent = 0x01000000;

        private int PureHeartGain(ActorRecord actor, int gain) => gain > 0 && HasSharedTalent(actor, PureHeartTalent) ? gain * 2 : gain;

        private const int AbductProofTalents = 0x00020000 | LoyalFriendTalent; // Kid and Dragon have the original bit

        /// <summary>A guest always has its own traits, also the ones given after it was saved or won by evolving.</summary>
        private static void AddGuestTraits(ActorRecord actor)
        {
            actor.StatusFlags |= (MonsterSpecies)actor.Species switch // the same as talentIds in unit_progression.json
            {
                MonsterSpecies.CROAKKEL => FrogProofTalent,
                MonsterSpecies.DEMOROID => EuphoriaTalent,
                MonsterSpecies.MISSURE => QuickStepTalent,
                MonsterSpecies.UNIGON => PureHeartTalent,
                MonsterSpecies.BOWDER or MonsterSpecies.GUNDAGAL => LoyalFriendTalent,
                MonsterSpecies.LEOSTAR => LoyalFriendTalent | GoodBoyTalent,
                MonsterSpecies.HOWHOOT or MonsterSpecies.HOOTKUN => LowFlightTalent,
                _ => 0
            };
        }

        /// <summary>Good Boy raises the luck used in every roll; Dreamin's Jinx halves it.</summary>
        private int GoodBoyLuck(ActorRecord actor, int luck)
        {
            if (HasSharedTalent(actor, GoodBoyTalent)) luck += Mathf.Max(1, Mathf.RoundToInt(luck * GoodBoyPercent / 100f));
            return actor != null && _jinxedActors.ContainsKey(actor) ? luck / 2 : luck;
        }

        private bool HasSharedTalent(ActorRecord actor, int talent) =>
            actor != null && (HasTalent(actor, talent) || HasActiveFamiliarImmunity(actor, talent));

        /// <summary>Guy as a boss and whoever is euphoric: nothing lowers their attributes or level.</summary>
        private bool ResistsDebuff(ActorRecord actor)
        {
            if (GuyResistsDebuff(actor)) return true;
            if (!HasSharedTalent(actor, EuphoriaTalent)) return false;
            GuardFeedback(actor, true);
            AddSpeciesMessage(T($"Euphoria protects {TowerCombatName(actor)}!", $"A euforia protege {TowerCombatName(actor)}!"));
            return true;
        }

        // ----- Bosses ---------------------------------------------------------------------------

        private const int PokePokeHits = 3, PokePokeMp = 6, HackAndSlashMp = 8, TailWhipMp = 6, TailWhipTiles = 2;

        /// <summary>Black Nyuel: three quick stabs of the tongue, each half as strong and with its own hit and critical rolls.</summary>
        private bool TryPokePoke(CreatureState boss, ActorRecord target, Vector2Int targetCell)
        {
            if (!TryWildTouch(boss, target, targetCell) ||
                !QueueSpeciesAbility(boss.Actor, boss.View, targetCell - boss.Cell, PokePokeMp, (int)RetailSfx.MonsterAttack, false, null))
                return false;
            AddSpeciesMessage(T($"{TowerCombatName(boss.Actor)} used Poke-Poke Attack!", $"{TowerCombatName(boss.Actor)} usou o ataque Poke-Poke!"));
            for (int i = 0; i < PokePokeHits; i++)
                QueueAbilityDamage(boss.Actor, target, WithItemCombatEffects(boss.Actor, Mathf.Max(1, boss.Actor.CurrentAttack / 2),
                    target, boss.Cell, targetCell), UnitElement(boss.Actor));
            return true;
        }

        /// <summary>Pulunpa boss (and Lv. 40+ Tyrant): a lash of the tail, a fifth stronger than its blow, that throws the target back.</summary>
        private bool TryTailWhip(CreatureState boss, ActorRecord target, Vector2Int targetCell) =>
            TryWildTouch(boss, target, targetCell) &&
            QueueTailWhip(boss.Actor, boss.View, boss.Cell, new SpeciesTarget(target, targetCell));

        private bool QueueTailWhip(ActorRecord actor, GameObject view, Vector2Int from, SpeciesTarget target)
        {
            if (target.Actor == null) return false;
            var step = target.Cell - from;
            var landing = target.Cell;
            if (!QueueSpeciesAbility(actor, view, step, TailWhipMp, (int)RetailSfx.MonsterAttack, false, () =>
                    FinishShove(target, landing))) return false;
            AddSpeciesMessage(T($"{TowerCombatName(actor)} used Tail Whip!", $"{TowerCombatName(actor)} usou a chicotada de cauda!"));
            int damage = WithItemCombatEffects(actor, actor.CurrentAttack * 6 / 5, target.Actor, from, target.Cell);
            QueueAbilityDamage(actor, target.Actor, damage, UnitElement(actor));
            if (damage > 0)
            {
                landing = StartShove(target, step, TailWhipTiles);
                if (AssetMode.IsReimagined && landing != target.Cell)
                {
                    if (ParticlesEnabled) SpawnFx(_fxDust, CellPosition(target.Cell) + Vector3.up * 0.15f);
                    ShakeCamera(0.06f, 0.14f);
                }
            }
            return true;
        }

        /// <summary>Mandara boss: a turning slash that strikes everybody around it with a quarter more strength.</summary>
        private bool TryHackAndSlash(CreatureState boss)
        {
            var foes = FoesAround(boss.Actor, boss.Cell, 1);
            foes.RemoveAll(foe => !CanStrike(boss.Cell, foe.Cell));
            if (foes.Count == 0 || RollActorRange(GuestSkillOdds) != 0 ||
                !QueueSpeciesAbility(boss.Actor, boss.View, foes[0].Cell - boss.Cell, HackAndSlashMp, (int)RetailSfx.MonsterAttack, false, null))
                return false;
            AddSpeciesMessage(T($"{TowerCombatName(boss.Actor)} used Hack 'n' Slash!", $"{TowerCombatName(boss.Actor)} usou Hack 'n' Slash!"));
            foreach (var foe in foes.ToArray())
                QueueAbilityDamage(boss.Actor, foe.Actor, WithItemCombatEffects(boss.Actor, boss.Actor.CurrentAttack * 5 / 4,
                    foe.Actor, boss.Cell, foe.Cell), UnitElement(boss.Actor));
            return true;
        }
    }
}
