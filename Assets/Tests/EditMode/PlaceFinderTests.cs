using System.Collections.Generic;
using System.Linq;
using Game.Explore;
using Game.UI;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The teleport list: what it shows, what a search finds, and the order.</summary>
    public class PlaceFinderTests
    {
        static readonly List<MapPlace> k_Places = new List<MapPlace>
        {
            new MapPlace { Name = "Corner Shop", Tier = MapTier.Shop, World = new Vector2(10f, 0f) },
            new MapPlace { Name = "Reef Hotel", Tier = MapTier.Place, World = new Vector2(500f, 0f) },
            new MapPlace { Name = "Palm Hotel", Tier = MapTier.Shop, World = new Vector2(100f, 0f) },
            new MapPlace { Name = "Main Resort", Tier = MapTier.Main, World = new Vector2(900f, 0f) },
            new MapPlace { Name = "Golf Hotel", Tier = MapTier.Main, World = new Vector2(2000f, 0f) },
        };

        static string[] Names(string search) => PlaceFinder.Find(k_Places, search, Vector2.zero).Select(p => p.Name).ToArray();

        [Test]
        public void WithoutASearchTheMainPlacesComeFirst() =>
            Assert.AreEqual(new[] { "Golf Hotel", "Main Resort", "Reef Hotel" }, Names(""));

        [Test]
        public void ASearchFindsEveryPlaceMainOnesThenNearest() =>
            Assert.AreEqual(new[] { "Golf Hotel", "Palm Hotel", "Reef Hotel" }, Names(" hoTEL"));

        [Test]
        public void EveryWordHasToFit()
        {
            Assert.AreEqual(new[] { "Reef Hotel" }, Names("hotel reef"));
            Assert.IsEmpty(Names("hotel volcano"));
        }
    }
}
