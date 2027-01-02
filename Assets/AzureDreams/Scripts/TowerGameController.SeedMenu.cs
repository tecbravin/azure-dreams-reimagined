using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using ItemKind = AzureDreams.Core.ItemSystem.Kind;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Seeding menu: "Create Seed" in Settings (rules, starting items, save with a name, code to share) and the question
    /// asked by New Game (normal game, type a code, pick a saved seed). The rules themselves live in SeedRules.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum SeedPage { Closed, Options, Items, Monsters, Text, Show, Saved, NewGame }
        private enum SeedTextUse { Gold, Name, Code, Import, ImportName }

        private const float SeedHelpHeight = 96f, SeedFooterHeight = 34f;
        internal const byte PortableElevatorSubtype = 16; // category 12 (collar, gifts, misc)
        private const string SeedTextControl = "Seed text";

        private SeedPage _seedPage, _seedTextReturn, _seedShowReturn;
        private SeedTextUse _seedTextUse;
        private SeedRules _seedDraft;
        private string _seedText = string.Empty, _seedNotice, _seedShownName, _seedShownCode, _seedFocusHelp;
        private bool _seedForNewGame, _seedDeleteArmed;
        private List<SavedSeeds.Entry> _seedEntries;
        private readonly Dictionary<SeedPage, (float Scroll, float Height)> _seedScrolls = new();
        private List<(byte Kind, byte Id, string Name)> _seedCatalog;
        private string _seedCatalogLanguage;
        private GUIStyle _seedHelpStyle;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void Azure_CopyText(string text, string title);
#endif

        private static readonly SeedOption[] SeedMenuOrder =
        {
            SeedOption.Gold, SeedOption.RandomMonsters, SeedOption.RandomSpells, SeedOption.EnemyElements, SeedOption.StarterMonster,
            SeedOption.StarterElement, SeedOption.KohElement, SeedOption.DormantSpells, SeedOption.MonsterRate, SeedOption.LevelMinutes,
            SeedOption.BarongFirstFloor, SeedOption.AllLiftable, SeedOption.ItemRate, SeedOption.BarongItems, SeedOption.NewBalls,
            SeedOption.PortableElevators, SeedOption.RandomEggs, SeedOption.RandomStarterItems, SeedOption.Survival, SeedOption.NoEntryLimit,
            SeedOption.BlueCollar, SeedOption.FullBlacksmith, SeedOption.SingleRooms, SeedOption.SecondTowerOpen, SeedOption.SeededTower,
            SeedOption.TrapRate, SeedOption.TrapWarp, SeedOption.TrapSlam, SeedOption.TrapFrog, SeedOption.TrapPrison, SeedOption.TrapUpheaval,
            SeedOption.TrapGoUp, SeedOption.TrapGoDown, SeedOption.TrapSleep, SeedOption.TrapSeal, SeedOption.TrapReversal, SeedOption.TrapStench,
            SeedOption.TrapChaos, SeedOption.TrapBlinder, SeedOption.TrapBump, SeedOption.TrapRust, SeedOption.TrapSlow, SeedOption.TrapBomb,
            SeedOption.TrapPoison, SeedOption.TrapCrack, SeedOption.MonsterDen
        };

        // ------------------------------------------------------------------ opening and closing
        private void OpenSeedCreator()
        {
            _settingsRow = SeedMenuRow;
            _seedForNewGame = false;
            if (_seedDraft == null) ResetSeedDraft();
            ShowSeedPage(SeedPage.Options);
        }

        private void ResetSeedDraft() =>
            _seedDraft = new SeedRules { Number = unchecked((uint)Guid.NewGuid().GetHashCode()) };

        private void ShowSeedPage(SeedPage page)
        {
            _seedPage = page;
            _seedNotice = null;
            _seedDeleteArmed = false;
            _touchSettingsTooltip = null;
            ResetFormNavigation();
            if (page is SeedPage.NewGame or SeedPage.Show) _formNavFocus = 0; // plain questions: confirm works at once
        }

        private void SeedBack()
        {
            PlayRetailSound(RetailSfx.Cancel);
            switch (_seedPage)
            {
                case SeedPage.Items or SeedPage.Monsters: ShowSeedPage(SeedPage.Options); break;
                case SeedPage.Text: ShowSeedPage(_seedTextReturn); break;
                case SeedPage.Show: ShowSeedPage(_seedShowReturn); break;
                case SeedPage.Saved: ShowSeedPage(_seedForNewGame ? SeedPage.NewGame : SeedPage.Options); break;
                case SeedPage.Options when _seedForNewGame:
                    _seedEntries = SavedSeeds.Load();
                    ShowSeedPage(SeedPage.NewGame);
                    break;
                case SeedPage.NewGame:
                    _seedPage = SeedPage.Closed;
                    _titlePage = TitlePage.Main;
                    break;
                default: _seedPage = SeedPage.Closed; break;
            }
        }

        // ------------------------------------------------------------------ new game
        /// <summary>New Game asks for a seed first; every way out of the question starts the game or returns to the title.</summary>
        private void AskNewGameSeed()
        {
            _titlePage = TitlePage.Seed;
            _seedForNewGame = true;
            _seedEntries = SavedSeeds.Load();
            ShowSeedPage(SeedPage.NewGame);
        }

        private bool TryStartSeed(string code)
        {
            var rules = ReadSeedCode(code);
            if (rules == null) return false;
            StartSeededGame(rules);
            return true;
        }

        /// <summary>The rules of a typed code, or null with the reason on screen.</summary>
        private SeedRules ReadSeedCode(string code)
        {
            var rules = SeedRules.Decode(code);
            if (rules == null)
            {
                PlayRetailSound(RetailSfx.LiftFail);
                _seedNotice = FileText("This code is incomplete, mistyped or from a newer version.", "Este código está incompleto, com erro ou é de uma versão mais nova.",
                    "El código está incompleto, mal escrito o es de una versión más nueva.", "Der Code ist unvollständig, falsch oder aus einer neueren Version.",
                    "Ce code est incomplet, erroné ou vient d’une version plus récente.");
            }
            return rules;
        }

        // ------------------------------------------------------------------ import (someone else's code, kept for later)
        private string _seedImportCode;

        private static string SeedImportLabel => FileText("Import seed", "Importar seed", "Importar seed", "Seed importieren", "Importer une seed");

        private bool DrawSeedImportRow() => SeedRow(FileText("Type a code you received. It is saved in your list to use later.",
            "Digite um código que você recebeu. Ele fica salvo na sua lista para usar depois.", "Escribe un código que recibiste. Se guarda en tu lista para usarlo después.",
            "Gib einen erhaltenen Code ein. Er wird in deiner Liste für später gespeichert.", "Saisissez un code reçu. Il est gardé dans votre liste pour plus tard."), out var row) &&
            HudFormButton(row, SeedImportLabel);

        private void ImportSeedCode(string text)
        {
            var rules = ReadSeedCode(text);
            if (rules == null) return;
            _seedImportCode = rules.Encode();
            PlayRetailSound(RetailSfx.Confirm);
            EditSeedText(SeedTextUse.ImportName);
        }

        /// <summary>The name this code already has in the list, or the first free "Seed N".</summary>
        internal static string ImportedSeedName(List<SavedSeeds.Entry> seeds, string code)
        {
            var known = seeds.Find(seed => seed.code == code);
            if (known != null) return known.name;
            int number = 1;
            while (seeds.Exists(seed => seed.name == "Seed " + number)) number++;
            return "Seed " + number;
        }

        private void StartSeededGame(SeedRules rules)
        {
            _newGameSeed = rules?.Encode();
            _seedPage = SeedPage.Closed;
            PlayRetailSound(RetailSfx.Confirm);
            BeginNewGame();
        }

        private string _newGameSeed;

        // ------------------------------------------------------------------ text entry (gold, name, code)
        private void EditSeedText(SeedTextUse use)
        {
            if (_seedPage != SeedPage.Text) _seedTextReturn = _seedPage; // the name of an imported seed follows its code
            _seedTextUse = use;
            _seedText = use == SeedTextUse.Gold ? _seedDraft[SeedOption.Gold].ToString() :
                use == SeedTextUse.ImportName ? ImportedSeedName(SavedSeeds.Load(), _seedImportCode) : string.Empty;
            ShowSeedPage(SeedPage.Text);
        }

        private int SeedTextLimit => _seedTextUse switch { SeedTextUse.Gold => 6, SeedTextUse.Name or SeedTextUse.ImportName => SavedSeeds.NameLimit, _ => 160 };

        private string SeedTextTitle => _seedTextUse switch
        {
            SeedTextUse.Gold => SeedOptionName(SeedOption.Gold),
            SeedTextUse.Name or SeedTextUse.ImportName => FileText("Name of the seed", "Nome da seed", "Nombre de la seed", "Name des Seeds", "Nom de la seed"),
            _ => FileText("Seed code", "Código da seed", "Código de la seed", "Seed-Code", "Code de la seed")
        };

        private void ConfirmSeedText()
        {
            string text = (_seedText ?? string.Empty).Trim();
            switch (_seedTextUse)
            {
                case SeedTextUse.Gold:
                    int gold = 0;
                    foreach (char digit in text)
                        if (digit is >= '0' and <= '9') gold = Mathf.Min(SeedRules.MaxGold, gold * 10 + digit - '0');
                    _seedDraft[SeedOption.Gold] = gold;
                    PlayRetailSound(RetailSfx.Confirm);
                    ShowSeedPage(SeedPage.Options);
                    break;
                case SeedTextUse.Name or SeedTextUse.ImportName:
                    if (text.Length == 0) { PlayRetailSound(RetailSfx.LiftFail); return; }
                    string code = _seedTextUse == SeedTextUse.ImportName ? _seedImportCode : _seedDraft.Encode();
                    var seeds = SavedSeeds.Load();
                    bool stored = SavedSeeds.Add(seeds, text, code);
                    if (stored) SavedSeeds.Store(seeds);
                    _seedEntries = seeds;
                    PlayRetailSound(stored ? RetailSfx.Restore : RetailSfx.LiftFail);
                    ShowSeedCode(text, code, _seedTextUse == SeedTextUse.ImportName ? SeedPage.Saved : SeedPage.Options);
                    if (!stored) _seedNotice = FileText("The list is full: delete a saved seed first. The code still works.", "A lista está cheia: apague uma seed salva antes. O código funciona mesmo assim.",
                        "La lista está llena: borra una seed antes. El código funciona igual.", "Die Liste ist voll: lösche zuerst einen Seed. Der Code gilt trotzdem.",
                        "La liste est pleine : supprimez d’abord une seed. Le code reste valable.");
                    break;
                case SeedTextUse.Import:
                    ImportSeedCode(text);
                    break;
                default:
                    TryStartSeed(text);
                    break;
            }
        }

        private void PasteSeedText()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // The browser only lets its own box paste.
            _seedText = Azure_PromptText(SeedTextTitle, _seedText ?? string.Empty, SeedTextLimit);
#else
            string pasted = GUIUtility.systemCopyBuffer ?? string.Empty;
            _seedText = pasted.Length > SeedTextLimit ? pasted[..SeedTextLimit] : pasted;
#endif
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void CopySeedCode(string code)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Azure_CopyText(code, SeedTextTitle);
#else
            GUIUtility.systemCopyBuffer = code;
#endif
            PlayRetailSound(RetailSfx.Confirm);
            _seedNotice = FileText("Code copied.", "Código copiado.", "Código copiado.", "Code kopiert.", "Code copié.");
        }

        private void ShowSeedCode(string name, string code, SeedPage back)
        {
            _seedShownName = name;
            _seedShownCode = code;
            ShowSeedPage(SeedPage.Show);
            _seedShowReturn = back;
        }

        // ------------------------------------------------------------------ input
        private void HandleSeedInput()
        {
            if (_seedPage == SeedPage.Text)
            {
                if (HandleNameKeyboard()) return;
                var keys = Keyboard.current;
                if (keys?.escapeKey.wasPressedThisFrame == true) SeedBack();
                else if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) ConfirmSeedText();
                return;
            }
            if (_cancel?.WasPressedThisFrame() == true) { SeedBack(); return; }
            ReadFormNavigation();
        }

        // ------------------------------------------------------------------ drawing
        private void DrawSeedMenu(float width, float height)
        {
            var panel = new Rect(0f, 0f, width, height);
            DrawHudPanel(panel);
            _hudFormTooltip = null;
            if (Event.current.type == EventType.Repaint) _seedFocusHelp = null;
            _seedHelpStyle ??= new GUIStyle(_messageStyle) { wordWrap = true, alignment = TextAnchor.UpperLeft };
            _settingsHeadingStyle ??= new GUIStyle(GUI.skin.label) { fontSize = MinTextSize, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var area = new Rect(24f, 14f, width - 48f, height - 28f);
            var body = new Rect(area.x, area.y + 34f, area.width, area.height - 34f);
            DrawHudText(new Rect(area.x, area.y, area.width, 30f), SeedPageTitle(), _settingsHeadingStyle, dialogue: true);
            if (Event.current.type == EventType.Repaint)
                DrawHudFill(new Rect(area.x, area.y + 30f, area.width, 1f), new Color(HudGold.r, HudGold.g, HudGold.b, 0.55f));
            switch (_seedPage)
            {
                case SeedPage.Options: DrawSeedOptions(body); break;
                case SeedPage.Items: DrawSeedItems(body); break;
                case SeedPage.Monsters: DrawSeedMonsters(body); break;
                case SeedPage.Saved: DrawSavedSeeds(body); break;
                case SeedPage.Text: DrawSeedText(body, width, height); break;
                case SeedPage.Show: DrawSeedCode(body); break;
                case SeedPage.NewGame: DrawSeedQuestion(body); break;
            }
        }

        private string SeedPageTitle() => _seedPage switch
        {
            SeedPage.Items => $"{SeedItemsLabel}: {_seedDraft.Items.Count}/{SeedRules.MaxItems}",
            SeedPage.Monsters => SeedOptionName(SeedOption.StarterMonster),
            SeedPage.Saved => SeedSavedLabel,
            SeedPage.Text => SeedTextTitle,
            SeedPage.Show => _seedShownName,
            SeedPage.NewGame => FileText("Play with a seed?", "Jogar com uma seed?", "¿Jugar con una seed?", "Mit einem Seed spielen?", "Jouer avec une seed ?"),
            _ => SeedCreateLabel
        };

        // The list wraps around, so the buttons under it are one step up from its first row.
        private void BeginSeedForm(Rect viewport)
        {
            _seedScrolls.TryGetValue(_seedPage, out var state);
            if (Event.current.type == EventType.Repaint && _formNavTotal > 0)
            {
                if (_formNavStep < 0 && _formNavFocus == 0) _formNavFocus = _formNavTotal;
                else if (_formNavStep > 0 && _formNavFocus == _formNavTotal - 1) _formNavFocus = -1;
            }
            BeginHudForm(viewport, state.Scroll, state.Height);
            BeginFormNavigation();
        }

        private float _seedFormScroll, _seedFormHeight;
        private void EndSeedList() => _seedFormScroll = EndHudForm(out _seedFormHeight);

        private void EndSeedForm(SeedPage page, float viewportHeight) =>
            _seedScrolls[page] = (EndFormNavigation(_seedFormScroll, viewportHeight), _seedFormHeight);

        private bool SeedRow(string help, out Rect row, float height = SettingsRowHeight)
        {
            FormNavItem();
            if (_formNavNext) _formNavBottom = _formCursor + height;
            if (!HudFormRow(height, out row)) return false;
            HudFormTooltip(row, help);
            if (_formRowFocused && Event.current.type == EventType.Repaint) _seedFocusHelp = help;
            return true;
        }

        // A button outside the scrolling list that the cursor also reaches.
        private bool SeedFooterButton(Rect rect, string label)
        {
            FormNavItem();
            _formRowFocused = _formNavNext;
            _formNavNext = false;
            bool clicked = HudFormButton(rect, label, confirmSound: false);
            _formRowFocused = false;
            return clicked;
        }

        private bool SeedFooterDoor(Rect rect)
        {
            bool clicked = SeedFooterButton(rect, string.Empty);
            DrawDoorIcon(rect);
            return clicked;
        }

        /// <summary>Label, "‹ value ›". Click a side, use left/right, or confirm for the next value. Returns the step asked for.</summary>
        private int SeedStepper(Rect rect, string label, string value, bool less, bool more)
        {
            const float arrow = 34f;
            float labelWidth = rect.width * SeedLabelShare;
            bool hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint && hovered)
                DrawHudFill(rect, new Color(0.16f, 0.26f, 0.52f, 0.24f));
            HudFormLabel(new Rect(rect.x, rect.y, labelWidth, rect.height), label, _formRowFocused, SeedLabelStyle);
            int step = FormNavSide();
            if (step == 0 && FormNavConfirmed()) step = 1;
            _formNavInChoice = true;
            var left = new Rect(rect.x + labelWidth + 6f, rect.y, arrow, rect.height);
            var right = new Rect(rect.xMax - arrow, rect.y, arrow, rect.height);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && less;
            if (HudFormButton(left, "‹", confirmSound: false)) step = -1;
            GUI.enabled = enabled && more;
            if (HudFormButton(right, "›", confirmSound: false)) step = 1;
            GUI.enabled = enabled;
            _formNavInChoice = false;
            var valueBox = new Rect(left.xMax + 4f, rect.y + 2f, Mathf.Max(1f, right.x - left.xMax - 8f), Mathf.Max(1f, rect.height - 4f));
            if (Event.current.type == EventType.Repaint)
            {
                DrawHudFill(valueBox, HudDim(HudFillDark));
                DrawHudBorder(valueBox, HudDim(hovered || _formRowFocused ? HudGoldBright : new Color(HudGold.r, HudGold.g, HudGold.b, 0.42f)), 1f);
            }
            DrawInventoryFittedText(valueBox, value, SeedValueStyle);
            if (step < 0 && !less || step > 0 && !more) return 0;
            if (step != 0) PlayRetailSound(RetailSfx.Cursor);
            return step;
        }

        private const float SeedLabelShare = .55f;
        private GUIStyle _seedLabelStyle, _seedLabelSource;
        private GUIStyle SeedLabelStyle
        {
            get
            {
                if (_seedLabelStyle != null && _seedLabelSource == _bodyStyle) return _seedLabelStyle;
                _seedLabelSource = _bodyStyle;
                return _seedLabelStyle = new GUIStyle(_bodyStyle) { wordWrap = true, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            }
        }

        // Long names take a second line instead of shrinking (narrow screens, German).
        private float SeedRowHeight(string label, float width) =>
            Mathf.Max(SettingsRowHeight, CachedTextHeight(SeedLabelStyle, label, width) + 4f);

        private GUIStyle _seedValueStyle;
        private GUIStyle SeedValueStyle => _seedValueStyle ??= new GUIStyle(_bodyStyle)
            { alignment = TextAnchor.MiddleCenter, wordWrap = false, normal = { textColor = HudGoldBright } };

        private float SeedNoticeHeight(float width) =>
            Mathf.Max(46f, CachedTextHeight(_seedHelpStyle, _seedNotice, width - 20f) + 14f);

        private void DrawSeedHelp(Rect rect, string idle)
        {
            string help = _seedNotice ?? (UseCompactMobileHud ? _touchSettingsTooltip ?? _hudFormTooltip : _hudFormTooltip) ?? _seedFocusHelp ?? idle;
            if (string.IsNullOrEmpty(help)) return;
            // A long explanation grows over the end of the list.
            float needed = CachedTextHeight(_seedHelpStyle, help, rect.width - 20f) + 14f;
            if (needed > rect.height) rect.yMin -= needed - rect.height;
            DrawHudPanel(rect);
            DrawHudText(new Rect(rect.x + 10f, rect.y + 7f, rect.width - 20f, rect.height - 14f), help, _seedHelpStyle);
        }

        private void DrawSeedOptions(Rect body)
        {
            var footer = new Rect(body.x, body.yMax - SeedFooterHeight, body.width, SeedFooterHeight);
            var help = new Rect(body.x, footer.y - 6f - SeedHelpHeight, body.width, SeedHelpHeight);
            var viewport = new Rect(body.x + 14f, body.y, body.width - 14f, help.y - 6f - body.y);
            BeginSeedForm(viewport);
            bool import = DrawSeedImportRow();
            for (int i = 0; i < SeedMenuOrder.Length; i++)
            {
                DrawSeedOption(SeedMenuOrder[i]);
                if (SeedMenuOrder[i] != SeedOption.Gold) continue;
                if (SeedRow(FileText("Up to 20 items that start in your bag. What does not fit goes to the storage at home.", "Até 20 itens que já começam na sua bolsa. O que não couber vai para o depósito de casa.",
                    "Hasta 20 objetos que empiezan en tu bolsa. Lo que no quepa va al almacén de casa.", "Bis zu 20 Gegenstände in deiner Tasche zu Beginn. Was nicht passt, kommt ins Lager zu Hause.",
                    "Jusqu’à 20 objets dans votre sac au départ. Le surplus va dans la réserve de la maison."), out var items) &&
                    HudFormButton(items, $"{SeedItemsLabel}: {_seedDraft.Items.Count}/{SeedRules.MaxItems}")) ShowSeedPage(SeedPage.Items);
            }
            EndSeedList();
            float quarter = (footer.width - 18f) / 4f;
            bool save = SeedFooterButton(new Rect(footer.x, footer.y, quarter, footer.height), FileText("Save", "Salvar", "Guardar", "Speichern", "Garder"));
            bool saved = SeedFooterButton(new Rect(footer.x + quarter + 6f, footer.y, quarter, footer.height), "Seeds");
            bool reset = SeedFooterButton(new Rect(footer.x + (quarter + 6f) * 2f, footer.y, quarter, footer.height), FileText("Reset", "Zerar", "Limpiar", "Leeren", "Effacer"));
            bool exit = SeedFooterDoor(new Rect(footer.x + (quarter + 6f) * 3f, footer.y, quarter, footer.height));
            EndSeedForm(SeedPage.Options, viewport.height);
            DrawSeedHelp(help, FileText("Choose special rules to make yourself stronger or the game harder, then save the seed to get a code you can share.",
                "Escolha regras especiais para ficar mais forte ou deixar o jogo mais difícil. Depois salve a seed para receber um código e compartilhar.",
                "Elige reglas especiales para ser más fuerte o hacer el juego más difícil. Después guarda la seed y comparte su código.",
                "Wähle besondere Regeln, um stärker zu werden oder das Spiel zu erschweren. Speichere dann den Seed und teile den Code.",
                "Choisissez des règles pour être plus fort ou corser le jeu, puis enregistrez la seed et partagez son code."));
            if (import) EditSeedText(SeedTextUse.Import);
            else if (save) { PlayRetailSound(RetailSfx.Confirm); EditSeedText(SeedTextUse.Name); }
            else if (saved) { PlayRetailSound(RetailSfx.Confirm); _seedEntries = SavedSeeds.Load(); ShowSeedPage(SeedPage.Saved); }
            else if (reset) { PlayRetailSound(RetailSfx.Cancel); ResetSeedDraft(); }
            else if (exit) SeedBack();
        }

        private void DrawSeedOption(SeedOption option)
        {
            var range = SeedRules.Range(option);
            string name = SeedRowName(option);
            bool stepper = option is not (SeedOption.Gold or SeedOption.StarterMonster) && range.Max > 1;
            if (!SeedRow(SeedOptionHelp(option), out var row, SeedRowHeight(name, stepper ? HudFormWidth * SeedLabelShare : HudFormWidth - 40f))) return;
            int value = _seedDraft[option];
            if (option == SeedOption.Gold)
            {
                if (HudFormButton(row, $"{SeedOptionName(option)}: {value} G")) EditSeedText(SeedTextUse.Gold);
            }
            else if (option == SeedOption.StarterMonster)
            {
                if (HudFormButton(row, $"{SeedOptionName(option)}: {SeedValueText(option, value)}")) ShowSeedPage(SeedPage.Monsters);
            }
            else if (range.Max == 1) _seedDraft[option] = HudFormToggle(row, name, value != 0) ? 1 : 0;
            else
            {
                int step = SeedStepper(row, name, SeedValueText(option, value), value > range.Min, value < range.Max);
                if (step != 0) _seedDraft[option] = value + step;
            }
        }

        private List<(byte Kind, byte Id, string Name)> SeedCatalog()
        {
            if (_seedCatalog != null && _seedCatalogLanguage == GameLanguage.CurrentCode) return _seedCatalog;
            _seedCatalogLanguage = GameLanguage.CurrentCode;
            _seedCatalog = new List<(byte, byte, string)>();
            foreach (var entry in InventoryText.Entries)
                if (CanStartWith((byte)entry.kind, (byte)entry.id)) _seedCatalog.Add(((byte)entry.kind, (byte)entry.id, T(entry.en, entry.ptBr)));
            var species = GetEggCatalog()?.species;
            if (species != null)
                foreach (var entry in species)
                    if (HasOwnEgg(entry.id) && !IsGuestMonster(entry.id))
                        _seedCatalog.Add((MonsterEgg.Kind, (byte)entry.id, FileText($"{entry.name} egg", $"Ovo de {entry.name}", $"Huevo de {entry.name}", $"{entry.name}-Ei", $"Œuf de {entry.name}")));
            _seedCatalog.Sort((a, b) => a.Kind != b.Kind ? SeedKindOrder(a.Kind).CompareTo(SeedKindOrder(b.Kind)) : a.Id.CompareTo(b.Id));
            return _seedCatalog;
        }

        private static int SeedKindOrder(byte kind) => kind switch
        {
            ItemKind.Sword => 0, ItemKind.Wand => 1, ItemKind.Shield => 2, ItemKind.Ball => 3, _ => 10 + kind
        };

        /// <summary>Story items, coins and the second copies kept by the disc are not offered.</summary>
        internal static bool CanStartWith(byte kind, byte id) => kind switch
        {
            13 or 14 => false,
            12 => id is 11 or 12 or 13 or 14 or PortableElevatorSubtype or FireRaySubtype or WaterRaySubtype or WindRaySubtype,
            ItemKind.Herb => id != ShopMedicinalHerbSubtype,
            ItemKind.Sword => id != SeraphimKeepsake,
            MonsterEgg.Kind => id is > 0 and < (byte)MonsterSpecies.FROG,
            _ => id > 0
        };

        private void DrawSeedItems(Rect body)
        {
            var back = new Rect(body.x, body.yMax - SeedFooterHeight, body.width, SeedFooterHeight);
            var viewport = new Rect(body.x + 14f, body.y, body.width - 14f, back.y - 6f - body.y);
            BeginSeedForm(viewport);
            foreach (var entry in SeedCatalog())
            {
                if (!SeedRow(string.Empty, out var row, SeedRowHeight(entry.Name, HudFormWidth * SeedLabelShare))) continue;
                int count = 0;
                foreach (var item in _seedDraft.Items)
                    if (item.Kind == entry.Kind && item.Id == entry.Id) count++;
                int step = SeedStepper(row, entry.Name, count.ToString(), count > 0, _seedDraft.Items.Count < SeedRules.MaxItems);
                if (step > 0) _seedDraft.Items.Add((entry.Kind, entry.Id));
                else if (step < 0) _seedDraft.Items.Remove((entry.Kind, entry.Id));
            }
            EndSeedList();
            bool leave = SeedFooterDoor(back);
            EndSeedForm(SeedPage.Items, viewport.height);
            if (leave) SeedBack();
        }

        private void DrawSeedMonsters(Rect body)
        {
            var back = new Rect(body.x, body.yMax - SeedFooterHeight, body.width, SeedFooterHeight);
            var viewport = new Rect(body.x + 14f, body.y, body.width - 14f, back.y - 6f - body.y);
            int current = SeedStarterSpecies(_seedDraft), picked = 0;
            BeginSeedForm(viewport);
            var species = GetEggCatalog()?.species;
            if (species != null)
                foreach (var entry in species)
                    if (entry.id != (int)MonsterSpecies.FROG && !IsGuestMonster(entry.id) && SeedRow(string.Empty, out var row) &&
                        HudFormButton(row, entry.name, entry.id == current)) picked = entry.id;
            EndSeedList();
            bool leave = SeedFooterDoor(back);
            EndSeedForm(SeedPage.Monsters, viewport.height);
            if (picked > 0)
            {
                _seedDraft[SeedOption.StarterMonster] = picked == (int)MonsterSpecies.KEWNE ? 0 : picked;
                ShowSeedPage(SeedPage.Options);
            }
            else if (leave) SeedBack();
        }

        internal static int SeedStarterSpecies(SeedRules rules) =>
            rules[SeedOption.StarterMonster] is var id && id is > 0 and < (int)MonsterSpecies.FROG ? id : (int)MonsterSpecies.KEWNE;

        private void DrawSavedSeeds(Rect body)
        {
            var back = new Rect(body.x, body.yMax - SeedFooterHeight, body.width, SeedFooterHeight);
            var viewport = new Rect(body.x + 14f, body.y, body.width - 14f, back.y - 6f - body.y - (_seedNotice != null ? SeedNoticeHeight(body.width) + 6f : 0f));
            SavedSeeds.Entry picked = null;
            _seedEntries ??= SavedSeeds.Load();
            BeginSeedForm(viewport);
            bool import = !_seedForNewGame && DrawSeedImportRow(); // New Game has its own "Enter a code"
            string current = FileText("This game's seed", "Seed deste jogo", "Seed de esta partida", "Seed dieses Spiels", "Seed de cette partie");
            if (!_seedForNewGame && _titlePage == TitlePage.Closed && SeedRules.HasSeed && SeedRow(string.Empty, out var own) && HudFormButton(own, current))
                picked = new SavedSeeds.Entry { name = current, code = SeedRules.Active.Encode() };
            foreach (var entry in _seedEntries)
                if (SeedRow(string.Empty, out var row) && HudFormButton(row, entry.name)) picked = entry;
            if (_seedEntries.Count == 0 && HudFormRow(SettingsRowHeight, out var empty))
                HudFormLabel(empty, FileText("No saved seeds yet.", "Nenhuma seed salva ainda.", "Aún no hay seeds guardadas.", "Noch keine Seeds gespeichert.", "Aucune seed enregistrée."));
            EndSeedList();
            bool leave = SeedFooterDoor(back);
            EndSeedForm(SeedPage.Saved, viewport.height);
            if (_seedNotice != null) DrawSeedHelp(new Rect(body.x, back.y - 6f, body.width, 0f), null);
            if (import) EditSeedText(SeedTextUse.Import);
            else if (picked != null)
            {
                if (_seedForNewGame) TryStartSeed(picked.code);
                else ShowSeedCode(picked.name, picked.code, SeedPage.Saved);
            }
            else if (leave) SeedBack();
        }

        private void DrawSeedCode(Rect body)
        {
            var viewport = new Rect(body.x + 14f, body.y, body.width - 14f, body.height);
            bool saved = _seedEntries != null && _seedEntries.Exists(entry => entry.code == _seedShownCode);
            BeginSeedForm(viewport);
            float codeHeight = CachedTextHeight(_seedHelpStyle, _seedShownCode, HudFormWidth - 24f) + 20f;
            if (HudFormRow(codeHeight, out var code))
            {
                bool copied = !string.IsNullOrEmpty(_seedNotice);
                DrawHudFill(code, copied ? new Color(0.10f, 0.16f, 0.28f, 0.94f) : HudFillDark);
                DrawHudBorder(code, copied ? HudGoldBright : HudGold, copied ? 2f : 1f);
                DrawHudText(new Rect(code.x + 12f, code.y + 10f, code.width - 24f, code.height - 20f), _seedShownCode, _seedHelpStyle);
            }
            string note = _seedNotice ?? FileText("Send this code to other players: choosing New Game and typing it starts the game with these rules.",
                "Envie este código para outros jogadores: em Novo jogo, digitar o código começa o jogo com estas regras.",
                "Envía este código a otros jugadores: en Nueva partida, escribirlo empieza el juego con estas reglas.",
                "Schicke diesen Code anderen Spielern: Neues Spiel wählen, Code eingeben, und es gelten diese Regeln.",
                "Envoyez ce code à d’autres joueurs : Nouvelle partie, puis le code, et la partie suit ces règles.");
            float noteHeight = CachedTextHeight(_seedHelpStyle, note, HudFormWidth) + 6f;
            if (HudFormRow(noteHeight, out var noteRow)) DrawHudText(noteRow, note, _seedHelpStyle);
            bool copy = SeedRow(string.Empty, out var copyRow) && HudFormButton(copyRow, FileText("Copy code", "Copiar código", "Copiar código", "Code kopieren", "Copier le code"), confirmSound: false);
            bool edit = SeedRow(string.Empty, out var editRow) && HudFormButton(editRow, FileText("Edit a copy", "Editar uma cópia", "Editar una copia", "Kopie bearbeiten", "Modifier une copie"));
            Rect deleteRow = default;
            bool delete = saved && SeedRow(string.Empty, out deleteRow) && HudFormButton(deleteRow, _seedDeleteArmed
                ? FileText("Delete? Press again to confirm.", "Apagar? Aperte de novo para confirmar.", "¿Borrar? Pulsa otra vez.", "Löschen? Zum Bestätigen erneut drücken.", "Supprimer ? Appuyez encore.")
                : FileText("Delete", "Apagar", "Borrar", "Löschen", "Supprimer"), confirmSound: false);
            if (saved && _seedDeleteArmed && deleteRow.width > 0f && Event.current.type == EventType.Repaint)
            {
                var danger = new Color(0.95f, 0.34f, 0.30f, 0.92f);
                DrawHudBorder(deleteRow, danger, 2f);
                DrawHudFill(new Rect(deleteRow.x + 1f, deleteRow.y + 2f, 4f, deleteRow.height - 4f), danger);
            }
            bool leave = SeedRow(string.Empty, out var backRow) && HudFormButton(backRow, string.Empty, confirmSound: false);
            if (backRow.width > 0f) DrawDoorIcon(backRow);
            EndSeedList();
            EndSeedForm(SeedPage.Show, viewport.height);
            if (copy) CopySeedCode(_seedShownCode);
            else if (edit)
            {
                var rules = SeedRules.Decode(_seedShownCode);
                if (rules == null) { PlayRetailSound(RetailSfx.LiftFail); return; }
                _seedDraft = rules;
                ShowSeedPage(SeedPage.Options);
            }
            else if (delete)
            {
                PlayRetailSound(RetailSfx.Cancel);
                if (!_seedDeleteArmed) { _seedDeleteArmed = true; return; }
                _seedEntries.RemoveAll(entry => entry.code == _seedShownCode);
                SavedSeeds.Store(_seedEntries);
                ShowSeedPage(SeedPage.Saved);
            }
            else if (leave) SeedBack();
        }

        private void DrawSeedQuestion(Rect body)
        {
            var viewport = new Rect(body.x + 14f, body.y, body.width - 14f, body.height);
            BeginSeedForm(viewport);
            string note = FileText("A seed is a code with special rules, made in Options > Settings > Create Seed.", "Uma seed é um código com regras especiais, feito em Options > Configurações > Criar seed.",
                "Una seed es un código con reglas especiales, hecho en Options > Configuración > Crear seed.", "Ein Seed ist ein Code mit besonderen Regeln, erstellt unter Options > Einstellungen > Seed erstellen.",
                "Une seed est un code avec des règles spéciales, créé dans Options > Paramètres > Créer une seed.");
            float noteHeight = CachedTextHeight(_seedHelpStyle, note, HudFormWidth) + 8f;
            if (HudFormRow(noteHeight, out var noteRow)) DrawHudText(noteRow, note, _seedHelpStyle);
            bool normal = SeedRow(string.Empty, out var normalRow) && HudFormButton(normalRow, FileText("No, start the normal game", "Não, começar o jogo normal", "No, empezar el juego normal", "Nein, normales Spiel starten", "Non, partie normale"), confirmSound: false);
            bool type = SeedRow(string.Empty, out var typeRow) && HudFormButton(typeRow, FileText("Enter a code", "Digitar um código", "Escribir un código", "Code eingeben", "Saisir un code"));
            bool create = SeedRow(string.Empty, out var createRow) && HudFormButton(createRow, SeedCreateLabel);
            bool saved = _seedEntries.Count > 0 && SeedRow(string.Empty, out var savedRow) && HudFormButton(savedRow, $"{SeedSavedLabel} ({_seedEntries.Count})");
            bool leave = SeedRow(string.Empty, out var backRow) && HudFormButton(backRow, string.Empty, confirmSound: false);
            if (backRow.width > 0f) DrawDoorIcon(backRow);
            EndSeedList();
            EndSeedForm(SeedPage.NewGame, viewport.height);
            if (normal) StartSeededGame(null);
            else if (type) EditSeedText(SeedTextUse.Code);
            else if (create)
            {
                if (_seedDraft == null) ResetSeedDraft();
                ShowSeedPage(SeedPage.Options);
            }
            else if (saved) ShowSeedPage(SeedPage.Saved);
            else if (leave) SeedBack();
        }

        private void DrawSeedText(Rect body, float width, float height)
        {
            if (!NameKeyboardOpen)
            {
                float y = body.y + 8f;
                bool code = _seedTextUse is SeedTextUse.Code or SeedTextUse.Import;
                var fieldStyle = _seedFieldStyle ??= new GUIStyle(GUI.skin.textField) { fontSize = 18, font = _bodyStyle.font, wordWrap = true, alignment = TextAnchor.MiddleLeft };
                fieldStyle.wordWrap = code;
                var field = new Rect(body.x, y, body.width, code ? 110f : 40f);
                GUI.SetNextControlName(SeedTextControl);
                string text = NameField(field, _seedText, SeedTextLimit, fieldStyle, SeedTextTitle) ?? string.Empty;
                if (GUI.GetNameOfFocusedControl() != SeedTextControl && !BrowserTextPrompt) GUI.FocusControl(SeedTextControl);
                _seedText = text.Replace("\n", string.Empty).Replace("\r", string.Empty);
                y = field.yMax + 12f;
                float third = (body.width - 12f) / 3f;
                if (HudFormButton(new Rect(body.x, y, third, 38f), T("Confirm", "Confirmar"), confirmSound: false)) { ConfirmSeedText(); return; }
                if (code && HudFormButton(new Rect(body.x + third + 6f, y, third, 38f), FileText("Paste", "Colar", "Pegar", "Einfügen", "Coller"), confirmSound: false)) PasteSeedText();
                var back = new Rect(body.x + (third + 6f) * 2f, y, third, 38f);
                bool leave = HudFormButton(back, string.Empty, confirmSound: false);
                DrawDoorIcon(back);
                if (leave) { SeedBack(); return; }
                if (_seedNotice != null) DrawSeedHelp(new Rect(body.x, y + 50f, body.width, SeedNoticeHeight(body.width)), null);
            }
            else
            {
                // The keys give the notice its room; typing anything clears it.
                float notice = _seedNotice != null ? SeedNoticeHeight(body.width) : 0f;
                DrawNameKeyboard(width, height - notice);
                if (notice > 0f) DrawSeedHelp(new Rect(body.x, height - notice - 4f, body.width, notice), null);
            }
        }

        private GUIStyle _seedFieldStyle;
    }
}
