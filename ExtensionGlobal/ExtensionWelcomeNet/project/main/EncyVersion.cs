namespace ExtensionWelcomeNet;

/// <summary>
/// Order of the versions of ENCY in the form of ICamApiApplication.Version, such as 3.4.1-dev.47
/// </summary>
internal static class EncyVersion
{
    /// <summary>
    /// Negative when a is older than b, positive when it is newer, 0 when they are the same; null when one of them
    /// is not a full version: a build without the manifest of the installation gives only the major version
    /// </summary>
    public static int? Compare(string a, string b)
    {
        if (Parse(a) is not { } versionA || Parse(b) is not { } versionB)
            return null;

        var byCore = versionA.Core.CompareTo(versionB.Core);
        if (byCore != 0)
            return byCore;

        // a release is newer than its pre-releases
        if (versionA.PreRelease.Length == 0 || versionB.PreRelease.Length == 0)
            return versionB.PreRelease.Length.CompareTo(versionA.PreRelease.Length);

        for (var i = 0; i < Math.Min(versionA.PreRelease.Length, versionB.PreRelease.Length); i++)
        {
            var byPart = ComparePart(versionA.PreRelease[i], versionB.PreRelease[i]);
            if (byPart != 0)
                return byPart;
        }
        return versionA.PreRelease.Length.CompareTo(versionB.PreRelease.Length);
    }

    private static (Version Core, string[] PreRelease)? Parse(string text)
    {
        // build metadata takes no part in the order
        var plus = text.IndexOf('+');
        if (plus >= 0)
            text = text[..plus];

        var dash = text.IndexOf('-');
        var core = dash < 0 ? text : text[..dash];
        if (!Version.TryParse(core, out var version) || version.Build < 0)
            return null;
        return (version, dash < 0 ? [] : text[(dash + 1)..].Split('.'));
    }

    private static int ComparePart(string a, string b)
    {
        var aIsNumber = int.TryParse(a, out var numberA);
        var bIsNumber = int.TryParse(b, out var numberB);
        if (aIsNumber && bIsNumber)
            return numberA.CompareTo(numberB);
        if (aIsNumber != bIsNumber)
            return aIsNumber ? -1 : 1;
        return string.CompareOrdinal(a, b);
    }
}
