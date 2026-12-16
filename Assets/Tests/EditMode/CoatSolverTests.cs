using System.Diagnostics;
using Game.Characters;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public class CoatSolverTests
    {
        const int k_Chains = 10, k_Points = 4;
        const float k_Frame = 1f / 60f;

        static Vector3[] Skirt(Vector3 offset)
        {
            var rest = new Vector3[k_Chains * k_Points];
            for (int c = 0; c < k_Chains; c++)
                for (int j = 0; j < k_Points; j++)
                    rest[c * k_Points + j] = offset + Quaternion.Euler(0f, 36f * c, 0f) * Vector3.forward * 0.16f + Vector3.up * (0.9f - 0.088f * j);
            return rest;
        }

        static Vector3[] Outward()
        {
            var o = new Vector3[k_Chains];
            for (int c = 0; c < k_Chains; c++) o[c] = Quaternion.Euler(0f, 36f * c, 0f) * Vector3.forward;
            return o;
        }

        static bool[] Joined()
        {
            var j = new bool[k_Chains];
            for (int c = 0; c < k_Chains; c++) j[c] = c != 4 && c != 9;
            return j;
        }

        static CoatSolver.Leg[] Leg(Vector3 knee) => new[]
        {
            new CoatSolver.Leg { From = new Vector3(0f, 0.9f, 0f), To = knee, FromRadius = 0.12f, ToRadius = 0.1f }
        };

        [Test]
        public void ClothLagsBehindAStartAndCatchesUp()
        {
            Vector3[] rest = Skirt(Vector3.zero);
            var solver = new CoatSolver(rest, k_Points, Joined());
            solver.Reset(rest);
            CoatSolver.Leg[] none = new CoatSolver.Leg[0];
            float lag = 0f, step = 1.5f * k_Frame; // sets off at 1.5 metres a second
            Vector3 at = Vector3.zero;
            Vector3[] before = rest;
            for (int f = 0; f < 240; f++)
            {
                // The hips travel, but the cloth is not told: that is what a lurch of the hips looks like.
                at += Vector3.forward * (f < 20 ? step : 0f);
                Vector3[] now = Skirt(at);
                solver.Simulate(before, now, none, none, Outward(), Vector3.zero, k_Frame);
                before = now;
                if (f < 20) lag = Mathf.Max(lag, now[3].z - solver.Points[3].z);
            }
            Assert.Greater(lag, 0.03f, "the hem should trail when the body sets off");
            Assert.Less(Mathf.Abs(before[3].z - solver.Points[3].z), 0.03f, "and settle again");
        }

        [Test]
        public void ClothNeverStretchesAndNoLegComesThrough()
        {
            Vector3[] rest = Skirt(Vector3.zero);
            var solver = new CoatSolver(rest, k_Points, Joined());
            solver.Reset(rest);
            CoatSolver.Leg[] before = Leg(new Vector3(0f, 0.45f, 0f));
            for (int f = 0; f < 120; f++)
            {
                float lift = Mathf.Sin(f * 0.1f);
                CoatSolver.Leg[] now = Leg(new Vector3(0f, 0.5f + 0.1f * Mathf.Abs(lift), 0.35f * lift));
                solver.Simulate(rest, rest, before, now, Outward(), Vector3.zero, k_Frame);
                before = now;
                for (int i = 0; i < rest.Length; i++)
                {
                    if (i % k_Points == 0) continue;
                    Assert.AreEqual(0.088f, Vector3.Distance(solver.Points[i], solver.Points[i - 1]), 0.001f, $"cloth length, frame {f}");
                }
                // The front of the coat stays in front of the leg's middle line at its own height.
                Vector3 hem = solver.Points[3];
                Vector3 thigh = Vector3.Lerp(now[0].From, now[0].To, Mathf.InverseLerp(now[0].From.y, now[0].To.y, hem.y));
                Assert.Greater(hem.z, thigh.z, $"leg through the front of the coat, frame {f}");
            }
        }

        [Test]
        public void CoatIsCheap()
        {
            Vector3[] rest = Skirt(Vector3.zero);
            var solver = new CoatSolver(rest, k_Points, Joined());
            solver.Reset(rest);
            CoatSolver.Leg one = Leg(new Vector3(0f, 0.45f, 0f))[0];
            var legs = new[] { one, one, one, one };
            Vector3[] outward = Outward();
            solver.Simulate(rest, rest, legs, legs, outward, Vector3.zero, k_Frame);
            var watch = Stopwatch.StartNew();
            for (int f = 0; f < 300; f++) solver.Simulate(rest, rest, legs, legs, outward, Vector3.zero, k_Frame);
            double ms = watch.Elapsed.TotalMilliseconds / 300;
            TestContext.WriteLine($"one coat, one frame: {ms:F3} ms");
            Assert.Less(ms, 3.0);
        }
    }
}
