using UnderCover.Agent.Api;

namespace UnderCover.Agent.Tools;

// What the claim tools share for the length of one attempt on a claim.
public sealed record ClaimContext(
    UnderCoverApiClient Api,
    string ClaimId,
    string ThreadId,
    IReadOnlyList<DocumentSection> Sections);
