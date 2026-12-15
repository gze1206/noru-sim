using System;
using System.Collections;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Noru.Sim
{
    /// <summary>입력 값을 문화권과 무관한 문자열로 적는다.</summary>
    internal static class ValueText
    {
        public static string Format(object? value)
        {
            var builder = new StringBuilder();
            Append(builder, value, 0);
            return builder.ToString();
        }

        private static void Append(StringBuilder builder, object? value, int depth)
        {
            if (depth > 16)
            {
                builder.Append("...");
                return;
            }

            switch (value)
            {
                case null:
                    builder.Append("null");
                    return;
                case string text:
                    builder.Append('"').Append(text.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
                    return;
                case bool flag:
                    builder.Append(flag ? "true" : "false");
                    return;
                case byte[] bytes:
                    builder.Append("0x");
                    foreach (var b in bytes) builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                    return;
                case ITuple tuple:
                    builder.Append('(');
                    for (var i = 0; i < tuple.Length; i++)
                    {
                        if (i > 0) builder.Append(", ");
                        Append(builder, tuple[i], depth + 1);
                    }

                    builder.Append(')');
                    return;
                case IFormattable formattable:
                    builder.Append(formattable.ToString(null, CultureInfo.InvariantCulture));
                    return;
                case IEnumerable sequence:
                    builder.Append('[');
                    var first = true;
                    foreach (var item in sequence)
                    {
                        if (!first) builder.Append(", ");
                        first = false;
                        Append(builder, item, depth + 1);
                    }

                    builder.Append(']');
                    return;
                default:
                    builder.Append(value.ToString());
                    return;
            }
        }
    }
}
