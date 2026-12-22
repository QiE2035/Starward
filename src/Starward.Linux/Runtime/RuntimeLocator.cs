namespace Starward.Linux.Runtime;

/// <summary>Combines Proton candidates with fallback launchers, keeping Proton first.</summary>
public sealed class RuntimeLocator
{
    private readonly ProtonLocator _proton;
    private readonly FallbackRunnerLocator? _fallback;

    public RuntimeLocator(ProtonLocator proton, FallbackRunnerLocator? fallback = null)
    {
        _proton = proton;
        _fallback = fallback;
    }

    public IReadOnlyList<ProtonRuntime> Locate()
    {
        var result = new List<ProtonRuntime>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var runtime in _proton.Locate().Concat(_fallback?.Locate() ?? []))
        {
            if (seen.Add(runtime.Id))
            {
                result.Add(runtime);
            }
        }
        return result;
    }

    public ProtonRuntime? Find(string id) =>
        Locate().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.Ordinal));

    public ProtonRuntime? FirstUsableProton() =>
        _proton.Locate().FirstOrDefault(x => x.IsUsable);
}
