namespace AzureDreamsReimagined
{
    /// <summary>
    /// Italian and Russian, written for the remake (Italian.json and Russian.json, keyed by the English text). Both are
    /// drawn by OpenDyslexic itself; the lookup is the one of the Japanese file.
    /// </summary>
    internal static partial class GameLanguage
    {
        private const string Italian = "it";
        private const string Russian = "ru";
        private static readonly KanjiCatalog ItalianTexts = new("Localization/Italian");
        private static readonly KanjiCatalog RussianTexts = new("Localization/Russian");

        internal static bool IsRussian => CurrentCode == Russian;

        /// <summary>The languages whose texts all come from one catalog keyed by English; null for the others.</summary>
        private static KanjiCatalog WholeCatalog(string code) => code switch
        {
            Italian => ItalianTexts,
            Russian => RussianTexts,
            Japanese => JapaneseTexts,
            Chinese => ChineseTexts,
            _ => null
        };
    }
}
