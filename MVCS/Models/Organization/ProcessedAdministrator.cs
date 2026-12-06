namespace BaseEFAPI.MVCS.Models.Organization;


public sealed class ProcessedAdministrator
{
    public string? CDSCode { get; set; }
    public string? OrganizationType { get; set; }
    public string? Name { get; set; }
    public string? ActiveStatus { get; set; }
    public bool IsActive { get; set; }
    public string? AdministratorName { get; set; }
    public string? IsPublic { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? PhoneExtension { get; set; }
    public string? AdministratorPhone { get; set; }
    public string? AdministratorPhoneExtension { get; set; }
}
