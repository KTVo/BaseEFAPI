using BaseEFAPI.MVCS.Models.Python;

namespace BaseEFAPI.MVCS.Services.Python.Interfaces;

public interface IPythonProcessService
{
    Task<PythonResult> ExecuteAsync(
        string scriptName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default);
}
