namespace WinToolkit.Domain;

public sealed record AppUpdate(Version Version, long AssetId, string FileName, long Size, string Sha256, string Notes)
{
    public string ReleaseUrl => $"https://github.com/tentypcic/WinToolkit/releases/tag/v{Version.ToString(3)}";
    public bool IsNewerThan(Version current) => Version > Normalize(current);
    public static Version Normalize(Version version) => new(version.Major,version.Minor,Math.Max(0,version.Build),Math.Max(0,version.Revision));
}

public sealed record PortableUpdatePlan(int ParentPid, long ParentStartedUtcTicks, string Destination, string Candidate,
    string Backup, string ExpectedSha256, string Version);
