using System.Collections.Generic;
using Game.EditorTools.World;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Poster, hoarding and banner artwork (D-150).</summary>
    public class PrintTests
    {
        [Test]
        public void EveryPrintHasItsOwnCellInsideTheAtlas()
        {
            var posters = new List<Rect>();
            var wide = new List<Rect>();
            for (int i = 0; i < 16; i++) { posters.Add(SignArt.Poster(i)); posters.Add(SignArt.Poster(i, true)); }
            for (int i = 0; i < 8; i++) wide.Add(SignArt.Hoarding(i));
            for (int i = 0; i < 4; i++) { wide.Add(SignArt.Hoarding(i, true)); wide.Add(SignArt.Banner(i, true)); }
            for (int i = 0; i < 12; i++) wide.Add(SignArt.Banner(i));
            foreach (List<Rect> atlas in new[] { posters, wide })
                for (int i = 0; i < atlas.Count; i++)
                {
                    Assert.That(atlas[i].xMin >= 0f && atlas[i].yMin >= 0f && atlas[i].xMax <= 1.0001f && atlas[i].yMax <= 1.0001f, $"cell {i} {atlas[i]}");
                    for (int j = 0; j < i; j++) Assert.That((atlas[i].center - atlas[j].center).sqrMagnitude, Is.GreaterThan(1e-5f), $"cells {i} and {j}");
                }
        }

        [Test]
        public void SomePrintsAreStainedAndSomeAreNot()
        {
            int stained = 0;
            for (int i = 0; i < 3000; i++) if (SignArt.Stained(i)) stained++;
            Assert.That(stained, Is.InRange(700, 1300));
        }
    }
}
