using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.EditorTools.Characters
{
    /// <summary>
    /// The crawling zombies' animator, made from the project's own clips (tools/art/blender_crawler_anims.py). It takes
    /// the same parameters as the walkers' one, so every zombie outfit can use it.
    /// </summary>
    public static class CrawlerAssets
    {
        const string k_Clips = "Assets/_Game/Art/Characters/Animations/ZMB_Crawl.fbx";
        const string k_Rest = "Assets/_Game/Art/Characters/Animations/ZMB_Crawl_Rest.fbx";
        const string k_Controller = "Assets/_Game/Resources/AC_Crawler.controller";

        [MenuItem("Game/Characters/Build Crawler Animator")]
        public static void Build()
        {
            ZombieAssets.ConfigureHumanoid(k_Rest, animations: false);
            ZombieAssets.ConfigureHumanoid(k_Clips, animations: true, AssetDatabase.LoadAssetAtPath<Avatar>(k_Rest));
            AssetDatabase.DeleteAsset(k_Controller);
            AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(k_Controller);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Dancing", AnimatorControllerParameterType.Bool);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            c.AddParameter("GaitPhase", AnimatorControllerParameterType.Float);
            c.AddParameter(new AnimatorControllerParameter { name = "GaitRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            AnimatorState move = c.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Crawl_Idle_Loop"), 0f);
            tree.AddChild(Clip("Crawl_Fwd_Loop"), Game.AI.ZombieGait.k_CrawlerSpeed);
            move.speedParameter = "GaitRate";
            move.speedParameterActive = true;
            move.cycleOffsetParameter = "GaitPhase";
            move.cycleOffsetParameterActive = true;
            AnimatorStateMachine sm = c.layers[0].stateMachine;
            sm.defaultState = move;

            AnimatorState attack = sm.AddState("Attack");
            attack.motion = Clip("Crawl_Attack");
            AnimatorStateTransition toAttack = move.AddTransition(attack);
            toAttack.hasExitTime = false;
            toAttack.duration = 0.1f;
            toAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            Return(attack, move);

            AnimatorState hit = sm.AddState("Hit");
            hit.motion = Clip("Crawl_Hit");
            AnimatorStateTransition toHit = sm.AddAnyStateTransition(hit);
            toHit.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            toHit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            toHit.duration = 0.08f;
            Return(hit, move);

            AnimatorState death = sm.AddState("Death");
            death.motion = Clip("Crawl_Death");
            AnimatorStateTransition toDeath = sm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.duration = 0.12f;
            toDeath.canTransitionToSelf = false;
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            Debug.Log("[CrawlerAssets] crawler animator built");
        }

        static void Return(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = 0.9f;
            t.duration = 0.2f;
        }

        static AnimationClip Clip(string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(k_Clips).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
            if (clip == null) throw new FileNotFoundException("[CrawlerAssets] Missing clip " + name + " (run tools/art/blender_crawler_anims.py)");
            return clip;
        }
    }
}
