namespace BaseEFAPI.MVCS.Models.Python;

public sealed class PythonOptions
{
    public const string SectionName = "Python";

    public string ExecutablePath { get; set; } = string.Empty;

    public string ScriptDirectory { get; set; } = string.Empty;

    public int TimeoutSeconds { get; set; } = 120;

    public int MaxConcurrentProcesses { get; set; } = 4;

    // Zero disables the output character limit. Positive values cap each stream.
    public int MaxOutputCharacters { get; set; } = 0;

}
