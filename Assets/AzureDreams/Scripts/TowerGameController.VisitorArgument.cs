using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Floor 2, Ghosh and Selfi quarrel over a monster's money (owner's additions): the scene can be skipped by
    /// holding Cancel, or by touching the prompt, and the money they fought for stays on the floor.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private float _argumentSkipHeld;

        private bool ArgumentCanBeSkipped => _visitorEvent == VisitorEvent.Argument && IsTowerEventFloor &&
            _visitorStage is VisitorStage.Approach or VisitorStage.Dialogue;

        private bool TickVisitorArgumentSkip()
        {
            bool held = ArgumentCanBeSkipped && Application.isFocused && _cancel?.IsPressed() == true;
            _argumentSkipHeld = held ? _argumentSkipHeld + Time.unscaledDeltaTime : 0f;
            if (_argumentSkipHeld < KewneSkipHoldSeconds) return held && _visitorStage == VisitorStage.Dialogue;
            SkipVisitorArgument();
            return true;
        }

        private void SkipVisitorArgument()
        {
            if (!ArgumentCanBeSkipped) return;
            _argumentSkipHeld = 0f;
            // Finish Koh's approach first, so he ends on the same tile as when the scene is watched.
            if (_visitorStage == VisitorStage.Approach) PresentVisitorApproach(1f);
            _visitorScriptOverride = null;
            BeginVisitorDeparture();
        }

        private void DrawVisitorArgumentSkip(float width)
        {
            if (!ArgumentCanBeSkipped) return;
            DrawDialogueSkipPrompt(width, _argumentSkipHeld / KewneSkipHoldSeconds);
            // The touch buttons are hidden during a dialogue: the prompt itself is the button there.
            float hitW = Mathf.Min(width - 24f, 220f);
            if (_mobileControls && CrispButton(new Rect(width - hitW - 12f, 10f, hitW, 58f), GUIContent.none, GUIStyle.none))
            {
                PlayRetailSound(RetailSfx.Cancel);
                SkipVisitorArgument();
            }
        }

        private void DropArgumentMoney()
        {
            // One gold coin of 200 G, the value of a plain retail gold coin (Param x 10 when the flag is 1).
            if (_towerItemTraps == null || !DropTowerReward(FloorTwoVisitorCell,
                new DungeonItemEntry(ItemSystem.Id.GoldCoin, ItemSystem.Kind.Coin, 20, 1))) return;
            _message = T("They left the money behind!", "Eles deixaram o dinheiro para trás!");
        }
    }
}
