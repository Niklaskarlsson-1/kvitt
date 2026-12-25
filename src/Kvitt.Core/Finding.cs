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
/// <param name="Line">Raden på fakturan som det gäller, räknat från 0. Tomt om det gäller hela fakturan.</param>
public record Finding(string Code, Severity Severity, string Message, int? Line = null);
