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

            var weather = root.AddComponent<WeatherSystem>();
            weather.Configure(cycle, Rain(root.transform), WorldBuilder.k_Seed);
            root.AddComponent<ColdClimate>().Configure(player, weather, Snowfall(root.transform), Breath(root.transform),
                NatureAssets.Texture("Assets/_Game/Art/World/Snow/T_FrostEdge.png", false, true, 2048));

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

        /// <summary>Snowflakes drifting down in a 36 m box round the camera; they end on whatever they touch, so none fall indoors.</summary>
        static ParticleSystem Snowfall(Transform parent)
        {
            ParticleSystem snow = Particles(parent, "Snowfall", "M_Snowflakes", "Assets/_Game/Art/World/Snow/T_Snowflakes.png", new Color(0.95f, 0.97f, 1f, 0.95f));
            snow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem.MainModule main = snow.main;
            main.startLifetime = 9f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.055f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 9000;
            ParticleSystem.ShapeModule shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 36f, 4f);
            ParticleSystem.VelocityOverLifetimeModule wind = snow.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            wind.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            wind.z = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
            ParticleSystem.NoiseModule drift = snow.noise;
            drift.enabled = true;
            drift.strength = 0.55f;
            drift.frequency = 0.35f;
            drift.quality = ParticleSystemNoiseQuality.Low;
            ParticleSystem.RotationOverLifetimeModule turn = snow.rotationOverLifetime;
            turn.enabled = true;
            turn.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            ParticleSystem.CollisionModule hit = snow.collision;
            hit.enabled = true;
            hit.type = ParticleSystemCollisionType.World;
            hit.mode = ParticleSystemCollisionMode.Collision3D;
            hit.quality = ParticleSystemCollisionQuality.Low; // cached voxels: static ground and roofs
            hit.voxelSize = 0.5f;
            hit.lifetimeLoss = 1f;
            ParticleSystem.TextureSheetAnimationModule sheet = snow.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            return snow;
        }

        /// <summary>A puff of breath; ColdClimate emits it every few seconds.</summary>
        static ParticleSystem Breath(Transform parent)
        {
            ParticleSystem breath = Particles(parent, "Breath", "M_Breath", "Assets/_Game/Art/World/Water/T_SoftDot.png", new Color(1f, 1f, 1f, 0.1f));
            ParticleSystem.MainModule main = breath.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.maxParticles = 40;
            ParticleSystem.ShapeModule shape = breath.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.02f;
            ParticleSystem.SizeOverLifetimeModule grow = breath.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1.8f));
            ParticleSystem.ColorOverLifetimeModule fade = breath.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            return breath;
        }

        static ParticleSystem Particles(Transform parent, string name, string materialName, string texture, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.startColor = colour;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = WaterfallBuilder.SoftMaterial($"Assets/_Game/Data/World/{materialName}.mat", texture, 512);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.maxParticleSize = 0.2f;
            return system;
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
