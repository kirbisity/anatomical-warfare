namespace Hacs.Menu
{
    /// <summary>A {en, zh} pair, as pick() (src/i18n/words.js) reads it.</summary>
    public readonly struct Localized
    {
        public Localized(string en, string zh)
        {
            En = en ?? "";
            Zh = zh ?? "";
        }

        public string En { get; }
        public string Zh { get; }

        /// <summary>The text in a language; Chinese falls back to English when it is empty.</summary>
        public string Pick(Lang lang)
        {
            if (lang != Lang.En && !string.IsNullOrEmpty(Zh)) return Zh;
            return En ?? "";
        }
    }
}
