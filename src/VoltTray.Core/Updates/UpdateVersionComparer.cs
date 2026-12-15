using System.Globalization;

namespace VoltTray.Core.Updates;

/// <summary>
/// AOT-safe semantic version parser and comparer supporting optional 'v' prefixes and pre-release labels.
/// </summary>
public static class UpdateVersionComparer
{
    public static int Compare(string? left, string? right)
    {
        ParsedVersion a = Parse(left);
        ParsedVersion b = Parse(right);

        int major = a.Major.CompareTo(b.Major);
        if (major != 0)
        {
            return major;
        }

        int minor = a.Minor.CompareTo(b.Minor);
        if (minor != 0)
        {
            return minor;
        }

        int patch = a.Patch.CompareTo(b.Patch);
        if (patch != 0)
        {
            return patch;
        }

        bool aPre = !string.IsNullOrEmpty(a.PreRelease);
        bool bPre = !string.IsNullOrEmpty(b.PreRelease);

        if (!aPre && !bPre)
        {
            return 0;
        }

        if (!aPre)
        {
            return 1;
        }

        if (!bPre)
        {
            return -1;
        }

        return ComparePreRelease(a.PreRelease!, b.PreRelease!);
    }

    public static bool IsNewer(string? candidate, string? current) =>
        Compare(candidate, current) > 0;

    private static int ComparePreRelease(string left, string right)
    {
        string[] leftParts = left.Split('.');
        string[] rightParts = right.Split('.');
        int max = Math.Max(leftParts.Length, rightParts.Length);

        for (int i = 0; i < max; i++)
        {
            if (i >= leftParts.Length)
            {
                return -1;
            }

            if (i >= rightParts.Length)
            {
                return 1;
            }

            bool leftIsNum = int.TryParse(leftParts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int leftNum);
            bool rightIsNum = int.TryParse(rightParts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int rightNum);

            if (leftIsNum && rightIsNum)
            {
                int cmp = leftNum.CompareTo(rightNum);
                if (cmp != 0)
                {
                    return cmp;
                }
            }
            else if (leftIsNum != rightIsNum)
            {
                return leftIsNum ? -1 : 1;
            }
            else
            {
                int cmp = string.CompareOrdinal(leftParts[i], rightParts[i]);
                if (cmp != 0)
                {
                    return cmp;
                }
            }
        }

        return 0;
    }

    private static ParsedVersion Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return default;
        }

        string trimmed = raw.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        int plusIdx = trimmed.IndexOf('+');
        if (plusIdx >= 0)
        {
            trimmed = trimmed[..plusIdx];
        }

        string? preRelease = null;
        int dashIdx = trimmed.IndexOf('-');
        if (dashIdx >= 0)
        {
            preRelease = trimmed[(dashIdx + 1)..];
            trimmed = trimmed[..dashIdx];
        }

        string[] coreParts = trimmed.Split('.');
        int major = coreParts.Length > 0 && int.TryParse(coreParts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int m) ? m : 0;
        int minor = coreParts.Length > 1 && int.TryParse(coreParts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
        int patch = coreParts.Length > 2 && int.TryParse(coreParts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int p) ? p : 0;

        return new ParsedVersion(major, minor, patch, preRelease);
    }

    private readonly record struct ParsedVersion(int Major, int Minor, int Patch, string? PreRelease);
}
