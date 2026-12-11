using System.Collections.Generic;
using System.IO;
using Game.Player;
using Game.Sky;
using Game.UI;
using Game.World;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Master spec milestone 4 systems in the Island scene (D-144): play area guard (estate gate, northern
    /// checkpoint, soft ocean boundary), day and night, weather with rain, and the island map on M.
    /// </summary>
    public static class IslandSystems
    {
        public const string k_MapPath = "Assets/_Game/Data/World/IslandMap.png";
        const string k_RainMaterial = "Assets/_Game/Data/World/M_Rain.mat";

        /// <summary>Estate bounds around the mansion slice, in slice local metres (the garage exit line is x 48).</summary>
        public static readonly Rect k_EstateLocal = Rect.MinMaxRect(-50f, -45f, 64f, 52f);

        /// <summary>Quarantine line: open sea beyond this world rect is off limits.</summary>
        public static readonly Rect k_OceanLimit = Rect.MinMaxRect(80f, 80f, WorldGrid.k_SizeX - 80f, WorldGrid.k_SizeZ - 80f);

        public static void Build(WorldPlan plan, FirstPersonController player, Vector3 sliceOrigin)
        {
            var root = new GameObject("Island Systems");
            Rect estate = k_EstateLocal;
            estate.position += new Vector2(sliceOrigin.x, sliceOrigin.z);
            root.AddComponent<PlayAreaGuard>().Configure(player.transform, k_OceanLimit, estate, DistrictMap.NorthernZone);

            Light sun = RenderSettings.sun;
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.65f, 0.9f);
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            moon.transform.SetParent(root.transform, true);
            var cycle = root.AddComponent<DayNightCycle>();
            cycle.Configure(sun, moon, 8f, 48f);

            root.AddComponent<WeatherSystem>().Configure(cycle, Rain(root.transform), WorldBuilder.k_Seed);

            var pins = new List<MapPin>();
            foreach (Location l in plan.Locations) pins.Add(new MapPin { Label = l.Name, World = new Vector2(l.Position.x, l.Position.z) });
            root.AddComponent<IslandMapScreen>().Configure(MapTexture(plan), new Vector2(WorldGrid.k_SizeX, WorldGrid.k_SizeZ), player, pins);
        }

        static Texture2D MapTexture(WorldPlan plan)
        {
            Texture2D texture = IslandPreview.Render(plan, 5, true, out _);
            Directory.CreateDirectory(Path.GetDirectoryName(k_MapPath)!);
            File.WriteAllBytes(k_MapPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(k_MapPath);
            if (AssetImporter.GetAtPath(k_MapPath) is TextureImporter importer)
            {
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(k_MapPath);
        }

        /// <summary>Rain streaks in a 60 m box that the weather system moves with the camera.</summary>
        static ParticleSystem Rain(Transform parent)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = rain.main;
            main.playOnAwake = false;
            main.startLifetime = 1.2f;
            main.startSpeed = 22f;
            main.startSize3D = true;
            main.startSizeX = 0.03f;
            main.startSizeY = 0.7f;
            main.startSizeZ = 0.03f;
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.35f);
            main.maxParticles = 6000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.ShapeModule shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(60f, 60f, 1f);
            ParticleSystem.EmissionModule emission = rain.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.03f;
            renderer.lengthScale = 1f;
            var material = AssetDatabase.LoadAssetAtPath<Material>(k_RainMaterial);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
                material.SetFloat("_Surface", 1f);
                material.SetColor("_BaseColor", new Color(0.8f, 0.85f, 0.95f, 0.4f));
                AssetDatabase.CreateAsset(material, k_RainMaterial);
            }
            renderer.sharedMaterial = material;
            return rain;
        }
    }
}
