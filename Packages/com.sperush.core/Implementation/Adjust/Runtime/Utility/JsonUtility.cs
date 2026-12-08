namespace Sperush.Adjust
{
    static class JsonUtility
    {
        public static string PrettyFormatJson(System.Collections.Generic.Dictionary<string, object> dict)
        {
            if (dict == null || dict.Count == 0) return "{}";
            var sb = new System.Text.StringBuilder();
            AppendPrettyJson(sb, dict, 0);
            return sb.ToString();
        }

        static void AppendPrettyJson(System.Text.StringBuilder sb, object value, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is string s)
            {
                sb.Append('"');
                sb.Append(EscapeString(s));
                sb.Append('"');
                return;
            }

            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }

            if (value is System.Collections.Generic.Dictionary<string, object> d)
            {
                sb.Append("{\n");
                int i = 0;
                foreach (var kv in d)
                {
                    AppendIndent(sb, indent + 2);
                    sb.Append('"').Append(EscapeString(kv.Key)).Append('"').Append(": ");
                    AppendPrettyJson(sb, kv.Value, indent + 2);
                    if (i < d.Count - 1) sb.Append(',');
                    sb.Append('\n');
                    i++;
                }
                AppendIndent(sb, indent);
                sb.Append('}');
                return;
            }

            if (value is System.Collections.Generic.List<object> list)
            {
                sb.Append("[\n");
                for (int i = 0; i < list.Count; i++)
                {
                    AppendIndent(sb, indent + 2);
                    AppendPrettyJson(sb, list[i], indent + 2);
                    if (i < list.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                AppendIndent(sb, indent);
                sb.Append(']');
                return;
            }

            // Fallback: number or other types
            sb.Append(value.ToString());
        }

        static void AppendIndent(System.Text.StringBuilder sb, int count)
        {
            for (int i = 0; i < count; i++) sb.Append(' ');
        }

        static string EscapeString(string input)
        {
            if (string.IsNullOrEmpty(input)) return input ?? string.Empty;
            return input
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "\\r")
                .Replace("\t", "\\t");
        }
    }
}