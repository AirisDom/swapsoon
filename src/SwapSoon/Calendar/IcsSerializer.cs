using System.Globalization;
using System.Text;

namespace SwapSoon.Calendar;

public record IcsEvent(string Uid, DateOnly Date, string Summary, string Description);

/// <summary>
/// Minimal RFC 5545 (iCalendar) writer for all-day events.
/// </summary>
public static class IcsSerializer
{
    private const string LineBreak = "\r\n";
    private const int MaxLineOctets = 75;
    private const string DateFormat = "yyyyMMdd";
    private const string UtcDateTimeFormat = "yyyyMMdd'T'HHmmss'Z'";

    public static string Serialize(IEnumerable<IcsEvent> events, DateTimeOffset stamp)
    {
        ArgumentNullException.ThrowIfNull(events);

        var culture = CultureInfo.InvariantCulture;
        var dtStamp = stamp.UtcDateTime.ToString(UtcDateTimeFormat, culture);
        var sb = new StringBuilder();

        AppendLine(sb, "BEGIN:VCALENDAR");
        AppendLine(sb, "VERSION:2.0");
        AppendLine(sb, "PRODID:-//SwapSoon//EN");
        AppendLine(sb, "CALSCALE:GREGORIAN");

        foreach (var e in events)
        {
            AppendLine(sb, "BEGIN:VEVENT");
            AppendLine(sb, "UID:" + EscapeText(e.Uid));
            AppendLine(sb, "DTSTAMP:" + dtStamp);
            AppendLine(sb, "DTSTART;VALUE=DATE:" + e.Date.ToString(DateFormat, culture));
            AppendLine(sb, "DTEND;VALUE=DATE:" + e.Date.AddDays(1).ToString(DateFormat, culture));
            AppendLine(sb, "SUMMARY:" + EscapeText(e.Summary));
            AppendLine(sb, "DESCRIPTION:" + EscapeText(e.Description));
            AppendLine(sb, "END:VEVENT");
        }

        AppendLine(sb, "END:VCALENDAR");

        return sb.ToString();
    }

    /// <summary>
    /// Escapes a TEXT value per RFC 5545 section 3.3.11.
    /// </summary>
    public static string EscapeText(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(value.Length);

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            switch (c)
            {
                case '\\':
                    sb.Append(@"\\");
                    break;
                case ';':
                    sb.Append(@"\;");
                    break;
                case ',':
                    sb.Append(@"\,");
                    break;
                case '\r':
                    // Treat CRLF and lone CR as a single newline.
                    if (i + 1 < value.Length && value[i + 1] == '\n')
                    {
                        i++;
                    }
                    sb.Append(@"\n");
                    break;
                case '\n':
                    sb.Append(@"\n");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Appends a content line terminated by CRLF, folding it so that no physical
    /// line exceeds 75 octets of UTF-8 (RFC 5545 section 3.1). Continuation lines
    /// start with a single space, and multi-byte characters are never split.
    /// </summary>
    private static void AppendLine(StringBuilder sb, string line)
    {
        Span<char> buffer = stackalloc char[2];
        var octets = 0;

        foreach (var rune in line.EnumerateRunes())
        {
            var length = rune.Utf8SequenceLength;
            if (octets + length > MaxLineOctets)
            {
                sb.Append(LineBreak).Append(' ');
                octets = 1;
            }

            var written = rune.EncodeToUtf16(buffer);
            sb.Append(buffer[..written]);
            octets += length;
        }

        sb.Append(LineBreak);
    }
}
