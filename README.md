# Base EF API

A minimal ASP.NET Core API scaffold targeting .NET 10, with Entity Framework Core organization models.

## Run locally

```sh
dotnet run --project BaseEFAPI.csproj
```

In the Development environment, Swagger is available at `/swagger`.

## Python file processing

From the repository root, create a Python virtual environment and install the file readers. If `.venv` already exists, skip the first command.

### Windows (PowerShell)

```powershell
py -m venv .\Python\.venv
.\Python\.venv\Scripts\python.exe -m pip install -r .\Python\requirements.txt
```

### macOS and Linux

```sh
python3 -m venv Python/.venv
Python/.venv/bin/python -m pip install -r Python/requirements.txt
```

In Development, the API defaults to the virtual environment and script directory under `Python`. Set `Python:ExecutablePath` and `Python:ScriptDirectory` to absolute paths to override these defaults or configure another environment.

POST an uploaded `file` to `/api/v1/nexus/process/administrator/raw/file`, or supply a server-local `filePath` to `/api/v1/nexus/process/administrator/raw/file/path`. CSV, XLSX, and XLS are supported; Excel imports read the first worksheet. Pandas reads cells as strings and preserves blank cells as empty strings.

`UpdateLeadershipInfo` passes the file path and format to Python, captures a JSON array from stdout, and deserializes it into `List<Dictionary<string, JsonElement>>`. Each dictionary is a row keyed by column name. The endpoints return these rows as JSON; they do not save them to the database or write a JSON file. Uploaded source files are temporarily saved and deleted after processing; files supplied through the path endpoint are retained. Output remains subject to `Python:MaxOutputCharacters` (default 1,000,000 characters).

## Organization data

`AgencyAdministrator` is the single persisted organization model. Each row captures agency and administrator details together as a historical snapshot. `NexusDbContext` maps it to the `AgencyAdministrator` table, and `NexusRepository` contains the snapshot persistence logic. `AgencyAdministratorResponse` describes the save outcome and is not a database entity.

`Program.cs` registers `NexusDbContext` and scoped `NexusRepository`. Set `Database:Provider` to `SqlServer` (default) or `PostgreSql`, and configure `ConnectionStrings:DefaultConnection` through local configuration or environment variables. The connection is required when database services are resolved. `appsettings.Example.json` shows the configuration shape; do not commit credentials.

### Set up SQL Server and apply EF Core migrations

Set `ConnectionStrings:DefaultConnection` in your local `appsettings.json` to the following value. This example uses Windows Authentication and trusts the local SQL Server certificate.

```text
Server=KEVIN_DESKTOP;Database=AdministratorSnapshot;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;
```

From the directory containing `BaseEFAPI.csproj`, install the EF Core CLI if you do not already have it. The CLI version matches the project's EF Core packages, which include `Microsoft.EntityFrameworkCore.Design`.

```powershell
dotnet tool install --global dotnet-ef --version 10.0.10
```

If `InitialSqlServer` is already present in `Migrations/`, use the existing migration. To generate it for the first time, select `SqlServer` and run the following command.

```powershell
dotnet ef migrations add InitialSqlServer --context NexusDbContext
```

Review the generated migration. If `AdministratorSnapshot` is empty or has yet to be created, apply the migration with the following command.

```powershell
dotnet ef database update --context NexusDbContext
```

If the database already contains the application tables, compare its schema with the generated migration before applying anything. Transfer any existing PostgreSQL rows separately. The API leaves migration execution to the operator. [EF Core migrations overview](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/)

### Commit or remove migrations

Commit the generated migration `.cs` and `.Designer.cs` files and `Migrations/NexusDbContextModelSnapshot.cs` alongside the model changes they describe. Keep local `appsettings.json` and credentials out of Git.

To discard the latest unapplied migration, run the following command. EF Core removes the migration files and updates the model snapshot.

```powershell
dotnet ef migrations remove --context NexusDbContext
```

If the latest migration was already applied to your local database, roll back to the preceding migration before removing it. For the first migration, use `0` as the target. This can drop tables created by the migration and delete their data.

```powershell
dotnet ef database update 0 --context NexusDbContext
dotnet ef migrations remove --context NexusDbContext
```

If a migration has already been applied to a shared database, keep it in Git and use a new migration to make any corrections. [Managing EF Core migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/managing)

## Build

```sh
dotnet build BaseEFAPI.slnx
```

## Using organization models

Inject `NexusRepository` into an import service or controller:

```csharp
AgencyAdministratorResponse outcome = await repository.AddAgencyAdministratorAsync(observation, cancellationToken);
AgencyAdministrator? current = await repository.GetCurrentAgencyAsync(cdsCode, cancellationToken);
List<AgencyAdministrator> history = await repository.GetAgencyHistoryAsync(cdsCode, cancellationToken);
```

`observation` is an `AgencyAdministrator` with a CDS code. Administrator first and last names are optional. The repository stamps `RecordedAtUtc` and appends when any agency or administrator detail differs from the latest observation. Identical details return `RecordHasChanged = false`. Comparisons are exact, including capitalization; the incoming CDS code is trimmed. Recording time and snapshot ID are excluded from the comparison.

`GetCurrentAgencyAsync` returns the latest untracked `AgencyAdministrator` snapshot for a CDS code, or null when no record exists. `GetAgencyHistoryAsync` returns untracked snapshots newest first, with ID as a deterministic timestamp tie-breaker. IDs identify observations, not independently managed agencies or people.

This supports one tracked administrator position per agency. Multiple simultaneous administrators require a position/source identifier. Concurrent imports for the same agency should be serialized by the caller; the check-and-insert operation does not prevent concurrent duplicate observations.

`RecordedAtUtc` maps to the existing `TimeStampUTC` database column. No database migration or automatic table creation is performed. The current-agency view represents the latest ingested observation, not independently verified employment dates. No HTTP endpoints are added by these repository methods.

## Nested snapshot details

`AgencyAdministrator` contains `Agency` and `Person` complex properties. Both objects are required, while their individual fields retain their nullable database types. They have no independent IDs or tables. Explicit EF column mappings preserve the existing flat `AgencyAdministrator` table, including `AgencyName`, `AgencyAddress`, `AgencyEmail`, `PersonEmail`, and `TimeStampUTC`.

```csharp
AgencyAdministrator observation = new AgencyAdministrator
{
    Agency = new Agency { CDSCode = "01234560000000", Name = "Example District" },
    Person = new Person { FirstName = "Jane", LastName = "Doe", Email = "jane@example.org" }
};
```

CSV importers must map flat columns into these nested properties (for example, `AgencyName` to `Agency.Name` and `PersonEmail` to `Person.Email`). No CSV importer is currently implemented. JSON serialization now produces nested `Agency` and `Person` objects. The repository still compares all captured details and returns complete snapshots for current and history queries. This restructuring does not automatically migrate or modify a database.
