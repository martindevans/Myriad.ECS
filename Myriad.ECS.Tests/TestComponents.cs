using System.Numerics;
using Myriad.ECS.Command;
using Myriad.ECS.Components;

namespace Myriad.ECS.Tests;

public record struct ComponentByte(byte Value) : IComponent;
public record struct ComponentInt16(short Value) : IComponent;
public record struct ComponentFloat(float Value) : IComponent;
public record struct ComponentInt32(int Value) : IComponent;
public record struct ComponentInt64(long Value) : IComponent;
public record struct ComponentObject(object Value) : IComponent;
public record struct ComponentVector3(Vector3 Value) : IComponent;

public record struct Component0 : IComponent;
public record struct Component1 : IComponent;
public record struct Component2 : IComponent;
public record struct Component3 : IComponent;
public record struct Component4 : IComponent;
public record struct Component5 : IComponent;
public record struct Component6 : IComponent;
public record struct Component7 : IComponent;
public record struct Component8 : IComponent;
public record struct Component9 : IComponent;
public record struct Component10 : IComponent;
public record struct Component11 : IComponent;
public record struct Component12 : IComponent;
public record struct Component13 : IComponent;
public record struct Component14 : IComponent;
public record struct Component15 : IComponent;
public record struct Component16 : IComponent;
public record struct Component17 : IComponent;

public record struct TestPhantom0 : IPhantomComponent;
public record struct TestPhantom1 : IPhantomComponent;
public record struct TestPhantom2 : IPhantomComponent;

public record struct PhantomNotifier : IPhantomNotifierComponent
{
    public required List<EntityId> CalledWith;

    public void OnBecomePhantom(EntityId self)
    {
        CalledWith.Add(self);
    }
}

public record struct Relational1(Entity Target) : IEntityRelationComponent;
public record struct Relational2(Entity Target, int x) : IEntityRelationComponent;
public record struct Relational3(Entity Target, float y) : IEntityRelationComponent;

public record struct RelationalId1(EntityId TargetId) : IEntityIdRelationComponent
{
    public Entity Target
    {
        set => TargetId = value;
    }
}
public record struct RelationalId2(EntityId TargetId, int x) : IEntityIdRelationComponent
{
    public Entity Target
    {
        set => TargetId = value;
    }
}
public record struct RelationalId3(EntityId TargetId, float y) : IEntityIdRelationComponent
{
    public Entity Target
    {
        set => TargetId = value;
    }
}

public struct RelationalCountSet
    : IEntityRelationComponent
{
    public int TargetSetCount { get; private set; }

    private Entity _value;
    public Entity Target
    {
        get => _value;
        set
        {
            TargetSetCount++;
            _value = value;
        }
    }
}

public class BoxedInt
{
    public string? ID;
    public int Value;
}

public readonly record struct TestDisposable
    : IDisposableComponent
{
    private readonly BoxedInt _box;

    public TestDisposable(BoxedInt box)
    {
        _box = box;
    }

    public void Dispose(ref LazyCommandBuffer lazy)
    {
        _box.Value++;
    }
}

public record struct TestDisposableParent
    : IDisposableComponent, IEntityRelationComponent
{
    public Entity Target { get; set; }

    public void Dispose(ref LazyCommandBuffer lazy)
    {
        lazy.CommandBuffer.Delete(Target);
    }
}

public readonly record struct TestDisposablePhantom
    : IDisposableComponent, IPhantomComponent
{
    private readonly BoxedInt _box;

    public TestDisposablePhantom(BoxedInt box)
    {
        _box = box;
    }

    public void Dispose(ref LazyCommandBuffer laz)
    {
        _box.Value++;
    }
}

public record struct TestDisposableLazy
    : IDisposableComponent
{
    private readonly BoxedInt _box;

    public Entity Target { get; set; }

    public TestDisposableLazy(BoxedInt box)
    {
        _box = box;
    }

    public void Dispose(ref LazyCommandBuffer lazy)
    {
        _box.Value++;
        lazy.CommandBuffer.Delete(Target);
    }
}

/// <summary>
/// A disposable component which always throws when disposed, used to force
/// exceptions during <see cref="CommandBuffer.Playback"/>
/// </summary>
public readonly record struct TestDisposableThrows
    : IDisposableComponent
{
    public void Dispose(ref LazyCommandBuffer lazy) => throw new InvalidOperationException("TestDisposableThrows should not be disposed");
}