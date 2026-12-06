using BaseEFAPI.MVCS.Models.Python;
using BaseEFAPI.MVCS.Repositories.Intel.Interfaces;
using BaseEFAPI.MVCS.Services.Administrators;
using BaseEFAPI.MVCS.Services.Administrators.Interfaces;
using BaseEFAPI.MVCS.Services.Context;
using BaseEFAPI.MVCS.Services.Python.Implementations;
using BaseEFAPI.MVCS.Services.Python.Interfaces;
using Microsoft.EntityFrameworkCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddLogging(builder => builder.AddConsole());

builder.Services.AddDbContext<NexusDbContext>(options =>
{
    string? connection = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connection))
        throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection before using database services.");

    string provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
    switch (provider.ToLowerInvariant())
    {
        case "sqlserver": options.UseSqlServer(connection); break;
        case "postgresql": options.UseNpgsql(connection); break;
        default: throw new InvalidOperationException("Database:Provider must be SqlServer or PostgreSql.");
    }
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
        policy.WithOrigins("http://localhost")
              .AllowAnyHeader()
              .AllowAnyMethod());
});


// LEARN MORE ABOUT CONFIGURING SWAGGER
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ADD CONTROLLERS TO THE CONTAINER
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = null;
});

builder.Services.AddProblemDetails();

if (builder.Environment.IsDevelopment())
{
    builder.Services.PostConfigure<PythonOptions>(options =>
    {
        string scriptDirectory = Path.Combine(builder.Environment.ContentRootPath, "Python");
        string executable = OperatingSystem.IsWindows()
            ? Path.Combine("Scripts", "python.exe")
            : Path.Combine("bin", "python");

        if (string.IsNullOrWhiteSpace(options.ExecutablePath))
            options.ExecutablePath = Path.Combine(scriptDirectory, ".venv", executable);

        if (string.IsNullOrWhiteSpace(options.ScriptDirectory))
            options.ScriptDirectory = scriptDirectory;
    });
}

builder.Services
    .AddOptions<PythonOptions>()
    .BindConfiguration(PythonOptions.SectionName)
    .Validate(
        options => File.Exists(options.ExecutablePath),
        "Python executable does not exist.")
    .Validate(
        options => Path.IsPathFullyQualified(
            options.ExecutablePath),
        "Python executable path must be absolute.")
    .Validate(
        options => Directory.Exists(options.ScriptDirectory),
        "Python script directory does not exist.")
    .Validate(
        options => Path.IsPathFullyQualified(
            options.ScriptDirectory),
        "Python script directory must be absolute.")
    .Validate(
        options => options.TimeoutSeconds > 0,
        "Timeout must be positive.")
    .Validate(
        options => options.MaxConcurrentProcesses > 0,
        "Concurrency must be positive.")
    .Validate(
        options => options.MaxOutputCharacters >= 0,
        "Output limit must be zero (unlimited) or positive.")
    .ValidateOnStart();

builder.Services
    .AddSingleton<IPythonProcessService,PythonProcessService>()
    .AddScoped<ILeadershipChanges, LeadershipChanges>()
    .AddScoped<INexusRepository, NexusRepository>();

// Register CORS policies.
if (builder.Environment.IsDevelopment())
{
    Console.WriteLine("Development environment detected. Enabling CORS for all origins.");

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowAll",
                       bldr => bldr.AllowAnyMethod()
                                   .AllowAnyHeader()
                                   .AllowAnyOrigin());
    });

}
else
{
    builder.Services.AddCors(options =>
   {
       options.AddPolicy("AllowAppServices",
                                 bldr => bldr
                                 .AllowAnyMethod()
                                 .AllowAnyHeader()
                                 .WithOrigins());
   });
}

WebApplication app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    // ENABLE MIDDLEWARE TO SERVE GENERATED SWAGGER AS JSON ENDPOINT
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "v1");
        // options.RoutePrefix = string.Empty;
    });

    app.Lifetime.ApplicationStarted.Register(() =>
    {
        string? address = app.Urls.FirstOrDefault(url =>
            url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            ?? app.Urls.FirstOrDefault();

        if (address is null)
            return;

        string swaggerUrl = $"{address.TrimEnd('/')}/swagger";
        try
        {
            using System.Diagnostics.Process? browser = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(swaggerUrl)
                {
                    UseShellExecute = true
                });
        }
        catch (Exception exception)
        {
            app.Logger.LogWarning(exception,
                "Could not open Swagger UI automatically. Open {SwaggerUrl} in your browser.",
                swaggerUrl);
        }
    });
}

app.UseCors(app.Environment.IsDevelopment()
    ? "AllowAll"
    : "AllowAppServices");

app.MapControllers();

app.Run();
