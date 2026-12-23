namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        /// <summary>Set by the controller: Madillon and its king stay rolled up, on the last drawing of the skill.</summary>
        internal bool Curled { get; set; }

        // Rolling up plays normally first; only sleep and defeat take the ball apart.
        private bool ShowsCurl => Curled && !_sleeping && !_defeated && _progress >= 1f;
    }
}
