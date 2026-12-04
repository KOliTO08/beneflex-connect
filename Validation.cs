using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace BeneflexConnect
{
    /// <summary>
    /// Small reusable checks. Each one returns null when the value is OK,
    /// or a human-readable error message when it is not.
    /// </summary>
    public static class Validation
    {
        public static string? Required(string value, string field) =>
            string.IsNullOrWhiteSpace(value) ? $"{field} is required." : null;

        public static string? Name(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value)) return $"{field} is required.";
            if (value.Trim().Length > 50) return $"{field} must be at most 50 characters.";
            if (!Regex.IsMatch(value.Trim(), @"^[\p{L}\- ]+$")) return $"{field} may contain only letters, spaces and '-'.";
            return null;
        }

        public static string? Username(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Username is required.";
            if (!Regex.IsMatch(value.Trim(), @"^[A-Za-z0-9_.]{3,20}$"))
                return "Username must be 3-20 characters: letters, digits, '_' or '.'.";
            return null;
        }

        public static string? Password(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Password is required.";
            // problem C: stronger passwords than before
            if (value.Length < 8) return "Password must be at least 8 characters.";
            if (!value.Any(char.IsLetter) || !value.Any(char.IsDigit)) return "Password must contain letters and digits.";
            return null;
        }

        /// <summary>Phone: digits only (optional leading +), max 10 characters.</summary>
        public static string? Phone(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Phone number is required.";
            string v = value.Trim();
            if (v.Length > 10) return "Phone number must not be longer than 10 characters.";
            if (!Regex.IsMatch(v, @"^\+?[0-9]{6,10}$")) return "Phone number must contain only digits (6-10).";
            return null;
        }

        public static string? Text(string value, string field, int max, bool required = true)
        {
            if (required && string.IsNullOrWhiteSpace(value)) return $"{field} is required.";
            if (value.Trim().Length > max) return $"{field} must be at most {max} characters.";
            return null;
        }

        public static string? Email(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "Email is required.";
            if (!Regex.IsMatch(value.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$")) return "Email address is not valid.";
            return null;
        }
    }
}
