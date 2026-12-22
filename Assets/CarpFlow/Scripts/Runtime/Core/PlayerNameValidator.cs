using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CarpFlow.Core
{
    public enum PlayerNameValidationError
    {
        None = 0,
        Empty = 1,
        TooShort = 2,
        TooLong = 3,
        InvalidCharacters = 4,
        UnsafePattern = 5,
    }

    /// <summary>
    /// Validates and normalizes player display names across all Unicode scripts (EN, VI, JP, KR, ZH, etc.)
    /// while strictly blocking SQL injection, script injection, TMP rich-text tags, and control characters.
    /// </summary>
    public static class PlayerNameValidator
    {
        public const int MinNameLength = 2;

        private static readonly Regex UnsafeSqlPatternRegex = new Regex(
            @"(?:" +
                @"\bUNION\s+(?:ALL\s+)?SELECT\b|" +
                @"\bSELECT\s+.+\s+FROM\b|" +
                @"\bINSERT\s+INTO\b|" +
                @"\bDELETE\s+FROM\b|" +
                @"\bUPDATE\s+\S+\s+SET\b|" +
                @"\b(?:DROP|TRUNCATE|ALTER|CREATE)\s+(?:TABLE|DATABASE|SCHEMA|INDEX|VIEW|USER|ALL)\b|" +
                @"\b(?:EXEC|EXECUTE|XP_CMDSHELL|SP_EXECUTESQL|INTO\s+OUTFILE|LOAD_FILE|INFORMATION_SCHEMA)\b|" +
                @"\b(?:OR|AND)\s+(?:[0-9]+\s*=\s*[0-9]+|TRUE|FALSE)\b|" +
                @"\b(?:WAITFOR\s+DELAY|BENCHMARK|SLEEP)\b|" +
                @"^(?:SELECT|INSERT|UPDATE|DELETE|DROP|UNION|TRUNCATE|ALTER|EXEC|EXECUTE|DECLARE)$" +
            @")",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// Normalizes to Unicode NFC (so decomposed Vietnamese/Korean combining marks render cleanly),
        /// strips control/format characters and unpaired surrogates, trims, and collapses repeated whitespace.
        /// </summary>
        public static string NormalizeUnicode(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;

            string nfc;
            try
            {
                nfc = raw.Normalize(NormalizationForm.FormC);
            }
            catch (ArgumentException)
            {
                nfc = raw;
            }

            var sb = new StringBuilder(nfc.Length);
            bool lastWasSpace = true;

            for (int i = 0; i < nfc.Length; i++)
            {
                char c = nfc[i];

                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < nfc.Length && char.IsLowSurrogate(nfc[i + 1]))
                    {
                        sb.Append(c);
                        sb.Append(nfc[++i]);
                        lastWasSpace = false;
                    }
                    continue;
                }
                if (char.IsLowSurrogate(c)) continue;

                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (char.IsControl(c) || cat == UnicodeCategory.Format || cat == UnicodeCategory.Control)
                    continue;

                if (char.IsWhiteSpace(c))
                {
                    if (!lastWasSpace)
                    {
                        sb.Append(' ');
                        lastWasSpace = true;
                    }
                    continue;
                }

                sb.Append(c);
                lastWasSpace = false;
            }

            if (sb.Length > 0 && sb[sb.Length - 1] == ' ')
                sb.Length--;

            return sb.ToString();
        }

        /// <summary>
        /// Allowlist check for safe display name characters: Unicode letters, non-spacing combining marks,
        /// ASCII digits, space, underscore, hyphen, and period. Blocks SQL/XSS/NoSQL/TMP metacharacters.
        /// </summary>
        public static bool IsAllowedChar(char c)
        {
            if (c >= '0' && c <= '9') return true;
            if (c == ' ' || c == '_' || c == '-' || c == '.') return true;
            if (char.IsControl(c)) return false;

            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat == UnicodeCategory.NonSpacingMark) return true;
            if (char.IsLetter(c)) return true;

            return false;
        }

        public static bool ContainsUnsafeSqlPattern(string normalized)
        {
            if (string.IsNullOrEmpty(normalized)) return false;

            if (normalized.Contains("--", StringComparison.Ordinal) ||
                normalized.Contains("..", StringComparison.Ordinal) ||
                normalized.Contains("/*", StringComparison.Ordinal) ||
                normalized.Contains("*/", StringComparison.Ordinal) ||
                normalized.Contains(";", StringComparison.Ordinal))
            {
                return true;
            }

            return UnsafeSqlPatternRegex.IsMatch(normalized);
        }

        public static bool TryValidate(
            string raw,
            int maxLength,
            out string cleanName,
            out PlayerNameValidationError error)
        {
            cleanName = string.Empty;
            string normalized = NormalizeUnicode(raw);

            if (string.IsNullOrEmpty(normalized))
            {
                error = PlayerNameValidationError.Empty;
                return false;
            }

            // Validate characters BEFORE length truncation so hidden illegal chars cannot slip through.
            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                if (char.IsHighSurrogate(c) && i + 1 < normalized.Length && char.IsLowSurrogate(normalized[i + 1]))
                {
                    if (!char.IsLetter(normalized, i))
                    {
                        error = PlayerNameValidationError.InvalidCharacters;
                        return false;
                    }
                    i++;
                    continue;
                }

                if (!IsAllowedChar(c))
                {
                    error = PlayerNameValidationError.InvalidCharacters;
                    return false;
                }
            }

            if (ContainsUnsafeSqlPattern(normalized))
            {
                error = PlayerNameValidationError.UnsafePattern;
                return false;
            }

            if (normalized.Length < MinNameLength)
            {
                error = PlayerNameValidationError.TooShort;
                return false;
            }

            int clampedMax = maxLength > MinNameLength ? maxLength : 16;
            if (normalized.Length > clampedMax)
            {
                error = PlayerNameValidationError.TooLong;
                return false;
            }

            cleanName = normalized;
            error = PlayerNameValidationError.None;
            return true;
        }

        /// <summary>
        /// Returns a strictly safe display name or <paramref name="fallback"/> if validation fails.
        /// Used for reads, PlayerPrefs recovery, and defensive Firestore writes.
        /// </summary>
        public static string SanitizeOrFallback(string raw, string fallback, int maxLength)
        {
            string safeFallback = string.IsNullOrWhiteSpace(fallback) ? "Player" : fallback.Trim();
            int clampedMax = maxLength > MinNameLength ? maxLength : 16;

            if (TryValidate(raw, clampedMax, out string valid, out _))
                return valid;

            string normalized = NormalizeUnicode(raw);
            if (string.IsNullOrEmpty(normalized)) return safeFallback;

            if (ContainsUnsafeSqlPattern(normalized))
                return safeFallback;

            var sb = new StringBuilder(Math.Min(normalized.Length, clampedMax));
            for (int i = 0; i < normalized.Length && sb.Length < clampedMax; i++)
            {
                char c = normalized[i];
                if (char.IsHighSurrogate(c) && i + 1 < normalized.Length && char.IsLowSurrogate(normalized[i + 1]))
                {
                    if (char.IsLetter(normalized, i) && sb.Length + 2 <= clampedMax)
                    {
                        sb.Append(c);
                        sb.Append(normalized[i + 1]);
                    }
                    i++;
                    continue;
                }

                if (IsAllowedChar(c))
                    sb.Append(c);
            }

            string stripped = NormalizeUnicode(sb.ToString());
            if (stripped.Length < MinNameLength || ContainsUnsafeSqlPattern(stripped))
                return safeFallback;

            return stripped;
        }
    }
}
