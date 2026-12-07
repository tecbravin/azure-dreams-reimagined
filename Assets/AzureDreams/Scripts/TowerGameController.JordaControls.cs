using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Optional controls lesson requested for the remake, before Jorda's retail secrets.
        private bool _jordaControlsMapping;

        private string JordaControlKey(InputAction action, string fallback) =>
            $"[{BindingLabel(action, fallback)}]";

        private (string Speaker, string En, string Pt) JordaControlsDialogue(BlessingCue cue)
        {
            string confirm = JordaControlKey(_interact, "E");
            string cancel = JordaControlKey(_cancel, "Q");
            string attack = JordaControlKey(_attackAction, "F");
            string lift = JordaControlKey(_liftAction, "X");
            string face = JordaControlKey(_faceAction, "C");
            string skip = JordaControlKey(_skipAction, "T");
            string inventory = JordaControlKey(_inventoryAction, "I");
            string map = JordaControlKey(_mapAction, "M");
            string run = JordaControlKey(_runAction, "Shift");
            string left = JordaControlKey(_rotateLeftAction, "K");
            string right = JordaControlKey(_rotateRightAction, "L");
            string settings = JordaControlKey(_settingsAction, "O");
            string zoomIn = JordaControlKey(_zoomInAction, "Mouse Wheel Up");
            string zoomOut = JordaControlKey(_zoomOutAction, "Mouse Wheel Down");
            return cue switch
            {
                BlessingCue.ControlsConfirm => ("Jorda",
                    $"Press {confirm} to confirm and {cancel} to cancel. {attack} lets you attack whatever is in front of you. You can hold a direction to try pushing a monster, but be careful: it may fight back!",
                    $"Aperte {confirm} para confirmar e {cancel} para cancelar. {attack} permite atacar o que estiver à sua frente. Você pode segurar o direcional para tentar empurrar um monstro, mas cuidado que ele pode revidar!"),
                BlessingCue.ControlsLift => ("Jorda",
                    $"Press {lift} to lift items and even lighter monsters. While holding an item, {attack} throws it and {lift} puts it back on the ground. Hold {face} to face any direction without moving.\n\nPress {skip} to pass your turn. This lets monsters approach so you can attack them. Or just rest for a while. Ho ho ho!",
                    $"Pressione {lift} para levantar itens e até monstros mais leves. Com um item nas mãos, {attack} irá arremessá-lo e {lift} colocá-lo de volta no chão. Segure {face} para se virar na direção que quiser sem se mover.\n\nAperte {skip} para passar o turno, isso permite deixar que os monstros se aproximem para que você ataque. Ou só para descansar um pouco. Ho ho ho!"),
                BlessingCue.ControlsInventory => ("Jorda",
                    $"{inventory} opens your inventory to equip and use items. {map} expands your minimap. {settings} opens settings so you can make everything comfortable for you.",
                    $"{inventory} abre seu inventário para equipar e usar seus itens. {map} expande seu minimapa. {settings} permite abrir as configurações para deixar tudo confortável para você."),
                BlessingCue.ControlsCamera => ("Jorda",
                    $"Hold {run} to run faster. You can also press {left} and {right} to rotate the camera, or {zoomIn} and {zoomOut} to zoom in or out.",
                    $"Com {run} você consegue correr mais rápido. E se quiser melhorar sua câmera, pode apertar {left} e {right} para girar a câmera ou {zoomIn} e {zoomOut} para aproximar ou afastar a câmera."),
                _ => BlessingPages[_prologueLine].Dialogue
            };
        }

        private void OpenJordaControlsMapping()
        {
            _jordaControlsMapping = true;
            _prologueHold = 0f;
            OpenSettings();
            OpenInputMapping();
        }

        private void FinishJordaControlsMapping()
        {
            if (!_jordaControlsMapping) return;
            _jordaControlsMapping = false;
            if (_prologue != Prologue.Blessing || CurrentBlessingCue != BlessingCue.ControlsConfigure) return;
            _prologueLine = System.Array.FindIndex(BlessingPages, page => page.Cue == BlessingCue.Secrets);
            _prologueChoice = 0;
            _dialogueTextScroll = Vector2.zero;
            _prologueHold = 0f;
            _prologueSkipNeedsRelease = true;
        }

        private void CloseInputMapping()
        {
            _rebindingRow = -1;
            if (_jordaControlsMapping) CloseSettings();
            else _mappingOpen = false;
        }
    }
}
