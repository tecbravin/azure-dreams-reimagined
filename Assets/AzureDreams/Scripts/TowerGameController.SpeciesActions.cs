using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const byte RockSpecies = 0x36;
        private const int RockMpCost = 4 * 256;
        private const int IceWallSpecies = 52;
        private const int SpeciesSpawnLimit = 32;
        private readonly Dictionary<ActorRecord, bool> _speciesAiRolls = new();
        private readonly Dictionary<ActorRecord, (GameObject View, Renderer[] Renderers)> _submergedActors = new();
        private readonly List<(ActorRecord Actor, Vector2Int Cell)> _pendingRocks = new();
        private readonly Dictionary<ActorRecord, bool> _manoevaDisguised = new(); // true = disfarcado de item, false = de monstro
        // Ovo que cada Viper esta carregando (comeu do chao, ainda nao foi derrotada) -
        // ver TryViperGrabEgg. Cai de volta no chao quando a Viper e derrotada (Movement.cs).
        private readonly Dictionary<ActorRecord, AzureDreams.Core.DungeonItemEntry> _viperCarriedEgg = new();
        private string _speciesActionMessages;

        // Narcolepsia do Naplass e involuntaria e nunca aparece como comando no menu da coleira.
        private bool HasSpeciesCommand(ActorRecord actor) =>
            actor != null && (IsDirectionalSpecies(actor) || (MonsterSpecies)EffectiveSpecies(actor) is
                MonsterSpecies.U_BOAT or MonsterSpecies.BALOON or MonsterSpecies.STEALTH or
                MonsterSpecies.MADILLON or MonsterSpecies.KING_MADILLON or MonsterSpecies.METURTLE or MonsterSpecies.DEMOROID or
                MonsterSpecies.GECOLA or MonsterSpecies.HOLIP);

        private string SpeciesCommandLabel(ActorRecord actor) => (MonsterSpecies)EffectiveSpecies(actor) switch
        {
            MonsterSpecies.U_BOAT => IsSubmerged(actor) ? T("Surface", "Emergir") : T("Dive", "Mergulhar"),
            MonsterSpecies.VOLCANO => T("Create Rock", "Criar pedra"),
            MonsterSpecies.GLACIER => T("Ice Boulder", "Bloco de gelo"),
            MonsterSpecies.BLUME => T("Brainwash", "Lavagem cerebral"),
            MonsterSpecies.DREAMIN => T("Hypnosis", "Hipnose"),
            MonsterSpecies.HOWHOOT => T("Evil Eye", "Mau-olhado"),
            MonsterSpecies.BOWDER or MonsterSpecies.GUNDAGAL or MonsterSpecies.LEOSTAR => T("Flame Rush", "Investida flamejante"),
            MonsterSpecies.MADILLON or MonsterSpecies.KING_MADILLON => T("Curl Up", "Enrolar"),
            MonsterSpecies.METURTLE => T("Hide in Shell", "Entrar no casco"),
            MonsterSpecies.HOLIP => T("Mega Flash", "Mega Flash"),
            MonsterSpecies.DYNAMON => T("Tumna", "Tumna"),
            MonsterSpecies.HOOTKUN => T("Crazy Glance", "Olhar maluco"),
            MonsterSpecies.LOUIE => T("Death Vacuum", "Vácuo da morte"),
            MonsterSpecies.GONPHANTO => T("Capture", "Capturar"),
            MonsterSpecies.GECOLA => T("Self-Destruct", "Autodestruição"),
            MonsterSpecies.DEMOROID => T("Boing-Boing Dance", "Dança do Gingado"),
            MonsterSpecies.BLOODY => T("Bloodsucking", "Sugar sangue"),
            MonsterSpecies.CAPRAN => T("Super-Sticky Goo", "Gosma supergrudenta"),
            MonsterSpecies.ZU => T("Bark", "Latir"),
            MonsterSpecies.MANDARA => T("Spin", "Girar alvo"),
            MonsterSpecies.NOISE => T("Seal Magic", "Selar magia"),
            MonsterSpecies.CYCLONE => T("Cure Appetite", "Curar apetite"),
            MonsterSpecies.SABER or MonsterSpecies.SNOWMAN => T("Heavy Strike", "Golpe forte"),
            MonsterSpecies.WEADOG => T("Throw Meat", "Jogar carne"),
            MonsterSpecies.BALOON => T("Float Up", "Subir andar"),
            MonsterSpecies.GARUDA => T("Seize", "Seize"),
            MonsterSpecies.MANOEVA => T("Copy", "Copiar"),
            MonsterSpecies.GOLEM => T("Rocket Punch", "Soco à distância"),
            MonsterSpecies.TYRANT => T("Berserk", "Fúria"),
            MonsterSpecies.KILLER => T("Psych Up", "Golpe poderoso"),
            MonsterSpecies.STEALTH => IsInvisible(actor) ? T("Appear", "Aparecer") : T("Vanish", "Sumir"),
            _ => string.Empty
        };

        private bool IsSubmerged(ActorRecord actor) =>
            actor != null && _submergedActors.TryGetValue(actor, out var dive) && dive.View;

        private static int SpeciesDistance(Vector2Int from, Vector2Int to) =>
            Mathf.Max(Mathf.Abs(from.x - to.x), Mathf.Abs(from.y - to.y));

        private bool RollSpeciesAiOnce(ActorRecord actor, int divisor)
        {
            if (_speciesAiRolls.TryGetValue(actor, out bool enabled)) return enabled;
            enabled = RollActorRange(divisor) == 0;
            _speciesAiRolls.Add(actor, enabled);
            return enabled;
        }

        // Chances roll_actor_flag_once por ator (latch 0x8000). VOLCANO e GLACIER exigem que o monstro tenha
        // percebido Koh (aware); U_BOAT, NAPLASS e GARUDA nao.
        private bool TryEnemySpeciesAction(CreatureState creature, bool canAct, bool aware, Vector2Int kohCell)
        {
            var actor = creature.Actor;
            var from = creature.Cell;
            int distance = SpeciesDistance(from, kohCell);
            if (IsSubmerged(actor))
            {
                // u_boat/update_actor_turn_and_action.c: with no MP it surfaces and the turn ends (mode 0);
                // when it decides to strike it surfaces and the same action continues (mode 1).
                if (IsFrog(actor) || MonsterExhausted(actor))
                {
                    Surface(actor, from);
                    return true;
                }
                if (canAct && distance <= 1) Surface(actor, from);
                return false;
            }
            if (!canAct) return false;
            var toKoh = HeadingStep(RoundedHeading(from, kohCell).Heading);
            switch ((MonsterSpecies)actor.Species)
            {
                case MonsterSpecies.U_BOAT when distance >= 2 && RollSpeciesAiOnce(actor, 8):
                    Dive(actor, creature.View, from);
                    return true;
                // select_creature_action_and_target.c / roll_actor_flag_once: 1/32 per actor.
                case MonsterSpecies.VOLCANO when aware && distance == 2 && RollSpeciesAiOnce(actor, 32):
                    return TryQueueSpeciesObstacle(actor, creature.View, from, toKoh);
                case MonsterSpecies.GLACIER when aware && distance is >= 2 and <= 8 && IsAligned(from, kohCell) &&
                    IceBoulderPathClear(from, kohCell) && RollSpeciesAiOnce(actor, 4):
                    return QueueIceBoulder(actor, creature.View, from, toKoh);
                // select_creature_action_and_target.c MONSTER_TYRANT: latched 1/32, aware, not yet berserk -> action 9.
                case MonsterSpecies.TYRANT when aware && !IsBerserk(actor) && RollSpeciesAiOnce(actor, 32):
                    return BeginTyrantBerserk(actor, creature.View, toKoh);
                case MonsterSpecies.STEALTH when aware && !IsInvisible(actor) && !_seeMonsters && RollSpeciesAiOnce(actor, 4):
                    return TryVanish(actor, creature.View, toKoh);
                case MonsterSpecies.GOLEM when aware && distance is >= 2 and <= GolemPunchRange && IsAligned(from, kohCell) &&
                    !IsSacredTile(kohCell) && GolemPunchPathClear(from, kohCell) && RollSpeciesAiOnce(actor, 4):
                    return QueueGolemPunch(actor, creature.View, from, toKoh);
                case MonsterSpecies.NAPLASS when RollSpeciesAiOnce(actor, 32):
                    NaplassNarcolepsy(actor, from);
                    return true;
                case MonsterSpecies.GARUDA when RollSpeciesAiOnce(actor, 16) && TryGarudaAbduct(actor, from):
                    return true;
                // select_creature_action_and_target.c check_forward_target: only when it has no target to engage,
                // copies whatever stands on the tile it faces; no roll, no sight requirement.
                case MonsterSpecies.MANOEVA when !_speciesHasEngageTarget && ManoevaDisguiseTier(actor) > 0 &&
                    !_manoevaDisguised.ContainsKey(actor) && TryManoevaDisguise(actor, from):
                    return true;
                default:
                    return false;
            }
        }

        // Abduct do Garuda: pega um familiar adjacente (nunca Koh - so os dois "slots" de
        // familiar existem como alvo possivel, igual ao original, que varre apenas o anel
        // de aliados e nunca a lista de alvos do jogador) e o leva para um canto aleatorio
        // do andar, reaproveitando o mesmo teletransporte das armadilhas de warp.
        private bool TryGarudaAbduct(ActorRecord actor, Vector2Int cell)
        {
            if (IsHeldByVine(actor)) return false;
            ActorRecord target = null;
            Vector2Int targetCell = default;
            if (_familiar && _familiarActor.Hp > 0 && !IsCaptured(_familiarActor) && !HasTalent(_familiarActor, AbductProofTalents) &&
                Mathf.Abs(TowerTileHeight(cell) - TowerTileHeight(_familiarCell)) <= HeightRiseLimit &&
                !IsSubmerged(_familiarActor) && SpeciesDistance(cell, _familiarCell) == 1)
            {
                target = _familiarActor;
                targetCell = _familiarCell;
            }
            else if (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0 && !IsCaptured(_blueCollarAlly.Actor) && !HasTalent(_blueCollarAlly.Actor, AbductProofTalents) &&
                     Mathf.Abs(TowerTileHeight(cell) - TowerTileHeight(_blueCollarAlly.Cell)) <= HeightRiseLimit && !IsSubmerged(_blueCollarAlly.Actor) &&
                     SpeciesDistance(cell, _blueCollarAlly.Cell) == 1)
            {
                target = _blueCollarAlly.Actor;
                targetCell = _blueCollarAlly.Cell;
            }
            // Clay Halo 3.2, Kid/Dragon Abduct-proof; native talent bit in unit_progression.
            if (target == null || HasTalent(target, AbductProofTalents)) return false;
            if (!QueueGarudaAbduction(actor, target, cell, targetCell)) return false;
            var name = TowerCombatName(actor);
            var familiarName = TowerCombatName(target);
            AddSpeciesMessage(T($"{name} carries {familiarName} away!", $"{name} levou {familiarName} pelos ares!"));
            return true;
        }

        // Manoeva so usa a habilidade de copiar a partir do andar 16 (ou na segunda torre) -
        // nos andares baixos (5-8) ela nunca aparece, conforme pedido. O limiar exato nao
        // esta nos dados extraidos, entao fica como escolha de design.
        // Set by the monster planner before TryEnemySpeciesAction: the creature already has a target to engage.
        private bool _speciesHasEngageTarget;

        // spawn_manoeva.c strength variant from the spawn level: below 10 cannot copy, 10..19 copies only floor
        // items, 20+ copies monsters (species 1..45, never another Manoeva) and items.
        private static int ManoevaDisguiseTier(ActorRecord actor) =>
            actor == null ? 0 : actor.Level < 10 ? 0 : actor.Level < 20 ? 1 : 2;

        // Manoeva mira o alvo na frente dela (monstro ou item no chao, igual ao
        // check_forward_target do decomp) e se disfarca dele. Enquanto disfarcada ela fica
        // parada, mas ataca o primeiro alvo que chegar a distancia; atacar ou receber dano
        // desfaz o disfarce (ver RevertManoevaDisguise).
        private bool TryManoevaDisguise(ActorRecord actor, Vector2Int cell)
        {
            int tier = ManoevaDisguiseTier(actor);
            if (tier == 0) return false;
            var target = cell + HeadingStep(CurrentHeading(actor));
            bool enemyActor = CreatureIndexOf(actor) >= 0;
            if (tier >= 2)
            {
                int enemy = CreatureAt(target);
                if (enemy >= 0 && _creatures[enemy].Actor != actor &&
                    IsTowerMonster(_creatures[enemy].Actor.Species) &&
                    _creatures[enemy].Actor.Species != (byte)MonsterSpecies.MANOEVA)
                {
                    _manoevaDisguised[actor] = false;
                    ShowManoevaAsMonster(actor, _creatures[enemy].Actor);
                    if (!enemyActor)
                    {
                        var copiedName = TowerCombatName(_creatures[enemy].Actor);
                        AddSpeciesMessage(T($"{TowerCombatName(actor)} copies {copiedName}!",
                            $"{TowerCombatName(actor)} copiou {copiedName}!"));
                    }
                    return true;
                }
            }
            if (_towerItemTraps?.GetItemAt(target) is not { } copiedItem) return false;
            _manoevaDisguised[actor] = true;
            ShowManoevaAsItem(actor, copiedItem);
            if (!enemyActor)
                AddSpeciesMessage(T($"{TowerCombatName(actor)} disguises as the item!",
                    $"{TowerCombatName(actor)} se disfarcou do item!"));
            return true;
        }

        // Atacar ou receber dano devolve a forma original (pedido do usuario). Usado tanto
        // para monstros selvagens quanto para familiares disfarcados.
        private bool RevertManoevaDisguise(ActorRecord actor)
        {
            if (actor == null || !_manoevaDisguised.Remove(actor)) return false;
            RemoveManoevaForm(actor);
            var name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} reverts to its true form!", $"{name} voltou a forma verdadeira!"));
            return true;
        }

        // User-requested behavior: walk onto the egg before picking it up.
        // Keep the exact item entry for the death drop, including species/heat/flags.
        private bool TryViperGrabEgg(ActorRecord actor, Vector2Int cell)
        {
            if (_viperCarriedEgg.ContainsKey(actor)) return false;
            var item = _towerItemTraps?.GetItemAt(cell);
            if (item == null || item.Kind != AzureDreams.Core.ItemKind.Egg) return false;
            item = _towerItemTraps.TakeItem(cell);
            if (item == null) return false;
            _viperCarriedEgg[actor] = item;
            if (_itemMarkers.Remove(cell, out var view) && view) RemoveGenerated(view);
            PlayRetailSound(RetailSfx.Pickup, at: CellPosition(cell));
            AddSpeciesMessage(T($"{TowerCombatName(actor)} picked up the egg!",
                $"{TowerCombatName(actor)} pegou o ovo!"));
            return true;
        }

        // Manoeva se multiplica quando atingido e sobrevive - habilidade distinta e
        // paralela a de copiar forma (confirmado pelo usuario; nao achei o nome da
        // funcao correspondente no decomp nesta leva, entao a chance exata (50%) e a
        // divisao de HP (pela metade) sao uma reconstrucao razoavel, nao um valor
        // extraido byte a byte - ajustar se o usuario souber os numeros exatos).
        // So se aplica a Manoevas selvagens (lista _creatures); uma Manoeva domesticada
        // (familiar/aliado de colar azul) nao se multiplica.
        // Retorna o dano ajustado: quando ha divisao, o dano retornado e reduzido para
        // que o HP final do Manoeva original seja exatamente a metade que ele reteve.
        private int TryManoevaSplit(ActorRecord target, int damage, bool vitalSword = false)
        {
            if (damage <= 0 || target == null || target.Species != (byte)MonsterSpecies.MANOEVA ||
                _creatures.Count >= SpeciesSpawnLimit) return damage;
            int survivingHp = target.Hp - CapBossDamage(damage, target);
            if (survivingHp <= 1) return damage; // morreu ou ficaria com 1 HP - nao ha o que dividir
            int cellIndex = CreatureIndexOf(target);
            if (cellIndex < 0) return damage; // Manoeva domesticada (familiar/aliado) - nao se multiplica
            if (_creatures[cellIndex].Boss)
            {
                if (!vitalSword) CopyBossManoeva(target, damage, _creatures[cellIndex].Cell);
                return damage;
            }
            if (RollSpawnRange(2) != 0) return damage;
            Vector2Int cell = _creatures[cellIndex].Cell;
            var openCell = FindManoevaCopyCell(cell);
            if (openCell == null) return damage; // sem espaco livre ao lado - nao se multiplica
            int half = Mathf.Max(1, survivingHp / 2);
            SpawnManagedCreature(openCell.Value, AzureDreams.Core.MonsterSpecies.MANOEVA,
                levelOverride: target.Level, allowSpawnSleep: false);
            int cloneIndex = _creatures.Count - 1;
            var clone = _creatures[cloneIndex];
            clone.Actor.Hp = StatByte(half);
            clone.Health = half;
            _creatures[cloneIndex] = clone;
            ReserveSpawnTile(clone.Actor);
            AddSpeciesMessage(T($"{TowerCombatName(target)} splits in two!",
                $"{TowerCombatName(target)} se multiplicou!"));
            return target.Hp - half; // dano ajustado para que o HP final seja exatamente 'half'
        }

        // Narcolepsia do Naplass: 1 chance em 32 por turno de cochilar sozinho,
        // sem exigir alvo ou linha de visao (igual ao jogo original - ver
        // start_naplass_status_action.c no decomp). Reaproveita o gate generico
        // de imunidade a status em Status(), entao qualquer talento de
        // Sleep-proof que o Naplass venha a ter no futuro continua funcionando.
        private void NaplassNarcolepsy(ActorRecord actor, Vector2Int cell)
        {
            SpawnFx(_fxMagic, CellPosition(cell));
            var name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} nods off.", $"{name} cochilou."));
            Status(actor, StatusId.SLEEP, 4);
        }

        private void Dive(ActorRecord actor, GameObject view, Vector2Int cell)
        {
            var renderers = Array.FindAll(view.GetComponentsInChildren<Renderer>(), renderer => renderer.enabled);
            foreach (var renderer in renderers) renderer.enabled = false;
            _submergedActors[actor] = (view, renderers);
            // Reimagined: a black puddle with the periscope up marks where it is (added after the renderer list so it stays visible).
            UBoatPuddleView.Create(view.transform, CellPosition(cell) - Vector3.up * 0.55f);
            SpawnFx(_fxMagic, CellPosition(cell));
            var name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} dives underground.", $"{name} mergulhou no chão."));
        }

        private void Surface(ActorRecord actor, Vector2Int cell)
        {
            if (!_submergedActors.Remove(actor, out var dive)) return;
            foreach (var renderer in dive.Renderers)
                if (renderer) renderer.enabled = true;
            if (dive.View) UBoatPuddleView.Remove(dive.View.transform);
            SpawnFx(_fxMagic, CellPosition(cell));
            var name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} surfaces.", $"{name} emergiu."));
        }

        private bool IsOpenSpeciesTile(Vector2Int cell) =>
            InsideMap(cell) && !_walls.Contains(cell) && !_npcCells.Contains(cell) && cell != _stairCell &&
            !BellCellOccupied(cell) && !IsSacredTile(cell) && !_itemMarkers.ContainsKey(cell) &&
            (!_hasLoot || cell != _lootCell);

        private bool CanCreateRockAt(Vector2Int from, Vector2Int direction) =>
            direction != Vector2Int.zero && HasThrowPassage(from, direction) && IsOpenSpeciesTile(from + direction);

        // Pedra do Volcano (monstro 0x36), 4 MP.
        private bool TryQueueSpeciesObstacle(ActorRecord actor, GameObject view, Vector2Int from, Vector2Int direction)
        {
            var cell = from + direction;
            int cost = ConservedMpCost(actor, RockMpCost) * (_doubleMpCost.ContainsKey(actor) ? 2 : 1);
            if (!CanCreateRockAt(from, direction) ||
                // Retail never compares MP with the cost (spend_actor_mp only needs MP left); only a player-ordered familiar must afford it.
                (!_mpProtection.ContainsKey(actor) && (CreatureIndexOf(actor) >= 0 ? actor.MpRaw == 0 : actor.MpRaw < cost)) ||
                _pendingRocks.Exists(pending => pending.Cell == cell)) return false;
            _pendingRocks.Add((actor, cell));
            QueueMonsterSpriteAction(view, direction, casting: true, sound: (RetailSfx)0x80C);
            return true;
        }

        private void ResolveSpeciesObstacles()
        {
            foreach (var (caster, cell) in _pendingRocks)
            {
                if (!IsOpenSpeciesTile(cell)) continue;
                if (_creatures.Count + _thrownEggs.Count >= SpeciesSpawnLimit ||
                    !SpendMonsterMp(caster, RockMpCost)) continue;
                var name = TowerCombatName(caster);
                if (caster == _snowBlue || caster == _snowRed)
                {
                    RaiseSpellBlock(cell, caster.Level, 1);
                    AddSpeciesMessage(T($"{name} created an ice block.", $"{name} criou um bloco de gelo."));
                    continue;
                }
                var actor = CreateTowerEnemy((MonsterSpecies)RockSpecies, 1, allowSpawnSleep: false);
                actor.MaxHp = actor.Hp = AttributeByte(actor.MaxHp + caster.Level * 2 + RollSpawnRange(4));
                SetActorCell(actor, cell);
                var view = CreateMarker(cell, "Volcano Rock", _wallMaterial, PrimitiveType.Sphere, 0.78f, 0.39f);
                view.AddComponent<TowerObstacleArtView>().Initialize(false, heat: true);
                SpellRockView.Attach(view, "VolcanoRock", .39f, classicOnly: true);
                SpellGlow.Attach(view, new Color(1f, .36f, .1f), .5f, 2.8f, flicker: .1f);
                _creatures.Add(new CreatureState { Actor = actor, Cell = cell, Health = actor.Hp, View = view });
                SpawnFx(AssetMode.Load<GameObject>("FX/FX_Smoke"), CellPosition(cell) + Vector3.up * 0.4f);
                AddSpeciesMessage(T($"{name} created a rock.", $"{name} criou uma pedra."));
            }
            _pendingRocks.Clear();
            ResolveSpeciesEffects();
        }

        private GameObject CreateIceView(Vector2Int cell, string objectName, out float lift)
        {
            lift = 0.5f;
            var prefab = RegisteredMonsterPrefab(IceWallSpecies);
            if (prefab)
            {
                var registered = Spawn(prefab, cell, objectName);
                registered.AddComponent<GlacierIceArtView>().Configure();
                return registered;
            }
            // The retail sprite is not decoded yet. Keep the ice distinct from the rock and floor.
            var position = CellPosition(cell) + Vector3.up * 0.45f;
            var view = CreatePrimitive(PrimitiveType.Cube, objectName, position,
                new Vector3(0.82f, 0.90f, 0.76f), null, false);
            var tint = new MaterialPropertyBlock();
            var iceColor = new Color(0.43f, 0.76f, 0.96f);
            tint.SetColor("_BaseColor", iceColor);
            tint.SetColor("_Color", iceColor);
            view.GetComponent<Renderer>().SetPropertyBlock(tint);
            // CellPosition includes Koh's .55 foot offset; ground the HD mesh only.
            view.AddComponent<TowerObstacleArtView>().Initialize(true, -0.55f);
            SpellGlow.Attach(view, new Color(.36f, .74f, 1f), .28f, 2.6f);
            return view;
        }

        private void RevealStarGlassesTargets(bool revealMap = false)
        {
            if (revealMap) _starMapRevealed = true;
            _seeMonsters = _seeElevator = true;
            RevealAllInvisible();
            ActivateSeeAllLoupe();
            RevealTowerTraps();
        }

        private bool TryScoutTowerFloor(ActorRecord actor, GameObject view, Vector2Int direction)
        {
            const int cost = 16 * 256;
            int effectiveCost = ConservedMpCost(actor, cost) * (_doubleMpCost.ContainsKey(actor) ? 2 : 1);
            if ((!_mpProtection.ContainsKey(actor) && actor.MpRaw < effectiveCost) ||
                !SpendMonsterMp(actor, cost)) return false;
            QueueMonsterSpriteAction(view, direction, casting: true);
            RevealStarGlassesTargets(revealMap: true);
            DiscoverMinimapItems();
            UpdateMinimap();
            string name = TowerCombatName(actor);
            AddSpeciesMessage(T($"{name} scouted the floor.", $"{name} explorou o andar."));
            return true;
        }

        private bool TryRecycleThrownItem(ActorRecord target, Vector2Int impact)
        {
            if (target == null || target.Species != (byte)MonsterSpecies.BARONG || target.Hp == 0 ||
                MonsterExhausted(target) || IsFrog(target)) return false;

            // Recycle is triggered by the impact even with less than 5 MP remaining.
            SpendMonsterMp(target, 5 * 256);
            _barongRecycleLevel = target.Level;
            var item = RollBarongItem();
            if (item == null) return true;
            var landing = BarongSpitCell(target, impact);
            if (DropTowerReward(landing, item))
            {
                SpawnFx(_fxMagic, CellPosition(landing));
                string name = TowerCombatName(target);
                string itemName = InventoryItemName(item);
                AddSpeciesMessage(T($"{name} spat out {itemName}.", $"{name} cuspiu {itemName}."));
            }
            else AddSpeciesMessage(T("There is no room for the recycled item.", "Não há espaço para o item reciclado."));
            return true;
        }

        // Owner rule (2026-12-25): in front of the Barong first, then the tiles around it, turning away from the front.
        private Vector2Int BarongSpitCell(ActorRecord barong, Vector2Int from)
        {
            // The side its sprite is turned to.
            int index = CreatureIndexOf(barong);
            var sprite = index >= 0 && _creatures[index].View
                ? _creatures[index].View.GetComponentInChildren<MonsterTurnSpriteView>() : null;
            var facing = sprite ? sprite.Facing : Vector2.zero;
            int front = facing == Vector2.zero ? CurrentHeading(barong)
                : RoundedHeading(Vector2Int.zero, Vector2Int.RoundToInt(facing.normalized * 8f)).Heading;
            foreach (int turn in HeadingTurns)
            {
                var cell = from + HeadingStep(front + turn);
                if (cell != _playerCell && CanStrike(from, cell) && CanPlaceInventoryItem(cell) && !_walls.Contains(cell) &&
                    _towerItemTraps?.GetItemAt(cell) == null && CreatureAt(cell) < 0 && !BellCellOccupied(cell)) return cell;
            }
            return from;
        }

        private DungeonItemEntry RollBarongItem()
        {
            // barong/select_random_replacement_item.c: category then subtype, 16 attempts.
            // SLUS_006.14 category groups RAM0x80073414, each definition 20 bytes, flags&0x10 excluded.
            for (int attempt = 0; attempt < 16; attempt++)
            {
                int kind = 1 + RollSpawnRange(19);
                int count = BarongCategoryCounts[kind];
                if (count <= 1 || kind is 14 or 18) continue;
                int subtype = 1 + RollSpawnRange(count - 1);
                bool excluded = false;
                foreach (int id in BarongExcluded[kind]) if (id == subtype) { excluded = true; break; }
                if (excluded) continue;
                sbyte param = kind == ItemKind.Ball ? (subtype == 17 ? (sbyte)1 :
                    (sbyte)((_barongRecycleLevel + 15) / 16)) : (sbyte)0;
                var (outKind, outId) = SecondTowerItems.RemapRetailItem((byte)kind, (byte)subtype);
                return new DungeonItemEntry(outId, outKind, param, kind == ItemKind.Ball ? (byte)0x80 : (byte)0);
            }
            return null;
        }
        private int _barongRecycleLevel = 1;
        private static readonly byte[] BarongCategoryCounts = { 0, 16, 11, 11, 18, 8, 4, 4, 3, 6, 4, 6, 10, 8, 4, 16, 10, 12, 64, 64 };
        private static readonly int[][] BarongExcluded = {
            new int[] {  },
            new int[] { 1, 8 },
            new int[] { 9 },
            new int[] {  },
            new int[] { 10, 15, 16 },
            new int[] {  },
            new int[] {  },
            new int[] {  },
            new int[] {  },
            new int[] { 3 },
            new int[] {  },
            new int[] { 1, 2, 3, 4, 5 },
            new int[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            new int[] { 1, 2, 3, 4, 5, 6, 7 },
            new int[] { 1, 2, 3 },
            new int[] { 11, 12 },
            new int[] {  },
            new int[] {  },
            new int[] {  },
            new int[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63 },
        };

        private void AddSpeciesMessage(string message) =>
            _speciesActionMessages = JoinTowerMessages(_speciesActionMessages, message);

        private void ResetSpeciesActions()
        {
            ClearSpecialEffectPresentations(cancel: true);
            _redCollarThief = _blueCollarThief = null;
            _actorMinds.Clear();
            _submergedActors.Clear();
            _speciesAiRolls.Clear();
            _pendingRocks.Clear();
            _pendingSpeciesEffects.Clear();
            _pendingIceBoulders.Clear();
            ResetBossAbilities();
            _manoevaDisguised.Clear();
            _manoevaCopied.Clear();
            _manoevaForms.Clear();
            _manoevaSprites.Clear();
            _berserkActors.Clear();
            _curledActors.Clear();
            _coveringActors.Clear();
            _jinxedActors.Clear();
            _drainedActors.Clear();
            _boingEvasion.Clear();
            _rage.Clear();
            _hardback.Clear();
            _pendingDrain.Clear();
            _monsterMirrors.Clear();
            _huntedThisPhase.Clear();
            _invisibleActors.Clear();
            _viperCarriedEgg.Clear();
            _enemyStolenItems.Clear();
            _pendingEnemyThefts.Clear();
            _thiefFollowUps.Clear();
            _thiefMidCells.Clear();
            _speciesActionMessages = null;
        }
    }
}
