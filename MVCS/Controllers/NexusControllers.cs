using System.Text.Json;
using BaseEFAPI.MVCS.Services.Administrators.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace BaseEFAPI.MVCS.Controllers;


[ApiController]
[AllowAnonymous]
[Route("api/v1/nexus")]
public sealed class NexusControllers(ILeadershipChanges leadershipChanges) : ControllerBase
{
    private readonly ILeadershipChanges _leadershipChanges = leadershipChanges ?? throw new ArgumentNullException(nameof(leadershipChanges));


    [HttpPost]
    [Route("process/administrator/raw/file")]
    public async Task<IActionResult> ReadAdministratorDataFile(IFormFile file)
    {

        string? filePath = await StoreSmallFiles(file);

        if (string.IsNullOrWhiteSpace(filePath) == true) { return BadRequest(); }

        try
        {
            List<Dictionary<string, JsonElement>> records = await _leadershipChanges.UpdateLeadershipInfo(filePath);
            return Ok(records);
        }
        finally
        {
            System.IO.File.Delete(filePath);
        }
    }

    [HttpPost]
    [Route("process/administrator/raw/file/path")]
    public async Task<IActionResult> ReadAdministratorDataPath(string filePath)
    {
        
        if (string.IsNullOrWhiteSpace(filePath) == true) { return BadRequest(); }

        List<Dictionary<string, JsonElement>> records = await _leadershipChanges.UpdateLeadershipInfo(filePath);
        return Ok(records);
    }


    private async Task<string?> StoreSmallFiles(IFormFile file)
    {
        long fileSize = file.Length;

        if (fileSize <= 0) { return null; }

        // Keep the uploaded extension while generating a unique temporary filename.
        string extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        string filePath = Path.Combine(
            Path.GetTempPath(),
            $"{Guid.NewGuid():N}{extension}");

        using (FileStream stream = new(filePath, FileMode.CreateNew, FileAccess.Write))
        {

            // SAVES THE FILE TO LOCAL FILE SYSTEM
            await file.CopyToAsync(stream);
        }

        return filePath;
    }

    private async Task<string?> StoreLargeFiles(CancellationToken cancellationToken)
    {
        // Get the IFormFeature and read the form
        IFormFeature formFeature = Request.HttpContext.Features.GetRequiredFeature<IFormFeature>();
        await formFeature.ReadFormAsync(cancellationToken);

        // Access the uploaded file (example: first file)
        IFormFile? file = Request.Form.Files.FirstOrDefault();

        if (file == null) { return null; }

        // EXTRACTS FILE NAME TO PREVENT OVERWRITING API FILES (ATTACK)
        string fileName = Path.GetFileName(file.Name);

        return fileName;
    }
    
     
}
