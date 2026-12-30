using System.Text;
using ToolGood.Words.Pinyin;

namespace Jellyfin.Plugin.HanziSearch;

internal static class PinyinTitle
{
    private const int MaxVariants = 64;

    public static string ReadQuery(string value)
    {
        value = value.Normalize(NormalizationForm.FormKC);
        if (value.Any(character => !char.IsAsciiLetterOrDigit(character)
            && !char.IsWhiteSpace(character) && !char.IsPunctuation(character)))
        {
            return string.Empty;
        }

        return Normalize(value);
    }

    public static HashSet<string> GetKeys(string title)
    {
        title = title.Normalize(NormalizationForm.FormKC);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (!title.Any(IsHan))
        {
            return keys;
        }

        var syllables = WordsHelper.GetPinyinList(title).Select(Normalize).ToArray();
        AddKeys();
        var variants = 1;
        // Keep the phrase-aware reading, plus readings with one alternative syllable.
        // Independent substitutions avoid the Cartesian product of polyphonic characters.
        for (var index = 0; index < title.Length && variants < MaxVariants; index++)
        {
            if (!IsHan(title[index]))
            {
                continue;
            }

            var original = syllables[index];
            foreach (var reading in WordsHelper.GetAllPinyin(title[index]).Select(Normalize).Distinct())
            {
                if (reading.Length == 0 || reading == original)
                {
                    continue;
                }

                syllables[index] = reading;
                AddKeys();
                if (++variants >= MaxVariants)
                {
                    break;
                }
            }

            syllables[index] = original;
        }

        return keys;

        void AddKeys()
        {
            keys.Add(string.Concat(syllables));
            keys.Add(string.Concat(syllables.Where(syllable => syllable.Length > 0).Select(syllable => syllable[0])));
        }
    }

    private static bool IsHan(char character)
        => character is >= '\u3400' and <= '\u9fff' or >= '\uf900' and <= '\ufaff';

    private static string Normalize(string value)
        => string.Concat(value.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();
}
