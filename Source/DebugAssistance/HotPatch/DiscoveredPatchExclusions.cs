namespace DebugAssistance.HotPatch;

// Per hot-patch assembly path, the attribute-discovered patches the player deliberately left out
// (unchecked in the discovered-patches checklist, or removed from the active-patch list), so a
// sync reload (HotPatchSync) doesn't re-apply them. Session-only, like the loaded paths themselves.
internal sealed class DiscoveredPatchExclusions
{
    private readonly object _lock = new();
    private readonly Dictionary<string, HashSet<PatchIdentity>> _byPath = [];

    internal void Exclude(string path, PatchIdentity identity)
    {
        lock (_lock)
        {
            if (!_byPath.TryGetValue(path, out var identities))
            {
                identities = _byPath[path] = [];
            }
            _ = identities.Add(identity);
        }
    }

    internal void Include(string path, PatchIdentity identity)
    {
        lock (_lock)
        {
            if (_byPath.TryGetValue(path, out var identities))
            {
                _ = identities.Remove(identity);
            }
        }
    }

    internal bool IsExcluded(string path, PatchIdentity identity)
    {
        lock (_lock)
        {
            return _byPath.TryGetValue(path, out var identities) && identities.Contains(identity);
        }
    }
}
