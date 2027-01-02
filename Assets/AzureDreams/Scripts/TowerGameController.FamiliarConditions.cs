using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // UI/Hud/FamiliarConditions, left to right from the top. Each bit is one atlas cell.
        private enum ConditionIcon
        {
            Sleep, Confusion, Blind, Paralysis, Poison, Bind, Haste, Slow,
            Curse, Anger, Frog, Ally, Brainwash, MpDrain, FireWard, WaterWard,
            WindWard, Anorexia, Guard, Cover, Exhausted, MpWard, DoubleMp, Berserk,
            Jinx, Drain, Curl, Evasion
        }

        private Texture2D _familiarConditions;

        private uint FamiliarConditionMask(ActorRecord actor)
        {
            uint mask = 0;
            void Include(ConditionIcon icon) => mask |= 1u << (int)icon;
            for (int i = 0; i < 4; i++)
            {
                switch (actor.StatusId(i))
                {
                    case StatusId.SLEEP: Include(ConditionIcon.Sleep); break;
                    case StatusId.CONFUSION: Include(ConditionIcon.Confusion); break;
                    case StatusId.BLIND: Include(ConditionIcon.Blind); break;
                    case StatusId.PARALYSIS: Include(ConditionIcon.Paralysis); break;
                    case StatusId.POISON: Include(ConditionIcon.Poison); break;
                    case StatusId.MAGIC_BIND: Include(ConditionIcon.Bind); break;
                    case StatusId.CURSE: Include(ConditionIcon.Curse); break;
                    case StatusId.ANGER: Include(ConditionIcon.Anger); break;
                    case StatusId.FROG: Include(ConditionIcon.Frog); break;
                    case StatusId.PLAYER_SIDE: Include(ConditionIcon.Ally); break;
                    case StatusId.BRAINWASH: Include(ConditionIcon.Brainwash); break;
                    case StatusId.MP_DRAIN: Include(ConditionIcon.MpDrain); break;
                    case StatusId.FIRE_PROTECT: Include(ConditionIcon.FireWard); break;
                    case StatusId.WATER_PROTECT: Include(ConditionIcon.WaterWard); break;
                    case StatusId.WIND_PROTECT: Include(ConditionIcon.WindWard); break;
                    case StatusId.ANOREXIA: Include(ConditionIcon.Anorexia); break;
                    case StatusId.DAMAGE_GUARD: Include(ConditionIcon.Guard); break;
                }
            }
            // Includes innate Quick, overridden by an explicit slow.
            int speed = MovementSpeedTurns(actor);
            if (speed != 0) Include(speed > 0 ? ConditionIcon.Haste : ConditionIcon.Slow);
            if (MonsterExhausted(actor)) Include(ConditionIcon.Exhausted);
            if (_coveringActors.ContainsKey(actor)) Include(ConditionIcon.Cover);
            if (_mpProtection.ContainsKey(actor)) Include(ConditionIcon.MpWard);
            if (_doubleMpCost.ContainsKey(actor)) Include(ConditionIcon.DoubleMp);
            if (_berserkActors.ContainsKey(actor)) Include(ConditionIcon.Berserk);
            if (_jinxedActors.ContainsKey(actor)) Include(ConditionIcon.Jinx);
            if (_drainedActors.ContainsKey(actor)) Include(ConditionIcon.Drain);
            if (_curledActors.ContainsKey(actor)) Include(ConditionIcon.Curl);
            if (_boingEvasion.ContainsKey(actor)) Include(ConditionIcon.Evasion);
            if (SpellMirrorTurns(actor) > 0) Include(ConditionIcon.Guard);
            return mask;
        }

        private string _hoveredConditionTip;
        private Vector2 _hoveredConditionPos;

        private void ClearConditionTooltip() => _hoveredConditionTip = null;

        private void DrawFamiliarConditions(Rect portrait, ActorRecord actor)
        {
            uint mask = FamiliarConditionMask(actor);
            if (mask == 0) return;
            if (!_familiarConditions) _familiarConditions = AssetMode.Load<Texture2D>("UI/Hud/FamiliarConditions");
            if (!_familiarConditions) return;

            int count = 0;
            for (uint bits = mask; bits != 0; bits &= bits - 1) count++;
            int columns = count <= 6 ? 3 : 4;
            float size = Mathf.Floor(portrait.width / columns);
            bool allowHover = !HudCoveredByMenu && (!_mobileControls || !OnScreenButtonsEnabled);
            int slot = 0;
            for (int cell = 0; mask != 0; cell++, mask >>= 1)
            {
                if ((mask & 1) == 0) continue;
                var rect = new Rect(portrait.x + slot % columns * size,
                    portrait.yMax - (1 + slot / columns) * size, size, size);
                var uv = new Rect(cell % 8 / 8f, (3 - cell / 8) / 4f, 1f / 8, 1f / 4);
                GUI.DrawTextureWithTexCoords(rect, _familiarConditions, uv);
                if (AssetMode.IsReimagined && Event.current.type == EventType.Repaint)
                {
                    int remTurns = ConditionIconTurns((ConditionIcon)cell, actor);
                    if (remTurns is > 0 and < 99)
                    {
                        var pill = new Rect(rect.xMax - 13f, rect.yMax - 12f, 13f, 12f);
                        DrawHudFill(pill, new Color(0.04f, 0.08f, 0.16f, 0.85f));
                        var numStyle = InventoryFitStyle(_messageStyle, 10, false);
                        var prevAlign = numStyle.alignment;
                        numStyle.alignment = TextAnchor.MiddleCenter;
                        GUI.Label(pill, remTurns.ToString(), numStyle);
                        numStyle.alignment = prevAlign;
                    }
                }
                if (allowHover && rect.Contains(Event.current.mousePosition))
                {
                    _hoveredConditionTip = ConditionIconLabel((ConditionIcon)cell, actor);
                    _hoveredConditionPos = new Vector2(portrait.x, portrait.yMax + 4f);
                }
                slot++;
            }
        }

        private void DrawConditionTooltip(float hudWidth)
        {
            if (string.IsNullOrEmpty(_hoveredConditionTip) || Event.current.type != EventType.Repaint) return;
            var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize - 2), false);
            float tipW = Mathf.Clamp(CachedTextSize(style, _hoveredConditionTip).x + 18f, 110f, 300f);
            float tipX = Mathf.Clamp(_hoveredConditionPos.x, 8f, Mathf.Max(8f, hudWidth - tipW - 8f));
            var tipRect = new Rect(tipX, _hoveredConditionPos.y, tipW, 26f);
            DrawHudFill(tipRect, new Color(0.04f, 0.06f, 0.14f, 0.90f));
            DrawHudBorder(tipRect, new Color(0.76f, 0.61f, 0.32f, 0.70f), 1f);
            DrawHudText(new Rect(tipRect.x + 8f, tipRect.y + 3f, tipRect.width - 16f, tipRect.height - 6f), _hoveredConditionTip, style, dialogue: true);
        }

        private static int StatusTurnsOf(ActorRecord actor, sbyte status)
        {
            for (int i = 0; i < 4; i++)
                if (actor.StatusId(i) == status) return Mathf.Abs(actor.StatusValue(i));
            return 0;
        }

        private int ConditionIconTurns(ConditionIcon icon, ActorRecord actor) => icon switch
        {
            ConditionIcon.Sleep => StatusTurnsOf(actor, StatusId.SLEEP),
            ConditionIcon.Paralysis => StatusTurnsOf(actor, StatusId.PARALYSIS),
            ConditionIcon.Confusion => StatusTurnsOf(actor, StatusId.CONFUSION),
            ConditionIcon.Brainwash => StatusTurnsOf(actor, StatusId.BRAINWASH),
            ConditionIcon.Poison => StatusTurnsOf(actor, StatusId.POISON),
            ConditionIcon.Blind => StatusTurnsOf(actor, StatusId.BLIND),
            ConditionIcon.Curse => StatusTurnsOf(actor, StatusId.CURSE),
            ConditionIcon.Anorexia => StatusTurnsOf(actor, StatusId.ANOREXIA),
            ConditionIcon.Guard => SpellMirrorTurns(actor),
            _ => 0
        };

        private string ConditionIconLabel(ConditionIcon icon, ActorRecord actor)
        {
            int turns = 0;
            string name = icon switch
            {
                ConditionIcon.Sleep => (turns = StatusTurnsOf(actor, StatusId.SLEEP)) >= 0 ? T("Sleep", "Sono") : string.Empty,
                ConditionIcon.Confusion => (turns = StatusTurnsOf(actor, StatusId.CONFUSION)) >= 0 ? T("Confused", "Confuso") : string.Empty,
                ConditionIcon.Blind => (turns = StatusTurnsOf(actor, StatusId.BLIND)) >= 0 ? T("Blind", "Cego") : string.Empty,
                ConditionIcon.Paralysis => (turns = StatusTurnsOf(actor, StatusId.PARALYSIS)) >= 0 ? T("Paralyzed", "Paralisado") : string.Empty,
                ConditionIcon.Poison => (turns = StatusTurnsOf(actor, StatusId.POISON)) >= 0 ? T("Poisoned", "Envenenado") : string.Empty,
                ConditionIcon.Bind => (turns = StatusTurnsOf(actor, StatusId.MAGIC_BIND)) >= 0 ? T("Magic Sealed", "Magia selada") : string.Empty,
                ConditionIcon.Haste => (turns = Mathf.Max(0, MovementSpeedTurns(actor))) >= 0 ? T("Haste", "Acelerado") : string.Empty,
                ConditionIcon.Slow => (turns = Mathf.Max(0, -MovementSpeedTurns(actor))) >= 0 ? T("Slow", "Lento") : string.Empty,
                ConditionIcon.Curse => T("Cursed", "Amaldiçoado"),
                ConditionIcon.Anger => (turns = StatusTurnsOf(actor, StatusId.ANGER)) >= 0 ? T("Angry", "Fúria") : string.Empty,
                ConditionIcon.Frog => T("Frog", "Sapo"),
                ConditionIcon.Ally => T("Ally", "Aliado"),
                ConditionIcon.Brainwash => T("Brainwashed", "Lavagem cerebral"),
                ConditionIcon.MpDrain => T("MP Drain", "Dreno de PM"),
                ConditionIcon.FireWard => (turns = StatusTurnsOf(actor, StatusId.FIRE_PROTECT)) >= 0 ? T("Fire Ward", "Proteção Fogo") : string.Empty,
                ConditionIcon.WaterWard => (turns = StatusTurnsOf(actor, StatusId.WATER_PROTECT)) >= 0 ? T("Water Ward", "Proteção Água") : string.Empty,
                ConditionIcon.WindWard => (turns = StatusTurnsOf(actor, StatusId.WIND_PROTECT)) >= 0 ? T("Wind Ward", "Proteção Vento") : string.Empty,
                ConditionIcon.Anorexia => T("No Appetite", "Sem apetite"),
                ConditionIcon.Guard => Combat.HasStatus(actor, StatusId.DAMAGE_GUARD)
                    ? ((turns = StatusTurnsOf(actor, StatusId.DAMAGE_GUARD)) >= 0 ? T("Damage Guard", "Guarda de dano") : string.Empty)
                    : ((turns = SpellMirrorTurns(actor)) >= 0 ? T("Magic Mirror", "Espelho mágico") : string.Empty),
                ConditionIcon.Cover => (_coveringActors.TryGetValue(actor, out turns) || true) ? T("Covering", "Cobrindo") : string.Empty,
                ConditionIcon.Exhausted => T("Exhausted", "Exausto"),
                ConditionIcon.MpWard => (_mpProtection.TryGetValue(actor, out turns) || true) ? T("MP Protected", "PM protegido") : string.Empty,
                ConditionIcon.DoubleMp => (_doubleMpCost.TryGetValue(actor, out turns) || true) ? T("Double MP Cost", "Custo 2x PM") : string.Empty,
                ConditionIcon.Berserk => (_berserkActors.TryGetValue(actor, out turns) || true) ? T("Berserk", "Fúria") : string.Empty,
                ConditionIcon.Jinx => (_jinxedActors.TryGetValue(actor, out turns) || true) ? T("Jinxed", "Azarado") : string.Empty,
                ConditionIcon.Drain => (_drainedActors.TryGetValue(actor, out turns) || true) ? T("Drained", "Drenado") : string.Empty,
                ConditionIcon.Curl => (_curledActors.TryGetValue(actor, out turns) || true) ? T("Curled", "Enrolado") : string.Empty,
                ConditionIcon.Evasion => (_boingEvasion.TryGetValue(actor, out turns) || true) ? T("High Evasion", "Evasão alta") : string.Empty,
                _ => string.Empty
            };
            return turns > 0 && turns < 100 ? $"{name} ({turns})" : name;
        }

        private string FormatActiveConditions(ActorRecord actor)
        {
            if (actor == null) return null;
            uint mask = FamiliarConditionMask(actor);
            if (mask == 0) return null;
            var parts = new System.Text.StringBuilder(64);
            for (int cell = 0; mask != 0; cell++, mask >>= 1)
            {
                if ((mask & 1) == 0) continue;
                string label = ConditionIconLabel((ConditionIcon)cell, actor);
                if (string.IsNullOrEmpty(label)) continue;
                if (parts.Length > 0) parts.Append(", ");
                parts.Append(label);
            }
            return parts.Length > 0 ? parts.ToString() : null;
        }
    }
}
