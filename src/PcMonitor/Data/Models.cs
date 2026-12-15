namespace PcMonitor.Data;

/// <summary>Iso tunnusluku kortin yläosassa (esim. CPU-lämpötila).</summary>
public sealed record Hero(string Label, string Value, float? Fraction, Color Color);

public enum RowKind { Header, Item, Note }

/// <summary>Yksi rivi kortin listassa.</summary>
public sealed record Row(
    RowKind Kind,
    string Label,
    string Value = "",
    string Extra = "",
    float? Bar = null,
    Color? ValueColor = null,
    string? Key = null,
    Color? BarColor = null)
{
    public static Row Header(string text) => new(RowKind.Header, text);
    public static Row Note(string text) => new(RowKind.Note, text);
}

/// <summary>Yhden kortin sisältö. Key pitää kortin samana päivitysten välillä.</summary>
public sealed class CardModel
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public string Subtitle { get; init; } = "";
    public List<Hero> Heroes { get; } = new();
    public List<Row> Rows { get; } = new();

    /// <summary>Poistaa otsikot, joiden alle ei jäänyt yhtään riviä.</summary>
    public CardModel Compact()
    {
        for (int i = Rows.Count - 1; i >= 0; i--)
        {
            bool isHeader = Rows[i].Kind == RowKind.Header;
            bool nextIsHeaderOrEnd = i == Rows.Count - 1 || Rows[i + 1].Kind == RowKind.Header;
            if (isHeader && nextIsHeaderOrEnd) Rows.RemoveAt(i);
        }
        return this;
    }
}
