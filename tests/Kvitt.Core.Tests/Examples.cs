namespace Kvitt.Core.Tests;

/// <summary>Exempelfakturorna i mappen exempel, och beställningen de hör till.</summary>
internal static class Examples
{
    public static readonly PurchaseOrder Order = new("B-1001", "559999-0001", "SEK",
    [
        new("D-100", "Innerdörr vit 9x21", 10, 2000m),
        new("G-20", "Gångjärn", 30, 49.90m),
        new("F-1", "Frakt", 1, 500m),
    ]);

    public static Stream Open(string name) =>
        File.OpenRead(Path.Combine(AppContext.BaseDirectory, "exempel", $"{name}.xml"));

    public static string Text(string name)
    {
        using var reader = new StreamReader(Open(name));
        return reader.ReadToEnd();
    }

    public static Invoice Read(string name)
    {
        using var file = Open(name);
        return InvoiceReader.Read(file);
    }
}
