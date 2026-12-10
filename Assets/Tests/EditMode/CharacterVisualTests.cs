using Game.Characters;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CharacterVisualTests
    {
        [Test]
        public void FindHeadReturnsNullWhenModelHasNoHead()
        {
            var root = new GameObject("Model");
            new GameObject("Torso").transform.SetParent(root.transform);
            try { Assert.IsNull(CharacterVisual.FindHead(root)); }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void FindHeadFindsNestedHead()
        {
            var root = new GameObject("Model");
            var neck = new GameObject("Neck");
            neck.transform.SetParent(root.transform);
            var head = new GameObject("mixamorig:Head");
            head.transform.SetParent(neck.transform);
            try { Assert.AreSame(head.transform, CharacterVisual.FindHead(root)); }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
