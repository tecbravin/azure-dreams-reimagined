using System;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [Serializable]
        private sealed class PortableSave
        {
            public string format, payload, checksum;
        }

        private const string TransferFormat = "AzureDreamsReimagined/1";

        private static string EncodeTransfer(SaveSystem.Checkpoint data)
        {
            string payload = JsonUtility.ToJson(data);
            return JsonUtility.ToJson(new PortableSave
            {
                format = TransferFormat, payload = payload, checksum = Hash128.Compute(payload).ToString()
            });
        }

        private static SaveSystem.Checkpoint DecodeTransfer(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || System.Text.Encoding.UTF8.GetByteCount(json) > SaveFilePicker.MaxBytes)
                return null;
            try
            {
                var file = JsonUtility.FromJson<PortableSave>(json);
                if (file?.format != TransferFormat || string.IsNullOrEmpty(file.payload) ||
                    file.checksum != Hash128.Compute(file.payload).ToString()) return null;
                var save = JsonUtility.FromJson<SaveSystem.Checkpoint>(file.payload);
                if (save == null || save.townLevel < 1 || save.floor < 0 || save.floor > SaveSystem.HighestSavedFloor ||
                    save.town == null || save.town.Length > 8192 || save.gold < 0 ||
                    save.potions < 0 || save.storedPotions < 0 ||
                    !ValidTransferItems(save.carried) || !ValidTransferItems(save.stored) ||
                    (save.floor > 0 || save.actor?.Length > 0) && !ValidActorSnapshot(save.actor) ||
                    save.familiarActor?.Length > 0 && !ValidActorSnapshot(save.familiarActor) ||
                    save.parkedActor?.Length > 0 && !ValidActorSnapshot(save.parkedActor)) return null;

                var keys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in save.town)
                    if (entry == null || string.IsNullOrWhiteSpace(entry.key) || entry.key.Length > 256 ||
                        entry.key == "__known_keys" || entry.key.Contains('|') || entry.key.Contains('\0') ||
                        !keys.Add(entry.key) || entry.kind < 0 || entry.kind > 3 ||
                        float.IsInfinity(entry.number) || float.IsNaN(entry.number)) return null;
                return save;
            }
            catch (ArgumentException) { return null; }
            catch (FormatException) { return null; }
        }

        private static bool ValidTransferItems(string items) => string.IsNullOrEmpty(items) ||
            (items.Length <= 8192 && Convert.FromBase64String(items).Length % 4 == 0);

        // Convert the persisted town autosave to a normal town slot without saving the current run.
        private static SaveSystem.Checkpoint AutomaticTransfer()
        {
            var data = new SaveSystem.Checkpoint
            {
                town = TownSaveVariables.Capture(),
                familiarSpecies = TownSaveVariables.GetInt(ActiveEggSpeciesKey),
                carried = TownSaveVariables.GetString("town_carried_dungeon_items"),
                stored = TownSaveVariables.GetString("town_stored_dungeon_items"),
                storedPotions = TownSaveVariables.GetItemCount("town_storage_potions")
            };
            if (SaveSystem.HasSave)
                SaveSystem.Load(out data.gold, out data.townLevel, out data.familiar, out data.potions);
            else
            {
                data.gold = TownSaveVariables.Gold;
                data.townLevel = TownSaveVariables.TownLevel;
                data.familiar = TownSaveVariables.GetString("familiar");
                data.potions = TownSaveVariables.GetItemCount("Healing Draught");
            }
            var actor = new ActorRecord();
            if (RestoreStoredFamiliarActor(TownSaveVariables.GetString("traveling_familiar_record"), actor))
                data.familiarActor = CaptureActor(actor);
            return data;
        }

        private enum TransferPage { Closed, Menu, Export, Picking, Import, Replace, Result }
        private TransferPage _transfer;
        private int _transferChoice, _transferSlot;
        private string _transferNotice;
        private SaveSystem.Checkpoint _incomingSave, _automaticExport;

        private static string FileText(string en, string pt, string es, string de, string fr) =>
            GameLanguage.CurrentCode switch { "pt-BR" => pt, "es" => es, "de" => de, "fr" => fr, _ => GameLanguage.Text(en, null) };
        private static string TransferTitle => FileText("Export / import saves", "Exportar / importar saves",
            "Exportar / importar partidas", "Spielstände exportieren / importieren", "Exporter / importer des sauvegardes");
        private static string ExportLabel => FileText("Export", "Exportar", "Exportar", "Exportieren", "Exporter");
        private static string ImportLabel => FileText("Import", "Importar", "Importar", "Importieren", "Importer");

        private void OpenTransfer()
        {
            _settingsRow = TransferRow;
            _transfer = TransferPage.Menu;
            _transferChoice = 0;
            _incomingSave = _automaticExport = null;
        }

        private void ExitTransfer()
        {
            if (_transfer == TransferPage.Picking) SaveFilePicker.Cancel();
            _transfer = TransferPage.Closed;
            _incomingSave = _automaticExport = null;
        }

        private void TransferBack()
        {
            PlayRetailSound(RetailSfx.Cancel);
            if (_transfer == TransferPage.Replace) _transfer = TransferPage.Import;
            else if (_transfer == TransferPage.Menu) ExitTransfer();
            else { ExitTransfer(); OpenTransfer(); }
        }

        private void TransferResult(string message)
        {
            _transferNotice = message;
            _transferChoice = 0;
            _transfer = TransferPage.Result;
        }

        private void PickTransferSlot(int slot)
        {
            _transferSlot = slot;
            if (_transfer == TransferPage.Export)
            {
                var source = slot < 0 ? _automaticExport : _checkpointSlots[slot];
                if (source == null) { PlayRetailSound(RetailSfx.Cancel); return; }
                string json = EncodeTransfer(source);
                if (DecodeTransfer(json) == null) { InvalidTransfer(); return; }
                _transfer = TransferPage.Picking;
                SaveFilePicker.Export(json, ok => TransferResult(ok
                    ? FileText("Save exported.", "Save exportado.", "Partida exportada.", "Spielstand exportiert.", "Sauvegarde exportée.")
                    : FileText("Export canceled or failed.", "Exportação cancelada ou falhou.", "Exportación cancelada o fallida.", "Export abgebrochen oder fehlgeschlagen.", "Export annulé ou impossible.")));
            }
            else if (SaveSystem.SlotHasData(slot))
            {
                _transfer = TransferPage.Replace;
                _transferChoice = 1;
            }
            else CommitTransfer();
        }

        private void InvalidTransfer() => TransferResult(FileText("Invalid or incompatible save.", "Save inválido ou incompatível.",
            "Partida no válida o incompatible.", "Ungültiger oder inkompatibler Spielstand.", "Sauvegarde invalide ou incompatible."));

        private void CommitTransfer()
        {
            if (_incomingSave == null) return;
            try { SaveSystem.WriteSlot(_transferSlot, _incomingSave); }
            catch (PlayerPrefsException)
            {
                TransferResult(FileText("Could not save. Check free space.", "Falha ao salvar. Confira o espaço livre.",
                    "No hay espacio para guardar.", "Speichern fehlgeschlagen.", "Enregistrement impossible."));
                return;
            }
            _titleSlots[_transferSlot] = _checkpointSlots[_transferSlot] = _incomingSave;
            _titleHasSave = true;
            TransferResult(FileText("Imported. Select Continue on the title screen.", "Importado. Escolha Continuar na tela de título.",
                "Importada. Elige Continuar en el título.", "Importiert. Im Titelmenü Fortsetzen wählen.", "Importée. Choisissez Continuer à l’accueil."));
        }

        private void ReceiveTransfer(string json)
        {
            if (json == null) { OpenTransfer(); return; }
            _incomingSave = DecodeTransfer(json);
            if (_incomingSave == null) { InvalidTransfer(); return; }
            RefreshCheckpointSlots();
            _transferSlot = 0;
            while (_transferSlot < SaveSystem.SlotCount - 1 && SaveSystem.SlotHasData(_transferSlot)) _transferSlot++;
            _transfer = TransferPage.Import;
        }

        private void ActivateTransfer(int choice)
        {
            if (_transfer == TransferPage.Menu && choice == 0)
            {
                RefreshCheckpointSlots();
                _automaticExport = HasAutomaticProgress ? AutomaticTransfer() : null;
                _transferSlot = _automaticExport != null ? -1 : Array.FindIndex(_checkpointSlots, s => s != null);
                if (_automaticExport == null && _transferSlot < 0)
                    TransferResult(FileText("No saves yet.", "Nenhum jogo salvo.", "No hay partidas.", "Keine Spielstände.", "Aucune sauvegarde."));
                else _transfer = TransferPage.Export;
            }
            else if (_transfer == TransferPage.Menu && choice == 1)
            {
                _transfer = TransferPage.Picking;
                SaveFilePicker.Import(ReceiveTransfer);
            }
            else if (_transfer == TransferPage.Replace && choice == 0) CommitTransfer();
            else TransferBack();
        }

        private int TransferButtons => _transfer == TransferPage.Menu ? 3 : _transfer == TransferPage.Replace ? 2 : 1;

        private void HandleTransferInput()
        {
            if (_cancel?.WasPressedThisFrame() == true) { TransferBack(); return; }
            int delta = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
            if (delta != 0) PlayRetailSound(RetailSfx.Cursor);
            if (_transfer == TransferPage.Export || _transfer == TransferPage.Import)
            {
                int first = _transfer == TransferPage.Export && _automaticExport != null ? -1 : 0;
                _transferSlot = Mathf.Clamp(_transferSlot + delta, first, SaveSystem.SlotCount - 1);
                if (ConfirmPressed) PickTransferSlot(_transferSlot);
                return;
            }
            _transferChoice = Mathf.Clamp(_transferChoice + delta, 0, TransferButtons - 1);
            if (ConfirmPressed && _transfer != TransferPage.Picking) ActivateTransfer(_transferChoice);
        }

        private void DrawTransfer(float width, float height)
        {
            if (_transfer == TransferPage.Export || _transfer == TransferPage.Import)
            {
                bool export = _transfer == TransferPage.Export;
                DrawSaveSlotList(width, height, export ? ExportLabel : ImportLabel, _checkpointSlots,
                    _transferSlot, export, PickTransferSlot, TransferBack, export ? _automaticExport : null);
                return;
            }

            int count = TransferButtons;
            int n = _transferSlot + 1;
            string heading = _transfer switch
            {
                TransferPage.Result => _transferNotice,
                TransferPage.Replace => FileText($"Replace save {n}?", $"Substituir o save {n}?", $"¿Reemplazar la partida {n}?",
                    $"Spielstand {n} ersetzen?", $"Remplacer la sauvegarde {n} ?"),
                TransferPage.Picking => FileText("Choose a file", "Escolha um arquivo", "Elige un archivo", "Datei auswählen", "Choisissez un fichier"),
                _ => TransferTitle
            };
            FlexBegin(null);
            FlexText(heading, _bodyStyle);
            for (int i = 0; i < count; i++)
                FlexButton(i, i == count - 1 ? T("Back", "Voltar") :
                    _transfer == TransferPage.Replace ? T("Yes", "Sim") : i == 0 ? ExportLabel : ImportLabel, i == _transferChoice);
            float w = Mathf.Min(width - 16f, 500f);
            int picked = FlexShow((width - w) * .5f, w, height);
            if (picked >= 0) ActivateTransfer(picked);
        }
    }
}
