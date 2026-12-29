using System.Globalization;

namespace MeoCursor
{
    /// Every text the user sees is written once as "Tiếng Việt|English".
    static class Lang
    {
        public static volatile bool English = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "vi"; // until the user picks one

        public static string Say(string both)
        {
            int cut = both.IndexOf('|');
            return cut < 0 ? both : English ? both.Substring(cut + 1) : both.Substring(0, cut);
        }
    }
}
