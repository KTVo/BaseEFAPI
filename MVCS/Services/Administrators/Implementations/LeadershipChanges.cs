using BaseEFAPI.MVCS.Models.Python;
using BaseEFAPI.MVCS.Services.Administrators.Interfaces;
using BaseEFAPI.MVCS.Services.Python;
using System.Text.Json;

namespace BaseEFAPI.MVCS.Services.Administrators;

public sealed class LeadershipChanges : ILeadershipChanges
{
    private readonly IPythonProcessService _pythonProcessService;
    private readonly ILogger<LeadershipChanges> _logger;

    public LeadershipChanges(IPythonProcessService pythonProcessService, ILogger<LeadershipChanges> logger)
    {
        _pythonProcessService = pythonProcessService ??
            throw new ArgumentNullException(nameof(pythonProcessService));

        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<List<Dictionary<string, JsonElement>>> UpdateLeadershipInfo(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string fullPath = Path.GetFullPath(filePath);
        string format = Path.GetExtension(fullPath).TrimStart('.').ToLowerInvariant();

        if (format is not ("csv" or "xlsx" or "xls"))
            throw new ArgumentException("Only CSV, XLSX, and XLS files are supported.", nameof(filePath));

        if (File.Exists(fullPath) == false)
            throw new FileNotFoundException("The input file does not exist.", fullPath);

        string[] arguments = [fullPath, "--format", format];

        PythonResult result = await _pythonProcessService.ExecuteAsync(
            scriptName: "process_administrator_file.py",
            arguments: arguments);
            
        if (string.IsNullOrWhiteSpace(result.StandardOutput))
            throw new InvalidOperationException("Python returned no JSON data.");

        List<Dictionary<string, JsonElement>>? records = JsonSerializer.Deserialize<List<Dictionary<string, JsonElement>>>(result.StandardOutput)
            ?? throw new JsonException("Python returned null instead of a JSON array.");

        _logger.LogInformation("Python processed {RowCount} rows.", records.Count);

        return records;
    }

}
