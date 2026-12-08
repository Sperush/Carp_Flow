using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Sperush
{
    internal static class StringExtension
    {
        /// <summary>
        /// Chuyển đổi chuỗi từ PascalCase sang snake_case
        /// Ví dụ: "MaxBidfloorDefault" -> "max_bidfloor_default"
        /// </summary>
        /// <param name="input">Chuỗi đầu vào theo định dạng PascalCase</param>
        /// <returns>Chuỗi đã chuyển đổi sang snake_case</returns>
        internal static string PascalCaseToSnakeCase(this string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            // Sử dụng regex để tìm các vị trí cần chèn dấu gạch dưới
            // Tìm vị trí trước các chữ cái viết hoa (trừ ký tự đầu tiên)
            string result = Regex.Replace(input, "(?<!^)([A-Z])", "_$1");

            // Chuyển toàn bộ thành chữ thường
            return result.ToLower();
        }

        /// <summary>
        /// Phương thức thay thế sử dụng StringBuilder để tối ưu hiệu suất
        /// </summary>
        /// <param name="input">Chuỗi đầu vào theo định dạng PascalCase</param>
        /// <returns>Chuỗi đã chuyển đổi sang snake_case</returns>
        public static string PascalCaseToSnakeCaseOptimized(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            var result = new StringBuilder();

            for (int i = 0; i < input.Length; i++)
            {
                char currentChar = input[i];

                // Nếu là chữ cái viết hoa và không phải ký tự đầu tiên
                if (char.IsUpper(currentChar) && i > 0)
                {
                    result.Append('_');
                }

                result.Append(char.ToLower(currentChar));
            }

            return result.ToString();
        }

        /// <summary>
        /// Chuyển đổi tất cả các giá trị trong enum thành snake_case
        /// </summary>
        /// <param name="enumValue">Giá trị enum cần chuyển đổi</param>
        /// <returns>Chuỗi snake_case</returns>
        internal static string EnumToSnakeCase(this Enum enumValue)
        {
            return enumValue.ToString().PascalCaseToSnakeCase();
        }

        /// <summary>
        /// Converts a CamelCase or PascalCase string to "Camel Case" (adds spaces before uppercase letters except the first).
        /// Example: "camelCaseString" -> "Camel Case String"
        /// </summary>
        /// <param name="input">The input string in CamelCase or PascalCase.</param>
        /// <returns>The string with spaces before uppercase letters.</returns>
        public static string CamelCaseToWords(this string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            var result = new StringBuilder();
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (i > 0 && char.IsUpper(c))
                {
                    result.Append(' ');
                }
                result.Append(c);
            }
            // Optionally capitalize the first letter
            if (result.Length > 0)
                result[0] = char.ToUpper(result[0]);
            return result.ToString();
        }
    }
}