using System.Collections;
using System.Reflection;

namespace Void.Core.Middlewares.Logging;

internal static class LogSanitizer
{
    private const string Circular = "[CIRCULAR]";
    internal const string Redacted = "[REDACTED]";
    private const string Unreadable = "[UNREADABLE]";

    public static object? Sanitize(object? value)
    {
        return Sanitize(value, new HashSet<object>(ReferenceEqualityComparer.Instance));
    }

    private static object? Sanitize(object? value, HashSet<object> visited)
    {
        if (value is null)
            return null;

        if (value is string text)
            return text;

        if (value is Type or Delegate)
            return value.ToString();

        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is decimal or Guid or DateTime or DateTimeOffset or TimeSpan)
            return value;

        if (!type.IsValueType && !visited.Add(value))
            return Circular;

        try
        {
            if (value is IDictionary dictionary)
            {
                var result = new Dictionary<string, object?>();
                foreach (DictionaryEntry entry in dictionary)
                {
                    var name = entry.Key?.ToString() ?? string.Empty;
                    result[name] = IsSensitiveName(name)
                        ? Redacted
                        : Sanitize(entry.Value, visited);
                }

                return result;
            }

            if (value is IEnumerable enumerable)
            {
                return enumerable.Cast<object?>()
                    .Select(item => Sanitize(item, visited))
                    .ToArray();
            }

            var properties = new Dictionary<string, object?>();
            foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                         .Where(property => property.CanRead && property.GetIndexParameters().Length == 0))
            {
                if (IsSensitiveName(property.Name))
                {
                    properties[property.Name] = Redacted;
                    continue;
                }

                try
                {
                    properties[property.Name] = Sanitize(property.GetValue(value), visited);
                }
                catch
                {
                    properties[property.Name] = Unreadable;
                }
            }

            return properties;
        }
        finally
        {
            if (!type.IsValueType)
                visited.Remove(value);
        }
    }

    internal static bool IsSensitiveName(string name)
    {
        var normalized = string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();

        return normalized.Contains("password", StringComparison.Ordinal)
               || normalized.Contains("secret", StringComparison.Ordinal)
               || normalized.Contains("token", StringComparison.Ordinal)
               || normalized.Contains("recoverycode", StringComparison.Ordinal)
               || normalized.Contains("twofactorcode", StringComparison.Ordinal)
               || normalized.Contains("manualentrykey", StringComparison.Ordinal)
               || normalized.Contains("otpauthuri", StringComparison.Ordinal)
               || normalized.Contains("apikey", StringComparison.Ordinal)
               || normalized.Contains("privatekey", StringComparison.Ordinal)
               || normalized.Contains("codeverifier", StringComparison.Ordinal)
               || normalized.Contains("exchangecode", StringComparison.Ordinal)
               || normalized.Contains("registrationcode", StringComparison.Ordinal)
               || normalized.Contains("authorizationcode", StringComparison.Ordinal)
               || normalized.Contains("authorizationheader", StringComparison.Ordinal)
               || normalized is "jwt" or "code" or "state";
    }
}
