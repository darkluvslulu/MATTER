using System;
using System.Collections.Generic;
using Matter.Contracts;

namespace Matter.ProcessIntelligence;

/// <summary>
/// Produces <see cref="RelationshipContext"/> from what the engine knows. Pure and deterministic: the same engine
/// state always yields the same description. Produces no verdicts.
/// </summary>
public sealed class RelationshipDescriber
{
    private readonly ProcessRoleCatalog _roles;
    private readonly ImageLocationClassifier _locations;

    public RelationshipDescriber(ProcessRoleCatalog? roles = null, ImageLocationClassifier? locations = null)
    {
        _roles = roles ?? ProcessRoleCatalog.Default;
        _locations = locations ?? new ImageLocationClassifier();
    }

    public RelationshipContext? Describe(ProcessIntelligenceEngine engine, ProcessIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(identity);
        var ancestry = engine.GetAncestry(identity);
        if (ancestry is null)
        {
            return null;
        }

        var self = ancestry.Chain[0];
        var parent = ancestry.Chain.Count > 1 && self.Parent == ancestry.Chain[1].Identity ? ancestry.Chain[1] : null;
        return Describe(self, parent, ancestry);
    }

    public RelationshipContext Describe(ProcessView self, ProcessView? parent, ProcessAncestry ancestry)
    {
        ArgumentNullException.ThrowIfNull(self);
        ArgumentNullException.ThrowIfNull(ancestry);
        var role = _roles.RoleOf(self.ImagePath);
        var location = _locations.Classify(self.ImagePath);
        ProcessRole? parentRole = parent is null ? null : _roles.RoleOf(parent.ImagePath);
        ImageLocationClass? parentLocation = parent is null ? null : _locations.Classify(parent.ImagePath);
        var tags = new List<RelationshipTag>();

        if (parentRole == ProcessRole.OfficeApplication && role == ProcessRole.ScriptInterpreter)
        {
            tags.Add(RelationshipTag.OfficeApplicationStartedScriptInterpreter);
        }

        if (parentRole == ProcessRole.Browser && role != ProcessRole.Browser)
        {
            tags.Add(RelationshipTag.BrowserStartedNonBrowser);
        }

        if (role is ProcessRole.SystemUtility or ProcessRole.ServiceControlManager or ProcessRole.ServiceHost or ProcessRole.ScriptInterpreter
            && location is not ImageLocationClass.SystemDirectory and not ImageLocationClass.Unknown
            && IsWindowsInbox(self.ImagePath, role))
        {
            tags.Add(RelationshipTag.SystemBinaryNameOutsideSystemDirectory);
        }

        if (parentRole is ProcessRole.ServiceControlManager or ProcessRole.ServiceHost && location.IsUserWritableOrRemote())
        {
            tags.Add(RelationshipTag.ServiceStartedImageInUserWritableLocation);
        }

        if (location.IsUserWritableOrRemote())
        {
            tags.Add(RelationshipTag.ImageInUserWritableLocation);
        }

        var privilege = PrivilegeRelation.Unknown;
        var accountDiffers = false;
        if (parent is not null
            && self.Metadata?.Security is { State: MetadataState.Available } cs
            && parent.Metadata?.Security is { State: MetadataState.Available } ps)
        {
            if (cs.Integrity != IntegrityLevel.Unknown && ps.Integrity != IntegrityLevel.Unknown)
            {
                privilege = cs.Integrity > ps.Integrity ? PrivilegeRelation.ChildHigherIntegrity
                    : cs.Integrity < ps.Integrity ? PrivilegeRelation.ChildLowerIntegrity
                    : PrivilegeRelation.Same;
            }

            accountDiffers = cs.UserSid is not null && ps.UserSid is not null
                && !string.Equals(cs.UserSid, ps.UserSid, StringComparison.OrdinalIgnoreCase);
        }

        if (privilege == PrivilegeRelation.ChildHigherIntegrity)
        {
            tags.Add(RelationshipTag.IntegrityRaisedOverParent);
        }

        if (accountDiffers)
        {
            tags.Add(RelationshipTag.AccountDiffersFromParent);
        }

        if (self.ParentResolution == ParentResolution.NotObserved)
        {
            tags.Add(RelationshipTag.ParentNotObserved);
        }

        if (self.ParentResolution == ParentResolution.PidReused)
        {
            tags.Add(RelationshipTag.ParentIdReused);
        }

        if (self.ImageConflicts.Count > 0)
        {
            tags.Add(RelationshipTag.ImageIdentityConflict);
        }

        var chain = new List<ProcessRole>(ancestry.Chain.Count);
        foreach (var p in ancestry.Chain)
        {
            chain.Add(_roles.RoleOf(p.ImagePath));
        }

        return new RelationshipContext
        {
            Identity = self.Identity,
            Role = role,
            Location = location,
            ParentRole = parentRole,
            ParentLocation = parentLocation,
            ParentResolution = self.ParentResolution,
            Privilege = privilege,
            AccountDiffersFromParent = accountDiffers,
            AncestryDepth = ancestry.Chain.Count,
            AncestryEnd = ancestry.End,
            RoleChain = chain,
            Tags = tags,
        };
    }

    // Script interpreters such as python.exe are legitimately installed anywhere, so the masquerade tag is limited to
    // names that Windows itself ships. Only the inbox script hosts are included.
    private static bool IsWindowsInbox(string? path, ProcessRole role)
    {
        if (role != ProcessRole.ScriptInterpreter)
        {
            return true;
        }

        var name = ProcessRoleCatalog.FileNameOf(path);
        return name is not null && (name.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("wscript.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("cscript.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("mshta.exe", StringComparison.OrdinalIgnoreCase));
    }
}
