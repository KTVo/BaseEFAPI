using BaseEFAPI.MVCS.Models.Organization;
using BaseEFAPI.MVCS.Repositories.Intel.Interfaces;
using BaseEFAPI.MVCS.Services.Context;
using Microsoft.EntityFrameworkCore;
using MVCS.Models.Organization;

public sealed class NexusRepository : INexusRepository
{
    private readonly NexusDbContext _dBcontext;    
    private readonly ILogger<NexusRepository> _logger;

    public const string AddAgencyAdministratorSuccess = "SUCCESSFULLY ADDED ADMINISTRATOR.";
    public const string AdministratorNotChanged = "ADMINISTRATOR HAS NOT CHANGED!";

    public NexusRepository(NexusDbContext context, ILogger<NexusRepository> logger)
    {
        _dBcontext = context;
        _logger = logger;

        if (ValidateServices() == false)
        {
            throw new InvalidOperationException("Required services are not properly initialized.");
        }
    }

    /// <summary>
    /// VALIDATES SERVICES
    /// </summary>
    /// <returns></returns>
    public bool ValidateServices()
    {
        if (_dBcontext == null) { throw new ArgumentNullException("NexusDbContext is not initialized."); }
        if (_logger == null) { throw new ArgumentNullException("Logger is not initialized."); }

        return true;
    }

    #region PRIVATE_HELPERS
    /// <summary>
    /// GETS THE LATEST RECORDS OF AN AGENCY IN DESCENDING ORDER BY TIME
    /// </summary>
    /// <param name="cdsCode"></param>
    /// <returns></returns>
    private IQueryable<AgencyAdministrator> Latest(string cdsCode) =>
        _dBcontext.AgencyAdministrator.AsNoTracking()
            .Where(x => x.Agency.CDSCode == cdsCode)
            .OrderByDescending(x => x.RecordedAtUtc)
            .ThenByDescending(x => x.Id);
    #endregion PRIVATE_HELPERS

    /// <summary>
    /// APPENDS A ROW WHEN THERE HAS BEEN A CHANGE FROM MOST RECENT RECORD
    /// </summary>
    /// <param name="agencyAdministrator"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    public async Task<AgencyAdministratorResponse> AddUniqueAgencyAdministratorsAsync(
        IList<AgencyAdministrator> agencyAdministrators,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(agencyAdministrators);

        if (agencyAdministrators.Count == 0)
            return new() { IsSuccess = true, RecordHasChanged = false };

        // Each import supplies one snapshot per CDS code. The last row wins.
        Dictionary<string, AgencyAdministrator> incomingByCdsCode =
            new(StringComparer.OrdinalIgnoreCase);

        foreach (AgencyAdministrator administrator in agencyAdministrators)
        {
            if (administrator?.Agency is null ||
                administrator.Person is null ||
                string.IsNullOrWhiteSpace(administrator.Agency.CDSCode))
            {
                return new()
                {
                    IsSuccess = false,
                    Message = "Invalid agency or person details."
                };
            }

            string cdsCode = CdsCode.Normalize(administrator.Agency.CDSCode);
            administrator.Agency.CDSCode = cdsCode;
            incomingByCdsCode[cdsCode] = administrator;
        }

        try
        {
            List<string> cdsCodes = incomingByCdsCode.Keys.ToList();

            // RETRIEVE LATEST RECORD FOR EACH CDS CODE
            List<AgencyAdministrator> latestRecords = await _dBcontext.AgencyAdministrator
                .AsNoTracking()
                .Where(x => cdsCodes.Contains(x.Agency.CDSCode!))
                .GroupBy(x => x.Agency.CDSCode)
                .Select(x => x
                    .OrderByDescending(y => y.RecordedAtUtc)
                    .ThenByDescending(y => y.Id)
                    .First())
                .ToListAsync(cancellationToken);

            // CREATE DICTIONARY FOR FAST LOOKUPS
            Dictionary<string, AgencyAdministrator> latestByCdsCode = latestRecords.ToDictionary(
                x => x.Agency.CDSCode!,
                StringComparer.OrdinalIgnoreCase);

            List<AgencyAdministrator> recordsToInsert = new List<AgencyAdministrator>();

            // COMPARE RECORDS IN MEMORY
            foreach ((string cdsCode, AgencyAdministrator administrator) in incomingByCdsCode)
            {
                cancellationToken.ThrowIfCancellationRequested();

                administrator.ChangedColumns = null;
                if (latestByCdsCode.TryGetValue(cdsCode, out AgencyAdministrator? latest))
                {
                    string changedColumns = GetChangedColumns(latest, administrator);
                    if (changedColumns.Length == 0)
                        continue;

                    administrator.ChangedColumns = changedColumns;
                }

                administrator.RecordedAtUtc = DateTime.UtcNow;

                recordsToInsert.Add(administrator);
            }

            if (recordsToInsert.Count == 0)
            {
                return new()
                {
                    IsSuccess = true,
                    RecordHasChanged = false,
                    Message = AdministratorNotChanged
                };
            }

            // ADD ALL CHANGED RECORDS
            _dBcontext.AgencyAdministrator.AddRange(recordsToInsert);

            // SAVE ALL CHANGES
            await _dBcontext.SaveChangesAsync(cancellationToken);

            return new()
            {
                IsSuccess = true,
                RecordHasChanged = true,
                Message = $"{recordsToInsert.Count} records added successfully."
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to save administrator observations.");

            return new()
            {
                IsSuccess = false,
                Message = "Unable to save administrator observations."
            };
        }
    }

    // One tracked administrator position per agency. Historic rows are not a roster.
    /// <summary>
    /// GET CURRENT RECORDS OF AGENCY
    /// </summary>
    /// <param name="cdsCode"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<AgencyAdministrator?> GetCurrentAgencyAsync(
        string cdsCode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cdsCode);
        return await Latest(CdsCode.Normalize(cdsCode)).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// GET HISTORICAL RECORDS OF AN AGENCY
    /// </summary>
    /// <param name="cdsCode"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<AgencyAdministrator>> GetAgencyHistoryAsync(
        string cdsCode, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cdsCode);
        return await Latest(CdsCode.Normalize(cdsCode)).ToListAsync(cancellationToken);
    }

    private static string GetChangedColumns(AgencyAdministrator previous, AgencyAdministrator current)
    {
        Agency previousAgency = previous.Agency;
        Agency currentAgency = current.Agency;
        Person previousPerson = previous.Person;
        Person currentPerson = current.Person;
        List<string> columns = new();

        void Compare(string column, string? before, string? after)
        {
            if (!string.Equals(before, after, StringComparison.OrdinalIgnoreCase))
                columns.Add(column);
        }

        Compare("CDSCode", previousAgency.CDSCode, currentAgency.CDSCode);
        Compare("OrganizationType", previousAgency.OrganizationType, currentAgency.OrganizationType);
        Compare("AgencyName", previousAgency.Name, currentAgency.Name);
        Compare("AgencyAddress", previousAgency.Address, currentAgency.Address);
        Compare("ActiveStatus", previousAgency.ActiveStatus, currentAgency.ActiveStatus);
        if (previousAgency.IsActive != currentAgency.IsActive)
            columns.Add("IsActive");

        Compare("Website", previousAgency.Website, currentAgency.Website);
        Compare("AgencyEmail", previousAgency.Email, currentAgency.Email);
        Compare("FirstName", previousPerson.FirstName, currentPerson.FirstName);
        Compare("MiddleName", previousPerson.MiddleName, currentPerson.MiddleName);
        Compare("LastName", previousPerson.LastName, currentPerson.LastName);
        Compare("Suffix", previousPerson.Suffix, currentPerson.Suffix);
        Compare("Title", previousPerson.Title, currentPerson.Title);
        Compare("PhoneNumber", previousPerson.PhoneNumber, currentPerson.PhoneNumber);
        Compare("PhoneExtension", previousPerson.PhoneExtension, currentPerson.PhoneExtension);
        Compare("PersonEmail", previousPerson.Email, currentPerson.Email);

        return string.Join(", ", columns);
    }
}
