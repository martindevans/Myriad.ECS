using Myriad.ECS.Systems;

namespace Myriad.ECS.Tests.Systems;

[TestClass]
public class CleanupSystemTests
{
    private class TrackedDisposable(List<string> log, string name) : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
            log.Add(name);
        }
    }

    [TestMethod]
    public void Update_DoesNothing()
    {
        var log = new List<string>();
        var d = new TrackedDisposable(log, "a");
        var system = new CleanupSystem<object>(d);

        system.Update(new object());

        Assert.IsFalse(d.IsDisposed);
        Assert.AreEqual(0, log.Count);
    }

    [TestMethod]
    public void Dispose_DisposesAllGivenDisposables()
    {
        var log = new List<string>();
        var a = new TrackedDisposable(log, "a");
        var b = new TrackedDisposable(log, "b");
        var c = new TrackedDisposable(log, "c");

        var system = new CleanupSystem<object>(a, b, c);
        system.Dispose();

        Assert.IsTrue(a.IsDisposed);
        Assert.IsTrue(b.IsDisposed);
        Assert.IsTrue(c.IsDisposed);
        CollectionAssert.AreEquivalent(new[] { "a", "b", "c" }, log);
    }

    [TestMethod]
    public void Dispose_DisposesAllGivenDisposables_SpanConstructor()
    {
        var log = new List<string>();
        var a = new TrackedDisposable(log, "a");
        var b = new TrackedDisposable(log, "b");

        var system = new CleanupSystem<object>(new ReadOnlySpan<IDisposable>([a, b]));
        system.Dispose();

        Assert.IsTrue(a.IsDisposed);
        Assert.IsTrue(b.IsDisposed);
        CollectionAssert.AreEquivalent(new[] { "a", "b" }, log);
    }

    [TestMethod]
    public void Dispose_NoDisposables_DoesNotThrow()
    {
        var system = new CleanupSystem<object>();
        system.Dispose();
    }

    [TestMethod]
    public void Dispose_ToleratesNullDisposables()
    {
        var log = new List<string>();
        var a = new TrackedDisposable(log, "a");

        var system = new CleanupSystem<object>(null!, a, null!);
        system.Dispose();

        Assert.IsTrue(a.IsDisposed);
        CollectionAssert.AreEquivalent(new[] { "a" }, log);
    }

    [TestMethod]
    public void Dispose_IsIdempotent()
    {
        var log = new List<string>();
        var a = new TrackedDisposable(log, "a");

        var system = new CleanupSystem<object>(a);
        system.Dispose();
        system.Dispose();

        CollectionAssert.AreEquivalent(new[] { "a" }, log);
    }

    [TestMethod]
    public void SystemGroup_DisposesCleanupSystem()
    {
        var log = new List<string>();
        var a = new TrackedDisposable(log, "a");
        var system = new CleanupSystem<object>(a);

        var group = new SystemGroup<object>("test", system);
        group.Dispose();

        Assert.IsTrue(a.IsDisposed);
        CollectionAssert.AreEquivalent(new[] { "a" }, log);
    }
}