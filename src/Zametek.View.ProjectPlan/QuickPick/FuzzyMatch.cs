using System;

namespace Zametek.View.ProjectPlan
{
    /// <summary>
    /// A fuzzy match of a query against a text, as an editor finds a file: each word of the query must occur in the
    /// text as letters in order, not necessarily together. Letters together and letters at the start of a word score
    /// more, so "bcr" finds "Business case refresh" before "Abacus rollout".
    /// </summary>
    public static class FuzzyMatch
    {
        private const int c_Letter = 1;
        private const int c_Together = 5;
        private const int c_WordStart = 8;
        private const int c_TextStart = 10;

        /// <summary>
        /// The score of the text for the query, or null when the text does not match. An empty query matches each text
        /// with the score 0.
        /// </summary>
        public static int? Score(string query, string text)
        {
            ArgumentNullException.ThrowIfNull(query);
            ArgumentNullException.ThrowIfNull(text);
            int total = 0;

            foreach (string word in query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (ScoreWord(word, text) is not int score)
                {
                    return null;
                }
                total += score;
            }

            return total;
        }

        private static int? ScoreWord(string word, string text)
        {
            int score = 0;
            int previous = -2;
            int position = 0;

            foreach (char letter in word)
            {
                int found = IndexOf(text, letter, position);
                if (found < 0)
                {
                    return null;
                }

                score += c_Letter;
                if (found == previous + 1)
                {
                    score += c_Together;
                }
                if (found == 0)
                {
                    score += c_TextStart;
                }
                else if (!char.IsLetterOrDigit(text[found - 1]))
                {
                    score += c_WordStart;
                }

                previous = found;
                position = found + 1;
            }

            return score;
        }

        private static int IndexOf(string text, char letter, int start)
        {
            for (int i = start; i < text.Length; i++)
            {
                if (char.ToUpperInvariant(text[i]) == char.ToUpperInvariant(letter))
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
