using System;
using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

/// <summary>
/// An observed relationship worth analysis. A tag states a fact about identity, location, parentage or privilege.
/// It is not a verdict, carries no severity or score, and many tags describe legitimate software. Whether a tag
/// matters is for later, evidence-based analysis, with a baseline, and never for automatic action.
/// </summary>
public enum RelationshipTag
{
    OfficeApplicationStartedScriptInterpreter = 1,
    BrowserStartedNonBrowser = 2,

    /// <summary>A file name that belongs to a Windows system binary or service host runs from outside the system directory.</summary>
    SystemBinaryNameOutsideSystemDirectory = 3,

    /// <summary>The service manager or a service host started an image located in a user-writable or network location.</summary>
    ServiceStartedImageInUserWritableLocation = 4,

    ImageInUserWritableLocation = 5,

    /// <summary>The child's integrity level is higher than its resolved parent's.</summary>
    IntegrityRaisedOverParent = 6,

    /// <summary>The child runs as a different account (SID) than its resolved parent.</summary>
    AccountDiffersFromParent = 7,

    ParentNotObserved = 8,
    ParentIdReused = 9,
    ImageIdentityConflict = 10,
}

public enum PrivilegeRelation
{
    /// <summary>Not comparable: parent unresolved or security context unavailable for either process.</summary>
    Unknown = 0,
    Same = 1,
    ChildHigherIntegrity = 2,
    ChildLowerIntegrity = 3,
}

/// <summary>
/// Descriptive context for one process. Contains facts and tags only. By design there is no score, severity or
/// recommended action in this type.
/// </summary>
public sealed record RelationshipContext
{
    public required ProcessIdentity Identity { get; init; }

    public required ProcessRole Role { get; init; }

    public required ImageLocationClass Location { get; init; }

    public ProcessRole? ParentRole { get; init; }

    public ImageLocationClass? ParentLocation { get; init; }

    public required ParentResolution ParentResolution { get; init; }

    public required PrivilegeRelation Privilege { get; init; }

    public bool AccountDiffersFromParent { get; init; }

    public required int AncestryDepth { get; init; }

    public required AncestryEnd AncestryEnd { get; init; }

    /// <summary>Roles from the process up to its oldest known ancestor.</summary>
    public required IReadOnlyList<ProcessRole> RoleChain { get; init; }

    public required IReadOnlyList<RelationshipTag> Tags { get; init; }
}
