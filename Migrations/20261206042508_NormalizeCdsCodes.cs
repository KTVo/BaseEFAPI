using BaseEFAPI.MVCS.Services.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BaseEFAPI.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261206042508_NormalizeCdsCodes")]
public sealed class NormalizeCdsCodes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE [AgencyAdministrator]
            SET [CDSCode] = CONCAT('0', TRIM([CDSCode]))
            WHERE LEN(TRIM([CDSCode])) = 13
              AND TRIM([CDSCode]) COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The original spelling cannot be recovered after both versions share a code.
    }
}
