namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Validates application request syntax before constructing any provider query.</summary>
internal static class SupervisorRequestValidation
{
    private const string InvalidGroupRule = "Choose an explicit group rule with a positive one-based rank.";

    private const string InvalidRouting = "Routing requires known Text fields and explicit source/candidate owners.";

    /// <summary>
    /// Rejects unknown alternatives, invalid ranks, and invalid field owners without database access.
    /// </summary>
    internal static void Validate(
        SupervisorRequest request
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Matches);
        if (!Enum.IsDefined(request.SearchStart))
        {
            throw new ArgumentOutOfRangeException(nameof(request));
        }

        switch (request.Roles)
        {
            case NoRoleFilter:
                break;
            case MembershipRoleFilter { RoleId: var id } when id != Guid.Empty:
            case GlobalUserRole { RoleId: var id2 } when id2 != Guid.Empty:
            case EitherRole { RoleId: var id3 } when id3 != Guid.Empty:
                break;
            default:
                throw new ArgumentException(
                    "Choose an explicit person-role rule with a nonempty role identity.",
                    nameof(request));
        }

        // WHY: Callers can still pass null type lists or matches despite the annotations; reject them as
        // malformed request arguments instead of failing later with a NullReferenceException.
        switch (request.Groups)
        {
            case AllEligibleGroups all:
                _ = all.Types ?? throw new ArgumentException(InvalidGroupRule, nameof(request));
                break;
            case NthEligibleGroup { Number: > 0 } nth:
                _ = nth.Types ?? throw new ArgumentException(InvalidGroupRule, nameof(request));
                break;
            case NthTypeGroupThenValidate { Number: > 0 }:
                break;
            default:
                throw new ArgumentException(InvalidGroupRule, nameof(request));
        }

        // WHY: Request validation preserves the first invalid condition in the indexable input order.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var matchIndex = 0; matchIndex < request.Matches.Count; matchIndex++)
        {
            var match = request.Matches[matchIndex] ?? throw new ArgumentException(InvalidRouting, nameof(request));

            if (match.SourceOwner is not (MetadataOwner.SourceUser
                    or MetadataOwner.SourceMembership
                    or MetadataOwner.SourceGroup)
                || match.CandidateOwner is not (MetadataOwner.CandidateUser
                    or MetadataOwner.CandidateMembership
                    or MetadataOwner.CandidateGroup)
                || !IsKnownField(match.SourceFieldCode)
                || !IsKnownField(match.CandidateFieldCode))
            {
                throw new ArgumentException(InvalidRouting, nameof(request));
            }
        }
    }

    /// <summary>
    /// Keeps this runnable example's catalog deliberately finite rather than introducing a metadata framework.
    /// </summary>
    internal static bool IsKnownField(
        string code
    ) => code is "Route"
        or "ChannelClass"
        or "ManagerRoute"
        or "RoutingZone"
        or "Lane"
        or "Cluster"
        or "Protocol"
        or "Mode"
        or "Profile"
        or "Phase"
        or "Zone"
        or "Port"
        or "Rack"
        or "Batch"
        or "Firmware"
        or "DeviceProfile";
}
