using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static readonly int[] BallSpellIds =
        {
            0, 1, 4, 7, 10, 13, 17, 20, 23, 26, 29, 33, 36, 39, 42, 45, 44, 49, GoldStormSpell, BoingSpell, FlashSpell, JinxSpell
        };
        private const int FireWallSpell = 16;
        private const int FireWallSpecies = 51;
        private const int AcidRainSpell = 49;
        // Tao's Adventure (DS), "Lv. 3 Spell. Cures all status ailments.": Croakkel's spell, one form for all elements.
        // The Golden Orb teaches Heelan's Gold Storm.
        private const int GoldStormSpell = 51, GoldStormFamily = 19;
        private const int SalalSpell = 50, SalalFamily = 18; // 17 = no spell (QueueSpellCue)
        private static sbyte WallProtectionStatus(int spell) => spell switch
        {
            FireWallSpell => StatusId.FIRE_PROTECT,
            18 => StatusId.WIND_PROTECT,
            _ => StatusId.WATER_PROTECT
        };

        private static int SpellFamily(int spell) => spell is >= 1 and <= 48 ? (spell - 1) / 3 : spell == 49 ? 16 : spell == SalalSpell ? SalalFamily : spell is >= GoldStormSpell and <= CutterSpell ? GoldStormFamily + spell - GoldStormSpell : -1;
        private static int DirectSpellPower(int spell) => SpellFamily(spell) switch
        {
            0 => 16, // Breath
            1 => spell == 5 ? 10 : 8, // Sled (NeaSled hits harder)
            2 => 10, // Brid
            3 => 19, // Rise
            14 => 24, // LoGrave and its elemental variants
            16 => 32, _ => 0
        };

        // NTSC spell_mp_costs at 0x800DD880. One MP is 256 internal units.
        private static readonly byte[] SpellMpByFamily = { 12, 8, 10, 16, 8, 8, 8, 6, 10, 16, 8, 12, 10, 9, 12, 20, 32, 0, 12 };
        private static int NativeSpellCost(int spell)
        {
            int family = SpellFamily(spell);
            if (family < 0) return 0;
            if (IsBoostSpell(spell)) return BoostMp * 256;
            if (spell == GoldStormSpell) return GoldStormMp * 256;
            if (spell == CutterSpell) return Cutter.Mp * 256;
            if (family >= SpellMpByFamily.Length) return 0;
            return SpellMpByFamily[family] * 256; // base cost, see ConservedMpCost
        }

        private static int BallSpellLevel(int charges) => Mathf.Clamp(charges / 10, 0, 99);
        private static int EffectiveSpellLevel(ActorRecord caster, int level) =>
            Mathf.Clamp(HasTalent(caster, 128) ? level * 2 : level, 0, 99);
        private static sbyte DirectSpellStatus(int spell) => SpellFamily(spell) switch
        {
            4 => StatusId.POISON, 10 => (spell - 1) % 3 == 2 ? StatusId.BLIND : StatusId.CONFUSION, 11 => StatusId.PARALYSIS,
            12 => StatusId.SLEEP, _ => 0
        };

        private sealed class SpellCue
        {
            public MonsterTurnSpriteView BreathCaster;
            public Vector3 From, To;
            public Vector3? ReflectFrom;
            public bool FireWall, CycloneSmoke, FireArt, TargetArt;
            public Enchantment EnchantmentArt;
            public bool FallingDrop, Direct;
            public int Family, Variant;
            public Color Color;
            public string Impact;
            public float Travel, Delay;
            public Vector3 LightCentre;
            public float LightPower, LightRadius;

            public void Illuminate(Vector3 position, float charge, float impact = -1f)
            {
                if (!AssetMode.IsReimagined) return;
                LightCentre = position + Vector3.up * .24f;
                float peak = FallingDrop ? .64f : Mix ? 1.24f : 1.05f;
                float pulse = impact < 0f ? .52f * Mathf.SmoothStep(0f, 1f, charge)
                    : Mathf.SmoothStep(1f, 0f, impact);
                LightPower = peak * pulse;
                LightRadius = (FallingDrop ? 2.5f : 3.3f) + 1.2f * pulse;
            }
            public SpriteRenderer Orb;
            public MeshRenderer Wall;
            public SpellShape Shape;
            public bool HitShown, ReflectionShown, Sounded;
            public bool ResidueShown, SealShown;
            public int Sound; // original recording (SpellSound.cs), 0 = none
            public Vector3? MixSource;
            public Vector2Int MixDirection;
            public int MixPalette;
            public int Element = -1;   // caster element, for the Reimagined particles (SpellVfx.cs)
            public bool Mix, MixSword;  // Koh's mix magic, and whether he holds a sword (else a wand)
        }

        private readonly Stack<SpellCue> _rainCues = new(32);
        private readonly Stack<SpriteRenderer[]> _impactBuffers = new(8);
        private readonly List<SpellCue> _spellCues = new();
        private Action _spellImpactAction;
        private Sprite _spellOrbSprite;
        private Texture2D _spellOrbTexture;
        private Sprite _softOrbSprite;
        private Texture2D _softOrbTexture;
        private bool _spellPresentationStarted;
        private readonly HashSet<Vector3> _windOrigins = new();

        private static bool HasFlyingProjectile(SpellCue cue) =>
            !cue.Direct && !cue.TargetArt && !cue.FallingDrop && !cue.CycloneSmoke && !cue.MixSource.HasValue &&
            (cue.From.x != cue.To.x || cue.From.z != cue.To.z || cue.ReflectFrom.HasValue) && cue.Travel > 0f;
        private float _spellElapsed;
        private string _messageBeforeSpellResolution;
        private bool _kohMixingThisTurn;
        private Texture2D _swordMixtureAtlas;
        private Sprite[,] _swordMixtureFrames;
        private Texture2D _swordMixtureHdAtlas;
        private Sprite[,] _swordMixtureHdFrames;

        private enum Mixture { None, Sword, Wave, Blade, Summon, Area, DarkWave }

        // Owner-supplied FenLupis chart: Documentation/References/SpellMixtureReference.png.
        // Dark Wave is absent from that chart; its cost comes from the native alternate_spell_mp_costs table
        // (DUNGEON.BIN foff 1016148, spells 46-48 = 32, shifted by 6 = 2048 raw = 8 MP). The chart's Wall/Mirror 0.5 MP
        // differs from the native 3<<6 = 0.75 MP; the chart value is kept pending the owner's decision.
        private static (Mixture Type, int Cost) MixtureFor(int spell) => SpellFamily(spell) switch
        {
            0 or 1 or 2 or 3 or 8 or 9 => (Mixture.Sword, 128),
            4 or 13 => (Mixture.Wave, 192),
            14 => (Mixture.Wave, 1024),
            5 or 6 => (Mixture.Blade, 128),
            7 => (Mixture.Summon, 512),
            10 or 11 or 12 or GoldStormFamily => (Mixture.Area, 1024), // Heelan had LoSleep (39, family 12) before Gold Storm became its native spell
            15 => (Mixture.DarkWave, 2048),
            _ => (Mixture.None, 0)
        };

        private static string MixtureName(Mixture type, int element, bool armed) => type switch
        {
            Mixture.Sword when element == Element.Water => armed ? "Blizzard Sword" : "Ice Finger",
            Mixture.Sword when element == Element.Wind => armed ? "Wind Cutter" : "Thunder Finger",
            Mixture.Sword => armed ? "Flame Sword" : "Flay Finger",
            Mixture.Wave => element == Element.Water ? "Snow Wave" : element == Element.Wind ? "Thunder Wave" : "Heat Wave",
            Mixture.Blade => element == Element.Water ? "Aqua Blade" : element == Element.Wind ? "Thunder Blade" : "Burning Blade",
            Mixture.Summon => element == Element.Water ? "Snow Shot" : element == Element.Wind ? "Gaia Shoot" : "Fire Shot",
            Mixture.DarkWave => "Dark Wave",
            _ => element == Element.Water ? "Aqua Wheel" : element == Element.Wind ? "Earth Shaker" : "Mt. Burn"
        };

        // Hidden species spells are not learned spells and cannot enable Mix Magic.
        private int FamiliarMixSpell(ActorRecord actor)
        {
            if (actor == null) return 0;
            FillFamiliarSpellList(actor, _familiarAiSpells);
            foreach (var known in _familiarAiSpells)
                if (MixtureFor(known.Spell).Type != Mixture.None) return known.Spell;
            return 0;
        }

        private ActorRecord CastFamiliarMixForAttack()
        {
            var blue = _blueCollarAlly;
            // One mixture replaces Koh's strike. Try explicit orders before automatic Mix Magic, red then blue.
            return TryFamiliarMixForAttack(_familiarActor, _familiar, _familiarCell, manual: true) ??
                TryFamiliarMixForAttack(blue?.Actor, blue?.View, blue?.Cell ?? default, manual: true) ??
                TryFamiliarMixForAttack(_familiarActor, _familiar, _familiarCell, manual: false) ??
                TryFamiliarMixForAttack(blue?.Actor, blue?.View, blue?.Cell ?? default, manual: false);
        }

        private ActorRecord TryFamiliarMixForAttack(ActorRecord actor, GameObject view, Vector2Int from, bool manual)
        {
            if (!view || actor == null) return null;
            bool hasOrder = _pendingFamiliarCommands.TryGetValue(actor, out var order);
            bool wantsMix = manual ? hasOrder && order.Order == ManualOrder.Assist :
                !hasOrder && (actor != _familiarActor || !_familiarWaiting) &&
                OrdersFor(actor) is { } orders &&
                // Retail "back up with magic" joins Koh's strike with a mixture too.
                orders.MovementOverride == 0 && (orders.Ai is FamiliarAi.MixMagic or FamiliarAi.Support);
            return wantsMix && TryCastSelectedMixMagic(actor, view, from, manual ? OrderedFamiliarSpell(actor) : RandomFamiliarMixSpell(actor)) ? actor : null;
        }

        private bool TryCastMixMagic(ActorRecord actor, GameObject view, Vector2Int from) =>
            TryCastSelectedMixMagic(actor, view, from, FamiliarMixSpell(actor));

        private bool TryCastSelectedMixMagic(ActorRecord actor, GameObject view, Vector2Int from, int spell)
        {
            // A one-turn command owns this familiar's action. Enforce this at execution
            // as well as selection, so no mixture entry point can add a second action.
            if (actor == null || (_pendingFamiliarCommands.TryGetValue(actor, out var command) &&
                command.Order != ManualOrder.Assist)) return false;
            var origin = _playerCell;
            if (_kohMixingThisTurn || spell == 0 || actor.Hp == 0 || !CanCastMagic(actor) || IsSubmerged(actor) ||
                SlowBlocksAction(actor) || Combat.HasStatus(actor, StatusId.CONFUSION) ||
                (actor == _familiarActor && _landingFamiliar) || IsFamiliarLost(actor) || Distance(from, origin) > 2 ||
                KohSkipsAction || IsFrog(_playerActor) || _carriedView || !FamiliarHasSight(from, origin)) return false;
            var (type, cost) = MixtureFor(spell);
            if ((actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor)) ||
                !SpendMonsterMp(actor, cost)) return false;

            int level = actor.Level;
            for (int slot = 0; slot < MaxFamiliarSpells; slot++)
            {
                int offset = SpellSlotOffset(slot);
                if (actor.U8(offset) != spell) continue;
                level = Mathf.Max(1, actor.U8(offset + 1));
                break;
            }
            if (actor.Spells != null)
                foreach (var known in actor.Spells)
                {
                    if (known == null || SpellFamily(known.SpellId) != SpellFamily(spell)) continue;
                    level = known.StoredLevel;
                    break;
                }
            level = EffectiveSpellLevel(actor, level);
            int element = MixSpellElement(spell, actor);
            _mixtureSpell = SpellForElement(spell == GoldStormSpell ? 39 : spell, element);
            var direction = _towerFacing;
            var front = origin + direction;
            // Koh swings his own weapon: the front cell follows the strike rule (CanStrike). The line-of-sight test
            // refused diagonals beside a hole or a low step, and then the mixture ate a hit that would have landed.
            bool strikeFront = CanStrike(origin, front);
            bool canHitFront = strikeFront || FamiliarHasSight(origin, front);
            int adjacent = strikeFront ? CreatureAt(front) : -1;
            var weapon = CombatGear(_playerActor, false);
            byte wand = weapon?.Kind == ItemSystem.Kind.Wand ? weapon.Subtype : (byte)0;

            _kohMixingThisTurn = true;
            string name = MixtureName(type, element, weapon != null);
            _message = T($"Koh uses {name}.", $"Koh usa {name}.");
            QueueMonsterSpriteAction(view, origin - from, casting: true);
            RevertManoevaDisguise(actor);

            // Clay Halo: Dark Wave mixture defeats enemies in the 3x3 block ahead.
            if (type == Mixture.DarkWave)
            {
                var center = origin + direction * 2;
                for (int i = 0; i < _creatures.Count; i++)
                {
                    var creature = _creatures[i];
                    if (Mathf.Abs(creature.Cell.x - center.x) > 1 || Mathf.Abs(creature.Cell.y - center.y) > 1 ||
                        creature.Health <= 0) continue;
                    if (creature.Boss) { ShowBossImmunity(creature.Actor); continue; }
                    QueueCreatureDamage(_playerActor, i, creature.Health, element: element);
                }
                QueueElementalMixtureCue(element, center, center);
                if (AssetMode.IsReimagined)
                {
                    var darkPos = CellPosition(center) + Vector3.up * 0.5f;
                    var darkViolet = new Color(0.72f, 0.24f, 1f);
                    AddDetail(darkPos, Detail.Finisher, darkViolet, 0.72f);
                    if (isActiveAndEnabled) StartCoroutine(SpellLightFlash(darkPos, darkViolet, 2.6f));
                    ShakeCamera(0.13f, 0.28f);
                }
                return true;
            }

            if (type is Mixture.Sword or Mixture.Blade ||
                (type == Mixture.Wave && adjacent >= 0))
            {
                QueueSwordMixtureCue(element, from, origin, canHitFront ? front : origin, direction);
                int damage = 0;
                if (adjacent >= 0)
                {
                    var target = _creatures[adjacent].Actor;
                    damage = WithItemCombatEffects(_playerActor, PlayerWeaponDamage(), target, origin, front, element,
                        type == Mixture.Sword ? level : 0);
                    QueueCreatureDamage(_playerActor, adjacent, damage, wand, element, contact: type == Mixture.Sword);
                    if (type == Mixture.Blade && damage > 0 && element != Element.Water)
                    {
                        // update_attached_effect_state.c: chance (128 + level) / luck, level / 4 + 16 (blind) or + 2 (paralysis).
                        sbyte status = element == Element.Wind ? StatusId.PARALYSIS : StatusId.BLIND;
                        _spellImpactAction += () =>
                        {
                            if (target.Hp == 0 || !SpellHits(target, 128 + level) ||
                                status == StatusId.PARALYSIS && Combat.HasStatus(target, status)) return;
                            Status(target, status, (sbyte)(level / 4 + (status == StatusId.BLIND ? 16 : 2) + RollActorRange(4)), exactTurns: true);
                        };
                    }
                }
                if (type == Mixture.Blade && element == Element.Water && adjacent >= 0)
                {
                    QueueElementalMixtureCue(element, front, front, delay: 0.44f);
                    HitMixtureTarget(adjacent, origin, 8, level, element);
                }
                if (type is Mixture.Sword or Mixture.Blade) return true;
            }

            if (type == Mixture.Summon && element == Element.Water)
            {
                int room = BellRoomAt(origin);
                if (room >= 0) HitMixtureArea(origin, origin, 0, room, 12, level, element);
                else if (adjacent >= 0) HitMixtureTarget(adjacent, origin, 12, level, element);
                QueueElementalMixtureCue(element, origin, origin);
                return true;
            }

            if (type is Mixture.Wave or Mixture.Summon)
            {
                var end = origin;
                int target = -1;
                bool stopOnEnemy = type == Mixture.Wave || element == Element.Water;
                for (int step = 1; step <= 8; step++)
                {
                    var next = origin + direction * step;
                    if (!FamiliarHasSight(end, next) ||
                        (type == Mixture.Summon && element != Element.Water && TowerTileHeight(next) != TowerTileHeight(origin)))
                        break;
                    end = next;
                    target = CreatureAt(end);
                    if (stopOnEnemy && target >= 0) break;
                    if (!stopOnEnemy && target >= 0) HitMixtureTarget(target, origin, 12, level, element);
                }
                float delay = type == Mixture.Wave && adjacent >= 0 ? 0.44f : 0f;
                QueueElementalMixtureCue(element, origin, end, delay);
                if (type == Mixture.Wave && target >= 0)
                    HitMixtureTarget(target, origin, 10, level, element);
                return true;
            }

            if (element == Element.Fire)
            {
                var center = origin;
                HitMixtureArea(origin, center, 3, -1, 16, level, element);
                QueueElementalMixtureCue(element, origin, origin);
            }
            else
            {
                int room = BellRoomAt(origin);
                if (room >= 0) HitMixtureArea(origin, origin, 0, room, 16, level, element);
                else if (adjacent >= 0) HitMixtureTarget(adjacent, origin, 16, level, element);
                var impactCell = room < 0 && adjacent >= 0 ? front : origin;
                QueueElementalMixtureCue(element, impactCell, impactCell);
            }
            return true;
        }

        private void HitMixtureArea(Vector2Int origin, Vector2Int center, int radius, int room,
            int power, int level, int element)
        {
            for (int i = 0; i < _creatures.Count; i++)
            {
                var cell = _creatures[i].Cell;
                if (room >= 0 ? BellRoomAt(cell) != room :
                    Mathf.Abs(cell.x - center.x) > radius || Mathf.Abs(cell.y - center.y) > radius) continue;
                HitMixtureTarget(i, origin, power, level, element);
                QueueElementalMixtureCue(element, cell, cell);
            }
        }

        private void HitMixtureTarget(int enemy, Vector2Int origin, int power, int level, int element)
        {
            var creature = _creatures[enemy];
            if (creature.Health <= 0) return;
            int damage = SpellOrImpactDamage(creature.Actor, power, level, MixtureElements(element), _playerActor);
            QueueCreatureDamage(_playerActor, enemy, damage, element: element);
        }

        private static (Color Color, string Impact) MixtureArt(int element) => element switch
        {
            Element.Water => (new Color(0.36f, 0.78f, 1f), "FX_Water"),
            Element.Wind => (new Color(0.60f, 1f, 0.48f), "FX_Lightning"),
            _ => (new Color(1f, 0.43f, 0.12f), "FX_Fire")
        };

        private void QueueElementalMixtureCue(int element, Vector2Int origin, Vector2Int end, float delay = 0f)
        {
            var (color, impact) = MixtureArt(element);
            _spellCues.Add(new SpellCue
            {
                Direct = origin == end,
                From = CellPosition(origin) + Vector3.up * 0.36f,
                To = CellPosition(end) + Vector3.up * 0.36f,
                Color = color, Impact = impact, Delay = delay, Element = element, Mix = true, Sound = MixtureSoundOffset + _mixtureSpell,
                MixSword = CombatGear(_playerActor, false)?.Kind == ItemSystem.Kind.Sword,
                Travel = Mathf.Clamp(0.23f + Distance(origin, end) * 0.08f, 0.23f, 1.05f)
            });
        }

        private void QueueSwordMixtureCue(int element, Vector2Int familiar, Vector2Int koh, Vector2Int target, Vector2Int direction)
        {
            int palette = element == Element.Water ? 1 : element == Element.Wind ? 2 : 0;
            var (color, impact) = MixtureArt(element);
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(koh) + Vector3.up * 0.52f,
                To = CellPosition(target) + Vector3.up * 0.36f,
                MixSource = CellPosition(familiar) + Vector3.up * 0.40f,
                MixDirection = direction,
                MixPalette = palette,
                Element = element, Mix = true, Sound = MixtureSoundOffset + _mixtureSpell,
                MixSword = CombatGear(_playerActor, false)?.Kind == ItemSystem.Kind.Sword,
                Color = color,
                Impact = impact,
                Travel = 0.28f
            });
        }

        private MonsterTurnSpriteView FindBreathCaster(Vector2Int origin)
        {
            for (int i = _monsterSpriteActions.Count - 1; i >= 0; i--)
            {
                var view = _monsterSpriteActions[i].View;
                if (!view || !view.CastingHdDragon) continue;
                var at = view.transform.position;
                if (Mathf.RoundToInt(at.x) == origin.x && Mathf.RoundToInt(at.z) == origin.y) return view;
            }
            return null;
        }

        private void QueueSpellCue(int spell, int element, Vector2Int origin, Vector2Int destination,
            Vector2Int? reflectFrom = null, bool cycloneSmoke = false, bool pillarBall = false, bool confuse = false)
        {
            int family = spell > 0 ? SpellFamily(spell) : 17;
            if (family == SalalFamily) family = 8; // drawn like the healing spells
            if (IsBoostSpell(spell)) family = 5; // Rage like the wall of fire, Hardback like the wall of water
            if (family == JinxFamily) family = 10; // and the curse like the blinding ones
            // Familias 0,1,2,3,6,7,8,9,13,14,15,16 sao todas magias elementais (fogo/agua/vento)
            // tanto na forma nativa (conjurada por um monstro) quanto na mistura manual do Koh
            // (MixtureFor/MixtureArt usam o elemento do conjurador para elas - sword, blade,
            // summon e wave sao todas elementais). Antes, varias dessas familias tinham cor e/ou
            // impacto fixos (ex: familia 8 sempre azul/agua mesmo com conjurador de fogo; familias
            // 0-3 com elemento agua/vento nao mostravam NENHUM impacto - 'impact' ficava null),
            // o que deixava a conjuracao nativa inconsistente com a mesma familia quando usada via
            // mistura manual (que sempre usa MixtureArt). Corrigido para cair no caso 'elemento do
            // conjurador' (ultimo _ do switch) em vez de forcar uma cor/impacto fixo, exceto para
            // familias que sao de fato nao-elementais: veneno (4), parede elemental (5 - identidade
            // vem do spell id, nao do elemento do conjurador, ver WallProtectionStatus), cegueira
            // (10), paralisia (11), sono (12) e o placeholder de giro sem magia (17, spell==0).
            Color color = family switch
            {
                4 => new Color(0.38f, 0.95f, 0.2f),
                5 when spell is FireWallSpell or RageSpell => MixtureArt(Element.Fire).Color,
                5 when spell == 18 => MixtureArt(Element.Wind).Color,
                5 => MixtureArt(Element.Water).Color,
                10 or 17 => new Color(0.76f, 0.38f, 1f),
                11 => new Color(1f, 0.9f, 0.35f),
                12 => new Color(0.55f, 0.56f, 1f),
                _ => element == Element.Water ? new Color(0.34f, 0.76f, 1f) :
                    element == Element.Wind ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.42f, 0.15f)
            };
            string impact = family switch
            {
                4 or 10 or 12 or 17 => "FX_Smoke",
                5 when spell is FireWallSpell or RageSpell => "FX_Fire",
                5 when spell == 18 => "FX_Lightning",
                5 => "FX_Water",
                11 => "FX_Lightning",
                _ => element == Element.Water ? "FX_Water" : element == Element.Wind ? "FX_Lightning" : "FX_Fire"
            };
            var from = CellPosition(origin) + Vector3.up * 0.3f;
            var to = CellPosition(destination) + Vector3.up * 0.3f;
            Vector3? reflection = reflectFrom.HasValue
                ? CellPosition(reflectFrom.Value) + Vector3.up * 0.3f : null;
            var enchantment = AssetMode.IsReimagined ? EnchantmentFor(spell, confuse) : Enchantment.None;
            if (enchantment == Enchantment.Confuse) color = new Color(1f,.36f,.69f);
            float distance = Vector3.Distance(from, reflection ?? to) + (reflection.HasValue ? Vector3.Distance(reflection.Value, to) : 0f);
            _spellCues.Add(new SpellCue
            {
                BreathCaster = family == 0 && !confuse && !cycloneSmoke && (reflection.HasValue || origin != destination)
                    ? FindBreathCaster(origin) : null,
                From = from, To = to, ReflectFrom = reflection, Family = family, Variant = SpellVariant(spell), Color = color, Impact = impact, Element = element, Sound = SpellSoundIndex(spell, element),
                EnchantmentArt = enchantment,
                TargetArt = enchantment != Enchantment.None || (AssetMode.IsReimagined && UsesTargetArt(spell, element, pillarBall)),
                Direct = family == 4 && !reflection.HasValue && BellRoomAt(destination) >= 0,
                FireWall = spell == FireWallSpell, CycloneSmoke = cycloneSmoke,
                Travel = Mathf.Clamp(0.30f + distance * 0.08f, 0.30f, 1.05f)
            });
        }

        private bool _acidRainActive;

        // Screen-space shower behind the HUD. The world drops below still mark actual hits.
        // Reconstructed timing and palette, independent of camera zoom and combat RNG.
        private readonly Dictionary<(string Name, bool Hd), GameObject> _impactPrefabs = new();
        private GameObject ImpactPrefab(string name)
        {
            var key = (name, AssetMode.IsReimagined);
            if (_impactPrefabs.TryGetValue(key, out var prefab) && prefab) return prefab;
            prefab = AssetMode.Load<GameObject>("FX/" + name);
            if (prefab) _impactPrefabs[key] = prefab;
            return prefab;
        }

        private Mesh _rainMesh;
        private Material _rainMaterial;
        private readonly List<Vector3> _rainVertices = new(896);
        private readonly List<Color32> _rainColors = new(896);
        private readonly List<int> _rainIndices = new(1344);

        private void ReleaseAcidRainResources()
        {
            if (_rainMesh) { Destroy(_rainMesh); _rainMesh = null; }
            if (_rainMaterial) { Destroy(_rainMaterial); _rainMaterial = null; }
        }

        private void RainRect(Rect rect, Color color)
        {
            if (color.a <= .002f) return;
            if (!_rainMaterial) { DrawHudFill(rect, color); return; }
            int i = _rainVertices.Count;
            _rainVertices.Add(new Vector3(rect.xMin, rect.yMin));
            _rainVertices.Add(new Vector3(rect.xMax, rect.yMin));
            _rainVertices.Add(new Vector3(rect.xMax, rect.yMax));
            _rainVertices.Add(new Vector3(rect.xMin, rect.yMax));
            Color32 tint = color;
            for (int j = 0; j < 4; j++) _rainColors.Add(tint);
            _rainIndices.Add(i); _rainIndices.Add(i + 1); _rainIndices.Add(i + 2);
            _rainIndices.Add(i); _rainIndices.Add(i + 2); _rainIndices.Add(i + 3);
        }

        private void DrawAcidRain(float width, float height)
        {
            if (!_acidRainActive || _area != Area.Tower || Event.current.type != EventType.Repaint) return;
            float time = _spellElapsed;
            float fade = Mathf.SmoothStep(0f, 1f, time / .18f) * Mathf.SmoothStep(0f, 1f, (1f - time) / .27f);
            if (fade <= 0f) return;
            DrawHudFill(new Rect(0, 0, width, height), new Color(.012f, .028f, .05f, .54f * fade));

            if (!_rainMaterial)
            {
                var shader = AssetMode.Load<Shader>("AcidRainOverlay");
                if (shader && shader.isSupported)
                    _rainMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            _rainVertices.Clear();
            _rainColors.Clear();
            _rainIndices.Clear();
            int count = MobileProfile.Active
                ? Mathf.Clamp(Mathf.RoundToInt(width * height / 9000f), 32, 64)
                : Mathf.Clamp(Mathf.RoundToInt(width * height / 5400f), 48, 112);
            for (int i = 0; i < count; i++)
            {
                float depth = (i % 3) * .5f;
                float speed = 1.8f + depth * 1.2f + (i % 7) * .05f;
                float cycle = time * speed + Mathf.Repeat(i * .438579f, 1f);
                float x = width * Mathf.Repeat(i * .618034f + Mathf.Floor(cycle) * .317f, 1f);
                float ground = height * (.32f + .68f * Mathf.Repeat(i * .754878f, 1f));
                float progress = Mathf.Repeat(cycle, 1f);
                float alpha = fade * (.38f + depth * .56f);
                float size = 1.2f + depth * 1.6f;
                if (progress < .85f)
                {
                    float y = ground * progress / .85f;
                    float length = size * 8f;
                    RainRect(new Rect(x, y - length, size, length), new Color(.53f, 1f, .36f, alpha * .48f));
                    RainRect(new Rect(x, y - size * 2f, size, size * 2f), new Color(.88f, 1f, .65f, alpha));
                }
                else
                {
                    float ripple = (progress - .85f) / .15f;
                    float radius = size * (1f + ripple * 3f);
                    RainRect(new Rect(x - radius, ground, 2f * radius, size * .65f),
                        new Color(.72f, 1f, .46f, alpha * (1f - ripple)));
                }
            }
            if (!_rainMaterial || _rainVertices.Count == 0) return;
            if (!_rainMesh)
            {
                _rainMesh = new Mesh { name = "Acid rain overlay", hideFlags = HideFlags.HideAndDontSave };
                _rainMesh.MarkDynamic();
            }
            const UnityEngine.Rendering.MeshUpdateFlags rainFlags =
                UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices |
                UnityEngine.Rendering.MeshUpdateFlags.DontNotifyMeshUsers |
                UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;
            _rainMesh.Clear(keepVertexLayout: true);
            _rainMesh.SetVertices(_rainVertices, 0, _rainVertices.Count, rainFlags);
            _rainMesh.SetColors(_rainColors, 0, _rainColors.Count, rainFlags);
            _rainMesh.SetTriangles(_rainIndices, 0, false);
            GL.PushMatrix();
            try
            {
                GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
                if (_rainMaterial.SetPass(0)) Graphics.DrawMeshNow(_rainMesh, GUI.matrix);
            }
            finally { GL.PopMatrix(); }
        }

        private readonly List<Vector2Int> _acidTargets = new(24);

        private void QueueAcidRainCues(Vector2Int origin, int room)
        {
            _acidRainActive = true;
            var targets = _acidTargets;
            targets.Clear();
            foreach (var creature in _creatures)
            {
                if (creature.Health <= 0 || IsSubmerged(creature.Actor)) continue;
                if (room >= 0 && BellRoomAt(creature.Cell) != room) continue;
                if (room < 0 && Mathf.Max(Mathf.Abs(creature.Cell.x - origin.x), Mathf.Abs(creature.Cell.y - origin.y)) > 3) continue;
                targets.Add(creature.Cell);
            }

            // Keep the spell visible even when the room is empty or the caster is in a corridor.
            if (targets.Count == 0) targets.Add(origin);
            int dropLimit = MobileProfile.Active ? Mathf.Min(targets.Count, 10) : targets.Count;
            for (int i = 0; i < dropLimit; i++)
            {
                Vector3 landing = CellPosition(targets[i]) + Vector3.up * 0.3f;
                var cue = _rainCues.Count > 0 ? _rainCues.Pop() : new SpellCue();
                cue.From = landing + Vector3.up * 2.2f;
                cue.To = landing;
                cue.Family = SpellFamily(AcidRainSpell);
                cue.Element = Element.Water;
                cue.Color = new Color(0.70f, 1f, 0.58f);
                cue.Impact = "FX_Water";
                cue.Sound = AcidRainSpell;
                cue.FallingDrop = true;
                cue.Delay = (i % 5) * 0.025f;
                cue.Travel = 0.48f;
                _spellCues.Add(cue);
            }
        }

        private bool TickSpellPresentation(float deltaTime)
        {
            _spellElapsed += deltaTime;
            bool waiting = false;
            const float charge = 0.20f;
            const float impactHold = 0.32f;
            foreach (var cue in _spellCues)
            {
                cue.LightPower = 0f;
                if (AssetMode.IsReimagined && FireSequence(cue) && !cue.FireArt && cue.Shape == null && !cue.Orb)
                    cue.FireArt = EnsureFireMaterial();
                if (cue.BreathCaster && cue.BreathCaster.CastingHdDragon)
                {
                    float flight = cue.Travel * (cue.ReflectFrom.HasValue ? .5f : 1f);
                    float after = _spellElapsed - cue.Delay - charge - flight;
                    cue.BreathCaster.PresentAction(Mathf.Lerp(.5f, 1f, after / .18f));
                    if (after <= 0f) cue.From = cue.BreathCaster.DragonMouth();
                }
                if (!cue.SealShown && _spellElapsed >= cue.Delay && _spellElapsed < cue.Delay + charge)
                    BeginSpellSeal(cue);
                if (cue.MixSource.HasValue)
                {
                    waiting |= PresentSwordMixture(cue);
                    continue;
                }
                float elapsed = _spellElapsed - cue.Delay;
                if (elapsed < 0f)
                {
                    waiting = true;
                    continue;
                }
                if (cue.Direct && elapsed < charge && cue.Family != MegaFlashArt) { waiting = true; continue; }
                // Guy's Whoosh has no impact sound ID. Use the flight itself, once per origin.
                if (deltaTime != float.MaxValue && elapsed >= charge && HasFlyingProjectile(cue) && _windOrigins.Add(cue.From))
                {
                    if (!_launchWind) _launchWind = AssetMode.Load<AudioClip>("Sfx/Retail/LaunchWind");
                    if (_launchWind) PlayPlacedClip(_launchWind, .42f, cue.From);
                    else PlayRetailSound(RetailSfx.CycloneDash, .20f, cue.From);
                }
                float hitTime = cue.Direct ? charge : charge + cue.Travel;
                float endTime = hitTime + impactHold;
                // Walls and spells on the caster have no flight: they sound as they form.
                bool forms = cue.From == cue.To && !cue.ReflectFrom.HasValue || cue.Family == 5 && !cue.Mix;
                if (!cue.Sounded && elapsed >= (forms ? charge : hitTime - 0.04f))
                {
                    if (deltaTime == float.MaxValue) cue.Sounded = true; // presentation skipped
                    else PlaySpellSound(cue);
                }
                if (cue.Family != MegaFlashArt && !cue.ResidueShown && elapsed >= (forms ? charge : hitTime) && elapsed < endTime)
                    SpellResidue(cue);
                if (elapsed >= endTime)
                {
                    ReleaseSpellShape(cue);
                    if (cue.Wall) RemoveGenerated(cue.Wall.gameObject);
                    cue.Wall = null;
                    if (cue.Orb) ReturnOrb(cue.Orb);
                    cue.Orb = null;
                    continue;
                }
                waiting = true;
                if (cue.Family == 5 && !cue.Mix)
                {
                    // Use the existing time budget. Self casts need no projectile.
                    bool self = !cue.ReflectFrom.HasValue && cue.From == cue.To;
                    float arrival = self ? charge : hitTime - .16f;
                    float wallPhase = (elapsed - arrival) / (endTime - arrival);
                    if (elapsed >= arrival && PresentWall(cue, wallPhase))
                    {
                        cue.Illuminate(cue.To, 1f, wallPhase);
                        continue;
                    }
                    if (!self && elapsed > charge && elapsed < arrival)
                        elapsed = charge + (elapsed - charge) * cue.Travel / (arrival - charge);
                }
                if (cue.CycloneSmoke)
                {
                    if (elapsed >= hitTime) cue.Illuminate(cue.To, 1f, (elapsed - hitTime) / impactHold);
                    if (!cue.HitShown && elapsed >= hitTime)
                    {
                        cue.HitShown = true;
                        StartCoroutine(AnimateImpactBurst(cue.To, new Color(0.80f, 0.86f, 0.82f), swirl: true));
                    }
                    continue;
                }
                float t = cue.Direct ? 1f : Mathf.Clamp01((elapsed - charge) / cue.Travel);
                bool meteor = cue.FallingDrop && cue.Element == Element.Fire;
                Vector3 position = cue.Direct ? cue.To : Vector3.Lerp(cue.From, cue.To, meteor ? t * t : t);
                if (cue.ReflectFrom is Vector3 mirror)
                {
                    if (t < 0.5f) position = Vector3.Lerp(cue.From, mirror, t * 2f);
                    else
                    {
                        float back = Mathf.Clamp01(t * 2f - 1f);
                        if (AssetMode.IsReimagined) back = Mathf.Pow(back, 0.85f);
                        position = Vector3.Lerp(mirror, cue.To, back);
                    }
                    if (t >= 0.5f && !cue.ReflectionShown)
                    {
                        cue.ReflectionShown = true;
                        if (AssetMode.IsReimagined)
                            AddDetail(mirror, Detail.Mirror, new Color(.43f,.86f,1f), .41f);
                        else PresentImpactBurst(mirror, 0);
                    }
                }
                else if (cue.Direct || cue.FallingDrop || cue.TargetArt) { /* no arc */ }
                else if (cue.EnchantmentArt == Enchantment.Tumna) position.y += TumnaArc(t);
                else if (cue.FireArt)
                {
                    if (cue.Family == 2) position.y += .18f * Mathf.Sin(t * Mathf.PI);
                }
                else if (cue.Family == 1) position.y -= 0.35f;
                else if (cue.Family is 3 or 14 or 16)
                    position.y += Mathf.Sin(t * Mathf.PI) * (cue.Family == 3 ? 1.15f : 0.75f);
                else position.y += Mathf.Sin(t * Mathf.PI) * 0.18f;

                // Use flight time to form the effect at the destination. A mirror changes
                // the point of formation halfway through, without moving the damage tick.
                if (cue.TargetArt)
                    position = cue.ReflectFrom is Vector3 reflector && t < .5f ? reflector : cue.To;
                float hold = Mathf.Clamp01((elapsed - hitTime) / impactHold);
                float phase = cue.From == cue.To && !cue.ReflectFrom.HasValue
                    ? Mathf.Clamp01((elapsed - charge) / (endTime - charge)) : hold;
                bool landed = t >= 1f || (cue.From == cue.To && !cue.ReflectFrom.HasValue && elapsed >= charge);
                if (cue.Family == MegaFlashArt)
                {
                    // One continuous envelope and one light at the caster. No stacked point lights, HDR burst or camera shake.
                    cue.Illuminate(cue.From, elapsed / charge, elapsed >= charge ? (elapsed - charge) / (endTime - charge) : -1f);
                    PresentSpellShape(cue, cue.From, 1f, elapsed / endTime, 1f);
                    continue;
                }
                cue.Illuminate(position, elapsed / charge, landed ? phase : -1f);
                if (PresentSpellShape(cue, position, t, phase, Mathf.Clamp01(elapsed / charge))) continue;
                if (!cue.Orb)
                {
                    cue.Orb = RentOrb(cue.Color, position);
                    if (!cue.Direct && (!cue.FallingDrop || meteor)) AttachSpellTrail(cue.Orb, cue.Family, cue.Element, cue.Color);
                }
                cue.Orb.transform.position = position;
                float size = t >= 1f ? Mathf.Lerp(0.48f, 0.82f, hold) :
                    Mathf.Lerp(0.18f, cue.Family == 2 ? 0.48f : 0.34f, Mathf.Clamp01(elapsed / charge));
                cue.Orb.transform.localScale = meteor
                    ? (t < 1f ? new Vector3(.32f, .36f + .42f * t, .32f) : new Vector3(size, .2f, size))
                    : cue.FallingDrop
                    ? new Vector3(0.12f, Mathf.Lerp(0.62f, 0.28f, t), 0.12f)
                    : cue.Family switch
                    {
                        0 or 1 when t < 1f => new Vector3(size * 1.65f, size * 0.65f, size),
                        3 when t >= 1f => new Vector3(size * 0.72f, size * 2.2f, size),
                        5 or 6 when t >= 1f => new Vector3(size * 1.6f, size * 1.6f, size),
                        _ => Vector3.one * size
                    };
                float orbFade = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, hold) : hold;
                cue.Orb.color = new Color(cue.Color.r, cue.Color.g, cue.Color.b, 1f - orbFade);
                if (t >= 1f && !cue.HitShown)
                {
                    cue.HitShown = true;
                    if (cue.Family == 16 && cue.FallingDrop && AssetMode.IsReimagined)
                    {
                        var acidGreen = new Color(0.58f, 1f, 0.34f);
                        AddDetail(cue.To, Detail.Splash, acidGreen, 0.45f);
                        SpellImpactVfx(cue.To, 4, Element.Water, acidGreen, shake: false);
                    }
                    else
                        SpellImpactVfx(cue.To, cue.Family, cue.Element, cue.Color, cue.Mix, cue.MixSword);
                    if (cue.FireWall) PresentFireWall(cue.To);
                    // Keep a splash on every target. Avoid stacking the generic water
                    // prefab over the HD acid burst in crowded rooms.
                    else if (cue.Impact != null && !(AssetMode.IsReimagined && cue.FallingDrop &&
                        cue.Sound == AcidRainSpell && _acidTargets.Count > (MobileProfile.Active ? 3 : 6)))
                        SpawnFx(ImpactPrefab(cue.Impact), cue.To);
                }
            }
            if (waiting) return false;
            var impact = _spellImpactAction;
            ClearSpellPresentation();
            impact?.Invoke();
            return true;
        }

        private void PresentFireWall(Vector3 center)
        {
            var prefab = RegisteredMonsterPrefab(FireWallSpecies);
            if (prefab)
            {
                SpawnFx(prefab, center - Vector3.up * 0.3f);
                return;
            }

            // Use the project's fire particles until a renderable retail wall sprite is available.
            var fire = ImpactPrefab("FX_Fire");
            var right = _gameCamera ? _gameCamera.transform.right : Vector3.right;
            if (MobileProfile.Active)
            {
                SpawnFx(fire, center - right * 0.18f);
                SpawnFx(fire, center + right * 0.18f);
            }
            else
            {
                for (int column = -1; column <= 1; column++)
                    SpawnFx(fire, center + right * (column * 0.26f));
            }
        }

        private bool PresentSwordMixture(SpellCue cue)
        {
            const float linkDuration = 0.24f;
            const float fadeDuration = 0.24f;
            float strike = Mathf.Clamp01((_spellElapsed - linkDuration) / cue.Travel);
            if (_kohSprite) _kohSprite.PresentAttack(cue.MixDirection, strike);
            float elapsedAfterStrike = _spellElapsed - linkDuration - cue.Travel;
            if (elapsedAfterStrike >= fadeDuration)
            {
                if (cue.Orb) ReturnOrb(cue.Orb);
                cue.Orb = null;
                return false;
            }
            if (!cue.Orb) { cue.Orb = RentOrb(cue.Color, cue.MixSource.Value); AttachSpellTrail(cue.Orb, cue.Family, cue.Element, cue.Color); }
            if (_spellElapsed < linkDuration)
            {
                float link = Mathf.Clamp01(_spellElapsed / linkDuration);
                float linkEase = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, link) : link;
                cue.Orb.transform.position = Vector3.Lerp(cue.MixSource.Value, cue.From, linkEase) +
                    Vector3.up * (Mathf.Sin(link * Mathf.PI) * 0.24f);
                cue.Orb.transform.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.46f, linkEase);
                cue.Illuminate(cue.Orb.transform.position, link);
                return true;
            }

            BuildSwordMixtureSprites();
            float progress = Mathf.Clamp01((_spellElapsed - linkDuration) / (cue.Travel + fadeDuration));
            int frame = Mathf.Min(7, (int)(progress * 8f));
            var slashFrames = AssetMode.IsReimagined && _swordMixtureHdFrames != null ? _swordMixtureHdFrames : _swordMixtureFrames;
            cue.Orb.sprite = slashFrames[cue.MixPalette, frame];
            float strikeEase = AssetMode.IsReimagined ? 1f - (1f - strike) * (1f - strike) : strike;
            cue.Orb.transform.position = Vector3.Lerp(cue.From, cue.To, 0.3f + strikeEase * 0.7f);
            cue.Illuminate(cue.Orb.transform.position, 1f, strike >= .7f ? Mathf.Max(0f, elapsedAfterStrike / fadeDuration) : -1f);
            cue.Orb.transform.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.55f, strikeEase);
            if (_gameCamera)
                cue.Orb.flipX = Vector3.Dot(_gameCamera.transform.right,
                    new Vector3(cue.MixDirection.x, 0f, cue.MixDirection.y)) < 0f;
            cue.Orb.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(elapsedAfterStrike / fadeDuration));
            if (strike >= 0.7f && !cue.HitShown)
            {
                cue.HitShown = true;
                if (elapsedAfterStrike < fadeDuration) PlaySpellSound(cue);
                SpawnFx(ImpactPrefab(cue.Impact), cue.To);
                SpellResidue(cue);
                SpellImpactVfx(cue.To, 0, cue.Element, cue.Color, mix: true, sword: cue.MixSword);
                if (AssetMode.IsReimagined && isActiveAndEnabled)
                    StartCoroutine(SpellLightFlash(cue.To + Vector3.up * 0.45f, cue.Color, 2.2f));
            }
            return true;
        }

        private void BuildSwordMixtureSprites()
        {
            if (AssetMode.IsReimagined)
            {
                BuildSwordMixtureHdSprites();
                return;
            }
            if (_swordMixtureFrames != null) return;
            const int size = 32, frames = 8, palettes = 3;
            var colors = new Color32[,]
            {
                { new(205, 42, 9, 240), new(255, 138, 21, 255), new(255, 243, 153, 255) },
                { new(31, 95, 208, 240), new(76, 201, 255, 255), new(224, 250, 255, 255) },
                { new(44, 140, 65, 240), new(129, 231, 110, 255), new(234, 255, 190, 255) }
            };
            int stride = size * frames;
            var pixels = new Color32[stride * size * palettes];
            for (int palette = 0; palette < palettes; palette++)
            for (int frame = 0; frame < frames; frame++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - 14.5f, dy = y - 15.5f;
                float angle = Mathf.Atan2(dy, dx);
                float tip = -0.85f + frame * 0.32f;
                float trail = tip - angle;
                if (trail < 0f || trail > 1.85f) continue;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float wave = palette == 0 ? Mathf.Sin(angle * 14f - frame) * 0.85f :
                    palette == 1 ? Mathf.Abs(Mathf.Sin(angle * 11f)) * 1.45f : 0f;
                float edge = Mathf.Abs(radius - (12f + wave));
                float thickness = Mathf.Lerp(3.7f, 0.7f, trail / 1.85f);
                bool sparkle = edge > thickness && edge < thickness + 3f &&
                    (x * 13 + y * 7 + frame * 5) % 23 == 0;
                if (edge > thickness && !sparkle) continue;
                int shade = sparkle || edge < thickness * 0.28f ? 2 : edge < thickness * 0.65f ? 1 : 0;
                pixels[(palette * size + y) * stride + frame * size + x] = colors[palette, shade];
            }
            _swordMixtureAtlas = new Texture2D(stride, size * palettes, TextureFormat.RGBA32, false)
            {
                name = "Sword Mix Magic",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _swordMixtureAtlas.SetPixels32(pixels);
            _swordMixtureAtlas.Apply(false, true);
            _swordMixtureFrames = new Sprite[palettes, frames];
            for (int palette = 0; palette < palettes; palette++)
            for (int frame = 0; frame < frames; frame++)
                _swordMixtureFrames[palette, frame] = Sprite.Create(_swordMixtureAtlas,
                    new Rect(frame * size, palette * size, size, size), Vector2.one * 0.5f, size, 0, SpriteMeshType.FullRect);
        }

        private void BuildSwordMixtureHdSprites()
        {
            if (_swordMixtureHdFrames != null) return;
            const int size = 96, frames = 8, palettes = 3;
            var outer = new Color[] { new(0.95f, 0.22f, 0.04f), new(0.14f, 0.45f, 0.96f), new(0.18f, 0.68f, 0.30f) };
            var mid = new Color[] { new(1f, 0.60f, 0.12f), new(0.35f, 0.84f, 1f), new(0.55f, 0.96f, 0.48f) };
            var core = new Color[] { new(1f, 0.97f, 0.72f), new(0.92f, 0.99f, 1f), new(0.94f, 1f, 0.80f) };
            int stride = size * frames;
            var pixels = new Color32[stride * size * palettes];
            for (int palette = 0; palette < palettes; palette++)
            for (int frame = 0; frame < frames; frame++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - 43.5f) / 3f, dy = (y - 46.5f) / 3f;
                float angle = Mathf.Atan2(dy, dx);
                float tip = -0.85f + frame * 0.32f;
                float trail = tip - angle;
                if (trail < 0f || trail > 1.9f) continue;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float wave = palette == 0 ? Mathf.Sin(angle * 14f - frame) * 0.85f :
                    palette == 1 ? Mathf.Abs(Mathf.Sin(angle * 11f)) * 1.35f : 0f;
                float edge = Mathf.Abs(radius - (12f + wave));
                float trailT = trail / 1.9f;
                float thickness = Mathf.Lerp(3.9f, 0.65f, trailT);
                float band = 1f - Mathf.SmoothStep(thickness * 0.35f, thickness + 1.2f, edge);
                if (band <= 0.01f) continue;
                float hot = 1f - Mathf.SmoothStep(0f, thickness * 0.55f, edge);
                float tailFade = 1f - trailT * trailT * 0.65f;
                Color c = Color.Lerp(Color.Lerp(outer[palette], mid[palette], band), core[palette], hot * (1f - trailT * 0.4f));
                c.a = Mathf.Clamp01(band * tailFade);
                pixels[(palette * size + y) * stride + frame * size + x] = c;
            }
            _swordMixtureHdAtlas = new Texture2D(stride, size * palettes, TextureFormat.RGBA32, false)
            {
                name = "Sword Mix Magic HD",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            _swordMixtureHdAtlas.SetPixels32(pixels);
            _swordMixtureHdAtlas.Apply(false, true);
            _swordMixtureHdFrames = new Sprite[palettes, frames];
            for (int palette = 0; palette < palettes; palette++)
            for (int frame = 0; frame < frames; frame++)
                _swordMixtureHdFrames[palette, frame] = Sprite.Create(_swordMixtureHdAtlas,
                    new Rect(frame * size, palette * size, size, size), Vector2.one * 0.5f, size, 0, SpriteMeshType.FullRect);
        }

        private void PresentImpactBurst(Vector3 center, int element)
        {
            Color color = element switch
            {
                Element.Fire or Element.Water or Element.Wind => MixtureArt(element).Color,
                _ => new Color(1f, 0.94f, 0.78f)
            };
            if (isActiveAndEnabled) StartCoroutine(AnimateImpactBurst(center, color));
        }

        private System.Collections.IEnumerator AnimateImpactBurst(Vector3 center, Color color, bool swirl = false)
        {
            const int bufferSize = 5;
            int count = MobileProfile.Active ? 3 : bufferSize;
            var puffs = _impactBuffers.Count > 0 ? _impactBuffers.Pop() : new SpriteRenderer[bufferSize];
            var right = _gameCamera ? _gameCamera.transform.right : Vector3.right;
            var up = _gameCamera ? _gameCamera.transform.up : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                puffs[i] = RentOrb(color, center);
                puffs[i].sortingOrder = 4;
            }

            try
            {
                float duration = swirl ? 0.42f : 0.24f;
                float step = Mathf.PI * 2f / count;
                float dc = Mathf.Cos(step), ds = Mathf.Sin(step);
                for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
                {
                    if (!puffs[0]) yield break;
                    float progress = elapsed / duration;
                    float omt = 1f - progress;
                    float spread = Mathf.Lerp(0.035f, 0.25f, 1f - omt * omt);
                    float scale = swirl ? Mathf.Lerp(0.16f, 0.25f, progress) : Mathf.Lerp(0.19f, 0.10f, progress);
                    Vector3 scaleVec = Vector3.one * scale;
                    Vector3 lift = swirl ? Vector3.up * (0.16f * progress) : Vector3.zero;
                    float baseAngle = swirl ? progress * 0.75f * Mathf.PI * 2f : 0f;
                    float cx = Mathf.Cos(baseAngle), sy = Mathf.Sin(baseAngle);
                    color.a = omt;
                    for (int i = 0; i < count; i++)
                    {
                        var puff = puffs[i];
                        puff.transform.position = center + spread * (right * cx + up * sy) + lift;
                        puff.transform.localScale = scaleVec;
                        puff.color = color;
                        float nx = cx * dc - sy * ds;
                        sy = cx * ds + sy * dc;
                        cx = nx;
                    }
                    yield return null;
                }
            }
            finally
            {
                for (int i = 0; i < count; i++)
                    if (puffs[i]) ReturnOrb(puffs[i]);
                Array.Clear(puffs, 0, count);
                if (_impactBuffers.Count < 8) _impactBuffers.Push(puffs);
            }
        }

        private SpriteRenderer CreateSpellOrb(Color color)
        {
            if (!_spellOrbSprite)
            {
                const int size = 9;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int distance = (x - 4) * (x - 4) + (y - 4) * (y - 4);
                    if (distance <= 16) pixels[y * size + x] =
                        new Color32(255, 255, 255, distance < 10 ? (byte)255 : (byte)150);
                }
                _spellOrbTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                _spellOrbTexture.SetPixels32(pixels);
                _spellOrbTexture.Apply(false, true);
                _spellOrbSprite = Sprite.Create(_spellOrbTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
            }
            var view = new GameObject("Spell projectile");
            view.transform.SetParent(transform, false);
            var sprite = view.AddComponent<SpriteRenderer>();
            sprite.sprite = AssetMode.IsReimagined ? SoftOrbSprite() : _spellOrbSprite;
            sprite.color = color;
            sprite.sortingOrder = 3;
            view.AddComponent<CameraFacingSprite>();
            _generated.Add(view);
            return sprite;
        }

        /// <summary>Remake orb for projectiles and hit puffs: a smooth core and halo instead of 9x9 pixels.</summary>
        private Sprite SoftOrbSprite()
        {
            if (_softOrbSprite) return _softOrbSprite;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.72f, radius));
                float edge = Mathf.Clamp01(1f - radius);
                pixels[y * size + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(core + edge * edge * 0.45f) * 255f));
            }
            _softOrbTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { name = "Soft spell orb", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _softOrbTexture.SetPixels32(pixels);
            _softOrbTexture.Apply(false, true);
            _softOrbSprite = Sprite.Create(_softOrbTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
            return _softOrbSprite;
        }

        private void ClearSpellPresentation()
        {
            foreach (var cue in _spellCues)
            {
                if (cue.BreathCaster && cue.BreathCaster.CastingHdDragon) cue.BreathCaster.PresentAction(1f);
                if (cue.Orb) ReturnOrb(cue.Orb);
                ReleaseSpellShape(cue);
                if (cue.Wall) RemoveGenerated(cue.Wall.gameObject);
                if (cue.FallingDrop && cue.Sound == AcidRainSpell && _rainCues.Count < 32)
                {
                    cue.Orb = null;
                    cue.Wall = null;
                    cue.Shape = null;
                    cue.LightCentre = default;
                    cue.LightPower = cue.LightRadius = 0f;
                    cue.HitShown = cue.ReflectionShown = cue.Sounded = false;
                    cue.ResidueShown = cue.SealShown = cue.FireArt = cue.TargetArt = false;
                    _rainCues.Push(cue);
                }
                if (cue.MixSource.HasValue && _kohSprite) _kohSprite.PresentAttack(cue.MixDirection, 1f);
            }
            _spellCues.Clear();
            _acidRainActive = false;
            _spellElapsed = 0f;
            _spellPresentationStarted = false;
            _windOrigins.Clear();
            _spellImpactAction = null;
        }
    }
}
