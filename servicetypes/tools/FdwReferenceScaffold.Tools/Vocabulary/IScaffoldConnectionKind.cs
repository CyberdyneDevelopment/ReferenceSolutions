using System.Collections.Generic;
using Fdw.Collections;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>A connection type the wizard offers for Platform Configuration and the other connections, with the authentication it offers for it.</summary>
public interface IScaffoldConnectionKind : ITypeOption<int, IScaffoldConnectionKind>
{
    /// <summary>Gets the place of the kind in the list the wizard shows.</summary>
    int Order { get; }

    /// <summary>Gets what the wizard tells about the kind (not named Description, which TypeOptionBase already has).</summary>
    string About { get; }

    /// <summary>Gets the authentication choices for the kind: its real authentication types, or none for a file-backed kind.</summary>
    IReadOnlyList<(string Value, string Description)> AuthenticationOptions { get; }

    /// <summary>Says whether an authentication type of this kind needs a password.</summary>
    /// <param name="authenticationType">The authentication type.</param>
    /// <returns><c>true</c> when it needs one.</returns>
    bool RequiresSecret(string authenticationType);
}
