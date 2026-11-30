namespace BaseEFAPI.Exceptions;

public sealed class PythonExecutionException : Exception
{
    public int? ExitCode { get; }

    public PythonExecutionException(string message, int? exitCode = null,
        Exception? innerException = null): base(message, innerException)
    {
        ExitCode = exitCode;
    }
}
