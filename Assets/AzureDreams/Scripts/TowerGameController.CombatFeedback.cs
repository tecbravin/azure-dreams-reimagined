using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Preserve the attack mask before temporary equipment and forms are restored.
        private readonly Dictionary<(ActorRecord, ActorRecord), (int elements, int affinity)> _hitElements = new();

        private void RememberElements(ActorRecord source, ActorRecord target, int mask, int shield, bool spell)
        {
            if (!AssetMode.IsReimagined) return;
            int defense = UnitElement(target) | shield;
            bool guarded = (mask & shield) != 0;
            int score = 0;
            for (int bit = 1; bit <= 4; bit <<= 1)
            {
                if ((mask & bit) == 0) continue;
                if (Combat.HasStatus(target, Elements.ProtectingStatusId(bit))) guarded = true;
                else score += spell ? Elements.AffinitySpell(bit, defense) : Elements.AffinityPhysical(bit, defense);
            }
            _hitElements[(source, target)] = (mask, guarded ? -1 : System.Math.Sign(score));
        }

        private enum Detail { Metal, Stone, Splash, Fire, Water, Wind, Residue, Immune, Resist,
            Finisher, Mirror, Sleep, Confusion, Poison, Shock, Bind, Blind, Buff, Debuff, Cure }
        private readonly struct ImpactDetail
        {
            internal readonly Vector3 Center;
            internal readonly Detail Kind;
            internal readonly Color Color;
            internal readonly float Start, Duration;
            internal ImpactDetail(Vector3 center, Detail kind, Color color, float duration)
            {
                Center = center;
                Kind = kind;
                Color = color;
                Start = Time.time;
                Duration = duration;
            }
        }

        private readonly List<ImpactDetail> _impactDetails = new(32);
        private SpellShape _impactBatch;

        private void StatusDetail(ActorRecord actor, sbyte status, int turns)
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower || actor.Hp == 0 || IsSubmerged(actor)) return;
            var view = TowerActorView(actor);
            int index = CreatureIndexOf(actor);
            if (index >= 0 && !SeesMonsterFight(_creatures[index].Cell)) return;
            if (!view || !view.activeInHierarchy) return;
            var (kind, color) = status switch
            {
                _ when turns == 0 => (Detail.Cure, new Color(.38f,1f,.76f)),
                StatusId.SLEEP => (Detail.Sleep, new Color(.48f,.72f,1f)),
                StatusId.CONFUSION or StatusId.BRAINWASH => (Detail.Confusion, new Color(1f,.58f,.96f)),
                StatusId.POISON => (Detail.Poison, new Color(.69f,.25f,1f)),
                StatusId.PARALYSIS => (Detail.Shock, new Color(1f,.88f,.13f)),
                StatusId.MAGIC_BIND => (Detail.Bind, new Color(1f,.4f,.27f)),
                StatusId.BLIND => (Detail.Blind, new Color(.76f,.48f,1f)),
                _ when IsBeneficialStatus(status) && turns > 0 => (Detail.Buff, new Color(.38f,1f,.56f)),
                _ => (Detail.Debuff, new Color(1f,.36f,.19f))
            };
            AddDetail(view.transform.position + Vector3.up * .62f, kind, color, .78f);
        }

        private void GuardFeedback(ActorRecord actor, bool immune)
        {
            if (!AssetMode.IsReimagined || _area != Area.Tower || actor == null || IsSubmerged(actor)) return;
            var view = TowerActorView(actor);
            int index = CreatureIndexOf(actor);
            if (index >= 0 && !SeesMonsterFight(_creatures[index].Cell)) return;
            if (!view || !view.activeInHierarchy || !_gameCamera) return;
            var center = view.transform.position + Vector3.up * .3f;
            var kind = immune ? Detail.Immune : Detail.Resist;
            foreach (var fx in _impactDetails)
                if (fx.Kind == kind && fx.Center == center && Time.time - fx.Start < .12f) return;
            var color = immune ? new Color(1f,.88f,.46f) : new Color(.42f,.87f,1f);
            AddDetail(center, kind, color, .43f);
            string label = GameLanguage.CurrentCode switch
            {
                "pt-BR" => immune ? "Imune" : "Resistiu",
                "es" => immune ? "Inmune" : "Resistió",
                "de" => immune ? "Immun" : "Widerstanden",
                "fr" => immune ? "Immunisé" : "Résiste",
                "it" => immune ? "Immune" : "Resiste",
                "ja" => immune ? "無効" : "抵抗",
                "zh" or "zh-CN" => immune ? "免疫" : "抵抗",
                "ru" => immune ? "Иммунитет" : "Сопротивление",
                _ => immune ? "Immune" : "Resisted"
            };
            ShowCombatPopup(view, label, color, .9f);
        }

        private void ImpactDetails(ActorRecord actor, Vector3 center, int mask, int affinity)
        {
            if (!AssetMode.IsReimagined) return;
            if (affinity < 0) AddDetail(center, Detail.Resist, new Color(.28f,.7f,1f), .32f);
            switch ((MonsterSpecies)actor.Species)
            {
                case MonsterSpecies.METAL or MonsterSpecies.METALBEE or MonsterSpecies.FLAME or MonsterSpecies.U_BOAT:
                    AddDetail(center, Detail.Metal, new Color(1f,.68f,.19f), .24f);
                    break;
                case MonsterSpecies.GOLEM or MonsterSpecies.ROCK or MonsterSpecies.BLOCK or MonsterSpecies.VOLCANO:
                    AddDetail(center, Detail.Stone, new Color(.8f,.54f,.32f), .38f);
                    break;
                case MonsterSpecies.PULUNPA or MonsterSpecies.MANOEVA:
                    AddDetail(center, Detail.Splash, new Color(.45f,.8f,1f), .34f);
                    break;
            }
            if ((mask & Element.Fire) != 0) AddDetail(center, Detail.Fire, new Color(1f,.29f,.035f), .55f);
            if ((mask & Element.Water) != 0) AddDetail(center, Detail.Water, new Color(.23f,.75f,1f), .47f);
            if ((mask & Element.Wind) != 0) AddDetail(center, Detail.Wind, new Color(.48f,1f,.36f), .5f);
        }

        private void SpellResidue(SpellCue cue)
        {
            cue.ResidueShown = true;
            if (AssetMode.IsReimagined && !cue.FallingDrop)
                AddDetail(cue.To, Detail.Residue, cue.Color, .86f);
        }

        private void AddDetail(Vector3 center, Detail kind, Color tint, float duration)
        {
            if (!_gameCamera || !EnsureSpellMaterial()) return;
            int limit = RuntimeDeviceProfile.IsMobile() ? 12 : 32;
            if (_impactDetails.Count >= limit)
            {
                if (kind == Detail.Residue) return;
                _impactDetails.RemoveAt(0);
            }
            _impactDetails.Add(new ImpactDetail(center, kind, tint, duration));
        }

        // A single camera-facing mesh for all simultaneous contacts and fading motes.
        private void TickImpactDetails()
        {
            if (_impactDetails.Count == 0) return;
            TickImpactDetailsAt(Time.time);
        }

        private void TickImpactDetailsAt(float now)
        {
            for (int i = _impactDetails.Count - 1; i >= 0; i--)
                if (now - _impactDetails[i].Start >= _impactDetails[i].Duration) _impactDetails.RemoveAt(i);
            if (!_gameCamera || !AssetMode.IsReimagined) _impactDetails.Clear();
            if (_impactDetails.Count == 0)
            {
                if (_impactBatch?.View) _impactBatch.View.SetActive(false);
                return;
            }
            _impactBatch ??= new SpellShape();
            if (!_impactBatch.View)
            {
                var go = _impactBatch.View = new GameObject("Tower contacts");
                _generated.Add(go);
                go.AddComponent<MeshFilter>().sharedMesh = _impactBatch.Geometry;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _spellShapeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = 6;
            }
            if (!_impactBatch.View.activeSelf) _impactBatch.View.SetActive(true);
            var rotation = _gameCamera.transform.rotation;
            var origin = _impactDetails[0].Center;
            _impactBatch.View.transform.SetPositionAndRotation(origin - rotation * Vector3.forward * .24f, rotation);
            _impactBatch.DrawDetails(_impactDetails, now, origin, Quaternion.Inverse(rotation));
        }

        private sealed partial class SpellShape
        {
            public void DrawDetails(List<ImpactDetail> details, float now, Vector3 origin, Quaternion inverse)
            {
                vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
                foreach (var fx in details)
                {
                    int first = vertices.Count;
                    float t = Clamp01((now - fx.Start) / fx.Duration);
                    tint = fx.Color;
                    light = Color.Lerp(tint, Color.white, .64f);
                    opacity = 1f - t*t;
                    DrawContact(fx.Kind, t);
                    Vector3 offset = inverse * (fx.Center - origin);
                    for (int k = first; k < vertices.Count; k++) vertices[k] += offset;
                }
                Upload();
            }

            private void DrawStatusDetail(Detail kind, float t)
            {
                Vector2 p = Y*(.16f + .36f*t);
                switch (kind)
                {
                    case Detail.Sleep:
                        for (int j=0; j<3; j++)
                        {
                            var a = p + new Vector2(.13f*j, .14f*j);
                            float r = .035f + j*.014f;
                            Line(a+(Y-X)*r,a+(Y+X)*r,.025f,tint);
                            Line(a+(Y+X)*r,a-(Y+X)*r,.025f,light);
                            Line(a-(Y+X)*r,a+(X-Y)*r,.025f,tint);
                        }
                        break;
                    case Detail.Confusion:
                        for (int j=0; j<4; j++)
                            Star(p+Polar(j*Tau/4+6*t)*new Vector2(.31f,.11f),.095f);
                        break;
                    case Detail.Poison:
                        for (int j=0; j<4; j++)
                            Loop(p+new Vector2(.21f*Sin(5*t+2*j), j*.08f),.055f,.06f,0,8,.021f);
                        break;
                    case Detail.Shock:
                        for (int j=-1; j<=1; j+=2)
                        {
                            var a = X*(j*(.24f+.03f*Sin(22*t)));
                            Line(a+Y*.22f,a-X*.06f,.04f,tint);
                            Line(a-X*.06f,a+X*.06f,.04f,light);
                            Line(a+X*.06f,a-Y*.22f,.04f,tint);
                        }
                        break;
                    case Detail.Bind:
                        Loop(p,.16f,.16f,0,14,.028f);
                        Line(p+(Y-X)*.12f,p-(Y-X)*.12f,.035f,light);
                        break;
                    case Detail.Blind:
                        Loop(p,.21f,.085f,0,8,.025f);
                        Line(p-(X+Y)*.16f,p+(X+Y)*.16f,.037f,light);
                        break;
                    case Detail.Cure:
                        Line(p-X*.11f,p+X*.11f,.05f,tint);
                        Line(p-Y*.11f,p+Y*.11f,.05f,tint);
                        Star(p+X*.19f,.094f);
                        break;
                    default:
                        float sign = kind == Detail.Buff ? 1f : -1f;
                        for (int j=0; j<2; j++)
                        {
                            var tip = Y*(.29f + sign*(.45f*t-.16f*j));
                            Line(tip,tip+X*.12f-Y*(sign*.09f),.033f,tint);
                            Line(tip,tip-X*.12f-Y*(sign*.09f),.033f,tint);
                        }
                        break;
                }
            }

            private void DrawContact(Detail kind, float t)
            {
                float spread = t * (2f - t);
                if (kind == Detail.Finisher)
                {
                    float radius = .18f + .66f*spread;
                    Loop(Vector2.zero, radius, radius*.52f, 0, 20, .03f*(1-t));
                    for (int j = 0; j < 10; j++)
                    {
                        Vector2 ray = Polar(j*Tau/10f + .32f);
                        Line(ray*radius*t, ray*radius*(j%2 == 0 ? 1f : .7f), .031f, tint);
                        if (j%2 == 0) Star(ray*radius, .1f*(1-t));
                    }
                    Star(Vector2.zero, .46f*Max(0f,1-3*t));
                    return;
                }
                if (kind == Detail.Mirror)
                {
                    float w = .24f + .15f*spread;
                    Loop(Vector2.zero, w, w*1.42f, 0, 4, .04f);
                    Loop(Vector2.zero, w*.79f, w*1.12f, 0, 4, .018f);
                    float x = w*(2*spread-1);
                    Vector2 p = X*x;
                    Vector2 edge = (Y-X*.2f)*(w-Abs(x));
                    Line(p-edge,p+edge,.068f,light);
                    Star(p,.18f);
                    return;
                }
                if (kind >= Detail.Sleep)
                {
                    DrawStatusDetail(kind, t);
                    return;
                }
                if (kind is Detail.Immune or Detail.Resist)
                {
                    float r = .25f + .18f * spread;
                    Loop(Vector2.zero, r, r, PI/2, 6, .033f);
                    if (kind == Detail.Immune) Loop(Vector2.zero, r*.8f, r*.8f, PI/2, 6, .016f);
                    Star(Y*r, .1f);
                    return;
                }
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Tau / 6 + .32f;
                    Vector2 axis = Polar(angle);
                    Vector2 p = axis * (.12f + (.32f + .07f*(i%3)) * spread);
                    switch (kind)
                    {
                        case Detail.Metal:
                            Line(p-axis*.16f, p, .026f, tint);
                            Glow(p,.048f,light);
                            break;
                        case Detail.Stone:
                            p.y -= .52f*t*t;
                            Vector2 edge = Polar(angle + 5*t)*.058f;
                            Line(p-edge,p+edge,.062f,tint);
                            Line(p,p+edge,.027f,light);
                            break;
                        case Detail.Splash:
                            p.y += .18f*t - .46f*t*t;
                            Glow(p,.086f,tint);
                            Glow(p+Y*.019f,.038f,light);
                            break;
                        case Detail.Fire:
                            p.y += .52f*t;
                            p.x += .06f*Sin(angle + 10*t);
                            Quad(p,X*.064f,Y*.14f,tint,.95f);
                            Glow(p,.055f,light);
                            break;
                        case Detail.Water:
                            p.y -= .23f*t*t;
                            Star(p,.087f);
                            break;
                        case Detail.Wind:
                            p = Polar(angle+2.6f*t)*p.magnitude;
                            Line(p, p + Polar(angle+2.6f*t+1.5f)*.14f, .04f, tint);
                            Glow(p,.045f,light);
                            break;
                        case Detail.Residue:
                            p = new Vector2(.37f*Sin(angle+2*t), .16f*Cos(angle)+t*(.28f+.09f*i));
                            Glow(p,.08f,tint,.64f);
                            Glow(p,.035f,light,.8f);
                            break;
                    }
                }
            }
        }
    }
}
