using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The type the wizard's connection kind collection is built on.</summary>
[ExcludeFromCodeCoverage]
public abstract class ScaffoldConnectionKindBase : TypeOptionBase<ScaffoldConnectionKindBase>, IScaffoldConnectionKind
{
    /// <summary>Initializes the kind with its name, its place and what the wizard tells about it.</summary>
    /// <param name="name">The connection type's name.</param>
    /// <param name="order">Its place in the list.</param>
    /// <param name="description">What the wizard tells about it.</param>
    protected ScaffoldConnectionKindBase(string name, int order, string description)
        : base(name)
    {
        Order = order;
        About = description;
    }

    /// <inheritdoc/>
    public int Order { get; }

    /// <inheritdoc/>
    public string About { get; }

    /// <inheritdoc/>
    public abstract IReadOnlyList<(string Value, string Description)> AuthenticationOptions { get; }

    /// <inheritdoc/>
    public abstract bool RequiresSecret(string authenticationType);
}
