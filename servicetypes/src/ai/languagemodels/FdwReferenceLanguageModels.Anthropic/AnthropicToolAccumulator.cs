using System.Text;

namespace FdwReferenceLanguageModels.Anthropic;

/// <summary>A tool call or a server tool use being read from a stream: its id and name, and the JSON of its input as the pieces arrive.</summary>
internal sealed class AnthropicToolAccumulator
{
    private readonly StringBuilder _json = new();

    public AnthropicToolAccumulator(string id, string name, bool runsInProvider)
    {
        Id = id;
        Name = name;
        RunsInProvider = runsInProvider;
    }

    public string Id { get; }

    public string Name { get; }

    public bool RunsInProvider { get; }

    public void Append(string piece) => _json.Append(piece);

    public string Json() => _json.Length == 0 ? "{}" : _json.ToString();
}
