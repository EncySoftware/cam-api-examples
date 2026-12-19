namespace ExtensionWelcomeNet;

/// <summary>
/// Header and body of the notification that greets the user, with the markup of the notifications
/// </summary>
internal record Greeting(string Header, string Body)
{
    /// <summary>
    /// Greeting for this start of ENCY; null when ENCY of the same version ran in the profile at the previous start,
    /// or the profile does not know the previous version
    /// </summary>
    /// <param name="isFirstRun">ICamApiApplication.IsFirstRun</param>
    /// <param name="previousVersion">ICamApiApplication.PreviousVersion, empty when the profile does not know it</param>
    /// <param name="version">ICamApiApplication.Version</param>
    public static Greeting? For(bool isFirstRun, string previousVersion, string version)
    {
        if (isFirstRun)
            return new Greeting("<b>Welcome to ENCY</b>",
                $"ENCY {version} starts in your profile for the first time.");
        if (previousVersion.Length == 0 || previousVersion == version)
            return null;

        // several versions of ENCY may run in one profile in turn: another version is not always a newer one
        return EncyVersion.Compare(version, previousVersion) switch
        {
            > 0 => new Greeting("<b>ENCY is updated</b>",
                $"ENCY {version} starts in your profile after ENCY {previousVersion}."),
            < 0 => new Greeting("<b>An older ENCY</b>",
                $"ENCY {version} starts in your profile after the newer ENCY {previousVersion}."),
            _ => new Greeting("<b>Another ENCY</b>",
                $"ENCY {version} starts in your profile after ENCY {previousVersion}.")
        };
    }
}
