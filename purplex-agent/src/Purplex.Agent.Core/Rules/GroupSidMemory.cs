using Purplex.Agent.Core.Applying;
using Purplex.Agent.Core.Hook;

namespace Purplex.Agent.Core.Rules;

/// <summary>
/// OS 조회를 감싸 그룹 이름의 SID를 이번 실행 동안 기억하고, 실패 경고와 재시도 시각을 관리한다(AGT-002 BR-1~BR-4, BR-14~BR-20).
/// <see cref="Resolve"/>는 부를 때마다 상태를 바꾼다. 바꾸면 안 되는 정규화는 <see cref="Peek"/>를 쓴다(BR-21).
/// SDDL 별칭은 그대로 넘긴다.
/// </summary>
public sealed class GroupSidMemory : ISidResolver
{
    private readonly object _gate = new();
    private readonly ISidResolver _resolver;
    private readonly GroupSidMemoryOptions _options;
    private readonly Dictionary<string, GroupSidState> _states = new(StringComparer.OrdinalIgnoreCase);

    public GroupSidMemory(ISidResolver resolver, GroupSidMemoryOptions options)
    {
        _resolver = resolver;
        _options = options;
        Peek = new PeekingSidResolver(this, resolver);
        Remembered = new RememberedSidResolver(this);
    }

    /// <summary>조회는 하되 실패하면 기억한 SID를 쓰고, 기억·횟수·경고·로그는 바꾸지 않는다.</summary>
    public ISidResolver Peek { get; }

    /// <summary>OS에 묻지 않고 기억만 읽는다. 조회를 끝낸 뒤 문서를 다시 만들 때 쓴다.</summary>
    internal ISidResolver Remembered { get; }

    public SidLookupResult Resolve(RuleLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        if (lookup.Kind is not (RuleLookupKind.AccountName or RuleLookupKind.UserName))
        {
            return _resolver.Resolve(lookup);
        }

        bool wasKnown;
        lock (_gate)
        {
            wasKnown = _states.ContainsKey(lookup.Value);
        }

        // 조회는 오래 걸릴 수 있어 잠금 밖에서 한다. 배포를 막으면 안 된다(BR-12).
        var result = _resolver.Resolve(lookup);
        lock (_gate)
        {
            // 조회하는 동안 적용 확인으로 버려진 이름은 되살리지 않는다. 되살리면 그 경고를 끌 계기가 없다.
            // 처음 묻는 이름은 지금 배포 중인 것이므로 기록한다.
            if (wasKnown && !_states.ContainsKey(lookup.Value))
            {
                return result;
            }

            Record(lookup.Value, result);
            return lookup.Kind == RuleLookupKind.UserName ? result : OrRememberedLocked(lookup.Value, result);
        }
    }

    /// <summary>적용이 확인된 문서에 없는 이름의 기억과 경고를 버린다(BR-4, BR-18).</summary>
    internal void Confirmed(HookDocument document)
    {
        if (document.Groups is not { } use)
        {
            return;
        }

        lock (_gate)
        {
            foreach (var name in _states.Keys.Where(name => !use.Sids.ContainsKey(name)).ToList())
            {
                _states.Remove(name);
            }

            // 문서를 만든 뒤 쓰기 전에 버린 이름이 있을 수 있어, DLL이 쓰는 SID는 다시 기억한다.
            foreach (var (name, sid) in use.Sids)
            {
                if (sid is not null)
                {
                    StateOf(name).Restore(sid);
                }
            }

            UpdateWarning();
        }
    }

    internal IReadOnlyList<string> DueRetries()
    {
        var now = _options.Clock.GetUtcNow();
        lock (_gate)
        {
            return [.. _states.Values.Where(state => state.RetryAt <= now).Select(state => state.Name)];
        }
    }

    internal SidLookupResult OrRemembered(string name, SidLookupResult result)
    {
        lock (_gate)
        {
            return OrRememberedLocked(name, result);
        }
    }

    internal SidLookupResult UserResult(string name)
    {
        lock (_gate)
        {
            return _states.TryGetValue(name, out var state) && !state.IsFailing && state.Sid is { } sid
                ? new SidLookupResult(SidLookupStatus.Resolved, sid)
                : new SidLookupResult(SidLookupStatus.TransientFailure, null);
        }
    }

    private SidLookupResult OrRememberedLocked(string name, SidLookupResult result) =>
        result.Status != SidLookupStatus.Resolved && _states.TryGetValue(name, out var state) && state.Sid is { } sid
            ? new SidLookupResult(SidLookupStatus.Resolved, sid)
            : result;

    private GroupSidState StateOf(string name)
    {
        if (!_states.TryGetValue(name, out var state))
        {
            _states[name] = state = new GroupSidState(name);
        }

        return state;
    }

    private void Record(string name, SidLookupResult result)
    {
        var state = StateOf(name);
        var wasFailing = state.IsFailing;
        var wasWarned = state.IsWarned;
        if (result.Sid is { } sid)
        {
            state.Succeeded(sid);
            if (wasFailing)
            {
                _options.Log.Information(GroupSidTexts.Recovered(state.Name));
            }
        }
        else
        {
            state.Failed(result.Status, _options.Clock.GetUtcNow());
            if (!wasFailing)
            {
                _options.Log.Warning(GroupSidTexts.Failed(state.Name, result.Status));
            }

            if (!wasWarned && state.IsWarned)
            {
                _options.Log.Warning(GroupSidTexts.Warned(state.Name));
            }
        }

        UpdateWarning();
    }

    private void UpdateWarning()
    {
        var names = _states.Values.Where(state => state.IsWarned).Select(state => state.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (names.Count == 0)
        {
            _options.Reasons.Clear(StatusReasonSlot.LdapGroupSid);
        }
        else
        {
            _options.Reasons.Set(StatusReasonSlot.LdapGroupSid, GroupSidTexts.Warning(names));
        }
    }
}
