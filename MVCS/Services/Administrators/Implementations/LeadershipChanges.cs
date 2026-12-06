using BaseEFAPI.MVCS.Models.Organization;
using BaseEFAPI.MVCS.Models.Python;
using BaseEFAPI.MVCS.Repositories.Intel.Interfaces;
using BaseEFAPI.MVCS.Services.Administrators.Interfaces;
using BaseEFAPI.MVCS.Services.Python.Interfaces;
using MVCS.Models.Organization;
using System.Text.Json;

namespace BaseEFAPI.MVCS.Services.Administrators;

public sealed class LeadershipChanges : ILeadershipChanges
{
    // PRIVATE CLASS MEMBERS
    private readonly IPythonProcessService _pythonProcessService;
    private readonly INexusRepository _nexusRepository;
    private readonly ILogger<LeadershipChanges> _logger;

    /// <summary>
    /// PROTOTYPE
    /// </summary>
    /// <param name="pythonProcessService"></param>
    /// <param name="logger"></param>
    /// <exception cref="ArgumentNullException"></exception>
    public LeadershipChanges(IPythonProcessService pythonProcessService, INexusRepository nexusRepository, ILogger<LeadershipChanges> logger)
    {
        _pythonProcessService = pythonProcessService ??
            throw new ArgumentNullException(nameof(pythonProcessService));

        _nexusRepository = nexusRepository ??
            throw new ArgumentNullException(nameof(nexusRepository));

        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }


    #region PRIVATE_HELPERS
    /// <summary>
    /// MAP THE AGENCY ADMINISTRATOR DATA FROM PYTHON RETURN MODEL TO DATABASE TABLE MODEL
    /// </summary>
    /// <param name="record"></param>
    /// <returns></returns>
    private static AgencyAdministrator? MapToAgencyAdministratorSnapshot(
     ProcessedAdministrator record)
    {
        string? cdsCode = record.CDSCode;

        // Skip rows without a CDS code.
        if (string.IsNullOrWhiteSpace(cdsCode) == true) { return null; }

        // BREAKS FIRSTNAME LASTNAME INTO SEPARATE STRINGS
        string[] nameParts = (record.AdministratorName ?? string.Empty).Split(
            ' ',
            count: 2,
            options: StringSplitOptions.RemoveEmptyEntries |
                     StringSplitOptions.TrimEntries);

        return new AgencyAdministrator
        {
            Agency = new Agency
            {
                CDSCode = cdsCode,
                OrganizationType = record.OrganizationType,
                Name = record.Name,
                ActiveStatus = record.ActiveStatus,
                IsActive = record.IsActive,
                Website = record.Website,
                Address = record.Address
            },
            Person = new Person
            {
                FirstName = nameParts.Length > 0 ? nameParts[0] : null,
                LastName = nameParts.Length > 1 ? nameParts[1] : null,
                PhoneNumber = record.AdministratorPhone?.Trim(),
                PhoneExtension = string.IsNullOrWhiteSpace(record.AdministratorPhoneExtension)
                    ? null
                    : record.AdministratorPhoneExtension.Trim()
            }
        };
    }

    /// <summary>
    /// ADDS A RECORD TO A DATABASE IF IT IS UNIQUE
    /// </summary>
    /// <param name="administratorData"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private async Task<AgencyAdministratorResponse> AddUniqueRecordsToDatabase(
     List<ProcessedAdministrator> administratorData,
     CancellationToken cancellationToken = default)
    {
        // MAPS THE DATA TO DATABASE SNAPSHOT FORMAT
        List<AgencyAdministrator> snapshots = administratorData
            .Select(MapToAgencyAdministratorSnapshot)
            .OfType<AgencyAdministrator>() //KEEPS LIST WITH TYPE OF AgencyAdministrator ONLY. ELSE, SKIPS (E.G. NULLS)
            .ToList();

        // ADDS UNIQUE/CHANGED ROWS TO DATABASE TABLE
        AgencyAdministratorResponse response = await _nexusRepository.AddUniqueAgencyAdministratorsAsync(
            snapshots, cancellationToken);

        return response;
    }
    #endregion PRIVATE_HELPERS

    /// <summary>
    /// WITH SUPPORTED DELIMINATED DATA FILEPATH IT WILL PASS IT ALONG WITH FILE TYPE INTO THE PYTHON MODULO FOR PROCCESSING.
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    /// <exception cref="FileNotFoundException"></exception>
    /// <exception cref="InvalidOperationException"></exception>
    /// <exception cref="JsonException"></exception>
    public async Task<List<ProcessedAdministrator>> UpdateLeadershipInfo(string filePath)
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
            scriptName: "main.py",
            arguments: arguments);
            
        if (string.IsNullOrWhiteSpace(result.StandardOutput))
            throw new InvalidOperationException("Python returned no JSON data.");

        // GETS PROCESSED DELIMINATED DATA FROM PYTHON
        List<ProcessedAdministrator>? records = JsonSerializer.Deserialize<List<ProcessedAdministrator>>(result.StandardOutput)
            ?? throw new JsonException("Python returned null instead of a JSON array.");

        _logger.LogInformation("Python processed {RowCount} rows.", records.Count);

        foreach (ProcessedAdministrator record in records)
        {
            if (record.CDSCode is string code)
                record.CDSCode = CdsCode.Normalize(code);
        }

        await AddUniqueRecordsToDatabase(administratorData: records);


        return records;
    }

}
