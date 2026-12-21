using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Crafting;
using Game.Inventory;
using Game.Save;
using Game.Story;
using Game.Survival;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Bag, crafting, hunger and save rules, with the shipped data checked as well.</summary>
    public class SurvivalTests
    {
        ItemCatalogue m_Items;

        [SetUp]
        public void SetUp()
        {
            m_Items = ScriptableObject.CreateInstance<ItemCatalogue>();
            m_Items.Configure(3, 10f, new[]
            {
                new ItemDefinition { Id = "cloth", Name = "Cloth", StackSize = 5, Weight = 0.1f },
                new ItemDefinition { Id = "bandage", Name = "Bandage", StackSize = 2, Weight = 0.1f, Category = ItemCategory.Medical },
                new ItemDefinition { Id = "brick", Name = "Brick", StackSize = 5, Weight = 4f },
            });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Items);

        static List<ItemStack> Parts(params (string id, int n)[] parts) => parts.Select(p => new ItemStack(p.id, p.n)).ToList();

        [Test]
        public void StacksFillBeforeNewSlotsAndStopWhenFull()
        {
            var bag = new ItemBag(m_Items);
            Assert.AreEqual(4, bag.Add("cloth", 4));
            Assert.AreEqual(3, bag.Add("cloth", 3));
            Assert.AreEqual(5, bag.Slots[0].Count);
            Assert.AreEqual(2, bag.Slots[1].Count);
            Assert.AreEqual(8, bag.Add("cloth", int.MaxValue), "only what fits is taken");
            Assert.AreEqual(15, bag.Count("cloth"));
            Assert.AreEqual(0, bag.Add("cloth"));
            Assert.IsFalse(bag.TryAdd("bandage", 1));
        }

        [Test]
        public void WeightLimitsTheBag()
        {
            var bag = new ItemBag(m_Items);
            Assert.AreEqual(2, bag.Add("brick", 5));
            Assert.AreEqual(8f, bag.Weight, 0.001f);
            Assert.IsFalse(bag.TryAdd("brick", 1));
        }

        [Test]
        public void BadIdsAndAmountsDoNothing()
        {
            var bag = new ItemBag(m_Items);
            int changes = 0;
            bag.Changed += () => changes++;
            Assert.AreEqual(0, bag.Add(null, 1));
            Assert.AreEqual(0, bag.Add("", 1));
            Assert.AreEqual(0, bag.Add("cloth", 0));
            Assert.AreEqual(0, bag.Add("cloth", -4));
            Assert.IsFalse(bag.TryAdd("cloth", -4));
            Assert.AreEqual(0, bag.Remove("cloth", 2));
            Assert.AreEqual(0, bag.Remove("cloth", -2));
            Assert.IsTrue(bag.RemoveAt(-1, 1).IsEmpty);
            Assert.IsTrue(bag.RemoveAt(99, 1).IsEmpty);
            Assert.IsFalse(bag.Move(0, 1));
            Assert.IsFalse(bag.Split(0));
            Assert.AreEqual(0, changes);
        }

        [Test]
        public void StoryItemsFitInAFullBag()
        {
            var bag = new ItemBag(m_Items);
            bag.Add("cloth", 15);
            Assert.AreEqual(1, bag.Add("suv03_fuel_can"));
            Assert.IsTrue(bag.Has("suv03_fuel_can"));
            Assert.AreEqual(1, bag.StoryItems.Count);
            CollectionAssert.AreEquivalent(new[] { "cloth", "suv03_fuel_can" }, bag.Ids);
        }

        [Test]
        public void SplitMoveAndSortKeepEveryItem()
        {
            var bag = new ItemBag(m_Items);
            bag.Add("cloth", 5);
            Assert.IsTrue(bag.Split(0));
            Assert.AreEqual(3, bag.Slots[0].Count);
            Assert.AreEqual(2, bag.Slots[1].Count);
            Assert.IsTrue(bag.Move(0, 2));
            Assert.IsTrue(bag.Slots[0].IsEmpty);
            bag.Add("bandage", 1);
            Assert.IsFalse(bag.Split(2), "no empty slot");
            Assert.AreEqual("bandage", bag.Slots[0].Id);
            Assert.IsTrue(bag.Move(0, 1), "different items change places");
            Assert.AreEqual("cloth", bag.Slots[0].Id);
            Assert.IsTrue(bag.Move(0, 2), "the same item joins");
            Assert.AreEqual(5, bag.Slots[2].Count);
            Assert.IsFalse(bag.Move(2, 2));
            bag.Sort();
            Assert.AreEqual("bandage", bag.Slots[0].Id);
            Assert.AreEqual(5, bag.Slots[1].Count);
            Assert.IsTrue(bag.Slots[2].IsEmpty);
        }

        [Test]
        public void ExchangeIsAllOrNothing()
        {
            var bag = new ItemBag(m_Items);
            bag.Add("cloth", 15);
            Assert.IsFalse(bag.TryExchange(Parts(("cloth", 2)), new ItemStack("bandage", 1)), "nowhere to put it");
            Assert.AreEqual(15, bag.Count("cloth"));
            Assert.IsFalse(bag.TryExchange(Parts(("cloth", 5), ("brick", 1)), new ItemStack("bandage", 1)));
            Assert.AreEqual(15, bag.Count("cloth"));
            Assert.IsFalse(bag.TryExchange(Parts(("cloth", -5)), new ItemStack("bandage", 1)));
            Assert.IsTrue(bag.CanExchange(Parts(("cloth", 5)), new ItemStack("bandage", 2)));
            Assert.AreEqual(15, bag.Count("cloth"), "asking changes nothing");
            Assert.IsTrue(bag.TryExchange(Parts(("cloth", 5)), new ItemStack("bandage", 2)), "the slot it frees is used");
            Assert.AreEqual(10, bag.Count("cloth"));
            Assert.AreEqual(2, bag.Count("bandage"));
            Assert.IsFalse(bag.TryExchange(Parts(("cloth", 6), ("cloth", 6)), new ItemStack("brick", 1)), "an ingredient listed twice counts twice");
            Assert.AreEqual(10, bag.Count("cloth"));
        }

        [Test]
        public void RecipesSayWhyTheyCannotBeMade()
        {
            var bag = new ItemBag(m_Items);
            var story = new StoryState();
            var recipe = new Recipe { Id = "r", Output = new ItemStack("bandage", 1), Ingredients = Parts(("cloth", 2)), Station = "kitchen", RequiredFlag = "known" };
            var kitchen = new HashSet<string> { "kitchen" };
            Assert.AreEqual(CraftState.Unknown, RecipeBook.Craft(recipe, bag, kitchen, story));
            Assert.AreEqual(CraftState.Unknown, RecipeBook.Craft(recipe, bag, kitchen, null));
            story.Set("known");
            Assert.AreEqual(CraftState.MissingItems, RecipeBook.Craft(recipe, bag, kitchen, story));
            bag.Add("cloth", 15);
            Assert.AreEqual(CraftState.NoStation, RecipeBook.Craft(recipe, bag, null, story));
            Assert.AreEqual(CraftState.NoRoom, RecipeBook.Craft(recipe, bag, kitchen, story));
            Assert.AreEqual(15, bag.Count("cloth"));
            bag.Remove("cloth", 5);
            Assert.AreEqual(CraftState.Ready, RecipeBook.Craft(recipe, bag, kitchen, story));
            Assert.AreEqual(8, bag.Count("cloth"));
            Assert.AreEqual(1, bag.Count("bandage"));
        }

        [Test]
        public void ShippedDataIsConsistent()
        {
            ItemCatalogue items = SurvivalData.Items;
            Assert.AreEqual(items.Items.Count, items.Items.Select(i => i.Id).Distinct().Count(), "item ids are unique");
            foreach (ItemDefinition item in items.Items)
            {
                Assert.IsNotEmpty(item.Name, item.Id);
                if (item.IsStory) continue;
                Assert.IsNotEmpty(item.Description, item.Id);
                Assert.Greater(item.StackSize, 0, item.Id);
                Assert.Greater(item.Weight, 0f, item.Id);
            }
            Assert.IsNotEmpty(SurvivalData.Recipes.Recipes);
            foreach (Recipe recipe in SurvivalData.Recipes.Recipes)
            {
                Assert.IsNotNull(items.Find(recipe.Output.Id), recipe.Id);
                Assert.IsNotEmpty(recipe.Ingredients, recipe.Id);
                foreach (ItemStack part in recipe.Ingredients) Assert.IsTrue(items.Find(part.Id) != null && part.Count > 0, recipe.Id + " " + part.Id);
                if (recipe.Station.Length > 0) Assert.IsTrue(SurvivalData.Loot.Props.Any(p => p.Station == recipe.Station), recipe.Station);
            }
            var findable = new HashSet<string>(SurvivalData.Recipes.Recipes.Select(r => r.Output.Id));
            foreach (LootTable table in SurvivalData.Loot.Tables)
                foreach (LootEntry entry in table.Entries)
                {
                    Assert.IsNotNull(items.Find(entry.Id), table.Id + " " + entry.Id);
                    Assert.IsTrue(entry.Min > 0 && entry.Max >= entry.Min && entry.Weight > 0f, table.Id + " " + entry.Id);
                    findable.Add(entry.Id);
                }
            foreach (PropUse prop in SurvivalData.Loot.Props)
                if (prop.Loot.Length > 0) Assert.IsNotNull(SurvivalData.Loot.Table(prop.Loot), prop.ObjectName);
            foreach (ItemDefinition item in items.Items) Assert.IsTrue(item.IsStory || findable.Contains(item.Id), item.Id + " can be had in the game");
        }

        [Test]
        public void LootIsTheSameEveryTime()
        {
            LootTable table = SurvivalData.Loot.Table("kitchen");
            int filled = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                List<ItemStack> a = LootTables.Roll(table, seed), b = LootTables.Roll(table, seed);
                CollectionAssert.AreEqual(a, b);
                Assert.AreEqual(a.Count, a.Select(s => s.Id).Distinct().Count());
                if (a.Count > 0) filled++;
            }
            Assert.That(filled, Is.InRange(140, 195));
            Assert.AreEqual("fridge", LootTables.PlainName("fridge (3)"));
            Assert.AreEqual("fridge", LootTables.PlainName("fridge(Clone)"));
            Assert.AreEqual(LootTables.Seed("a"), LootTables.Seed("a"));
        }

        [Test]
        public void VitalsDrainClampAndHurt()
        {
            var tuning = ScriptableObject.CreateInstance<SurvivalTuning>();
            var vitals = new Vitals();
            Assert.AreEqual(0f, vitals.Step(tuning, 15 * 60f, false));
            Assert.AreEqual(50f, vitals.Water, 0.1f);
            Assert.AreEqual(66.7f, vitals.Food, 0.1f);
            Assert.IsFalse(vitals.CanHeal(tuning) && vitals.Water <= 50f);
            vitals.Set(-5f, 400f);
            Assert.AreEqual(0f, vitals.Food);
            Assert.AreEqual(100f, vitals.Water);
            Assert.AreEqual(1f, vitals.Step(tuning, 1f, false), 0.001f);
            vitals.Set(0f, 0f);
            Assert.AreEqual(2.5f, vitals.Step(tuning, 1f, true), 0.001f);
            Assert.AreEqual(0f, vitals.Step(tuning, 0f, false), "a stopped clock takes nothing");
            Assert.IsTrue(vitals.IsLow(tuning));
            vitals.Lift(50f);
            Assert.AreEqual(50f, vitals.Food);
            vitals.Set(float.NaN, 10f);
            Assert.AreEqual(100f, vitals.Food);
            tuning.Enabled = false;
            Assert.AreEqual(0f, vitals.Step(tuning, 1e6f, false));
            Assert.AreEqual(10f, vitals.Water);
            Object.DestroyImmediate(tuning);
        }

        [Test]
        public void VersionOneSavesStillLoad()
        {
            SaveData old = SaveData.FromJson("{\"Version\":1,\"Scene\":\"MansionSlice\",\"Flags\":[\"a\"],\"Items\":[{\"Id\":\"suv02_battery\",\"Count\":1}],\"Position\":{\"x\":1,\"y\":2,\"z\":3}}");
            Assert.IsNotNull(old);
            Assert.IsFalse(old.HasVitals);
            Assert.IsEmpty(old.Dropped);
            var bag = new ItemBag(SurvivalData.Items);
            old.ApplyTo(new StoryState(), bag);
            Assert.IsTrue(bag.Has("suv02_battery"));
        }

        [Test]
        public void BrokenEntriesAreDroppedAndBrokenSavesRefused()
        {
            SaveData data = SaveData.FromJson("{\"Version\":2,\"Flags\":[\"\",\"a\"],\"Items\":[{\"Id\":\"cloth\",\"Count\":-3},{\"Id\":\"\",\"Count\":3},{\"Id\":\"cloth\",\"Count\":2},{\"Id\":\"cloth\",\"Count\":2}],\"Dropped\":[{\"Id\":\"cloth\",\"Count\":0}]}");
            Assert.AreEqual(1, data.Flags.Count);
            Assert.IsEmpty(data.Dropped);
            var bag = new ItemBag(SurvivalData.Items);
            var story = new StoryState();
            data.ApplyTo(story, bag);
            data.ApplyTo(story, bag);
            Assert.AreEqual(2, bag.Count("cloth"), "neither a double entry nor a second load doubles it");
            Assert.IsNull(SaveData.FromJson("{\"Version\":2,\"Items\":[{"));
            Assert.IsNull(SaveData.FromJson("{\"Version\":0}"));
            var lost = new SaveData { Position = new Vector3(float.NaN, 0f, 0f) };
            Assert.IsNull(SaveData.FromJson(lost.ToJson()));
        }

        [Test]
        public void FullBagSurvivesASave()
        {
            ItemCatalogue items = SurvivalData.Items;
            var bag = new ItemBag(items);
            foreach (ItemDefinition item in items.Items) bag.Add(item.Id, item.StackSize);
            var again = new ItemBag(items);
            SaveData.FromJson(SaveData.Capture(new StoryState(), bag).ToJson()).ApplyTo(new StoryState(), again);
            foreach (ItemDefinition item in items.Items) Assert.AreEqual(bag.Count(item.Id), again.Count(item.Id), item.Id);
        }

        [Test]
        public void BackupIsReadWhenTheSaveIsBroken()
        {
            string path = Path.Combine(Path.GetTempPath(), "after_party_save_test.json");
            void Clear() { File.Delete(path); File.Delete(SaveFiles.BackupPath(path)); }
            Clear();
            try
            {
                Assert.IsNull(SaveFiles.Read(path));
                SaveFiles.Write(new SaveData { Yaw = 1f }, path);
                SaveFiles.Write(new SaveData { Yaw = 2f }, path);
                Assert.AreEqual(2f, SaveFiles.Read(path).Yaw);
                File.WriteAllText(path, "{ broken");
                Assert.AreEqual(1f, SaveFiles.Read(path).Yaw);
                SaveFiles.Write(new SaveData { Yaw = 3f }, path);
                Assert.AreEqual(3f, SaveFiles.Read(path).Yaw);
                File.Delete(path);
                Assert.AreEqual(1f, SaveFiles.Read(path).Yaw, "the broken file did not replace the good backup");
            }
            finally { Clear(); }
        }
    }
}
