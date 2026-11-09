namespace Purplex.Agent.Core.Offsets;

/// <summary>
/// 키 하나의 후보를 모두 찾아본 결과(BR-8). 후보 중 하나라도 찾았으면 결과가 있고,
/// 위치가 하나로 정해지고 쓸 수 있을 때만 <see cref="Position"/>이 채워진다.
/// </summary>
internal sealed record CandidateFinding(uint? Position, SymbolCandidate? OnlyCandidate)
{
    /// <summary>후보를 하나도 찾지 못했으면 null. 찾았지만 불확실하거나 범위 밖이면 Position이 null인 결과.</summary>
    public static CandidateFinding? Resolve(FunctionTarget target, Func<string, uint?> lookup, PeImage image)
    {
        var hits = target.Candidates
            .Select(candidate => (Candidate: candidate, Position: lookup(candidate.Name)))
            .Where(hit => hit.Position.HasValue)
            .ToList();
        if (hits.Count == 0)
        {
            return null;
        }

        var positions = hits.Select(hit => hit.Position!.Value).Distinct().ToList();
        var usable = positions.Count == 1 && image.IsUsablePosition(positions[0]);
        return new CandidateFinding(usable ? positions[0] : null, hits.Count == 1 ? hits[0].Candidate : null);
    }
}
