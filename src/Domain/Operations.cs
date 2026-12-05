namespace WinToolkit.Domain;

public sealed record Label(string Pl, string En)
{
    public string In(bool polish) => polish ? Pl : En;
}

public enum Impact { Read, Change }
public sealed record Operation(string Id, Label Title, Label Description, string Executable,
    IReadOnlyList<string> Arguments, Impact Impact = Impact.Read, bool Admin = false)
{
    public string Preview => string.Join(" ", Arguments.Prepend(Executable));
}

public sealed record RunResult(string Id, DateTimeOffset Started, TimeSpan Duration, int ExitCode,
    string Output, string Error);
