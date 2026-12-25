using System.Globalization;

namespace HMS.Services;

/// <summary>
/// Canonical date formatting and parsing across SQLite storage and UI.
/// Timestamps use "yyyy-MM-dd HH:mm:ss"; date-only values (such as DOB)
/// use "yyyy-MM-dd".
/// </summary>
public static class DateHelper
{
    public const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";
    public const string DateOnlyFormat = "yyyy-MM-dd";

    private static readonly string[] AcceptedFormats =
    [
        TimestampFormat,
        DateOnlyFormat,
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
        "yyyy-MM-dd HH:mm",
        "MM/dd/yyyy HH:mm:ss",
        "MM/dd/yyyy",
        "dd/MM/yyyy HH:mm:ss",
        "dd/MM/yyyy"
    ];

    public static string ToTimestampString(DateTime value)
    {
        return value.ToString(TimestampFormat, CultureInfo.InvariantCulture);
    }

    public static string ToDateOnlyString(DateTime value)
    {
        return value.Date.ToString(DateOnlyFormat, CultureInfo.InvariantCulture);
    }

    public static string UtcNowString()
    {
        return DateTime.UtcNow.ToString(TimestampFormat, CultureInfo.InvariantCulture);
    }

    public static string LocalNowString()
    {
        return DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
    }

    public static DateTime Parse(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new FormatException("Date string cannot be empty.");
        }

        string trimmed = raw.Trim();

        if (DateTime.TryParseExact(
            trimmed,
            AcceptedFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind | DateTimeStyles.AllowWhiteSpaces,
            out DateTime exact))
        {
            return exact;
        }

        if (DateTime.TryParse(
            trimmed,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AllowWhiteSpaces,
            out DateTime parsed))
        {
            return parsed;
        }

        throw new FormatException($"Unrecognized date format: '{raw}'.");
    }

    public static DateTime? ParseNullable(string? raw)
    {
        return string.IsNullOrWhiteSpace(raw) ? null : Parse(raw);
    }
}
