using System.Collections.Generic;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Compact party HUD requested by the owner: portrait/HP count, name and plain HP/MP gauges.
    public sealed partial class TowerGameController
    {
        private const float PartyVitalsFooterY = 132f;
        private float _kohWaitPulseAt = -10f;

        private void TriggerKohWaitPulse() => _kohWaitPulseAt = Time.unscaledTime;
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

        /// <summary>
        /// The HUD is drawn before the menus, so its buttons see a click first. While a menu may lie on top
        /// (the save list reaches the portraits and the AI coins), only the menu may take it.
        /// </summary>
        private bool HudCoveredByMenu => ListMenuOpen || IsDialogueWindowActive;

        private void DrawPartyVitalsHud(float width)
        {
            ClearConditionTooltip();
            DrawPartyVitalsUnit(PartyVitalsSlot(width, 0), _playerActor, HeroName, true, _health, KohMaxHealth, 0);
            int slot = 1;
            if ((_familiar || _carriedFamiliar) && _familiarActor != null)
                DrawPartyVitalsUnit(PartyVitalsSlot(width, slot++), _familiarActor, FamiliarDisplayName,
                    false, _familiarHealth, FamiliarMaxHealth, 1);
            if (_blueCollarAlly?.View && _blueCollarAlly.Actor != null)
                DrawPartyVitalsUnit(PartyVitalsSlot(width, slot), _blueCollarAlly.Actor,
                    _blueCollarFamiliar?.Name ?? TowerCombatName(_blueCollarAlly.Actor), false,
                    _blueCollarAlly.Actor.Hp, _blueCollarAlly.Actor.MaxHp, 2);
            DrawConditionTooltip(width);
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
            bool enabled = GUI.enabled;
            bool interactive = enabled && !_turnBusy && !KohIsAsleep && !HudCoveredByMenu;
            bool hovered = interactive && button.Contains(Event.current.mousePosition);
            if (hovered && Event.current.type == EventType.Repaint)
            {
                var ring = new Rect(button.x - 2f, button.y - 2f, button.width + 4f, button.height + 4f);
                GUI.DrawTexture(ring, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                    new Color(1f, 0.86f, 0.36f, 0.85f), 2f, ring.width * 0.5f);
            }
            var icon = SettingsGearVisual.IconSprite(CollarIconName(actor));
            if (icon) DrawItemSprite(button, icon);
            else DrawInventoryFittedText(button, CollarWaiting(actor) ? "II" : ">", _bodyStyle);
            GUI.enabled = interactive;
            // Before the button: GUI.Button also answers the right mouse button and would change the AI.
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 1 && button.Contains(Event.current.mousePosition))
            {
                Event.current.Use(); OpenCollarCommands(collar);
            }
            if (PointerButton(button, GUIContent.none, RoundIconButton))
                ClickCollarCoin(collar);
            if (hovered && Event.current.type == EventType.Repaint)
            {
                string tip = T("Click: Stay/Follow\nDouble-click: Change AI\nRight-click: Commands", "Clique: Ficar/Seguir\nDuplo clique: Mudar IA\nBotão direito: Comandos");
                var style = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize - 2), false);
                Vector2 tipSize = CachedTextSize(style, tip);
                var tipRect = new Rect(button.x, button.yMax + 4f, Mathf.Clamp(tipSize.x + 18f, 180f, 380f), tipSize.y + 8f);
                DrawHudFill(tipRect, new Color(0.04f, 0.06f, 0.14f, 0.90f));
                DrawHudBorder(tipRect, new Color(0.76f, 0.61f, 0.32f, 0.70f), 1f);
                DrawHudText(new Rect(tipRect.x + 8f, tipRect.y + 3f, tipRect.width - 16f, tipRect.height - 6f), tip, style, dialogue: true);
            }
            GUI.enabled = enabled;
        }

        private readonly bool[] _shownLost = new bool[3];
        private readonly Dictionary<Texture2D, Texture> _greyPortraits = new();
        private bool _greyPortrait; // set while a lost familiar's HUD portrait is drawn

        // Contact is only read between turns: asking it while the actors walk would change who loses whom.
        private bool ShownAsLost(ActorRecord actor, int cache)
        {
            if (!_turnBusy) _shownLost[cache] = IsFamiliarLost(actor);
            return _shownLost[cache];
        }

        private Material _lostPortraitMaterial;

        private Texture PortraitShade(Texture2D source)
        {
            if (!_greyPortrait || !source) return source;
            if (Event.current != null && Event.current.type != EventType.Repaint) return source;
            if (_greyPortraits.TryGetValue(source, out var cached) && cached &&
                (cached is not RenderTexture rt || rt.IsCreated())) return cached;
            if (!source.isReadable)
            {
                if (!_lostPortraitMaterial)
                {
                    var shader = AssetMode.Load<Shader>("Shaders/LostPortrait");
                    if (shader && shader.isSupported)
                        _lostPortraitMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                }
                if (_lostPortraitMaterial)
                {
                    var output = cached as RenderTexture;
                    if (!output) output = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                        { name = source.name + " lost", filterMode = source.filterMode, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                    if (output.Create())
                    {
                        _lostPortraitMaterial.SetFloat("_Indexed", source.format == TextureFormat.R8 ? 1f : 0f);
                        var previous = RenderTexture.active;
                        try { Graphics.Blit(source, output, _lostPortraitMaterial); }
                        finally { RenderTexture.active = previous; }
                        return _greyPortraits[source] = output;
                    }
                    if (Application.isPlaying) Destroy(output); else DestroyImmediate(output);
                }
            }
            var pixels = MonsterPalettes.ReadPixels(source);
            if (pixels == null) return source;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                byte light = (byte)((p.r * 77 + p.g * 150 + p.b * 29) >> 8);
                pixels[i] = new Color32(light, light, light, p.a);
            }
            var grey = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
                { name = source.name + " lost", filterMode = source.filterMode, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            grey.SetPixels32(pixels);
            grey.Apply(false, true);
            return _greyPortraits[source] = grey;
        }

        private void ReleaseGreyPortraits()
        {
            foreach (var texture in _greyPortraits.Values)
                if (texture) { if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture); }
            _greyPortraits.Clear();
            if (_lostPortraitMaterial)
            {
                if (Application.isPlaying) Destroy(_lostPortraitMaterial); else DestroyImmediate(_lostPortraitMaterial);
                _lostPortraitMaterial = null;
            }
        }

        private void DrawPartyVitalsUnit(Rect card, ActorRecord actor, string name, bool koh, int hp, int maxHp, int cache)
        {
            if (actor == null) return;
            const float portraitSize = 56f;
            var portrait = new Rect(card.x, card.y, portraitSize, portraitSize);
            DrawHudFill(portrait, new Color(.02f, .03f, .05f, .25f));
            if (Event.current.type == EventType.Repaint)
            {
                if (koh)
                {
                    DrawPartyKohPortrait(portrait, actor);
                    float waitAge = Time.unscaledTime - _kohWaitPulseAt;
                    if (waitAge >= 0f && waitAge < .22f)
                    {
                        float pulse = Mathf.Sin((waitAge / .22f) * Mathf.PI);
                        var ring = new Color(.72f, .92f, 1f, .42f * pulse);
                        DrawHudFill(new Rect(portrait.x, portrait.y, portrait.width, 2f), ring);
                        DrawHudFill(new Rect(portrait.x, portrait.yMax - 2f, portrait.width, 2f), ring);
                        DrawHudFill(new Rect(portrait.x, portrait.y + 2f, 2f, portrait.height - 4f), ring);
                        DrawHudFill(new Rect(portrait.xMax - 2f, portrait.y + 2f, 2f, portrait.height - 4f), ring);
                        DrawHudFill(portrait, new Color(.85f, .96f, 1f, .14f * pulse));
                    }
                    DrawFamiliarConditions(portrait, actor);
                }
                else
                {
                    Color previous = GUI.color;
                    bool lost = ShownAsLost(actor, cache);
                    _greyPortrait = lost;
                    if (_greyPortrait) GUI.color *= new Color(.8f, .8f, .8f);
                    else if (Combat.HasStatus(actor, StatusId.POISON)) GUI.color *= new Color(.8f, 1f, .65f);
                    else if (Combat.HasStatus(actor, StatusId.PARALYSIS)) GUI.color *= new Color(1f, .92f, .52f);
                    else if (Combat.HasStatus(actor, StatusId.CONFUSION) || Combat.HasStatus(actor, StatusId.BRAINWASH)) GUI.color *= new Color(1f, .72f, 1f);
                    else if (Combat.HasStatus(actor, StatusId.ANGER)) GUI.color *= new Color(1f, .65f, .65f);
                    else if (Combat.HasStatus(actor, StatusId.SLEEP)) GUI.color *= new Color(.7f, .8f, 1f);
                    DrawFamiliarStatusPortrait(portrait, actor, null);
                    _greyPortrait = false;
                    GUI.color = previous;
                    if (!lost) DrawFamiliarConditions(portrait, actor);
                }
            }
            bool canOpen = !_turnBusy && !_inventoryOpen && _inventoryMenu == InventoryMenu.Closed &&
                !_settingsOpen && !_applicationUnfocused && !HudCoveredByMenu;
            if (Event.current.type == EventType.Repaint)
            {
                bool portraitHovered = canOpen && (!_mobileControls || !OnScreenButtonsEnabled) &&
                    portrait.Contains(Event.current.mousePosition);
                DrawHudBorder(portrait, portraitHovered
                    ? new Color(0.96f, 0.84f, 0.48f, 0.95f)
                    : new Color(0.76f, 0.61f, 0.32f, 0.55f), portraitHovered ? 1.5f : 1f);
            }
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
            if (Event.current.type == EventType.Repaint)
            {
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
                DrawPartyResourceBar(new Rect(left, card.y + 26f, barWidth, 12f), cache, actor, false, hp, maxHp, PartyHpColor(hp, maxHp));
                if (!koh)
                    DrawPartyResourceBar(new Rect(left, card.y + 44f, barWidth, 10f), cache, actor, true, actor.CurrentMp, actor.MaxMp,
                        actor.CurrentMp >= Mathf.Max(1, (int)actor.MaxMp) ? new Color(.12f, .36f, .86f) : new Color(.35f, .80f, 1f)); // darker when full
                // Experience towards the next level, below MP (Koh has no MP, so it takes that place).
                if (AssetMode.IsReimagined)
                {
                    ref var gauge = ref _partyGaugeStates[cache * 2];
                    float age = Time.unscaledTime - gauge.Started;
                    bool hurt = gauge.From > gauge.Target;
                    if (age >= 0 && age < .36f && gauge.From != gauge.Target && gauge.Actor == actor)
                    {
                        float fade = 1f - age / .36f;
                        var accent = hurt ? new Color(1f,.43f,.32f,fade) : new Color(.36f,1f,.72f,fade);
                        Rect reactivePortrait = portrait;
                        if (hurt && !ReduceMotionEnabled && age < .18f)
                        {
                            float shake = (1f - age / .18f) * 2.5f;
                            reactivePortrait.x += Mathf.Sin(age * 95f) * shake;
                            reactivePortrait.y += Mathf.Cos(age * 78f) * (shake * 0.6f);
                        }
                        DrawHudBorder(reactivePortrait, accent, 2f);
                        float w = reactivePortrait.width * fade;
                        DrawHudFill(new Rect(reactivePortrait.center.x-w*.5f,reactivePortrait.yMax-3f,w,3f),accent);
                    }
                }
                DrawPartyVitalsBar(new Rect(left, card.y + (koh ? 44f : 60f), barWidth, 8f),
                    PartyExperienceFraction(cache, actor, Time.unscaledTime), new Color(.78f, .80f, .84f)); // silver
            }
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

        private static void DrawPartyVitalsBar(Rect bar, float fraction, Color color, float ghostFraction = 0f, bool showSegments = true)
        {
            DrawHudFill(bar, new Color(.02f, .03f, .05f, .55f));
            DrawHudBorder(bar, color, 1f);
            float innerW = Mathf.Max(0f, bar.width - 4f);
            float clamped = Mathf.Clamp01(fraction);
            if (AssetMode.IsReimagined && ghostFraction > clamped + 0.002f)
            {
                float ghostW = innerW * Mathf.Clamp01(ghostFraction);
                DrawHudFill(new Rect(bar.x + 2f, bar.y + 2f, ghostW, bar.height - 4f), new Color(1f, 0.92f, 0.74f, 0.72f));
            }
            float fill = innerW * clamped;
            if (fill > 0f)
            {
                var fillRect = new Rect(bar.x + 2f, bar.y + 2f, fill, bar.height - 4f);
                DrawHudFill(fillRect, color);
                if (AssetMode.IsReimagined && fillRect.height >= 4f)
                {
                    DrawHudFill(new Rect(fillRect.x, fillRect.y, fillRect.width, Mathf.Min(2f, fillRect.height * 0.4f)),
                        new Color(1f, 1f, 1f, .36f));
                    DrawHudFill(new Rect(fillRect.x, fillRect.yMax - 1f, fillRect.width, 1f),
                        color * new Color(0.60f, 0.60f, 0.60f, 1f));
                }
            }
            if (AssetMode.IsReimagined && showSegments && bar.height >= 10f && innerW >= 24f)
            {
                var pipColor = new Color(0.02f, 0.04f, 0.08f, 0.42f);
                for (int i = 1; i <= 3; i++)
                {
                    float px = Mathf.Round(bar.x + 2f + innerW * (i * 0.25f));
                    DrawHudFill(new Rect(px, bar.y + 2f, 1f, bar.height - 4f), pipColor);
                }
            }
        }
    }
}
