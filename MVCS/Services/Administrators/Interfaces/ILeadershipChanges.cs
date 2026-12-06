using BaseEFAPI.MVCS.Models.Organization;

namespace BaseEFAPI.MVCS.Services.Administrators.Interfaces;

public interface ILeadershipChanges
{
    Task<List<ProcessedAdministrator>> UpdateLeadershipInfo(string filePath);
}
