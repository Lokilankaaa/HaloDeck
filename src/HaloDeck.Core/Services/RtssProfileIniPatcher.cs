using System.Globalization;
using System.Text;

namespace HaloDeck.Core.Services;

/// <summary>
/// Pure helper for reading and updating RivaTuner Statistics Server (RTSS) Profiles\Global INI content
/// so framerate limiting works reliably even when HaloDeck runs non-elevated against Program Files ACLs.
/// </summary>
public static class RtssProfileIniPatcher
{
    public static bool TryReadGlobalFramerateLimit(string? content, out int limitFps)
    {
        limitFps = 0;
        if (string.IsNullOrEmpty(content))
        {
            return false;
        }

        string section = string.Empty;
        int? limit = null;
        int denominator = 1;

        foreach (string rawLine in content.Replace("\r\n", "\n").Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#'))
            {
                continue;
            }
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                continue;
            }
            if (!section.Equals("Framerate", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim();
            string val = line[(eq + 1)..].Trim();

            if (key.Equals("Limit", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedLimit))
            {
                limit = parsedLimit;
            }
            else if (key.Equals("LimitDenominator", StringComparison.OrdinalIgnoreCase) &&
                     int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedDenom) &&
                     parsedDenom > 0)
            {
                denominator = parsedDenom;
            }
        }

        if (!limit.HasValue)
        {
            return false;
        }

        if (limit.Value <= 0)
        {
            limitFps = 0;
            return true;
        }

        double effective = limit.Value / (double)denominator;
        limitFps = effective < 1.0 ? 0 : Math.Clamp((int)Math.Round(effective), 15, 500);
        return true;
    }

    public static string ApplyGlobalFramerateLimit(string? existingContent, int limitFps)
    {
        int clamped = limitFps <= 0 ? 0 : Math.Clamp(limitFps, 15, 500);
        string limitStr = clamped.ToString(CultureInfo.InvariantCulture);

        var lines = string.IsNullOrEmpty(existingContent)
            ? new List<string>()
            : existingContent.Replace("\r\n", "\n").Split('\n').ToList();

        // Trim trailing single empty line to avoid accumulating blank lines on repeated writes
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        SetOrInsertKey(lines, "Framerate", "Limit", limitStr);
        SetOrInsertKey(lines, "Framerate", "LimitDenominator", "1");
        SetOrInsertKey(lines, "Framerate", "LimitTime", "0");
        SetOrInsertKey(lines, "Framerate", "LimitTimeDenominator", "1");

        if (clamped > 0 && IsHookingExplicitlyDisabled(lines))
        {
            SetOrInsertKey(lines, "Hooking", "EnableHooking", "1");
        }

        var sb = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            sb.Append(lines[i]).Append("\r\n");
        }
        return sb.ToString();
    }

    private static bool IsHookingExplicitlyDisabled(List<string> lines)
    {
        string section = string.Empty;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                continue;
            }
            if (!section.Equals("Hooking", StringComparison.OrdinalIgnoreCase)) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            if (line[..eq].Trim().Equals("EnableHooking", StringComparison.OrdinalIgnoreCase))
            {
                return line[(eq + 1)..].Trim() == "0";
            }
        }
        return false;
    }

    private static void SetOrInsertKey(List<string> lines, string targetSection, string key, string value)
    {
        int sectionStart = -1;
        int sectionEnd = lines.Count;
        string currentSection = string.Empty;

        for (int i = 0; i < lines.Count; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                if (sectionStart >= 0)
                {
                    sectionEnd = i;
                    break;
                }
                currentSection = trimmed[1..^1].Trim();
                if (currentSection.Equals(targetSection, StringComparison.OrdinalIgnoreCase))
                {
                    sectionStart = i;
                }
                continue;
            }

            if (sectionStart >= 0 && !trimmed.StartsWith(';') && !trimmed.StartsWith('#'))
            {
                int eq = trimmed.IndexOf('=');
                if (eq > 0 && trimmed[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = $"{key}={value}";
                    return;
                }
            }
        }

        if (sectionStart >= 0)
        {
            int insertAt = sectionEnd;
            while (insertAt > sectionStart + 1 && string.IsNullOrWhiteSpace(lines[insertAt - 1]))
            {
                insertAt--;
            }
            lines.Insert(insertAt, $"{key}={value}");
        }
        else
        {
            lines.Add($"[{targetSection}]");
            lines.Add($"{key}={value}");
        }
    }
}
