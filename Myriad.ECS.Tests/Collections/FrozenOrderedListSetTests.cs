using Myriad.ECS.Collections;

namespace Myriad.ECS.Tests.Collections;

[TestClass]
public class FrozenOrderedListSetTests
{
    [TestMethod]
    public void Create_FromHashSet()
    {
        var set = FrozenOrderedListSet<int>.Create(new HashSet<int> { 1, 2, 3 });

        Assert.AreEqual(3, set.Count);
        Assert.IsTrue(set.Contains(1));
        Assert.IsTrue(set.Contains(2));
        Assert.IsTrue(set.Contains(3));
        Assert.IsFalse(set.Contains(4));
    }

    [TestMethod]
    public void Create_FromHashSet_Empty()
    {
        var set = FrozenOrderedListSet<int>.Create(new HashSet<int>());
        Assert.AreEqual(0, set.Count);
    }

    [TestMethod]
    public void Create_Span_Empty()
    {
        var set1 = FrozenOrderedListSet<int>.Create(Span<int>.Empty);
        var set2 = FrozenOrderedListSet<int>.Create(Span<int>.Empty);
        Assert.AreEqual(0, set1.Count);
        Assert.AreEqual(0, set2.Count);

        Assert.AreSame(set1, set2);
    }

    [TestMethod]
    public void Create_Span_Duplicates()
    {
        var set = FrozenOrderedListSet<int>.Create(new int[] { 3, 1, 3, 2, 1 });

        // A set has unique items, so duplicates must be collapsed
        Assert.AreEqual(3, set.Count);
        Assert.IsTrue(set.Contains(1));
        Assert.IsTrue(set.Contains(2));
        Assert.IsTrue(set.Contains(3));
        Assert.IsFalse(set.Contains(4));
    }

    [TestMethod]
    public void Create_FromList()
    {
        var set = FrozenOrderedListSet<int>.Create(new List<int> { 3, 1, 2 });

        Assert.AreEqual(3, set.Count);
        Assert.IsTrue(set.Contains(1));
        Assert.IsTrue(set.Contains(2));
        Assert.IsTrue(set.Contains(3));
        Assert.IsFalse(set.Contains(4));
    }

    [TestMethod]
    public void Create_FromList_Duplicates()
    {
        var set = FrozenOrderedListSet<int>.Create(new List<int> { 3, 1, 3, 2, 1 });

        // A set has unique items, so duplicates must be collapsed
        Assert.AreEqual(3, set.Count);
        Assert.IsTrue(set.Contains(1));
        Assert.IsTrue(set.Contains(2));
        Assert.IsTrue(set.Contains(3));
        Assert.IsFalse(set.Contains(4));
    }

    [TestMethod]
    public void Create_FromList_Empty()
    {
        var set = FrozenOrderedListSet<int>.Create(new List<int>());
        Assert.AreEqual(0, set.Count);
    }
}