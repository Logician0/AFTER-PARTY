using Game.World;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Takes the furnished storeys out of a scene on its way into a build or into play mode (D-157). The scene file keeps
    /// them, so light bake, NavMesh, audits and screenshots see whole buildings; the game loads them near the player.
    /// </summary>
    sealed class InteriorSceneStrip : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            int storeys = 0, buildings = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (BuildingInterior building in root.GetComponentsInChildren<BuildingInterior>(true))
            {
                storeys += building.Strip();
                buildings++;
            }
            if (buildings > 0) Debug.Log($"[InteriorSceneStrip] {scene.name}: {storeys} storeys of {buildings} buildings load near the player");
        }
    }
}
