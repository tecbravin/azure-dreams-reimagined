using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum FamiliarAi { Wait = 1, Follow, Support, Direct, Aggressive, MixMagic }
        private enum FamiliarOrderPicker { None, Formation, Ai, Fusion }
        private enum FamiliarMagic { Heal, Attack, Ward }
        private const int FamiliarAiCount = (int)FamiliarAi.MixMagic;
        // Display numbers are independent of the persisted enum values.
        private static readonly FamiliarAi[] FamiliarAiMenuOrder =
        {
            FamiliarAi.Wait, FamiliarAi.Follow, FamiliarAi.MixMagic,
            FamiliarAi.Support, FamiliarAi.Direct, FamiliarAi.Aggressive
        };
        private const float FamiliarAiPanelHeight = 39f + FamiliarAiCount * 29f;
        private const int FusionOrderIndex = 2;
        private int FamiliarOrderCount => HasBlueCollar ? 3 : 2;

        private sealed class FamiliarOrders
        {
            internal FamiliarAi Ai = FamiliarAi.Direct;
            internal FamiliarAi Starting = FamiliarAi.Direct; // what it had before any order of this run
            internal int MovementOverride; // 0 = AI, 1 = follow, 2 = wait; never persisted as AI.
            internal Vector2Int Offset;
        }

        private readonly Dictionary<ActorRecord, FamiliarOrders> _familiarOrders = new();
        private readonly List<(int Spell, int Level)> _familiarAiSpells = new(MaxFamiliarSpells);
        private Vector2Int? _redFamiliarFormationTarget, _blueFamiliarFormationTarget;
        private int _inventoryActorSlot, _familiarOrderChoice;
        private FamiliarOrderPicker _familiarOrderPicker;
        private FamiliarAi _familiarAiCursor;
        private Vector2Int _formationCursor;
        private static readonly Vector2Int[] FormationDirections =
        {
            Vector2Int.up, new(1, 1), Vector2Int.right, new(1, -1),
            Vector2Int.down, new(-1, -1), Vector2Int.left, new(-1, 1)
        };
        private const string RedFormationKey = "familiar.formation.red";
        private const string BlueFormationKey = "familiar.formation.blue";

        private int CollarFormationDirection(bool blue)
        {
            int red = TownSaveVariables.GetInt(RedFormationKey, 6) & 7;
            int second = TownSaveVariables.GetInt(BlueFormationKey, 2) & 7;
            return blue ? (second == red ? (red + 1) & 7 : second) : red;
        }

        private Vector2Int CollarFormationOffset(ActorRecord actor) =>
            FormationDirections[CollarFormationDirection(actor == _blueCollarAlly?.Actor)];

        private int KohFormationFacing => Mathf.Max(0, System.Array.IndexOf(FormationDirections, _towerFacing));

        private Vector2Int FamiliarFormationTargetOffset(ActorRecord actor) =>
            FormationDirections[(CollarFormationDirection(actor == _blueCollarAlly?.Actor) + KohFormationFacing) & 7];

        private Vector2Int FindArrivalFamiliarCell(bool blue, Vector2Int? occupied = null)
        {
            var preferred = _playerCell + FormationDirections[(CollarFormationDirection(blue) + KohFormationFacing) & 7];
            Vector2Int? reserveBlue = !blue && HasBlueCollar && _blueCollarFamiliar is { Defeated: false } reserve && reserve.Actor.Hp > 0
                ? _playerCell + FormationDirections[(CollarFormationDirection(true) + KohFormationFacing) & 7] : null;
            var queue = new Queue<Vector2Int>();
            var seen = new HashSet<Vector2Int> { _playerCell };
            queue.Enqueue(_playerCell);
            Vector2Int? best = null;
            int bestDistance = int.MaxValue;
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (cell != _playerCell && cell != _stairCell && cell != occupied && cell != reserveBlue &&
                    TrapAt(cell)?.IsActive != true && CreatureAt(cell) < 0)
                {
                    int distance = (cell - preferred).sqrMagnitude;
                    if (distance < bestDistance) { best = cell; bestDistance = distance; }
                    if (distance == 0) return cell;
                }
                foreach (var step in FormationDirections)
                {
                    var next = cell + step;
                    if (!seen.Contains(next) && CanTowerStep(cell, step))
                    { seen.Add(next); queue.Enqueue(next); }
                }
            }
            // Only reserve the other collar's ideal cell while another free cell exists.
            if (!best.HasValue && reserveBlue.HasValue)
                return FindArrivalFamiliarCell(true, occupied);
            return best ?? throw new System.InvalidOperationException("No reachable free familiar arrival cell.");
        }

        private bool FormationPositionAvailable(ActorRecord actor, Vector2Int screen)
        {
            int world = System.Array.IndexOf(FormationDirections, FormationWorldOffset(screen));
            if (world < 0) return false;
            bool blue = actor == _blueCollarAlly?.Actor;
            return FormationSlotAvailable((world - KohFormationFacing) & 7, CollarFormationDirection(!blue), HasBlueCollar);
        }

        private void OpenFamiliarFormation(ActorRecord actor)
        {
            if (IsFamiliarLost(actor)) return;
            _familiarOrderPicker = FamiliarOrderPicker.Formation;
            _formationCursor = Vector2Int.left;
            foreach (var option in FormationDirections)
                if (FormationWorldOffset(option) == FamiliarFormationTargetOffset(actor)) _formationCursor = option;
            PlayRetailSound(RetailSfx.Confirm);
        }
        private Vector3 _blueFamiliarFrom;

        private ActorRecord InventoryCollarActor(int slot) => _area != Area.Tower ? null : slot switch
        {
            1 when _familiar || _carriedFamiliar => _familiarActor,
            2 when _blueCollarAlly?.View => _blueCollarAlly.Actor,
            _ => null
        };

        private FamiliarOrders OrdersFor(ActorRecord actor)
        {
            var starting = StartingAi(actor);
            if (_familiarOrders.TryGetValue(actor, out var orders))
            {
                // Untouched so far: follows a spell learned meanwhile.
                if (orders.Ai == orders.Starting) orders.Ai = orders.Starting = starting;
                orders.Offset = CollarFormationOffset(actor);
                return orders;
            }
            orders = new FamiliarOrders
            {
                Offset = CollarFormationOffset(actor),
                Ai = starting,
                Starting = starting
            };
            _familiarOrders.Add(actor, orders);
            return orders;
        }

        private SaveSystem.FamiliarOrder CaptureFamiliarOrder(ActorRecord actor)
        {
            if (!_familiarOrders.TryGetValue(actor, out var orders) && (actor != _familiarActor || !_familiarWaiting))
                return default;
            orders ??= OrdersFor(actor);
            return new SaveSystem.FamiliarOrder
            {
                ai = (int)orders.Ai,
                chosen = ChosenAis.TryGetValue(actor, out _),
                offset = orders.Offset
            };
        }

        private void RestoreFamiliarOrder(ActorRecord actor, SaveSystem.FamiliarOrder saved)
        {
            if (saved.ai is < (int)FamiliarAi.Wait or > FamiliarAiCount) return;
            var orders = OrdersFor(actor);
            orders.Ai = (FamiliarAi)saved.ai;
            if (saved.chosen) RememberChosenAi(actor, orders.Ai);
            if (saved.offset != Vector2Int.zero && saved.offset.x is >= -1 and <= 1 && saved.offset.y is >= -1 and <= 1)
                orders.Offset = saved.offset;
        }

        // Status-page cycling follows the party on the current floor. Familiars
        // stored in the bag remain available from the familiar list, but do not
        // appear when the player switches character pages with PgUp/PgDn or
        // left/right in the root menu.
        private bool PrimaryFamiliarActiveForInventory => _familiarDefinition &&
            (_area != Area.Tower || _familiar || _carriedFamiliar);

        private bool BlueFamiliarActiveForInventory => _area == Area.Tower && _blueCollarAlly?.View;

        private bool IsActiveInventoryActorSlot(int slot) => slot == 0 ||
            (slot == 1 && PrimaryFamiliarActiveForInventory) ||
            (slot == 2 && BlueFamiliarActiveForInventory);

        private int ActiveInventoryActorCount => 1 +
            (PrimaryFamiliarActiveForInventory ? 1 : 0) +
            (BlueFamiliarActiveForInventory ? 1 : 0);

        private int ActiveInventoryActorIndex(int slot)
        {
            if (slot == 0) return 0;
            int index = 1;
            if (PrimaryFamiliarActiveForInventory)
            {
                if (slot == 1) return index;
                index++;
            }
            return BlueFamiliarActiveForInventory && slot == 2 ? index : 0;
        }

        private int InventoryActorSlotAtActiveIndex(int index)
        {
            if (index <= 0) return 0;
            if (PrimaryFamiliarActiveForInventory)
            {
                if (index == 1) return 1;
                index--;
            }
            return BlueFamiliarActiveForInventory && index == 1 ? 2 : 0;
        }

        private void CycleInventoryActor(int direction)
        {
            _familiarStatus = false;
            _familiarOrderChoice = 0;
            _familiarOrderPicker = FamiliarOrderPicker.None;

            int count = ActiveInventoryActorCount;
            int current = IsActiveInventoryActorSlot(_inventoryActorSlot)
                ? ActiveInventoryActorIndex(_inventoryActorSlot) : 0;
            int next = (current + direction % count + count) % count;
            _inventoryActorSlot = InventoryActorSlotAtActiveIndex(next);
            if (next != current) PlayRetailSound(RetailSfx.Cursor);
            ClampInventorySelection(_inventoryOffset);
        }

        // Slots are fixed to the red and blue collar familiars, while cycling
        // decides which of those active actors may be selected.
        private int InventoryActorRow(int slot)
        {
            if (slot == 1 && PrimaryFamiliarActiveForInventory) return FamiliarInventoryRow;
            if (slot == 2 && BlueFamiliarActiveForInventory)
            {
                int blue = _bagFamiliars.IndexOf(_blueCollarFamiliar);
                return blue >= 0 ? FamiliarInventoryRow - blue - 1 : -1;
            }
            return -1;
        }

        private int InventoryActorCollar(int slot) => slot switch
        {
            1 when PrimaryFamiliarActiveForInventory && InventoryCollarActor(1) != null => 1,
            2 when BlueFamiliarActiveForInventory && InventoryCollarActor(2) != null => 2,
            _ => 0
        };

        private static string FamiliarAiLabel(FamiliarAi ai) => ai switch
        {
            FamiliarAi.Wait => T("AI: Stay still", "IA: Ficar parado"),
            FamiliarAi.Follow => T("Follow", "Seguir"),
            FamiliarAi.Support => T("Prefer magic", "Preferir magia"),
            FamiliarAi.Direct => T("Attack directly", "Atacar diretamente"),
            FamiliarAi.MixMagic => "Mix Magic",
            _ => T("Attack aggressively", "Atacar agressivamente")
        };

        private bool IsFamiliarLost(ActorRecord actor)
        {
            if (_area != Area.Tower || actor == null) return false;
            if (actor == _familiarActor && _familiar) return IsFamiliarDistant();
            return _blueCollarAlly?.View && actor == _blueCollarAlly.Actor &&
                !UpdateAwareness(actor, _blueCollarAlly.Cell, _playerCell);
        }

        private Vector2Int FormationWorldOffset(Vector2Int screen) => Vector2Int.RoundToInt(CameraRelativeMovement(screen));

        private void OpenFamiliarOrderPicker(ActorRecord actor)
        {
            if (_familiarOrderChoice == FusionOrderIndex)
            {
                OpenTowerFusion();
                return;
            }
            if (_familiarOrderChoice == 1)
            {
                var preferred = actor == _familiarActor && _familiarWaiting ? FamiliarAi.Wait : OrdersFor(actor).Ai;
                _familiarAiCursor = FirstSelectableAi(actor, preferred);
                _familiarOrderPicker = FamiliarOrderPicker.Ai;
                return;
            }
            OpenFamiliarFormation(actor);
        }

        private bool FamiliarsWaitingOverride =>
            (_familiar && _familiarActor != null && StaysPut(_familiarActor)) ||
            (_blueCollarAlly?.View && StaysPut(_blueCollarAlly.Actor));

        /// <summary>Standing still, by the button or by the "Stay" AI: the coin shows the same icon for both.</summary>
        private bool StaysPut(ActorRecord actor) => _familiarOrders.TryGetValue(actor, out var orders) &&
            (orders.MovementOverride == 2 || orders.Ai == FamiliarAi.Wait);

        /// <summary>Owner (2026-12-29): the button takes a familiar out of the "Stay" AI into "Follow".</summary>
        private void ResumeOrStay(ActorRecord actor, int mode)
        {
            var orders = OrdersFor(actor);
            if (mode == 0 && orders.Ai == FamiliarAi.Wait) SetFamiliarAi(actor, FamiliarAi.Follow);
            else orders.MovementOverride = mode;
        }

        private void ToggleFamiliarMovementOverride()
        {
            // Owner: the button alternates between the familiar's own AI (follow) and staying put.
            int mode = FamiliarsWaitingOverride ? 0 : 2;
            if (_familiar && _familiarActor != null && _familiarActor.Hp > 0)
            {
                ResumeOrStay(_familiarActor, mode);
                _pendingFamiliarCommands.Remove(_familiarActor);
            }
            if (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0)
            {
                ResumeOrStay(_blueCollarAlly.Actor, mode);
                _pendingFamiliarCommands.Remove(_blueCollarAlly.Actor);
            }
            _familiarWaiting = false;
            _message = mode == 2 ? T("Familiars: Stay here.", "Familiares: Ficar aqui.") : ResumedAiMessage();
            RefreshMobileFamiliarCollars();
        }

        /// <summary>What a familiar does when it leaves "wait": its own AI, not always "follow".</summary>
        private static string FamiliarAiResumeMessage(string name, FamiliarAi ai) => ai switch
        {
            FamiliarAi.Wait => T($"{name}: AI stays still.", $"{name}: IA ficar parado."),
            FamiliarAi.Follow => T($"{name} will follow you.", $"{name} vai acompanhar você."),
            FamiliarAi.Support => T($"{name} will prefer magic.", $"{name} vai preferir usar magia."),
            FamiliarAi.Direct => T($"{name} will attack directly.", $"{name} vai atacar diretamente."),
            FamiliarAi.MixMagic => T($"{name} will use Mix Magic.", $"{name} vai usar Mix Magic."),
            _ => T($"{name} will attack aggressively.", $"{name} vai atacar agressivamente.")
        };

        private string ResumedAiMessage()
        {
            // Both collars at once: one line per familiar (each keeps its own AI).
            string red = _familiar && _familiarActor != null && _familiarActor.Hp > 0
                ? FamiliarAiResumeMessage(TowerCombatName(_familiarActor), OrdersFor(_familiarActor).Ai) : null;
            string blue = _blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0
                ? FamiliarAiResumeMessage(TowerCombatName(_blueCollarAlly.Actor), OrdersFor(_blueCollarAlly.Actor).Ai) : null;
            if (red != null && blue != null) return red + "\n" + blue;
            return red ?? blue ?? T("Familiars will follow you.", "Os familiares vão acompanhar você.");
        }

        /// <summary>The player's own choice: kept with the familiar.</summary>
        private void SetFamiliarAi(ActorRecord actor, FamiliarAi ai)
        {
            if (!FamiliarAiOptionEnabled(actor, ai)) return;
            RememberChosenAi(actor, ai);
            ApplyFamiliarAi(actor, ai);
        }

        private void ApplyFamiliarAi(ActorRecord actor, FamiliarAi ai)
        {
            var orders = OrdersFor(actor);
            orders.MovementOverride = 0;
            orders.Ai = ai;
            if (actor == _familiarActor) _familiarWaiting = false;
            _familiarOrderPicker = FamiliarOrderPicker.None;
        }

        private float _formationVisualAngle = float.NaN;
        private ActorRecord _formationVisualActor;

        /// <summary>
        /// Position picker drawn as a diagram: Koh in the middle and the familiars around him on the eight
        /// tiles. Moving the cursor turns the familiar around Koh to the new tile. The original menu overlay is
        /// not decoded; this follows the owner's description of it. Units use the status-screen portraits.
        /// </summary>
        private void DrawFormationDiagram(Vector2 centre, ActorRecord actor, bool blue)
        {
            const float radius = 62f, size = 40f;
            // Ring of tiles.
            for (int y = 1; y >= -1; y--)
                for (int x = -1; x <= 1; x++)
                {
                    var offset = new Vector2Int(x, y);
                    if (offset == Vector2Int.zero) continue;
                    var tile = FormationSlotRect(centre, offset, radius, size);
                    bool available = FormationPositionAvailable(actor, offset);
                    bool enabled = GUI.enabled;
                    GUI.enabled = enabled && available && !IsFamiliarLost(actor);
                    bool clicked = DrawInventoryButton(tile, "", offset == _formationCursor);
                    GUI.enabled = enabled;
                    if (!available && Event.current.type == EventType.Repaint)
                    {
                        var other = blue ? _familiarActor : _blueCollarAlly?.Actor;
                        if (other != null) DrawFormationUnit(tile, other, !blue);
                    }
                    if (clicked)
                    {
                        _formationCursor = offset;
                        SetFamiliarFormation(actor, offset);
                    }
                }
            if (Event.current.type != EventType.Repaint) return;
            // Koh in the centre.
            var koh = new Rect(centre.x - size * .5f, centre.y - size * .5f, size, size);
            DrawDialogueFrame(koh, pageCorner: false);
            if (KohHastePortrait() is { } haste)
                GUI.DrawTexture(new Rect(koh.x + 4f, koh.y + 4f, size - 8f, size - 8f), haste, ScaleMode.ScaleToFit, true);
            else if (KohStatusFacesTexture() is { } faces)
            {
                int face = Mathf.Min(9, KohStatusFace());
                GUI.DrawTextureWithTexCoords(new Rect(koh.x + 4f, koh.y + 4f, size - 8f, size - 8f), faces,
                    new Rect(face % 5 * 32 / 160f, 1f - (face / 5 * 32 + 32f) / 64f, 32f / 160f, .5f));
            }
            // The familiar turns around Koh towards the selected tile.
            float target = Mathf.Atan2(_formationCursor.y, _formationCursor.x) * Mathf.Rad2Deg;
            if (float.IsNaN(_formationVisualAngle) || _formationVisualActor != actor)
            {
                _formationVisualAngle = target;
                _formationVisualActor = actor;
            }
            _formationVisualAngle = Mathf.MoveTowardsAngle(_formationVisualAngle, target, 720f * Time.unscaledDeltaTime);
            float rad = _formationVisualAngle * Mathf.Deg2Rad;
            // Corner tiles sit on the square ring: blend the radius between edge and corner distance.
            float corner = Mathf.Abs(Mathf.Sin(2f * rad));
            float r = radius * Mathf.Lerp(1f, 1.18f, corner);
            var unit = new Rect(centre.x + Mathf.Cos(rad) * r - size * .5f, centre.y - Mathf.Sin(rad) * r - size * .5f, size, size);
            DrawFormationUnit(unit, actor, blue);
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 5.5f);
            DrawHudBorder(unit, new Color(0.45f, 0.84f, 1f, pulse), 2f);
        }

        private static Rect FormationSlotRect(Vector2 centre, Vector2Int offset, float radius, float size)
        {
            float k = offset.x != 0 && offset.y != 0 ? radius * 1.18f / Mathf.Sqrt(2f) : radius;
            return new Rect(centre.x + offset.x * k - size * .5f, centre.y - offset.y * k - size * .5f, size, size);
        }

        private void DrawFormationUnit(Rect tile, ActorRecord unit, bool blue)
        {
            var portrait = new Rect(tile.x + 3f, tile.y + 3f, tile.width - 6f, tile.height - 6f);
            DrawFamiliarStatusPortrait(portrait, unit, null);
            // Collar colour marker in the corner.
            int slot = blue ? BlueCollarIconSlot : RedCollarIconSlot;
            var icon = SuppliedItemSprite(GroundIconNames[slot]);
            if (!icon) icon = RetailGroundItemSprite(slot);
            if (icon) DrawItemSprite(new Rect(tile.xMax - 15f, tile.yMax - 15f, 14f, 14f), icon);
        }

        private void SetFamiliarFormation(ActorRecord actor, Vector2Int offset)
        {
            if (IsFamiliarLost(actor) || !FormationPositionAvailable(actor, offset)) return;
            int world = System.Array.IndexOf(FormationDirections, FormationWorldOffset(offset));
            bool blue = actor == _blueCollarAlly?.Actor;
            TownSaveVariables.SetInt(blue ? BlueFormationKey : RedFormationKey, (world - KohFormationFacing) & 7);
            OrdersFor(actor).MovementOverride = 0;
            OrdersFor(actor).Offset = CollarFormationOffset(actor);
            PlayRetailSound(RetailSfx.Confirm);
            _familiarOrderPicker = FamiliarOrderPicker.None;
        }

        private void HandleFamiliarOrders(ActorRecord actor, int horizontal, int vertical, bool confirm)
        {
            if (IsFamiliarLost(actor)) return;
            switch (_familiarOrderPicker)
            {
                case FamiliarOrderPicker.None:
                    _familiarOrderChoice = Mathf.Clamp(_familiarOrderChoice + vertical, 0, FamiliarOrderCount - 1);
                    if (confirm) OpenFamiliarOrderPicker(actor);
                    break;
                case FamiliarOrderPicker.Formation:
                    var delta = new Vector2Int(horizontal, -vertical);
                    var next = _formationCursor + delta;
                    if (next == Vector2Int.zero) next += delta;
                    if (Mathf.Abs(next.x) <= 1 && Mathf.Abs(next.y) <= 1 && next != Vector2Int.zero &&
                        FormationPositionAvailable(actor, next) && next != _formationCursor)
                    {
                        _formationCursor = next;
                        PlayRetailSound(RetailSfx.Cursor);
                    }
                    if (confirm && _formationCursor != Vector2Int.zero) SetFamiliarFormation(actor, _formationCursor);
                    break;
                case FamiliarOrderPicker.Ai:
                    if (ReadFamiliarAiNumber(UnityEngine.InputSystem.Keyboard.current) is int number && number != 0)
                    {
                        var chosen = FamiliarAiMenuOrder[number - 1];
                        if (FamiliarAiOptionEnabled(actor, chosen)) SetFamiliarAi(actor, chosen);
                        break;
                    }
                    if (vertical != 0 || horizontal != 0)
                    {
                        var nextAi = MoveFamiliarAiCursor(actor, _familiarAiCursor, vertical != 0 ? vertical : horizontal);
                        if (nextAi != _familiarAiCursor)
                        {
                            _familiarAiCursor = nextAi;
                            PlayRetailSound(RetailSfx.Cursor);
                        }
                    }
                    if (confirm && FamiliarAiOptionEnabled(actor, _familiarAiCursor)) SetFamiliarAi(actor, _familiarAiCursor);
                    break;
                case FamiliarOrderPicker.Fusion:
                    if (confirm) ConfirmFamiliarFusion();
                    break;
            }
        }

        private void DrawInventoryCollarOrders(Rect panel, Rect stats, ActorRecord actor)
        {
            bool blue = actor == _blueCollarAlly?.Actor;
            var preview = _fusionPreview;
            if (_familiarOrderPicker != FamiliarOrderPicker.Fusion || preview == null)
                DrawActorStatus(stats, blue ? _blueCollarFamiliar.Name : FamiliarDisplayName, actor, true,
                    blue ? actor.Hp : _familiarHealth, actor.MaxHp, actor.CurrentAttack, actor.CurrentDefense, showTraits: true);
            if (!_mobileControls) DrawFamiliarMenuHelp(new Rect(stats.x + 10f, stats.yMax + 6f, stats.width - 20f,
                Mathf.Max(0f, _familiarMenuHeight - stats.yMax - 18f)), FamiliarControlsHelp);

            var orders = OrdersFor(actor);
            if (_familiarOrderPicker == FamiliarOrderPicker.Fusion)
            {
                DrawInventoryText(new Rect(panel.x + 10f, panel.y + 7f, panel.width - 20f, 23f),
                    T("Fusion", "Fusão"), _bodyStyle);
                bool bothActive = _familiar && _blueCollarAlly?.View;
                string details = !bothActive ? T("Summon both familiars first.", "Invoque os dois familiares primeiro.") :
                    IsFrog(_familiarActor) || IsFrog(_blueCollarAlly.Actor) ? FrogFusionMessage() :
                    IsFamiliarLost(_familiarActor) || IsFamiliarLost(_blueCollarAlly.Actor)
                        ? T("Both familiars must be near Koh.", "Os dois familiares precisam estar perto de Koh.") :
                    preview == null ? T("These familiars cannot fuse.", "Esses familiares não podem se fundir.") :
                        preview.RedName + " + " + preview.BlueName + "\n" +
                        T("The other familiar will be absorbed.", "O outro familiar será absorvido.");
                DrawInventoryParagraph(new Rect(panel.x + 10f, panel.y + 38f, panel.width - 20f, 70f), details);
                if (preview != null)
                {
                    var result = preview.Result;
                    DrawFusionResultHeader(new Rect(stats.x + 10f, stats.y + 8f, stats.width - 20f, 44f), preview);
                    DrawFusionResultStatsChart(new Rect(stats.x + 10f, stats.y + 58f, stats.width - 20f, 100f), result);
                    DrawInventoryParagraph(new Rect(stats.x + 10f, stats.y + 163f, stats.width - 20f, 58f), DescribeFusionSpells(result), 2);
                    DrawHoverableTalents(new Rect(stats.x + 10f, stats.y + 224f, stats.width - 20f, Mathf.Max(0f, stats.height - 232f)),
                        result, _messageStyle);
                    if (DrawInventoryFittedButton(new Rect(panel.x + 10f, panel.yMax - 69f, panel.width - 20f, 26f),
                        T("Confirm fusion", "Confirmar fusão"), selected: true))
                        ConfirmFamiliarFusion();
                }
                if (DrawInventoryButton(new Rect(panel.x + 10f, panel.yMax - 38f, panel.width - 20f, 26f), T("Back", "Voltar")))
                {
                    PlayRetailSound(RetailSfx.Cancel);
                    _fusionPreview = null;
                    _familiarOrderPicker = FamiliarOrderPicker.None;
                }
                return;
            }
            if (_familiarOrderPicker == FamiliarOrderPicker.Formation)
            {
                DrawInventoryText(new Rect(panel.x + 10f, panel.y + 7f, panel.width - 20f, 23f),
                    T("Position", "Posição"), _bodyStyle);
                if (Event.current.type == EventType.Repaint)
                    DrawHudFill(new Rect(panel.x + 10f, panel.y + 30f, panel.width - 20f, 1f), new Color(0.38f, 0.78f, 1f, 0.45f));
                DrawFormationDiagram(new Vector2(panel.center.x, panel.y + 112f), actor, blue);
                if (DrawInventoryButton(new Rect(panel.x + 10f, panel.yMax - 34f, panel.width - 20f, 26f), T("Back", "Voltar")))
                {
                    PlayRetailSound(RetailSfx.Cancel);
                    _familiarOrderPicker = FamiliarOrderPicker.None;
                }
                return;
            }
            if (_familiarOrderPicker == FamiliarOrderPicker.Ai)
            {
                DrawInventoryText(new Rect(panel.x + 10f, panel.y + 7f, panel.width - 20f, 23f),
                    T("Change AI", "Mudar IA"), _bodyStyle);
                if (Event.current.type == EventType.Repaint)
                    DrawHudFill(new Rect(panel.x + 10f, panel.y + 30f, panel.width - 20f, 1f), new Color(0.38f, 0.78f, 1f, 0.45f));
                for (int i = 1; i <= FamiliarAiCount; i++)
                {
                    var ai = FamiliarAiMenuOrder[i - 1];
                    string label = $"{i}  {FamiliarAiLabel(ai)}";
                    bool prevEnabled = GUI.enabled;
                    var prevColor = GUI.color;
                    bool optionEnabled = FamiliarAiOptionEnabled(actor, ai);
                    GUI.enabled = prevEnabled && optionEnabled;
                    if (!GUI.enabled) GUI.color = prevColor * new Color(1f, 1f, 1f, 0.48f);
                    bool clicked = DrawInventoryButton(new Rect(panel.x + 10f, panel.y + 34f + (i - 1) * 29f, panel.width - 20f, 26f), label,
                        optionEnabled && ai == _familiarAiCursor);
                    GUI.enabled = prevEnabled;
                    GUI.color = prevColor;
                    if (clicked) SetFamiliarAi(actor, ai);
                }
                if (DrawInventoryButton(new Rect(panel.x + 10f, panel.yMax - 34f, panel.width - 20f, 26f), T("Back", "Voltar")))
                {
                    PlayRetailSound(RetailSfx.Cancel);
                    _familiarOrderPicker = FamiliarOrderPicker.None;
                }
                return;
            }

            DrawInventoryText(new Rect(panel.x + 10f, panel.y + 7f, panel.width - 46f, 23f),
                blue ? T("Familiar 2", "Familiar 2") : T("Familiar 1", "Familiar 1"), _bodyStyle);
            if (Event.current.type == EventType.Repaint)
            {
                int slot = blue ? BlueCollarIconSlot : RedCollarIconSlot;
                var icon = SuppliedItemSprite(GroundIconNames[slot]);
                if (!icon) icon = RetailGroundItemSprite(slot);
                if (icon) DrawItemSprite(new Rect(panel.xMax - 31f, panel.y + 8f, 20f, 20f), icon);
            }
            int orderCount = FamiliarOrderCount;
            for (int i = 0; i < orderCount; i++)
            {
                string label = i switch
                {
                    0 => T("Position", "Posição"),
                    1 => T("Change AI", "Mudar IA"),
                    _ => T("Fusion", "Fusão")
                };
                if (DrawInventoryButton(new Rect(panel.x + 10f, panel.y + 37f + i * 30f, panel.width - 20f, 26f), label,
                    i == _familiarOrderChoice))
                {
                    _familiarOrderChoice = i;
                    if (!IsFamiliarLost(actor)) OpenFamiliarOrderPicker(actor);
                }
            }
            DrawFamiliarMenuHelp(new Rect(panel.x + 10f, panel.y + 44f + orderCount * 30f, panel.width - 20f,
                Mathf.Max(0f, _familiarMenuHeight - panel.y - 52f - orderCount * 30f)),
                FamiliarAiLabel(actor == _familiarActor && _familiarWaiting ? FamiliarAi.Wait : orders.Ai));
        }

        private (Vector2Int Step, int Attack) PlanFamiliarTurn(ActorRecord actor, GameObject view, Vector2Int from,
            Vector2Int kohDestination, Vector2Int? reserved, Vector2Int? otherDestination, bool executeFamiliarCommands)
        {
            // Plan against Koh's completed step, including distance, support targets and
            // spell origins. Restore the snapshot before resolving movement conflicts.
            var previousCell = _playerCell;
            int previousX = _playerActor.TileX, previousY = _playerActor.TileY;
            try
            {
                _playerCell = kohDestination;
                SetActorCell(_playerActor, kohDestination);
                return PlanFamiliarAfterKoh(actor, view, from, kohDestination, reserved, otherDestination, executeFamiliarCommands);
            }
            finally
            {
                _playerCell = previousCell;
                _playerActor.TileX = (sbyte)previousX;
                _playerActor.TileY = (sbyte)previousY;
            }
        }

        private (Vector2Int Step, int Attack) PlanFamiliarAfterKoh(ActorRecord actor, GameObject view, Vector2Int from,
            Vector2Int kohDestination, Vector2Int? reserved, Vector2Int? otherDestination, bool executeFamiliarCommands)
        {
            if (IsSubmerged(actor) && (MonsterExhausted(actor) || IsFrog(actor)))
            {
                Surface(actor, from);
                return (Vector2Int.zero, -1);
            }
            if (executeFamiliarCommands && !IsFamiliarLost(actor) && _pendingFamiliarCommands.TryGetValue(actor, out var manual))
            {
                // Mix Magic is resolved with Koh's attack. Any unused Mix order falls through to the familiar's AI.
                if (manual.Order != ManualOrder.Assist)
                    return PlanManualFamiliarOrder(actor, view, from, manual.Direction, manual.Order, kohDestination, reserved, otherDestination);
                _pendingFamiliarCommands.Remove(actor);
            }
            var orders = OrdersFor(actor);
            bool staysStill = orders.Ai == FamiliarAi.Wait || (actor == _familiarActor && _familiarWaiting);
            bool isLost = IsFamiliarLost(actor);
            if (isLost) _pendingFamiliarCommands.Remove(actor);
            if (MonsterExhausted(actor) || ItemImmobilized(actor) || SlowBlocksAction(actor) || IsWithdrawn(actor) ||
                (actor == _familiarActor && _landingFamiliar)) return (Vector2Int.zero, -1);

            // Koh asleep or paralyzed: whatever the order, go for an enemy that is right next to him.
            if (TryDefendHelplessKoh(actor, from, kohDestination, reserved, otherDestination, out var defence)) return defence;

            // Stay: never moves, but strikes an enemy that touches it (also while lost).
            if (orders.MovementOverride == 2)
            {
                int touching = IsFrog(actor) || Combat.HasStatus(actor, StatusId.CONFUSION) ? -1 : FindAdjacentFamiliarEnemy(from);
                return touching >= 0 ? FamiliarStrike(actor, from, touching) : (Vector2Int.zero, -1);
            }
            // Owner rule (2026-12-25): a spell that removes ailments is used on Koh under every order that is not "stay".
            if (!staysStill && !isLost && TryCleanseKoh(actor, view, from)) return (Vector2Int.zero, -1);
            if (orders.MovementOverride == 1)
                return (CautiousFollowStep(actor, from, kohDestination, reserved, otherDestination), -1);
            var behaviour = staysStill ? FamiliarAi.Wait : orders.Ai;
            if (!isLost && behaviour == FamiliarAi.MixMagic)
                return (CautiousFollowStep(actor, from, kohDestination, reserved, otherDestination), -1);
            // Retail: with Koh asleep, paralyzed or a frog, every familiar in contact that is not
            // attacking aggressively attacks directly.
            if (!isLost && behaviour != FamiliarAi.Aggressive &&
                (ItemImmobilized(_playerActor) || IsFrog(_playerActor))) behaviour = FamiliarAi.Direct;

            if (Combat.HasStatus(actor, StatusId.CONFUSION))
                return PlanConfusedFamiliar(actor, from, kohDestination, reserved, otherDestination);
            if (TryBerserkFriendlyStrike(actor, from, kohDestination)) return (Vector2Int.zero, -1);
            if (!IsSubmerged(actor) && TryPlanMeatWalk(actor, from,
                    FamiliarStepTest(actor, from, kohDestination, reserved, otherDestination), out var meatStep))
                return (meatStep, -1);
            if (Combat.HasStatus(actor, StatusId.BLIND))
            {
                if (behaviour == FamiliarAi.Wait) return (Vector2Int.zero, -1);
                int heading = CurrentHeading(actor);
                var ahead = from + HeadingStep(heading);
                if (ahead == kohDestination || CellClaimed(ahead, actor)) return (Vector2Int.zero, -1);
                return (TurnedStep(actor, heading, FamiliarStepTest(actor, from, kohDestination, reserved, otherDestination)), -1);
            }

            // Owner rule: a lost U-Boat familiar dives underground and travels to find Koh instead of fighting.
            if (isLost && actor.Species == (byte)MonsterSpecies.U_BOAT && !IsFrog(actor))
            {
                if (!IsSubmerged(actor) && !MonsterExhausted(actor))
                {
                    Dive(actor, view, from);
                    return (Vector2Int.zero, -1);
                }
                var seekOpen = FamiliarStepTest(actor, from, kohDestination, reserved, otherDestination);
                var seekStep = ApproachStep(actor, from, kohDestination, seekOpen);
                if (seekStep == Vector2Int.zero) seekStep = FamiliarFollowStep(actor, from, kohDestination, reserved, otherDestination, isLost: true);
                return (seekStep, -1);
            }

            bool canUseMagic = !IsSubmerged(actor) && !IsFrog(actor) && CanCastMagic(actor);
            bool supports = behaviour is FamiliarAi.Direct or FamiliarAi.Aggressive or FamiliarAi.Support;
            if (canUseMagic && supports) FillFamiliarSpellList(actor, _familiarAiSpells);
            if (canUseMagic && supports && TryFamiliarAiMagic(actor, view, from, FamiliarMagic.Heal, kohKnown: !isLost))
                return (Vector2Int.zero, -1);

            if (behaviour == FamiliarAi.Wait)
            {
                int adjacent = IsFrog(actor) ? -1 : FindAdjacentFamiliarEnemy(from);
                return adjacent >= 0 ? FamiliarStrike(actor, from, adjacent) : (Vector2Int.zero, -1);
            }

            if (behaviour is FamiliarAi.Direct or FamiliarAi.Aggressive && !IsFrog(actor))
            {
                bool aggressive = behaviour == FamiliarAi.Aggressive;
                int bow = FindFamiliarBowGunTarget(actor, from);
                int enemy = ChooseFamiliarTarget(from, aggressive);
                if (bow >= 0 && (bow == enemy || (aggressive && enemy < 0))) return FamiliarStrike(actor, from, bow);
                if (enemy >= 0)
                {
                    var target = _creatures[enemy].Cell;
                    if (CanStrike(from, target)) return FamiliarStrike(actor, from, enemy);
                    // Only the aggressive order spends offensive magic, on one turn in four.
                    if (aggressive && canUseMagic && RollActorRange(4) == 0 &&
                        TryFamiliarAiMagic(actor, view, from, FamiliarMagic.Attack, kohKnown: !isLost, enemy))
                        return (Vector2Int.zero, -1);
                    return (ApproachStep(actor, from, target,
                        FamiliarStepTest(actor, from, kohDestination, reserved, otherDestination)), -1);
                }
            }
            var formationStep = !isLost && behaviour == FamiliarAi.Follow
                ? CautiousFollowStep(actor, from, kohDestination, reserved, otherDestination)
                : FamiliarFollowStep(actor, from, kohDestination, reserved, otherDestination, isLost);
            if (formationStep != Vector2Int.zero) return (formationStep, -1);
            if (!isLost && canUseMagic && behaviour == FamiliarAi.Support &&
                TryFamiliarAiMagic(actor, view, from, FamiliarMagic.Ward, kohKnown: true))
                return (Vector2Int.zero, -1);
            return (Vector2Int.zero, -1);
        }

        // Owner rule (2026-12-22): with Koh asleep or paralyzed, active familiars attack any enemy within one tile of him.
        private bool TryDefendHelplessKoh(ActorRecord actor, Vector2Int from, Vector2Int koh, Vector2Int? reserved,
            Vector2Int? otherDestination, out (Vector2Int Step, int Attack) plan)
        {
            plan = (Vector2Int.zero, -1);
            if (!ItemImmobilized(_playerActor) || IsFrog(actor) ||
                Combat.HasStatus(actor, StatusId.CONFUSION) || Combat.HasStatus(actor, StatusId.BLIND)) return false;
            int best = -1, bestScore = int.MaxValue;
            for (int i = 0; i < _creatures.Count; i++)
            {
                var enemy = _creatures[i];
                if (enemy.Health <= 0 || IsSubmerged(enemy.Actor) || enemy.Actor.Species == RockSpecies ||
                    IsVine(enemy.Actor) || TileDistance(koh, enemy.Cell) > 1) continue;
                int score = TileDistance(from, enemy.Cell) * 2 + (CanStrike(from, enemy.Cell) ? 0 : 1);
                if (score >= bestScore) continue;
                best = i;
                bestScore = score;
            }
            if (best < 0) return false;
            var target = _creatures[best].Cell;
            plan = CanStrike(from, target) || FindFamiliarBowGunTarget(actor, from) == best
                ? FamiliarStrike(actor, from, best)
                : (ApproachStep(actor, from, target, FamiliarStepTest(actor, from, koh, reserved, otherDestination)), -1);
            return true;
        }

        // Cached delegate with its state in fields, like EnemyStepTest: the capturing lambdas allocated
        // on every phase even when no branch used them. Valid until the other familiar is planned.
        private System.Func<Vector2Int, bool> FamiliarStepTest(ActorRecord actor, Vector2Int from, Vector2Int kohDestination,
            Vector2Int? reserved, Vector2Int? otherDestination)
        {
            _familiarStepActor = actor;
            _familiarStepFrom = from;
            _familiarStepKoh = kohDestination;
            _familiarStepReserved = reserved;
            _familiarStepOther = otherDestination;
            return _familiarStepOpen ??= FamiliarStepOpen;
        }

        private ActorRecord _familiarStepActor;
        private Vector2Int _familiarStepFrom, _familiarStepKoh;
        private Vector2Int? _familiarStepReserved, _familiarStepOther;
        private System.Func<Vector2Int, bool> _familiarStepOpen;

        private bool FamiliarStepOpen(Vector2Int step) => CanTowerStep(_familiarStepFrom, step, _familiarStepActor) &&
            FamiliarOrderCellOpen(_familiarStepActor, _familiarStepFrom + step, _familiarStepKoh,
                _familiarStepReserved, _familiarStepOther);

        // Towards its collar position around Koh; a familiar out of contact wanders on its own.
        private Vector2Int FamiliarFollowStep(ActorRecord actor, Vector2Int from, Vector2Int kohDestination,
            Vector2Int? reserved, Vector2Int? otherDestination, bool isLost)
        {
            var Open = FamiliarStepTest(actor, from, kohDestination, reserved, otherDestination);
            if (isLost) return RouteStep(actor, from, Open);
            var goal = kohDestination + FamiliarFormationTargetOffset(actor);
            if (actor == _familiarActor) _redFamiliarFormationTarget = goal;
            else _blueFamiliarFormationTarget = goal;
            if (from == goal) return Vector2Int.zero;
            // A blocked formation tile is given up for Koh himself, without circling around him.
            if (!Open(HeadingStep(RoundedHeading(from, goal).Heading))) goal = kohDestination;
            return ApproachStep(actor, from, goal, Open, holdPastRightAngle: TileDistance(from, kohDestination) == 1);
        }

        private (Vector2Int Step, int Attack) PlanConfusedFamiliar(ActorRecord actor, Vector2Int from,
            Vector2Int kohDestination, Vector2Int? reserved, Vector2Int? otherDestination)
        {
            if (IsSubmerged(actor))
            {
                Surface(actor, from);
                return (Vector2Int.zero, -1);
            }
            // Confused: a random direction whenever anyone is adjacent, Koh and the other familiar included.
            if (!IsFrog(actor) && HasAdjacentOther(actor, from, kohDestination))
            {
                var cell = from + HeadingStep(RollActorRange(8));
                if (!CanStrike(from, cell)) return (Vector2Int.zero, -1);
                int enemy = CreatureAt(cell);
                if (enemy >= 0) return (Vector2Int.zero, enemy);
                QueueConfusedFriendlyStrike(actor, from, cell, kohDestination);
                return (Vector2Int.zero, -1);
            }
            for (int heading = 0; heading < 8; heading++)
            {
                var neighbour = from + HeadingStep(heading);
                if (neighbour == kohDestination || CellClaimed(neighbour, actor)) return (Vector2Int.zero, -1);
            }
            return (TurnedStep(actor, RollActorRange(8),
                FamiliarStepTest(actor, from, kohDestination, reserved, otherDestination)), -1);
        }

        private (Vector2Int Step, int Attack) FamiliarStrike(ActorRecord actor, Vector2Int from, int enemy)
        {
            if (!IsSubmerged(actor)) return (Vector2Int.zero, enemy);
            Surface(actor, from);
            return (Vector2Int.zero, -1);
        }

        // Aggressive: anyone in the same room, or closer than four tiles along corridors.
        // Direct: closer than three tiles. A neighbour within reach always counts.
        private int ChooseFamiliarTarget(Vector2Int from, bool aggressive)
        {
            int room = ActorRoomAt(from), best = -1, bestScore = int.MaxValue;
            for (int i = 0; i < _creatures.Count; i++)
            {
                var candidate = _creatures[i];
                if (candidate.Health <= 0 || IsSubmerged(candidate.Actor)) continue;
                int distance = TileDistance(from, candidate.Cell);
                bool reachable = CanStrike(from, candidate.Cell);
                bool eligible = reachable || (aggressive
                    ? room == ActorRoomAt(candidate.Cell) && (room >= 0 || distance < 4)
                    : distance < 3);
                // A vine is only worth a blow when nobody else is around.
                int score = distance * 2 + (reachable ? 0 : 1) + (IsVine(candidate.Actor) ? 1000 : 0);
                if (!eligible || score >= bestScore) continue;
                best = i;
                bestScore = score;
            }
            return best;
        }

        private int FindAdjacentFamiliarEnemy(Vector2Int from)
        {
            int vine = -1;
            for (int i = 0; i < _creatures.Count; i++)
            {
                var candidate = _creatures[i];
                if (candidate.Health <= 0 || IsSubmerged(candidate.Actor) || !CanStrike(from, candidate.Cell)) continue;
                if (!IsVine(candidate.Actor)) return i;
                vine = i;
            }
            return vine;
        }

        private bool FamiliarOrderCellOpen(ActorRecord actor, Vector2Int cell, Vector2Int kohDestination,
            Vector2Int? reserved, Vector2Int? otherDestination, bool avoidTraps = true) =>
            cell != kohDestination && cell != reserved && cell != otherDestination && cell != _stairCell && !IsSacredTile(cell) &&
            (!_familiar || actor == _familiarActor || cell != _familiarCell) && !CreatureClaims(cell) &&
            !AnyThrownEggViewAt(cell, actor) &&
            (!avoidTraps || !IsRevealedActiveTrap(cell));

        // A revealed active trap is known danger for a familiar. Hidden traps and
        // disabled traps stay traversable, preserving the normal exploration rules.
        private bool IsRevealedActiveTrap(Vector2Int cell) =>
            TrapAt(cell) is { IsRevealed: true, IsActive: true };

        private static (int DistanceToKoh, int DistanceToFormation) FamiliarPositionScore(
            Vector2Int cell, Vector2Int kohCell, Vector2Int formationCell) =>
            ((cell - kohCell).sqrMagnitude, (cell - formationCell).sqrMagnitude);

        private bool FamiliarHasSight(Vector2Int from, Vector2Int to, bool clearShot = false)
        {
            var delta = to - from;
            int dx = Mathf.Abs(delta.x), dy = Mathf.Abs(delta.y);
            int sx = System.Math.Sign(delta.x), sy = System.Math.Sign(delta.y);
            int error = dx - dy;
            while (from != to)
            {
                int twice = 2 * error;
                var step = Vector2Int.zero;
                if (twice > -dy) { error -= dy; step.x = sx; }
                if (twice < dx) { error += dx; step.y = sy; }
                if (!HasTowerPassage(from, step) || (step.x != 0 && step.y != 0 &&
                    (!HasTowerPassage(from, new Vector2Int(step.x, 0)) || !HasTowerPassage(from, new Vector2Int(0, step.y)))))
                    return false;
                from += step;
                if (clearShot && from != to && BellCellOccupied(from)) return false;
            }
            return true;
        }

        // Tries every known spell (up to three, including ones learned from balls) in slot order.
        private bool TryFamiliarAiMagic(ActorRecord actor, GameObject view, Vector2Int from, FamiliarMagic purpose,
            bool kohKnown, int enemy = -1)
        {
            foreach (var known in _familiarAiSpells)
                if (TryFamiliarAiSpell(actor, view, from, known.Spell, known.Level, purpose, kohKnown, enemy)) return true;
            return false;
        }

        // check_scaled_value_threshold: healing waits until HP is low for the level.
        private static bool NeedsHealing(int health, int maxHealth, int level) =>
            health > 0 && health < maxHealth && health <= maxHealth / ((level >> 1) + 2);

        private bool TryFamiliarAiSpell(ActorRecord actor, GameObject view, Vector2Int from, int spell, int level,
            FamiliarMagic purpose, bool kohKnown, int enemy)
        {
            int cost = NativeSpellCost(spell);
            if (cost == 0 || actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor)) return false;
            int family = SpellFamily(spell);
            if (purpose == FamiliarMagic.Ward)
            {
                if (family == 15) return !Combat.HasStatus(_playerActor, StatusId.DAMAGE_GUARD) && Cast(_playerActor, _playerCell);
                if (family is not (5 or 6)) return false;
                // Koh first when he stands in a clear line, then the caster itself.
                if (kohKnown && IsAligned(from, _playerCell) && FamiliarHasSight(from, _playerCell, true) && !Warded(_playerActor))
                    return Cast(_playerActor, _playerCell);
                return !Warded(actor) && Cast(actor, from);

                bool Warded(ActorRecord unit) => family == 5
                    ? Combat.HasStatus(unit, WallProtectionStatus(spell)) : SpellMirrorTurns(unit) > 0;
            }
            if (purpose == FamiliarMagic.Heal)
            {
                if (family == SalalFamily)
                {
                    if (kohKnown && Ailing(_playerActor, _playerCell)) return Cast(_playerActor, _playerCell);
                    if (actor != _familiarActor && _familiar && _familiarHealth > 0 && Ailing(_familiarActor, _familiarCell))
                        return Cast(_familiarActor, _familiarCell);
                    if (_blueCollarAlly?.View && actor != _blueCollarAlly.Actor && _blueCollarAlly.Actor.Hp > 0 &&
                        Ailing(_blueCollarAlly.Actor, _blueCollarAlly.Cell)) return Cast(_blueCollarAlly.Actor, _blueCollarAlly.Cell);
                    return HasAilment(actor) && Cast(actor, from);

                    bool Ailing(ActorRecord unit, Vector2Int cell) => HasAilment(unit) && TileDistance(from, cell) <= 4 &&
                        FamiliarHasSight(from, cell, true);
                }
                if (IsBoostSpell(spell)) return WantsGroupBoost(actor, from, spell) && Cast(actor, from);
                if (family == GoldStormFamily)
                {
                    var hurt = HurtAlliesAround(actor, from, GoldStormHealRange);
                    if (hurt.Count == 0 || !SpendMonsterMp(actor, cost)) return false;
                    RevertManoevaDisguise(actor);
                    QueueMonsterSpriteAction(view, HeadingStep(CurrentHeading(actor)), casting: true);
                    AddSpeciesMessage(T($"{TowerCombatName(actor)} raised a Gold Storm!", $"{TowerCombatName(actor)} levantou uma tempestade dourada!"));
                    QueueGoldStormCues(from, hurt);
                    _spellImpactAction += () => HealByGoldStorm(actor, from);
                    return true;
                }
                if (family is not (8 or 9)) return false;
                if (kohKnown && NeedsHealing(_health, KohMaxHealth, _playerActor.Level) &&
                    TileDistance(from, _playerCell) <= 4 && FamiliarHasSight(from, _playerCell, true))
                    return Cast(_playerActor, _playerCell);
                if (SavesItself(actor)) return Cast(actor, from);
                if (actor != _familiarActor && _familiar && NeedsHealing(_familiarHealth, FamiliarMaxHealth, _familiarActor.Level) &&
                    TileDistance(from, _familiarCell) <= 4 && FamiliarHasSight(from, _familiarCell, true))
                    return Cast(_familiarActor, _familiarCell);
                var blue = _blueCollarAlly;
                if (blue?.View && actor != blue.Actor && NeedsHealing(blue.Actor.Hp, blue.Actor.MaxHp, blue.Actor.Level) &&
                    TileDistance(from, blue.Cell) <= 4 && FamiliarHasSight(from, blue.Cell, true))
                    return Cast(blue.Actor, blue.Cell);
                return NeedsHealing(actor == _familiarActor ? _familiarHealth : actor.Hp,
                    actor == _familiarActor ? FamiliarMaxHealth : actor.MaxHp, actor.Level) && Cast(actor, from);
            }
            if (spell == CutterSpell) return enemy >= 0 && CastCutter(actor, view, from, level);
            int power = DirectSpellPower(spell);
            sbyte status = DirectSpellStatus(spell);
            if (power == 0 && status == 0 && family != 13) return false;
            if (enemy < 0) return false;
            var chosen = _creatures[enemy];
            if (TileDistance(from, chosen.Cell) > 4 || !IsAligned(from, chosen.Cell) ||
                (family == 13 && chosen.Actor.Level <= 1) ||
                (status != 0 && Combat.HasStatus(chosen.Actor, status)) ||
                !FamiliarHasSight(from, chosen.Cell, true)) return false;
            return Cast(chosen.Actor, chosen.Cell);

            bool Cast(ActorRecord target, Vector2Int cell)
            {
                if (!SpendMonsterMp(actor, cost)) return false;
                RevertManoevaDisguise(actor);
                var direction = cell == from ? _towerFacing : cell - from;
                QueueMonsterSpriteAction(view, direction, casting: true);
                int element = UnitElement(actor);
                bool reflected = target != actor && purpose != FamiliarMagic.Ward && family != SalalFamily && SpellMirrorActive(target, element);
                QueueSpellCue(spell, element, from, reflected ? from : cell, reflected ? cell : null);
                _spellImpactAction += () => ResolveCrystalBall(spell, element, actor, reflected ? actor : target, from,
                    reflected ? from : cell, direction, from, level);
                return true;
            }
        }
    }
}
