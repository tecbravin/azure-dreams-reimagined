using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Original: 60 ticks (30 per second) until Koh takes his waiting pose, then 60 more counted by the Golem.
        private const float GolemRestDelay = 4f;
        private float _golemLastInput;

        /// <summary>A Golem familiar powers down while the player gives no input; any button wakes it.</summary>
        private void PresentRestingGolem()
        {
            bool red = _familiar && _familiarActor?.Species == MonsterTurnSpriteView.GolemSpecies;
            bool blue = _blueCollarAlly != null && _blueCollarAlly.View && _blueCollarAlly.Actor?.Species == MonsterTurnSpriteView.GolemSpecies;
            if (!red && !blue || _golemLastInput == 0f || PlayerInputHeld(ReadMove(), false)) _golemLastInput = Time.unscaledTime;
            bool rest = Time.unscaledTime - _golemLastInput >= GolemRestDelay;
            if (red && StatusSpriteView(_familiar) is { } first) first.Resting = rest;
            if (blue && StatusSpriteView(_blueCollarAlly.View) is { } second) second.Resting = rest;
        }
    }
}
