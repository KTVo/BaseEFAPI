using System.Text.Json;

namespace BaseEFAPI.MVCS.Services.Administrators.Interfaces;

public interface ILeadershipChanges
{
    Task<List<Dictionary<string, JsonElement>>> UpdateLeadershipInfo(string filePath);
}
