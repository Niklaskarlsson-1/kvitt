namespace Kvitt.Core;

public enum Severity
{
    /// <summary>Den som godkänner får avgöra.</summary>
    Warning,

    /// <summary>Fakturan får inte godkännas.</summary>
    Error,
}

/// <summary>Något som kontrollerna har hittat.</summary>
/// <param name="Code">Regelns kod. Koder som börjar med BR eller PEPPOL kommer från Peppols regelverk.</param>
public record Finding(string Code, Severity Severity, string Message);
