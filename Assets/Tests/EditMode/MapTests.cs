using System.Collections.Generic;
using Game.UI;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Minimap, big map and route finder (D-159).</summary>
    public class MapTests
    {
        [TestCase(0f), TestCase(90f), TestCase(200f), TestCase(-45f)]
        public void WhatLiesAheadIsStraightUpOnTheMinimap(float heading)
        {
            var here = new Vector2(1200f, 900f);
            MapView view = MiniMap.ViewFrom(here, heading, 1.25f);
            Vector2 player = view.ToLocal(here);
            Assert.AreEqual(0f, player.x, 0.001f, "the arrow is in the middle from left to right");
            Assert.Less(player.y, 0f, "the arrow stays below the middle");
            Assert.Greater(player.y, -MiniMap.k_Size.y * 0.25f, "only just below it");

            Vector3 forward = Quaternion.Euler(0f, heading, 0f) * Vector3.forward, right = Quaternion.Euler(0f, heading, 0f) * Vector3.right;
            Vector2 ahead = view.ToLocal(here + new Vector2(forward.x, forward.z) * 50f) - player, beside = view.ToLocal(here + new Vector2(right.x, right.z) * 50f) - player;
            Assert.AreEqual(0f, ahead.x, 0.01f);
            Assert.AreEqual(62.5f, ahead.y, 0.01f);
            Assert.AreEqual(62.5f, beside.x, 0.01f, "what is on the right is on the right of the map");
        }

        [Test]
        public void MapPointsComeBackFromTheWindow()
        {
            var view = new MapView { Centre = new Vector2(2000f, 1500f), Scale = 0.7f, Turn = 33f, Size = new Vector2(400f, 300f), Anchor = new Vector2(10f, -40f) };
            var world = new Vector2(2150f, 1390f);
            Assert.Less(Vector2.Distance(world, view.ToWorld(view.ToLocal(world))), 0.01f);
        }

        [Test]
        public void FarGoalsStayAtTheEdgeInTheirDirection()
        {
            MapView view = MiniMap.ViewFrom(Vector2.zero, 0f, 1f);
            Vector2 edge = view.Clamp(view.ToLocal(new Vector2(3000f, 3000f)), 14f), way = edge - view.Anchor;
            Assert.IsTrue(view.Contains(edge, 13.9f));
            Assert.AreEqual(way.x, way.y, 0.01f, "north east stays north east");
        }

        [Test]
        public void TheWayFollowsRoadsAndAvoidsBuildingsAndWater()
        {
            const int w = 60, h = 40;
            var costs = new byte[w * h];
            for (int i = 0; i < costs.Length; i++) costs[i] = MapRoute.k_Wild;
            for (int x = 5; x <= 50; x++) costs[30 * w + x] = MapRoute.k_Road; // a road further north
            for (int y = 5; y <= 30; y++) costs[y * w + 5] = costs[y * w + 50] = MapRoute.k_Road;
            for (int y = 0; y < 28; y++) costs[y * w + 25] = MapRoute.k_Sea;   // water on the straight line
            List<Vector2> way = MapRoute.Find(costs, w, 5f, new Vector2(27f, 27f), new Vector2(252f, 27f));
            Assert.AreEqual(new Vector2(27f, 27f), way[0]);
            Assert.AreEqual(new Vector2(252f, 27f), way[way.Count - 1]);
            float north = 0f;
            foreach (Vector2 p in way) north = Mathf.Max(north, p.y);
            Assert.That(north, Is.InRange(145f, 160f), "it goes round by the road");
        }

        [Test]
        public void TheIslandMapHasTheBaseTheStoryAndTheShops()
        {
            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MapData>("Assets/_Game/Data/World/Map/MapData.asset");
            Assert.IsNotNull(data, "run tools/unity.sh map");
            Assert.IsNotNull(data.Map);
            Assert.IsNotNull(data.Icons);
            Assert.AreEqual(0, data.Costs.bytes.Length % data.CostWidth);
            Assert.AreEqual(1, data.Places.FindAll(p => p.Icon == MapIcon.Home).Count, "one base");
            Assert.IsTrue(data.Places.Exists(p => p.Icon == MapIcon.Casino && p.Story));
            Assert.IsTrue(data.Places.Exists(p => p.Icon == MapIcon.Hotel && p.Story));
            foreach (MapIcon icon in new[] { MapIcon.Supermarket, MapIcon.Clothes, MapIcon.Pharmacy, MapIcon.Restaurant, MapIcon.Metro, MapIcon.Fuel, MapIcon.Police, MapIcon.Hospital, MapIcon.Marina })
                Assert.IsTrue(data.Places.Exists(p => p.Icon == icon), icon.ToString());
            foreach (MapPlace place in data.Places) Assert.IsTrue(new Rect(Vector2.zero, data.WorldSize).Contains(place.World), place.Name);
        }

        [Test]
        public void ALineIsCutAtTheWindow()
        {
            Vector2 a = new Vector2(-100f, 0f), b = new Vector2(100f, 0f);
            Assert.IsTrue(MapRouteGraphic.Clip(ref a, ref b, new Vector2(20f, 10f)));
            Assert.AreEqual(-20f, a.x, 0.001f);
            Assert.AreEqual(20f, b.x, 0.001f);
            (a, b) = (new Vector2(-100f, 30f), new Vector2(100f, 30f));
            Assert.IsFalse(MapRouteGraphic.Clip(ref a, ref b, new Vector2(20f, 10f)));
        }

        [Test]
        public void TheCloseUpMapKeepsItsShapesInTheirCells()
        {
            var house = new MapShape { Sheet = MapSheet.Building, Paint = MapPaint.Shop, Level = 1, World = new Vector2(610f, 260f), Size = new Vector2(14.5f, 9f), Yaw = -120f };
            byte[] bytes = MapDetail.Write(new Vector2(1000f, 500f), new[] { house }, new[] { new MapTree { World = new Vector2(10f, 20f), Radius = 5f, Shade = 99 } },
                new[] { new MapLabel { Text = "Palm Avenue", World = new Vector2(990f, 490f), Yaw = 45f, Street = true } });
            var detail = new MapDetail(bytes);
            Assert.AreEqual(4, detail.Columns);
            MapShape back = detail.Read(2, 1).Shapes[0];
            Assert.Less(Vector2.Distance(house.World, back.World), 0.02f);
            Assert.Less(Vector2.Distance(house.Size, back.Size), 0.02f);
            Assert.AreEqual(-120f, back.Yaw, 0.01f);
            Assert.AreEqual(MapPaint.Shop, back.Paint);
            Assert.AreEqual(5f, detail.Read(0, 0).Trees[0].Radius, 0.05f);
            Assert.AreEqual("Palm Avenue", detail.Read(3, 1).Labels[0].Text);
            Assert.AreEqual(0, detail.Read(1, 0).Shapes.Count);
        }

        [Test]
        public void ZoomingInLoadsMoreAndZoomingOutDropsIt()
        {
            var data = UnityEditor.AssetDatabase.LoadAssetAtPath<MapData>("Assets/_Game/Data/World/Map/MapData.asset");
            Assert.IsNotNull(data.Detail, "run tools/unity.sh map");
            var root = new GameObject("Map", typeof(RectTransform), typeof(Canvas));
            try
            {
                var layer = new MapDetailLayer(new MapDetail(data.Detail.bytes), root.transform);
                var view = new MapView { Centre = new Vector2(2400f, 1000f), Scale = 0.6f, Size = new Vector2(1920f, 1080f) };
                layer.Show(view, Vector2.zero, 0f);
                Assert.AreEqual(0, layer.Count, "from afar the picture is enough");
                view.Scale = 2.5f;
                layer.Show(view, Vector2.zero, 0f);
                Assert.That(layer.Count, Is.InRange(1, 2), "a few cells per frame");
                Assert.IsTrue(layer.Loading);
                for (int i = 0; i < 40; i++) layer.Show(view, Vector2.zero, 0.02f);
                Assert.IsFalse(layer.Loading);
                int shapes = 0;
                foreach (MapShapeGraphic g in root.GetComponentsInChildren<MapShapeGraphic>()) shapes += g.Shapes.Count;
                Assert.Greater(shapes, 300, "streets and houses");
                Assert.IsNotEmpty(root.GetComponentsInChildren<MapTreeGraphic>());
                view.Scale = 0.6f;
                layer.Show(view, Vector2.zero, 0f);
                Assert.AreEqual(0, layer.Count);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
