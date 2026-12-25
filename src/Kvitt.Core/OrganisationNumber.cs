namespace Kvitt.Core;

public static class OrganisationNumber
{
    /// <summary>Behåller bara siffrorna, så att 559999-0001 och 5599990001 räknas som samma företag.</summary>
    public static string Normalize(string? value) =>
        string.Concat((value ?? "").Where(char.IsAsciiDigit));

    public static bool AreSame(string? a, string? b) =>
        Normalize(a) is { Length: > 0 } number && number == Normalize(b);
}
