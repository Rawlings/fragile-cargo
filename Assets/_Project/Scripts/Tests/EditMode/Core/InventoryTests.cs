using FragileCargo.Core.Items;
using NUnit.Framework;

namespace FragileCargo.Core.Tests
{
    public class InventoryTests
    {
        [Test, Category("Critical")]
        public void SameItemsStackIntoPartialSlotsBeforeUsingEmptyOnes()
        {
            var inv = new Inventory(4);
            int stack = ItemCatalog.StackSize(ItemId.Plank);
            Assert.IsTrue(inv.TryAdd(ItemId.Plank, 5));
            Assert.IsTrue(inv.TryAdd(ItemId.Rope, 2));
            Assert.IsTrue(inv.TryAdd(ItemId.Plank, 7));
            Assert.AreEqual(12, inv.Get(0).Count, "planks share slot 0");
            Assert.AreEqual(ItemId.Rope, inv.Get(1).Id);
            Assert.IsTrue(inv.TryAdd(ItemId.Plank, stack));
            Assert.AreEqual(stack, inv.Get(0).Count, "first slot topped up to the stack size");
            Assert.AreEqual(12, inv.Get(2).Count, "the overflow opens a new slot");
            Assert.AreEqual(stack + 12, inv.Count(ItemId.Plank));
        }

        [Test]
        public void FullInventoryRejectsAllOrNothing()
        {
            var inv = new Inventory(1);
            Assert.IsTrue(inv.TryAdd(ItemId.Log, ItemCatalog.StackSize(ItemId.Log)));
            Assert.IsFalse(inv.TryAdd(ItemId.Log, 1));
            Assert.IsFalse(inv.TryAdd(ItemId.Rope, 1));
            Assert.AreEqual(ItemCatalog.StackSize(ItemId.Log), inv.Count(ItemId.Log));
            var small = new Inventory(2);
            int barrel = ItemCatalog.StackSize(ItemId.Barrel);
            Assert.IsFalse(small.TryAdd(ItemId.Barrel, barrel * 2 + 1));
            Assert.AreEqual(0, small.UsedSlots, "failed TryAdd changes nothing");
            Assert.AreEqual(3, small.Add(ItemId.Barrel, barrel * 2 + 3));
        }

        [Test]
        public void RemoveSpansStacksAndIsAllOrNothing()
        {
            var inv = new Inventory(3);
            int stack = ItemCatalog.StackSize(ItemId.Plank);
            inv.TryAdd(ItemId.Plank, stack + 10);
            Assert.IsFalse(inv.TryRemove(ItemId.Plank, stack + 11));
            Assert.AreEqual(stack + 10, inv.Count(ItemId.Plank));
            Assert.IsTrue(inv.TryRemove(ItemId.Plank, 15));
            Assert.AreEqual(stack - 5, inv.Count(ItemId.Plank));
            Assert.AreEqual(1, inv.UsedSlots, "the emptied slot is freed");
        }

        [Test]
        public void TakeAndMoveAndEvents()
        {
            var a = new Inventory(3);
            var b = new Inventory(1);
            int changes = 0;
            a.Changed += () => changes++;
            a.TryAdd(ItemId.Rope, 30);
            Assert.AreEqual(1, changes);
            Assert.AreEqual(10, a.MoveTo(0, b, 10));
            Assert.AreEqual(20, a.Count(ItemId.Rope));
            Assert.AreEqual(10, b.Count(ItemId.Rope));
            ItemStack t = a.Take(0);
            Assert.AreEqual(20, t.Count);
            Assert.IsTrue(a.Get(0).IsEmpty);
            Assert.AreEqual(0, a.MoveTo(0, b), "an empty source moves nothing");
        }

        [Test]
        public void CatalogHasManyStableItems()
        {
            Assert.GreaterOrEqual(ItemCatalog.Count, 24);
            foreach (ItemDef d in ItemCatalog.Items)
            {
                Assert.AreSame(d, ItemCatalog.Get(d.Id));
                Assert.AreSame(d, ItemCatalog.Get(d.Key));
                Assert.Greater(d.StackSize, 0);
                Assert.Greater(d.Weight, 0f);
            }

            Assert.AreEqual(1, (int)ItemId.Plank);
            Assert.AreEqual(25, (int)ItemId.Package);
            Assert.GreaterOrEqual(ItemCatalog.StackSize(ItemId.NailsAndBolts), 40);
            Assert.LessOrEqual(ItemCatalog.StackSize(ItemId.Log), 10);
        }
    }
}
