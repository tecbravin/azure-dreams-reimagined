using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string PlayedSecondsKey = "save.played_seconds";
        private const string ManualSaveCountKey = "save.manual_count";
        private static readonly string[] SaveIconNames =
            { "Nico", "Selfi", "Fur", "Vivian", "Cherrl", "Patty", "Mia", "Beldo" };

        [SerializeField] private Texture2D[] _saveSlotIcons;
        private Texture2D[] _saveSlotIconsHD;

        private bool _saveIconsPreloading;
        private System.Collections.IEnumerator PreloadSaveSlotIcons()
        {
            _saveIconsPreloading = true;
            yield return null;
            for (int i = 0; i <= SaveIconNames.Length; i++)
            {
                SaveSlotIcon(i);
                yield return null;
            }
        }

        private Texture2D SaveSlotIcon(int index)
        {
            var original = _saveSlotIcons != null && index >= 0 && index < _saveSlotIcons.Length
                ? _saveSlotIcons[index] : null;
            if (!AssetMode.IsReimagined || index < 0 || index > SaveIconNames.Length) return original;
            if (_saveSlotIconsHD == null)
            {
                _saveSlotIconsHD = new Texture2D[SaveIconNames.Length + 1];
                for (int i = 0; i < _saveSlotIconsHD.Length; i++)
                {
                    string name = i == 0 ? "question_mark" : SaveIconNames[i - 1].ToLowerInvariant();
                    _saveSlotIconsHD[i] = AssetMode.Load<Texture2D>("UI/SaveIcons/" + name + "_save_icon");
                }
            }
            return _saveSlotIconsHD[index] ? _saveSlotIconsHD[index] : original;
        }

        private readonly SaveSystem.Checkpoint[] _checkpointSlots = new SaveSystem.Checkpoint[SaveSystem.SlotCount];
        private float _unsavedPlaySeconds;
        private Vector2 _saveListScroll;
        private int _lastVisibleSaveSelection = -1;
        private GUIStyle _saveSlotLabel, _saveSlotHeading;
        private const float SaveSlotPitch = 112f;

        private void RecordPlayTime()
        {
            TownSaveVariables.SetFloat(PlayedSecondsKey,
                TownSaveVariables.GetFloat(PlayedSecondsKey) + _unsavedPlaySeconds);
            _unsavedPlaySeconds = 0f;
        }

        private void RefreshCheckpointSlots()
        {
            for (int i = 0; i < _checkpointSlots.Length; i++) _checkpointSlots[i] = SaveSystem.ReadSlot(i);
            ResetSaveListScroll();
        }

        private void ResetSaveListScroll()
        {
            _saveListScroll = Vector2.zero;
            _lastVisibleSaveSelection = -1;
            _saveSeedLines.Clear(); // a seed may have been named or renamed since
        }

        private static readonly Color SeedSaveOutline = new(0.55f, 0.86f, 1f);
        private readonly System.Collections.Generic.Dictionary<string, (float Width, string Title, string Code)> _saveSeedLines = new();

        /// <summary>"Seed: name" (the name it has in the player's list) and its code, cut to that width.</summary>
        private (float Width, string Title, string Code) SaveSeedLines(string code, float width)
        {
            if (_saveSeedLines.TryGetValue(code, out var lines) && Mathf.Approximately(lines.Width, width)) return lines;
            string name = SavedSeeds.Load().Find(seed => seed.code == code)?.name;
            return _saveSeedLines[code] = (width, CutToWidth(string.IsNullOrEmpty(name) ? "Seed" : "Seed: " + name, width), CutToWidth(code, width));
        }

        private string CutToWidth(string text, float width)
        {
            if (CachedTextSize(_saveSlotLabel, text).x <= width) return text;
            int length = text.Length - 1;
            while (length > 1 && CachedTextSize(_saveSlotLabel, text[..length] + "…").x > width) length--;
            return text[..length].TrimEnd('-', ' ') + "…";
        }

        private SaveSystem.Checkpoint ReadAutomaticSaveSummary()
        {
            int gold = TownSaveVariables.Gold;
            if (SaveSystem.HasSave) SaveSystem.Load(out gold, out _, out _, out _);
            return new SaveSystem.Checkpoint { gold = gold, town = TownSaveVariables.Capture() };
        }

        private void DrawSaveSlotList(float width, float height, string title, SaveSystem.Checkpoint[] slots,
            int selection, bool loading, Action<int> select, Action cancel, SaveSystem.Checkpoint automatic = null,
            Action openTransfer = null)
        {
            int count = slots.Length + (automatic != null ? 1 : 0);
            float panelWidth = Mathf.Min(width - 16f, 508f);
            float panelHeight = Mathf.Min(height - 16f, count * SaveSlotPitch + 69f);
            var panel = new Rect((width - panelWidth) * 0.5f, (height - panelHeight) * 0.5f, panelWidth, panelHeight);
            DrawDialogueFrame(panel, pageCorner: false);
            _saveSlotLabel ??= new GUIStyle(_messageStyle)
                { fontSize = MinTextSize, wordWrap = false, clipping = TextClipping.Clip };
            _saveSlotHeading ??= new GUIStyle(_saveSlotLabel) { fontStyle = FontStyle.Bold };
            DrawHudText(new Rect(panel.x + 12f, panel.y + 6f, panel.width - 24f, 22f), title,
                _saveSlotHeading, dialogue: true);

            var viewport = new Rect(panel.x + 9f, panel.y + 30f, panel.width - 18f, panel.height - 69f);
            float contentHeight = count * SaveSlotPitch;
            int selectedRow = selection + (automatic != null ? 1 : 0);
            if (_lastVisibleSaveSelection != selectedRow)
            {
                float rowTop = selectedRow * SaveSlotPitch;
                _saveListScroll.y = Mathf.Clamp(_saveListScroll.y,
                    Mathf.Max(0f, rowTop + SaveSlotPitch - viewport.height), Mathf.Max(0f, rowTop));
                _lastVisibleSaveSelection = selectedRow;
            }

            int clicked = int.MinValue;
            // Own row list instead of GUI.BeginScrollView, so the card text stays crisp (HudForm.cs).
            BeginHudForm(viewport, _saveListScroll.y, contentHeight);
            for (int row = 0; row < count; row++)
            {
                if (!HudFormRow(SaveSlotPitch, out var rect, gap: 0f)) continue;
                rect.height -= 4f;
                int index = row - (automatic != null ? 1 : 0);
                var data = index < 0 ? automatic : slots[index];
                string label = index < 0 ? T("Auto", "Auto") : $"{index + 1}";
                bool interactive = !loading || data != null;
                DrawSaveSlotCard(rect, label, data, selection == index, interactive);
                if (interactive && PickerRow(rect, loading ? PickerList.Load : PickerList.Save, index)) clicked = index;
            }
            _saveListScroll.y = EndHudForm(out _, SaveSlotPitch);

            if (clicked != int.MinValue) select(clicked);
            else if (openTransfer != null)
            {
                const float gap = 8f;
                float inner = panel.width - 20f;
                float transferW = Mathf.Floor((inner - gap) * 0.62f);
                float backW = inner - gap - transferW;
                string skipKey = _skipAction != null ? BindingLabel(_skipAction) : null;
                string transferLabel = _mobileControls && !_usingGamepad || string.IsNullOrEmpty(skipKey)
                    ? TransferTitle : $"{TransferTitle} [{skipKey}]";
                if (DrawInventoryFittedButton(new Rect(panel.x + 10f, panel.yMax - 35f, transferW, 30f), transferLabel))
                    openTransfer();
                else if (DrawInventoryButton(new Rect(panel.x + 10f + transferW + gap, panel.yMax - 35f, backW, 30f),
                    WithCancelHint("Back", "Voltar"))) cancel();
            }
            else if (DrawInventoryButton(new Rect(panel.x + 10f, panel.yMax - 35f, panel.width - 20f, 30f),
                WithCancelHint("Back", "Voltar"))) cancel();
        }

        private void DrawSaveSlotCard(Rect card, string label, SaveSystem.Checkpoint data, bool selected, bool interactive = true)
        {
            Color previousColor = GUI.color;
            if (!interactive) GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b, previousColor.a * 0.62f);
            DrawHudPanel(card);
            if (Event.current.type == EventType.Repaint)
            {
                bool hovered = interactive && GUI.enabled && !selected && card.Contains(Event.current.mousePosition);
                if (selected)
                {
                    DrawHudFill(new Rect(card.x + 2f, card.y + 2f, card.width - 4f, card.height - 4f),
                        new Color(0.22f, 0.36f, 0.65f, 0.36f));
                    DrawHudBorder(card, new Color(0.96f, 0.84f, 0.48f, 0.92f), 1.5f);
                }
                else if (hovered)
                {
                    DrawHudFill(new Rect(card.x + 2f, card.y + 2f, card.width - 4f, card.height - 4f),
                        new Color(0.14f, 0.24f, 0.50f, 0.26f));
                    DrawHudBorder(card, new Color(0.84f, 0.70f, 0.38f, 0.70f), 1f);
                }
            }
            string marker = selected ? "› " : "";
            if (data == null)
            {
                DrawHudText(new Rect(card.x + 10f, card.y + 8f, card.width - 20f, 21f),
                    marker + label + "   " + T("Empty", "Vazio"), _saveSlotHeading, dialogue: true);
                DrawSaveProgressIcons(card, 0);
                GUI.color = previousColor;
                return;
            }

            int Read(string key, int fallback = 0) => (int)(data.ProgressValue(key) ?? fallback);
            int reached = Mathf.Max(Read(TownReputation.HighestFloorKey),
                data.floor > 0 ? Mathf.Clamp(data.floor - 1, 1, TowerFloorRules.BeldoFloor) : 0);
            var flags = new TownRetailScriptFlags(index => unchecked((uint)Read("retail_flag_word_" + index)), (_, _) => { });
            int milestones = TownReputation.CompletedRoutes(key => Read(key), flags.IsFlagSet);
            if (Read(BeldoClearedKey) == 1)
            {
                milestones |= 1 << (SaveIconNames.Length - 1);
                reached = TowerFloorRules.BeldoFloor;
            }
            // Saves from before the second tower kept its own record: the floor under the one it resumes on was reached.
            int reachedSecond = Mathf.Max(Read(TownReputation.HighestSecondTowerFloorKey),
                data.floor - TowerFloorRules.BeldoFloor - 1);
            int buildings = 0;
            int homeRank = Read(HomeRankKey);
            int hutRank = Read(HutRankKey);
            foreach (var project in BuildingProjects)
                if (ProjectBuilt(project, homeRank, hutRank, Read(ConstructionKey + project.Id) == 1)) buildings++;

            string hero = data.ProgressText(HeroNameKey) ?? DefaultHeroName;
            long gold = (long)data.gold + data.loot;
            string saves = data.ProgressValue(ManualSaveCountKey) is double saveCount ? $"{(int)saveCount}" : "\u2014";
            string playTime = "\u2014";
            if (data.ProgressValue(PlayedSecondsKey) is double seconds)
            {
                var elapsed = TimeSpan.FromSeconds(Math.Clamp(seconds, 0d, int.MaxValue));
                playTime = $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
            }
            string highest = reached > 0 ? $"{reached}" : data.ProgressValue(TownReputation.HighestFloorKey).HasValue ? "0" : "\u2014";
            string location = data.floor == 0 ? T("Town (Monsbaiya)", "Cidade (Monsbaiya)") :
                SaveFloorLocation(data.floor);

            float left = (card.width - 22f) * 0.64f, right = card.width - 20f - left;
            DrawHudText(new Rect(card.x + 10f, card.y + 3f, left, 18f),
                marker + label + "  \u00b7  " + hero,
                _saveSlotHeading, dialogue: true);
            DrawHudText(new Rect(card.x + left + 10f, card.y + 3f, right, 18f),
                T($"Time {playTime}", $"Tempo {playTime}"), _saveSlotLabel, dialogue: true);
            float line = card.width - 20f;
            DrawHudText(new Rect(card.x + 10f, card.y + 22f, line * 0.415f, 18f),
                saves, _saveSlotLabel, dialogue: true);
            DrawHudText(new Rect(card.x + 10f + line * 0.415f, card.y + 22f, line * 0.26f, 18f),
                $"{gold}G", _saveSlotLabel, dialogue: true);
            string highestText = reachedSecond > 0
                ? T($"Highest floor: Tower 2, {reachedSecond}F", $"Andar mais alto: Torre 2, {reachedSecond}F")
                : reached > 0
                    ? T($"Highest floor: Tower {highest}F", $"Andar mais alto: Torre {highest}F")
                    : T($"Highest floor: Tower {highest}", $"Andar mais alto: Torre {highest}");
            DrawHudText(new Rect(card.x + 10f, card.y + 41f, card.width - 20f, 18f), highestText, _saveSlotLabel, dialogue: true);
            DrawHudText(new Rect(card.x + 10f + line * 0.675f, card.y + 22f, line * 0.325f, 18f),
                T($"Buildings {buildings}", $"Obras {buildings}"), _saveSlotLabel, dialogue: true);
            DrawSaveProgressIcons(card, milestones);
            string seed = data.ProgressText(SeedRules.CodeKey);
            bool seeded = !string.IsNullOrEmpty(seed);
            DrawHudText(new Rect(card.x + 10f, card.y + 86f, card.width - 20f, 19f), location,
                _saveSlotLabel, dialogue: true);
            if (!seeded) { GUI.color = previousColor; return; }
            if (Event.current.type == EventType.Repaint)
            {
                float seedIconSize = SaveIconSize(card);
                var seedRect = new Rect(card.xMax - 12f - seedIconSize, card.y + 60f, seedIconSize, seedIconSize);
                DrawSaveSeedIcon(seedRect);
            }
            DrawHudBorder(card, SeedSaveOutline, 2f);
            GUI.color = previousColor;
        }

        private void DrawSaveSeedIcon(Rect rect)
        {
            var sprite = SuppliedItemSprite("seed") ?? RetailGroundItemSprite(GroundIconSlot(AzureDreams.Core.ItemSystem.Kind.Seed, 0));
            if (sprite) DrawItemSprite(rect, sprite);
        }

        private static float SaveIconSize(Rect card) => Mathf.Min(25f, (card.width - 24f) / 16f);

        private void DrawSaveProgressIcons(Rect card, int milestones)
        {
            float size = SaveIconSize(card);
            for (int i = 0; i < SaveIconNames.Length; i++)
            {
                bool unlocked = (milestones & (1 << i)) != 0;
                int textureIndex = unlocked ? i + 1 : 0;
                var texture = SaveSlotIcon(textureIndex);
                var rect = new Rect(card.x + 10f + i * (size + 2f), card.y + 60f, size, size);
                if (texture) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
                else DrawHudText(rect, unlocked ? SaveIconNames[i].Substring(0, 1) : "?",
                    _saveSlotLabel, dialogue: true);
            }
        }
    }
}
