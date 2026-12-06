using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Options;
using BaseEFAPI.MVCS.Models.Python;
using BaseEFAPI.Exceptions;
using BaseEFAPI.MVCS.Services.Python.Interfaces;

namespace BaseEFAPI.MVCS.Services.Python.Implementations;

public sealed class PythonProcessService : IPythonProcessService, IDisposable
{
    private readonly PythonOptions _options;
    private readonly ILogger<PythonProcessService> _logger;
    private readonly SemaphoreSlim _semaphore;

    private static readonly HashSet<string> AllowedScripts =
        new(StringComparer.Ordinal)
        {
            "main.py",
            "administrator_processor.py",
            "print_person_info.py",
            "process_administrator_file.py"
        };

    public PythonProcessService(
        IOptions<PythonOptions> options,
        ILogger<PythonProcessService> logger)
    {
        _options = options.Value;
        _logger = logger;

        _semaphore = new SemaphoreSlim(
            _options.MaxConcurrentProcesses,
            _options.MaxConcurrentProcesses);
    }

    /// <summary>
    /// PUBLIC ENTRY POINT TO PASS SCRIPT NAME AND ARGUEMENTS THEN RUN THE PYTHON SCRIPT WITH RunProcessAsync()  
    /// </summary>
    /// <param name="scriptName"></param>
    /// <param name="arguments"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<PythonResult> ExecuteAsync(
        string scriptName,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default)
    {
        // Only approved scripts can be executed.
        if (AllowedScripts.Contains(scriptName) == false)
        {
            throw new ArgumentException(
                "Python script is not approved.",
                nameof(scriptName));
        }

        string scriptPath = Path.Combine(
            _options.ScriptDirectory,
            scriptName);

        if (File.Exists(scriptPath) == false)
        {
            throw new FileNotFoundException(
                "Python script was not found.",
                scriptPath);
        }

        // Wait until execution capacity is available.
        await _semaphore.WaitAsync(cancellationToken);

        try
        {
            return await RunProcessAsync(
                scriptPath,
                arguments,
                cancellationToken);
        }
        finally
        {
            // Always release the execution slot.
            _semaphore.Release();
        }
    }

    /// <summary>
    /// RUNS THE PYTHON SCRIPT
    /// </summary>
    /// <param name="scriptPath"></param>
    /// <param name="arguments"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="PythonExecutionException"></exception>
    /// <exception cref="TimeoutException"></exception> <summary>
    /// 
    /// </summary>
    /// <param name="scriptPath"></param>
    /// <param name="arguments"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private async Task<PythonResult> RunProcessAsync(
        string scriptPath,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutCts =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(_options.TimeoutSeconds));

        using CancellationTokenSource linkedCts =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCts.Token);

        CancellationToken token = linkedCts.Token;

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = _options.ExecutablePath,

            WorkingDirectory = _options.ScriptDirectory,

            UseShellExecute = false,

            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,

            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,

            CreateNoWindow = true
        };

        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        // Run Python in unbuffered mode.
        startInfo.ArgumentList.Add("-u");

        // Execute the approved script.
        startInfo.ArgumentList.Add(scriptPath);

        // Pass each argument separately.
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new Process
        {
            StartInfo = startInfo
        };

        Stopwatch stopwatch = Stopwatch.StartNew();

        bool started = false;

        try
        {
            token.ThrowIfCancellationRequested();

            started = process.Start();

            if (!started)
            {
                throw new PythonExecutionException(
                    "Unable to start Python.");
            }

            process.StandardInput.Close();

            _logger.LogInformation(
                "Python process {ProcessId} started for {Script}",
                process.Id,
                Path.GetFileName(scriptPath));

            // Read both output streams concurrently.
            Task<string> outputTask = ReadOutputAsync(
                process.StandardOutput,
                "stdout",
                token);

            Task<string> errorTask = ReadOutputAsync(
                process.StandardError,
                "stderr",
                token);

            Task exitTask = process.WaitForExitAsync(token);

            // Wait for execution and stream reading.
            await Task.WhenAll(
                outputTask,
                errorTask,
                exitTask);

            stopwatch.Stop();

            PythonResult result = new()
            {
                ExitCode = process.ExitCode,
                StandardOutput = await outputTask,
                StandardError = await errorTask,
                Duration = stopwatch.Elapsed
            };


            if (result.ExitCode != 0)
            {
                throw new PythonExecutionException(
                    "Python execution failed.",
                    result.ExitCode);
            }

            _logger.LogInformation(
                "Python completed in {DurationMs} milliseconds",
                result.Duration?.TotalMilliseconds);

            return result;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Python execution was cancelled.");

            throw;
        }
        catch (OperationCanceledException)
            when (timeoutCts.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Python exceeded its execution timeout.");

            throw new TimeoutException(
                "Python execution timed out.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Python execution failed.");

            throw;
        }
        finally
        {
            if (started)
            {
                await StopProcessAsync(process);
            }
        }
    }

    /// <summary>
    /// COLLECTS THE TEXT PYTHON WRITES FROM NORMAL OUTPUT AND ERROR OUTPUT AND RETURNS IT AS ONE STRING
    /// </summary>
    /// <param name="reader"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    private async Task<string> ReadOutputAsync(
        StreamReader reader,
        string streamName,
        CancellationToken cancellationToken)
    {
        StringBuilder result = new StringBuilder();

        char[] buffer = new char[4096];

        long totalCharactersRead = 0;

        int charactersRead;

        while ((charactersRead = await reader.ReadAsync(
            buffer.AsMemory(),
            cancellationToken)) > 0)
        {
            totalCharactersRead += charactersRead;

            int charactersToAppend = _options.MaxOutputCharacters == 0
                ? charactersRead
                : Math.Min(_options.MaxOutputCharacters - result.Length, charactersRead);

            if (charactersToAppend > 0)
            {
                result.Append(buffer, 0, charactersToAppend);
            }

            // Continue draining the stream even after
            // reaching the limit to prevent deadlocks.
        }

        if (_options.MaxOutputCharacters > 0 &&
            totalCharactersRead > _options.MaxOutputCharacters)
        {
            throw new PythonExecutionException(
                $"Python {streamName} returned {totalCharactersRead:N0} characters, exceeding " +
                $"the configured limit of {_options.MaxOutputCharacters:N0}. " +
                "Increase Python:MaxOutputCharacters or process a smaller file.");
        }

        return result.ToString();
    }

    /// <summary>
    /// KILLS THE PROVIDED PROCESS
    /// </summary>
    /// <param name="process"></param>
    /// <returns></returns>
    private async Task StopProcessAsync(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);

                using CancellationTokenSource cleanupCts =
                    new CancellationTokenSource(
                        TimeSpan.FromSeconds(5));

                await process.WaitForExitAsync(
                    cleanupCts.Token);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Unable to clean up Python process.");
        }
    }

    /// <summary>
    /// FREES UP RESOURCES OF NO LONGER NEEDED SERVICES
    /// </summary>
    public void Dispose()
    {
        _semaphore.Dispose();
    }
}
