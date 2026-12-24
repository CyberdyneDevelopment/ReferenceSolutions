using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>Reviews the answers and, when confirmed, generates.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Review")]
public sealed class ReviewScaffoldMenuItem : ScaffoldMenuItemBase
{
    /// <summary>Initializes a new instance of the <see cref="ReviewScaffoldMenuItem"/> class.</summary>
    public ReviewScaffoldMenuItem()
        : base("Review", 6, MainMenu.ReviewItem, isStep: false)
    {
    }

    /// <inheritdoc/>
    public override Task<int?> Choose(ScaffoldMenuSession session) => MainMenu.ReviewAndMaybeGenerate(session.Answers, session.TemplateReady);
}
