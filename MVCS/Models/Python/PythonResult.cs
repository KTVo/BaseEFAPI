namespace BaseEFAPI.MVCS.Models.Python;
public sealed class PythonResult
{
    public int? ExitCode { get; set; }
    public string? StandardOutput { get; set; }
    public string? StandardError { get; set; }
    public TimeSpan? Duration { get; set; }
}
