namespace AzureDreamsReimagined
{
    /// <summary>
    /// Simplified Chinese. There is no official Chinese version: Chinese.json was written for the remake. The template
    /// and line breaking rules are the ones of the Japanese file.
    /// </summary>
    internal static partial class GameLanguage
    {
        private const string Chinese = "zh-CN";
        private static readonly KanjiCatalog ChineseTexts = new("Localization/Chinese");

        internal static bool IsChinese => CurrentCode == Chinese;
    }
}
