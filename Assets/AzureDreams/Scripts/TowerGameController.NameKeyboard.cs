using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// On-screen letters for the name fields while a gamepad is in use (Koh, Kewne, familiar nickname).
    /// Stick/d-pad walk the keys, Confirm types, Cancel erases (hold to keep erasing), West changes case, North is
    /// a space and Start finishes. Touching the keyboard, the mouse or the screen brings the normal field back,
    /// with the same text: both edit the same draft.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum NameTarget { None, Hero, Kewne, Familiar, Seed }
        private enum NameKey { Case, Space, Delete, Cancel, Done }

        private const int NameColumns = 10;
        private const float NameEraseDelay = .4f, NameEraseRepeat = .09f;
        // Every letter the five languages need. '<', '{' and the like stay out: names go into rich text and templates.
        private const string NameLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ'-.!0123456789ÁÀÂÃÄÉÈÊËÍÎÏÓÔÕÖÚÙÛÜÇÑŒßÌÒ&?,+";
        private const int NameLetterRows = 7;
        private static readonly NameKey[] NameActions = { NameKey.Case, NameKey.Space, NameKey.Delete, NameKey.Done };
        private static readonly NameKey[] NameRenameActions = { NameKey.Case, NameKey.Space, NameKey.Delete, NameKey.Cancel, NameKey.Done };

        private static string[] _nameUpper, _nameLower;
        private GUIStyle _nameKeyStyle, _nameTextStyle, _nameButtonStyle;
        private int _nameRow, _nameColumn, _nameKeyboardFrame = -10;
        private bool _nameLowercase;
        private float _nameEraseNext;

        private NameTarget EditedName =>
            _seedPage == SeedPage.Text ? NameTarget.Seed :
            _settingsOpen || _titlePage != TitlePage.Closed ? NameTarget.None :
            _prologue != Prologue.Off ? EditingPrologueName && _prologueBlack <= 0f ? NameTarget.Hero : NameTarget.None :
            _kewneMeeting == KewneMeeting.Naming ? NameTarget.Kewne :
            _inventoryOpen && _familiarPrompt == ItemCommand.Rename ? NameTarget.Familiar : NameTarget.None;

        private bool NameKeyboardOpen => _usingGamepad && EditedName != NameTarget.None;

        private int NameLimit(NameTarget target) => target switch { NameTarget.Hero => 12, NameTarget.Seed => SeedTextLimit, _ => 24 };

        private string NameDraft
        {
            get => (EditedName switch { NameTarget.Hero => _prologueName, NameTarget.Kewne => _kewneNameDraft, NameTarget.Seed => _seedText, _ => _familiarNameDraft }) ?? string.Empty;
            set
            {
                switch (EditedName)
                {
                    case NameTarget.Hero: _prologueName = value; break;
                    case NameTarget.Kewne: _kewneNameDraft = value; break;
                    case NameTarget.Familiar: _familiarNameDraft = value; break;
                    case NameTarget.Seed: _seedText = value; _seedNotice = null; break;
                }
            }
        }

        /// <summary>Called by the three screens that ask for a name, before their own input. True while the letters are open.</summary>
        private bool HandleNameKeyboard()
        {
            if (!NameKeyboardOpen) return false;
            bool opened = Time.frameCount > _nameKeyboardFrame + 1;
            _nameKeyboardFrame = Time.frameCount;
            _prologueHold = 0f;
            _prologueSkipNeedsRelease = true; // Cancel erases here; holding it must not go on to skip the scene
            if (opened)
            {
                // The press that opened it (or that switched from the keyboard to the gamepad) types nothing.
                _nameRow = _nameColumn = 0;
                _nameLowercase = NameDraft.Length > 0 && EditedName != NameTarget.Seed;
                _nameEraseNext = float.PositiveInfinity;
                return true;
            }
            if (MenuDirectionPressed(1)) MoveNameCursor(-1, 0);
            else if (MenuDirectionPressed(2)) MoveNameCursor(1, 0);
            else if (MenuDirectionPressed(3)) MoveNameCursor(0, -1);
            else if (MenuDirectionPressed(4)) MoveNameCursor(0, 1);

            var pad = Gamepad.current;
            if (ConfirmPressed)
            {
                if (_nameRow < NameLetterRows) TypeName(NameKeyText(_nameRow * NameColumns + _nameColumn));
                else RunNameKey(CurrentNameActions()[NameActionIndex()]);
            }
            else if (_cancel?.WasPressedThisFrame() == true)
            {
                _nameEraseNext = Time.unscaledTime + NameEraseDelay;
                RunNameKey(NameKey.Delete);
            }
            else if (_cancel?.IsPressed() == true)
            {
                if (Time.unscaledTime >= _nameEraseNext && NameDraft.Length > 0)
                {
                    _nameEraseNext = Time.unscaledTime + NameEraseRepeat;
                    RunNameKey(NameKey.Delete);
                }
            }
            else if (pad?.startButton.wasPressedThisFrame == true) RunNameKey(NameKey.Done);
            else if (pad?.buttonWest.wasPressedThisFrame == true) RunNameKey(NameKey.Case);
            else if (pad?.buttonNorth.wasPressedThisFrame == true) RunNameKey(NameKey.Space);
            return true;
        }

        private NameKey[] CurrentNameActions() => EditedName is NameTarget.Familiar or NameTarget.Seed ? NameRenameActions : NameActions;

        // The last row has fewer, wider keys: the cursor keeps its letter column and maps it onto them.
        private int NameActionIndex() => _nameColumn * CurrentNameActions().Length / NameColumns;

        private void MoveNameCursor(int row, int column)
        {
            const int rows = NameLetterRows + 1;
            _nameRow = (_nameRow + row + rows) % rows;
            if (column != 0)
            {
                if (_nameRow < NameLetterRows) _nameColumn = (_nameColumn + column + NameColumns) % NameColumns;
                else
                {
                    int count = CurrentNameActions().Length;
                    int next = (NameActionIndex() + column + count) % count;
                    _nameColumn = (next * NameColumns + NameColumns / 2) / count;
                }
            }
            PlayRetailSound(RetailSfx.Cursor);
        }

        private void TypeName(string text)
        {
            string draft = NameDraft;
            if (draft.Length >= NameLimit(EditedName) || text == " " && (draft.Length == 0 || draft[^1] == ' '))
            {
                PlayRetailSound(RetailSfx.LiftFail);
                return;
            }
            NameDraft = draft + text;
            _nameLowercase = text != " " && (EditedName != NameTarget.Seed || _seedTextUse is SeedTextUse.Name or SeedTextUse.ImportName); // capital at the start of each word
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void RunNameKey(NameKey key)
        {
            switch (key)
            {
                case NameKey.Case:
                    _nameLowercase = !_nameLowercase;
                    PlayRetailSound(RetailSfx.Cursor);
                    break;
                case NameKey.Space:
                    TypeName(" ");
                    break;
                case NameKey.Delete:
                    string draft = NameDraft;
                    if (draft.Length == 0) { PlayRetailSound(RetailSfx.LiftFail); break; }
                    NameDraft = draft[..^1];
                    if (draft.Length == 1) _nameLowercase = false;
                    PlayRetailSound(RetailSfx.Cancel);
                    break;
                case NameKey.Cancel when EditedName == NameTarget.Seed:
                    SeedBack();
                    break;
                case NameKey.Cancel:
                    _familiarPrompt = null;
                    PlayRetailSound(RetailSfx.Cancel);
                    break;
                case NameKey.Done:
                    PlayRetailSound(RetailSfx.Confirm);
                    switch (EditedName)
                    {
                        case NameTarget.Hero: AdvancePrologue(); break;
                        case NameTarget.Kewne: ConfirmKewneName(); break;
                        case NameTarget.Familiar: ConfirmFamiliarInventoryPrompt(); break;
                        case NameTarget.Seed: ConfirmSeedText(); break;
                    }
                    break;
            }
        }

        private string NameKeyText(int index)
        {
            if (_nameUpper == null)
            {
                _nameLower = new string[NameLetters.Length];
                var upper = new string[NameLetters.Length];
                for (int i = 0; i < NameLetters.Length; i++)
                {
                    upper[i] = NameLetters[i].ToString();
                    _nameLower[i] = char.ToLowerInvariant(NameLetters[i]).ToString();
                }
                _nameUpper = upper;
            }
            return (_nameLowercase ? _nameLower : _nameUpper)[index];
        }

        private static string PadLabel(InputControl control) =>
            control == null ? string.Empty : string.IsNullOrEmpty(control.shortDisplayName) ? control.displayName : control.shortDisplayName;

        private string NameActionLabel(NameKey key) => key switch
        {
            NameKey.Case => _nameLowercase ? "ABC" : "abc",
            NameKey.Space => T("Space", "Espaço"),
            NameKey.Delete => T("Erase", "Apagar"),
            NameKey.Cancel => T("Cancel", "Cancelar"),
            _ => T("Confirm", "Confirmar")
        };

        // Second line of the key: "Triangle" and "Options" do not fit beside the label.
        private string NameActionButton(NameKey key) => key switch
        {
            NameKey.Case => PadLabel(Gamepad.current?.buttonWest),
            NameKey.Space => PadLabel(Gamepad.current?.buttonNorth),
            NameKey.Delete => BindingLabel(_cancel),
            NameKey.Done => PadLabel(Gamepad.current?.startButton),
            _ => string.Empty
        };

        // Drawn last, over the window that asked for the name. No clicks: the mouse closes it.
        private void DrawNameKeyboard(float width, float height)
        {
            if (Event.current.type != EventType.Repaint || !NameKeyboardOpen || _bodyStyle == null) return;
            _nameKeyStyle ??= new GUIStyle(_bodyStyle) { fontSize = 18, alignment = TextAnchor.MiddleCenter, richText = false };
            _nameTextStyle ??= new GUIStyle(_bodyStyle) { fontSize = 20, alignment = TextAnchor.MiddleLeft, richText = false };
            _nameButtonStyle ??= new GUIStyle(_nameKeyStyle) { fontSize = MinTextSize, normal = { textColor = HudGoldBright } };
            var target = EditedName;
            const float padding = 18f, gap = 4f, fieldHeight = 40f, titleHeight = 30f, fieldGap = 12f, actionHeight = 54f;
            float panelWidth = Mathf.Min(620f, width - 20f);
            float inner = panelWidth - padding * 2f;
            float keyHeight = Mathf.Min(36f, (height - 20f - padding * 2f - titleHeight - fieldHeight - fieldGap - actionHeight) / NameLetterRows - gap);
            float panelHeight = padding * 2f + titleHeight + fieldHeight + fieldGap + NameLetterRows * (keyHeight + gap) + actionHeight;
            var panel = new Rect((width - panelWidth) * .5f, (height - panelHeight) * .5f, panelWidth, panelHeight);
            DrawHudFill(new Rect(0f, 0f, width, height), new Color(0f, 0f, 0f, .45f));
            DrawDialogueFrame(panel, pageCorner: false);
            float x = panel.x + padding, y = panel.y + padding;
            string title = target switch
            {
                NameTarget.Hero => T("Your name", "Seu nome"),
                NameTarget.Kewne => StarterIsKewne ? T("Kewne's name", "Nome do Kewne") : StarterName,
                NameTarget.Seed => SeedTextTitle,
                _ => T("Name your familiar", "Nome do familiar")
            };
            string draft = NameDraft, shown = draft.Length > 30 ? "…" + draft[^29..] : draft; // seed codes: the end being typed
            DrawInventoryFittedText(new Rect(x, y, inner - 70f, titleHeight), title, _bodyStyle);
            DrawInventoryFittedText(new Rect(x + inner - 64f, y, 64f, titleHeight), $"{draft.Length}/{NameLimit(target)}", _nameKeyStyle);
            y += titleHeight;
            var field = new Rect(x, y, inner, fieldHeight);
            DrawHudFill(field, HudFillDark);
            DrawHudBorder(field, HudGold, 1f);
            bool caret = Mathf.Repeat(Time.unscaledTime, 1f) < .5f;
            DrawInventoryFittedText(new Rect(field.x + 10f, field.y, field.width - 20f, field.height), shown + (caret ? "|" : " "), _nameTextStyle);
            y += fieldHeight + fieldGap;

            float keyWidth = (inner - gap * (NameColumns - 1)) / NameColumns;
            for (int i = 0; i < NameLetters.Length; i++)
            {
                int row = i / NameColumns, column = i % NameColumns;
                DrawNameKey(new Rect(x + column * (keyWidth + gap), y + row * (keyHeight + gap), keyWidth, keyHeight),
                    NameKeyText(i), row == _nameRow && column == _nameColumn);
            }
            y += NameLetterRows * (keyHeight + gap);
            var actions = CurrentNameActions();
            float actionWidth = (inner - gap * (actions.Length - 1)) / actions.Length;
            for (int i = 0; i < actions.Length; i++)
            {
                var key = new Rect(x + i * (actionWidth + gap), y, actionWidth, actionHeight);
                string button = NameActionButton(actions[i]);
                bool plain = string.IsNullOrEmpty(button);
                Color? accent = actions[i] == NameKey.Done ? new Color(0.45f, 0.88f, 0.56f, 0.85f)
                    : actions[i] is NameKey.Delete or NameKey.Cancel ? new Color(0.92f, 0.40f, 0.34f, 0.85f) : (Color?)null;
                DrawNameKey(key, plain ? NameActionLabel(actions[i]) : null, _nameRow == NameLetterRows && i == NameActionIndex(), accent);
                if (plain) continue;
                DrawInventoryFittedText(new Rect(key.x + 3f, key.y, key.width - 6f, 29f), NameActionLabel(actions[i]), _nameKeyStyle);
                DrawInventoryFittedText(new Rect(key.x + 3f, key.y + 24f, key.width - 6f, 29f), button, _nameButtonStyle);
            }
        }

        private void DrawNameKey(Rect rect, string label, bool selected, Color? accent = null)
        {
            float pulse = selected ? 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
            DrawHudFill(rect, selected ? new Color(.24f, .34f, .65f, .96f) : HudFillDark);
            if (selected)
                DrawHudFill(new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, 2f), new Color(1f, 0.96f, 0.82f, 0.32f * pulse));
            var border = selected ? new Color(HudGoldBright.r, HudGoldBright.g, HudGoldBright.b, pulse)
                : accent ?? new Color(.76f, .61f, .32f, .35f);
            DrawHudBorder(rect, border, selected ? 2f : 1f);
            if (accent.HasValue && !selected)
                DrawHudFill(new Rect(rect.x + 1f, rect.y + 2f, 3f, rect.height - 4f), accent.Value);
            if (label != null) DrawInventoryFittedText(new Rect(rect.x + 3f, rect.y, rect.width - 6f, rect.height), label, _nameKeyStyle);
        }
    }
}
