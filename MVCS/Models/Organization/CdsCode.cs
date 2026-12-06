namespace MVCS.Models.Organization;

internal static class CdsCode
{
    public static string Normalize(string value)
    {
        string code = value.Trim();
        return code.Length == 13 && code.All(char.IsAsciiDigit)
            ? "0" + code
            : code;
    }
}
