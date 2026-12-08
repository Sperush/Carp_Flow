using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace Sperush.Utility
{
    internal class ClassUtility
    {
        internal static string GetStringDebugData(object target)
        {
            if (target == null)
            {
                return "null";
            }

            StringBuilder stringBuilder = new StringBuilder();
            HashSet<int> visitedObjects = new HashSet<int>();

            AppendObjectFields(stringBuilder, target, 0, visitedObjects);

            return stringBuilder.ToString().TrimEnd('\r', '\n');
        }

        private static void AppendObjectFields(StringBuilder builder, object target, int depth, HashSet<int> visited)
        {
            if (target == null)
            {
                return;
            }

            Type objectType = target.GetType();

            // Nếu là kiểu đơn giản, in thẳng và dừng
            if (IsSimpleType(objectType))
            {
                builder.Append(new string('\t', depth));
                builder.Append(objectType.Name);
                builder.Append(": ");
                builder.Append(FormatValue(target));
                builder.Append('\n');
                return;
            }

            int id = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(target);
            if (visited.Contains(id))
            {
                builder.Append(new string('\t', depth));
                builder.Append(objectType.Name);
                builder.Append(": <circular-reference>\n");
                return;
            }

            visited.Add(id);

            BindingFlags bindingFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            FieldInfo[] fieldInfos = objectType.GetFields(bindingFlags);

            for (int i = 0; i < fieldInfos.Length; i++)
            {
                FieldInfo fieldInfo = fieldInfos[i];
                object value;
                try
                {
                    value = fieldInfo.GetValue(target);
                }
                catch
                {
                    value = "<unreadable>";
                }

                // In dòng field hiện tại
                builder.Append(new string('\t', depth));
                builder.Append(fieldInfo.Name);
                builder.Append(": ");

                if (value == null)
                {
                    builder.Append("null\n");
                    continue;
                }

                Type valueType = value.GetType();

                if (IsSimpleType(valueType))
                {
                    builder.Append(FormatValue(value));
                    builder.Append('\n');
                }
                else if (value is IDictionary dictionary)
                {
                    builder.Append("{\n");
                    foreach (DictionaryEntry entry in dictionary)
                    {
                        builder.Append(new string('\t', depth + 1));
                        builder.Append("key: ");
                        builder.Append(FormatValue(entry.Key));
                        builder.Append('\n');

                        builder.Append(new string('\t', depth + 1));
                        builder.Append("value: ");
                        if (entry.Value == null || IsSimpleType(entry.Value.GetType()))
                        {
                            builder.Append(FormatValue(entry.Value));
                            builder.Append('\n');
                        }
                        else
                        {
                            builder.Append('\n');
                            AppendObjectFields(builder, entry.Value, depth + 2, visited);
                        }
                    }

                    builder.Append(new string('\t', depth));
                    builder.Append("}\n");
                }
                else if (value is IEnumerable enumerable && !(value is string))
                {
                    builder.Append("[\n");
                    int idx = 0;
                    foreach (object item in enumerable)
                    {
                        builder.Append(new string('\t', depth + 1));
                        builder.Append("[");
                        builder.Append(idx);
                        builder.Append("]: ");
                        if (item == null || IsSimpleType(item.GetType()))
                        {
                            builder.Append(FormatValue(item));
                            builder.Append('\n');
                        }
                        else
                        {
                            builder.Append('\n');
                            AppendObjectFields(builder, item, depth + 2, visited);
                        }

                        idx++;
                    }

                    builder.Append(new string('\t', depth));
                    builder.Append("]\n");
                }
                else
                {
                    // Object phức tạp: in type và xuống dòng, sau đó duyệt field con
                    builder.Append(valueType.Name);
                    builder.Append('\n');
                    AppendObjectFields(builder, value, depth + 1, visited);
                }
            }
        }

        private static bool IsSimpleType(Type type)
        {
            if (type.IsPrimitive || type.IsEnum)
            {
                return true;
            }

            if (type == typeof(string) || type == typeof(decimal) || type == typeof(DateTime) || type == typeof(TimeSpan) || type == typeof(Guid))
            {
                return true;
            }

            // Tránh khai triển sâu các kiểu UnityEngine thông dụng
            string ns = type.Namespace ?? string.Empty;
            if (ns.StartsWith("UnityEngine"))
            {
                return true;
            }

            // Struct không primitive: coi là phức tạp để có thể khai triển nếu cần
            return false;
        }

        private static string FormatValue(object value)
        {
            if (value == null)
            {
                return "null";
            }

            if (value is string s)
            {
                return $"\"{s}\"";
            }

            if (value is IDictionary dictionary)
            {
                StringBuilder builder = new StringBuilder();
                builder.Append("{");
                bool first = true;
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (!first)
                    {
                        builder.Append(", ");
                    }

                    first = false;
                    builder.Append(FormatValue(entry.Key));
                    builder.Append(": ");
                    builder.Append(FormatValue(entry.Value));
                }

                builder.Append("}");
                return builder.ToString();
            }

            if (value is IEnumerable enumerable && !(value is string))
            {
                StringBuilder builder = new StringBuilder();
                builder.Append("[");
                bool first = true;
                foreach (object item in enumerable)
                {
                    if (!first)
                    {
                        builder.Append(", ");
                    }

                    first = false;
                    builder.Append(FormatValue(item));
                }

                builder.Append("]");
                return builder.ToString();
            }

            return value.ToString();
        }
    }
}