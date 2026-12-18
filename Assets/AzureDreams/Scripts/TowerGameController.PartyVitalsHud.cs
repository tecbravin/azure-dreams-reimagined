using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Compact party HUD requested by the owner: portrait/HP count, name and plain HP/MP gauges.
    public sealed partial class TowerGameController
    {
        private const float PartyVitalsFooterY = 132f;
        private sealed class PartyHpLabel
        {
            internal int Hp = -1, Max = -1;
            internal string Text;
            internal string Get(int hp, int max)
            {
                if (Text == null || Hp != hp || Max != max)
                {
                    Hp = hp; Max = max; Text = hp + "/" + max;
                }
                return Text;
            }
        }
        private readonly PartyHpLabel[] _partyHpLabels = { new(), new(), new() };
        private GUIStyle _partyHpLabelStyle;
        private readonly GUIContent _partyHpMeasure = new("888/888");
        private float _partyHpWidth;
        private int _partyHpFontSize;
        private Font _partyHpFont;

        private static Rect PartyVitalsSlot(float width, int slot)
        {
            const float margin = 16f, gap = 8f;
            float cardWidth = Mathf.Min(240f, (width - margin * 2f - gap * 2f) / 3f);
            return new Rect(margin + slot * (cardWidth + gap), 12f, cardWidth, 76f);
        }

        private void DrawPartyVitalsHud(float width)
        {
            DrawPartyVitalsUnit(PartyVitalsSlot(width, 0), _playerActor, HeroName, true, _health, KohMaxHealth, 0);
            int slot = 1;
            if ((_familiar || _carriedFamiliar) && _familiarActor != null)
                DrawPartyVitalsUnit(PartyVitalsSlot(width, slot++), _familiarActor, FamiliarDisplayName,
                    false, _familiarHealth, FamiliarMaxHealth, 1);
            if (_blueCollarAlly?.View && _blueCollarAlly.Actor != null)
                DrawPartyVitalsUnit(PartyVitalsSlot(width, slot), _blueCollarAlly.Actor,
                    _blueCollarFamiliar?.Name ?? TowerCombatName(_blueCollarAlly.Actor), false,
                    _blueCollarAlly.Actor.Hp, _blueCollarAlly.Actor.MaxHp, 2);
            if (!HideControlsForTowerTransition && _mobileControls && OnScreenButtonsEnabled && Event.current.type == EventType.Repaint)
            {
                Rect red = PartyQuickAiRect(PartyVitalsSlot(width, 1));
                Rect blue = PartyQuickAiRect(PartyVitalsSlot(width, slot));
                _mobileControls.PlaceFamiliarButtons(MobileGuiScreenRect(red), MobileGuiScreenRect(blue));
            }
        }

        private static Rect PartyQuickAiRect(Rect card) => new(card.x + 10f, card.y + 86f, 36f, 36f);

        private void DrawPartyQuickAi(Rect card, ActorRecord actor, int collar)
        {
            if (HideControlsForTowerTransition) return;
            // On-screen mobile controls keep their original tap/hold handlers, press effect and coin flip.
            if (_mobileControls && OnScreenButtonsEnabled) return;
            Rect button = PartyQuickAiRect(card);
            var icon = SettingsGearVisual.IconSprite(CollarIconName(actor));
            if (icon) DrawItemSprite(button, icon);
            else DrawInventoryFittedText(button, CollarWaiting(actor) ? "II" : ">", _bodyStyle);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !_turnBusy && !KohIsAsleep;
            if (PointerButton(button, GUIContent.none, GUIStyle.none))
                ToggleCollarMovementOverride(collar);
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 1 && button.Contains(Event.current.mousePosition))
            {
                Event.current.Use(); OpenCollarCommands(collar);
            }
            GUI.enabled = enabled;
        }

        private void DrawPartyVitalsUnit(Rect card, ActorRecord actor, string name, bool koh, int hp, int maxHp, int cache)
        {
            if (actor == null) return;
            const float portraitSize = 56f;
            var portrait = new Rect(card.x, card.y, portraitSize, portraitSize);
            DrawHudFill(portrait, new Color(.02f, .03f, .05f, .25f));
            if (Event.current.type == EventType.Repaint)
            {
                if (koh) DrawPartyKohPortrait(portrait, actor);
                else
                {
                    Color previous = GUI.color;
                    if (Combat.HasStatus(actor, StatusId.POISON)) GUI.color *= new Color(.8f, 1f, .65f);
                    else if (Combat.HasStatus(actor, StatusId.ANGER)) GUI.color *= new Color(1f, .65f, .65f);
                    else if (Combat.HasStatus(actor, StatusId.SLEEP)) GUI.color *= new Color(.7f, .8f, 1f);
                    DrawFamiliarStatusPortrait(portrait, actor, null);
                    GUI.color = previous;
                    string status = PartyPortraitStatus(actor);
                    if (status != null)
                    {
                        var badge = new Rect(portrait.xMax - 30f, portrait.yMax - 20f, 30f, 20f);
                        DrawHudFill(badge, new Color(0f, 0f, 0f, .65f));
                        DrawInventoryFittedText(badge, status, _messageStyle);
                    }
                }
            }
            bool canOpen = !_turnBusy && !_inventoryOpen && _inventoryMenu == InventoryMenu.Closed &&
                !_settingsOpen && !IsDialogueWindowActive && !_applicationUnfocused;
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && canOpen;
            if (PointerButton(portrait, GUIContent.none, GUIStyle.none))
            {
                if (koh)
                {
                    OpenInventoryItems();
                    PlayRetailSound(RetailSfx.Confirm);
                }
                else OpenCollarCommands(cache);
            }
            GUI.enabled = wasEnabled;
            _partyHpLabelStyle ??= new GUIStyle(_messageStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset(), margin = new RectOffset() };
            _partyHpLabelStyle.fontSize = _messageStyle.fontSize;
            _partyHpLabelStyle.font = _messageStyle.font;
            if (_partyHpWidth <= 0f || _partyHpFontSize != _partyHpLabelStyle.fontSize || _partyHpFont != _partyHpLabelStyle.font)
            {
                _partyHpFontSize = _partyHpLabelStyle.fontSize; _partyHpFont = _partyHpLabelStyle.font;
                _partyHpWidth = Mathf.Max(88f, _partyHpLabelStyle.CalcSize(_partyHpMeasure).x + 8f);
            }
            float hpWidth = _partyHpWidth;
            float hpHeight = Mathf.Max(24f, _partyHpLabelStyle.lineHeight + 4f);
            DrawInventoryFittedText(new Rect(portrait.center.x - hpWidth * .5f, portrait.yMax, hpWidth, hpHeight),
                _partyHpLabels[cache].Get(Mathf.Max(0, hp), Mathf.Max(1, maxHp)), _partyHpLabelStyle);
            float left = portrait.xMax + 8f, barWidth = card.xMax - left;
            DrawInventoryFittedText(new Rect(left, card.y - 2f, barWidth, 24f), name, _bodyStyle);
            DrawPartyVitalsBar(new Rect(left, card.y + 26f, barWidth, 12f), PartyGaugeFraction(cache, actor, false, hp, maxHp, Time.unscaledTime), PartyHpColor(hp, maxHp));
            if (!koh)
                DrawPartyVitalsBar(new Rect(left, card.y + 44f, barWidth, 10f), PartyGaugeFraction(cache, actor, true, actor.CurrentMp, actor.MaxMp, Time.unscaledTime),
                    actor.CurrentMp >= Mathf.Max(1, (int)actor.MaxMp) ? new Color(.12f, .36f, .86f) : new Color(.35f, .80f, 1f)); // darker when full
            // Experience towards the next level, below MP (Koh has no MP, so it takes that place).
            DrawPartyVitalsBar(new Rect(left, card.y + (koh ? 44f : 60f), barWidth, 8f),
                PartyExperienceFraction(cache, actor, Time.unscaledTime), new Color(.78f, .80f, .84f)); // silver
            if (!koh && actor.Hp > 0) DrawPartyQuickAi(card, actor, cache);
        }

        private void DrawPartyKohPortrait(Rect portrait, ActorRecord actor)
        {
            if (IsFrog(actor))
            {
                var frog = FamiliarStatusTexture("Tower/portrait_koh_frog");
                if (frog) GUI.DrawTexture(portrait, frog, ScaleMode.ScaleToFit, true);
            }
            else if (KohHastePortrait() is { } haste)
                GUI.DrawTexture(portrait, haste, ScaleMode.ScaleToFit, true);
            else if (KohStatusFacesTexture() is { } faces)
            {
                int face = Mathf.Min(9, KohStatusFace());
                GUI.DrawTextureWithTexCoords(portrait, faces,
                    new Rect(face % 5 / 5f, 1f - (face / 5 + 1) * .5f, .2f, .5f));
            }
        }

        private static Color PartyHpColor(int hp, int maxHp) => hp >= Mathf.Max(1, maxHp)
            ? new Color(.15f, .82f, .25f) : (long)hp * 5 <= maxHp
                ? new Color(.94f, .12f, .10f) : new Color(1f, .80f, .10f);

        private static void DrawPartyVitalsBar(Rect bar, float fraction, Color color)
        {
            DrawHudFill(bar, new Color(.02f, .03f, .05f, .55f));
            DrawHudBorder(bar, color, 1f);
            DrawHudFill(new Rect(bar.x + 2f, bar.y + 2f, Mathf.Max(0f, bar.width - 4f) * fraction, bar.height - 4f), color);
        }

        private string PartyPortraitStatus(ActorRecord actor)
        {
            if (Combat.HasStatus(actor, StatusId.SLEEP)) return "Zzz";
            if (Combat.HasStatus(actor, StatusId.PARALYSIS)) return "!";
            if (Combat.HasStatus(actor, StatusId.POISON)) return T("PSN", "VEN");
            if (Combat.HasStatus(actor, StatusId.BLIND)) return T("BLD", "CEG");
            if (Combat.HasStatus(actor, StatusId.CONFUSION)) return "?";
            if (Combat.HasStatus(actor, StatusId.ANGER)) return "!!";
            int speed = MovementSpeedTurns(actor);
            return speed > 0 ? ">>" : speed < 0 ? "<<" : null;
        }
    }
}
