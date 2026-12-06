using Starward.Core;
using Starward.Linux.Registry;

namespace Starward.Linux.Accounts;

/// <summary>
/// The account list of one game: the account currently logged in inside the prefix first, then
/// every snapshot saved for that game.
/// </summary>
/// <remarks>
/// Mirrors <c>Starward/Features/GameAccount/GameAccountService.GetGameAccounts</c>. Nothing is
/// written until <see cref="Save"/> or <see cref="Switch"/> is called: browsing accounts must not
/// touch the registry.
/// </remarks>
public sealed class GameAccountService
{
    private readonly GameAccountRepository _repository;

    public GameAccountService(GameAccountRepository repository)
    {
        _repository = repository;
    }

    /// <summary>
    /// Snapshot the account currently in <paramref name="registry"/> and merge it with the saved
    /// ones. The live account is moved to the front and marked as saved when its blob is known.
    /// </summary>
    public IReadOnlyList<WineAccountSnapshot> GetAccounts(GameBiz biz, WineRegistryFile? registry)
    {
        var saved = _repository.List(biz).ToList();
        if (registry is null)
        {
            return saved;
        }

        WineAccountSnapshot? live;
        try
        {
            live = WineAccountRegistry.Capture(registry, biz);
        }
        catch (InvalidOperationException)
        {
            // No session in this prefix yet: saved snapshots are all we can show.
            return saved;
        }

        int index = saved.FindIndex(x => string.Equals(x.Sha256, live.Sha256, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            var known = saved[index];
            saved.RemoveAt(index);
            saved.Insert(0, known with { Uid = live.Uid });
        }
        else
        {
            saved.Insert(0, live);
        }

        return saved;
    }

    /// <summary>Remember the account currently in the prefix.</summary>
    public WineAccountSnapshot Save(GameBiz biz, WineRegistryFile registry, string? name = null, byte[]? adl = null)
    {
        var snapshot = WineAccountRegistry.Capture(registry, biz, name);
        _repository.Upsert(snapshot, adl);
        return snapshot;
    }

    public bool Delete(string sha256) => _repository.Delete(sha256);

    /// <summary>
    /// Write a snapshot back into a prefix's <c>user.reg</c> and verify the restore by re-reading it.
    /// </summary>
    /// <returns>True when the registry now describes exactly the requested account.</returns>
    /// <remarks>
    /// The verification is the point: the sections are replaced as raw text, so a malformed value on
    /// the way in must be caught here rather than at the next game launch, where the symptom would be
    /// a logged-out client.
    /// </remarks>
    public bool Switch(GameBiz biz, WineRegistryFile registry, WineAccountSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!string.Equals(snapshot.Biz, biz.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"snapshot is for {snapshot.Biz}, not {biz.Value}", nameof(snapshot));
        }

        WineAccountRegistry.Apply(registry, snapshot);

        var restored = WineAccountRegistry.Capture(registry, biz);
        if (!string.Equals(restored.Sha256, snapshot.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            Logger.Warn($"account restore did not verify for {biz.Value}: {restored.Sha256} != {snapshot.Sha256}");
            return false;
        }

        return true;
    }
}
