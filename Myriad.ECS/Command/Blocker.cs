using Myriad.ECS.Collections;
using Myriad.ECS.Worlds.Archetypes;

namespace Myriad.ECS.Command;

/// <summary>
/// Utility for blocking on archetypes. Stores which archetypes have already been blocked on
/// and skips blocking a second time.
/// </summary>
internal readonly struct Blocker
{
    private readonly OrderedListSet<long> _set;

    public Blocker(OrderedListSet<long> set)
    {
        _set = set;

        _set.Clear();
    }

    public void Block(Archetype archetype)
    {
        if (_set.Add(archetype.ArchetypeId))
            archetype.Block();
    }

    public bool HasBlocked(Archetype archetype)
    {
        return _set.Contains(archetype.ArchetypeId);
    }
}