using UnityEngine;

namespace Game.Dev
{
    /// <summary>
    /// Development only test ground for the protagonist's movement and animation (D-163). Not in any build list.
    /// Laid out from the spawn point (0,0,0) facing +Z: a measured lane with a mark every metre and a numbered post every
    /// five; ramps of 10, 20, 30 and 40 degrees; two stairs; a low ceiling that needs a crouch; steps and boxes of known
    /// heights; a doorway; and walls, pillars and a narrow corridor to test the camera against.
    /// </summary>
    public static class AnimationTestArena
    {
        static Material s_Grey, s_Dark, s_Mark, s_Orange, s_Blue;

        public static GameObject Build(Transform parent)
        {
            var root = new GameObject("AnimationTestArena");
            root.transform.SetParent(parent, false);
            s_Grey = Lit(new Color(0.62f, 0.62f, 0.6f));
            s_Dark = Lit(new Color(0.3f, 0.31f, 0.33f));
            s_Mark = Lit(new Color(0.95f, 0.95f, 0.92f));
            s_Orange = Lit(new Color(0.95f, 0.5f, 0.15f));
            s_Blue = Lit(new Color(0.25f, 0.45f, 0.8f));
            Transform t = root.transform;

            Box(t, "Floor", new Vector3(0f, -0.05f, 10f), new Vector3(80f, 0.1f, 80f), s_Grey);
            // Measured lane: a line every metre, a post with its number every five.
            for (int m = 0; m <= 30; m++)
            {
                Box(t, $"Mark {m} m", new Vector3(0f, 0.002f, m), new Vector3(m % 5 == 0 ? 2.4f : 1.2f, 0.004f, 0.04f), s_Mark);
                if (m % 5 != 0) continue;
                Box(t, $"Post {m} m", new Vector3(-1.6f, 0.6f, m), new Vector3(0.12f, 1.2f, 0.12f), s_Orange);
                Label(t, m + " m", new Vector3(-1.6f, 1.45f, m));
            }

            // Ramps along x = 7..19, from z = 4, each 3 m wide, rising 1.5 m then a flat top.
            float[] slopes = { 10f, 20f, 30f, 40f };
            for (int i = 0; i < slopes.Length; i++)
            {
                float x = 7f + i * 4f, rise = 1.5f, run = rise / Mathf.Tan(slopes[i] * Mathf.Deg2Rad);
                float length = Mathf.Sqrt(run * run + rise * rise);
                GameObject ramp = Box(t, $"Ramp {slopes[i]:0} deg", new Vector3(x, rise * 0.5f - 0.05f, 4f + run * 0.5f), new Vector3(3f, 0.1f, length), i % 2 == 0 ? s_Blue : s_Dark);
                ramp.transform.rotation = Quaternion.Euler(-slopes[i], 0f, 0f);
                Box(t, $"Ramp {slopes[i]:0} top", new Vector3(x, rise * 0.5f - 0.05f, 4f + run + 1.5f), new Vector3(3f, rise, 3f), s_Grey);
                Label(t, slopes[i].ToString("0") + " deg", new Vector3(x, 0.6f, 3.2f));
            }

            // Stairs at x = -7: ordinary (17 cm by 30 cm) and steep (22 cm by 24 cm), ten steps each.
            Stairs(t, "Stairs normal", new Vector3(-7f, 0f, 4f), 0.17f, 0.30f);
            Stairs(t, "Stairs steep", new Vector3(-11f, 0f, 4f), 0.22f, 0.24f);

            // Low ceiling at x = -16: 1.4 m clear, 6 m long, crouch to pass.
            Box(t, "Low ceiling", new Vector3(-16f, 1.5f, 7f), new Vector3(3f, 0.2f, 6f), s_Dark);
            Box(t, "Low ceiling wall L", new Vector3(-17.6f, 0.8f, 7f), new Vector3(0.2f, 1.6f, 6f), s_Grey);
            Box(t, "Low ceiling wall R", new Vector3(-14.4f, 0.8f, 7f), new Vector3(0.2f, 1.6f, 6f), s_Grey);
            Label(t, "1.4 m", new Vector3(-16f, 1.9f, 3.8f));

            // Steps and boxes of known heights at x = 24.
            float[] heights = { 0.15f, 0.3f, 0.5f, 1.0f, 1.5f };
            for (int i = 0; i < heights.Length; i++)
            {
                Box(t, $"Box {heights[i]:0.00} m", new Vector3(24f, heights[i] * 0.5f, 3f + i * 3f), new Vector3(1.5f, heights[i], 1.5f), s_Orange);
                Label(t, heights[i].ToString("0.00") + " m", new Vector3(24f, heights[i] + 0.35f, 3f + i * 3f));
            }

            // Doorway (1.0 m by 2.1 m) behind the spawn, and walls, pillars and a narrow corridor for the camera.
            Box(t, "Door wall L", new Vector3(-3f, 1.4f, -6f), new Vector3(5f, 2.8f, 0.2f), s_Grey);
            Box(t, "Door wall R", new Vector3(3f, 1.4f, -6f), new Vector3(5f, 2.8f, 0.2f), s_Grey);
            Box(t, "Door head", new Vector3(0f, 2.45f, -6f), new Vector3(1f, 0.7f, 0.2f), s_Grey);
            for (int i = 0; i < 4; i++)
                Box(t, $"Pillar {i}", new Vector3(-4f + i * 2.7f, 1.5f, -12f), new Vector3(0.5f, 3f, 0.5f), s_Dark);
            Box(t, "Corridor wall L", new Vector3(-0.6f, 1.4f, -20f), new Vector3(0.2f, 2.8f, 8f), s_Blue);
            Box(t, "Corridor wall R", new Vector3(0.6f, 1.4f, -20f), new Vector3(0.2f, 2.8f, 8f), s_Blue);
            Box(t, "Corner wall", new Vector3(6f, 1.5f, -18f), new Vector3(6f, 3f, 0.3f), s_Dark);
            Box(t, "Corner wall 2", new Vector3(3.15f, 1.5f, -20.5f), new Vector3(0.3f, 3f, 5f), s_Dark);
            Label(t, "1.0 m corridor", new Vector3(0f, 3.1f, -16f));
            return root;
        }

        static void Stairs(Transform parent, string name, Vector3 start, float rise, float run)
        {
            for (int i = 0; i < 10; i++)
            {
                float h = rise * (i + 1);
                Box(parent, $"{name} {i + 1}", start + new Vector3(0f, h * 0.5f, run * (i + 0.5f)), new Vector3(2.5f, h, run), i % 2 == 0 ? s_Grey : s_Dark);
            }
            Box(parent, name + " top", start + new Vector3(0f, rise * 5f, run * 10f + 1f), new Vector3(2.5f, rise * 10f, 2f), s_Grey);
            Label(parent, $"{rise * 100f:0} cm", start + new Vector3(0f, 0.7f, -0.8f));
        }

        static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.isStatic = true;
            return go;
        }

        static void Label(Transform parent, string text, Vector3 position)
        {
            var go = new GameObject("Label " + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.AddComponent<Billboard>();
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.fontSize = 64;
            mesh.characterSize = 0.05f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.color = Color.black;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
        }

        static Material Lit(Color colour)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", 0.2f);
            return m;
        }

        /// <summary>Turns a label to face the main camera.</summary>
        sealed class Billboard : MonoBehaviour
        {
            void LateUpdate()
            {
                Camera c = Camera.main;
                if (c != null) transform.rotation = Quaternion.LookRotation(transform.position - c.transform.position);
            }
        }
    }
}
