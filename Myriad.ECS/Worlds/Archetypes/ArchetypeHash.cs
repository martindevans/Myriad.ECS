using Myriad.ECS.Collections;
using Myriad.ECS.IDs;
using Myriad.ECS.xxHash;
using System.Runtime.InteropServices;

namespace Myriad.ECS.Worlds.Archetypes;

/// <summary>
/// An archetype hash is made by mixing all of the components in an archetype.
/// Components can be "toggled" to update the hash to a new value for an archetype with/without those components.
/// </summary>
internal readonly record struct ArchetypeHash
    : IComparable<ArchetypeHash>
{
    public long Value { get; private init; }

    /// <summary>
    /// Toggle (add or remove) the given component
    /// </summary>
    /// <param name="component"></param>
    public ArchetypeHash Toggle(ComponentID component)
    {
        return new ArchetypeHash
        {
            Value = Toggle(Value, component),
        };
    }

    private static long Toggle(long value, ComponentID component)
    {
        // Hash component value to smear bits across 64 bit hash space
        var cv = component.Value;
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref cv, 1));
        var v = unchecked((long)xxHash64.ComputeHash(bytes, 17));

        // xor this value to toggle it in the set
        return value ^ v;
    }

    public override string ToString()
    {
        return $"0x{Value:X16}";
    }

    internal static ArchetypeHash Create(OrderedListSet<ComponentID> componentIds)
    {
        long l = 0;
        foreach (var componentId in componentIds)
            l = Toggle(l, componentId);

        return new ArchetypeHash { Value = l };
    }

    public static ArchetypeHash Create<TV>(Dictionary<ComponentID, TV> componentIds)
    {
        long l = 0;
        foreach (var componentId in componentIds.Keys)
            l = Toggle(l, componentId);

        return new ArchetypeHash { Value = l };
    }

    public int CompareTo(ArchetypeHash other)
    {
        return Value.CompareTo(other.Value);
    }

    public override int GetHashCode()
    {
        return Value.GetHashCode();
    }
}