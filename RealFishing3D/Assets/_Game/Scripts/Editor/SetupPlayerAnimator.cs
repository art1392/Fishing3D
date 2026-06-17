using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;

public static class SetupPlayerAnimator
{
    [MenuItem("Tools/Setup Player Animator")]
    public static void Setup()
    {
        string modelPath = "Assets/_Game/Models/Y Bot.fbx";
        string[] animClips = new[] { "Idle", "Walking", "Walking Backwards", "Walk Strafe Left", "Walk Strafe Right" };

        var go = AssetDatabase.LoadMainAssetAtPath(modelPath) as GameObject;
        if (go == null) { Debug.LogError("Y Bot not found at " + modelPath); return; }
        var avatar = AssetDatabase.LoadAllAssetRepresentationsAtPath(modelPath).FirstOrDefault(a => a is Avatar) as Avatar;
        if (avatar == null) { Debug.LogError("Avatar not found in Y Bot"); return; }

        var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(
            "Assets/_Game/Animations/PlayerController.controller") as UnityEditor.Animations.AnimatorController;
        if (controller == null) { Debug.LogError("Failed to create controller"); return; }

        controller.AddParameter("SpeedZ", AnimatorControllerParameterType.Float);
        controller.AddParameter("SpeedX", AnimatorControllerParameterType.Float);

        var sm = controller.layers[0].stateMachine;

        var blendTree = new BlendTree();
        AssetDatabase.AddObjectToAsset(blendTree, controller);
        blendTree.name = "Locomotion";
        blendTree.blendType = BlendTreeType.SimpleDirectional2D;
        blendTree.blendParameter = "SpeedZ";
        blendTree.blendParameterY = "SpeedX";

        var motions = new[] {
            (clip: "Idle",              posZ: 0f,  posX: 0f),
            (clip: "Walking",           posZ: 1f,  posX: 0f),
            (clip: "Walking Backwards", posZ: -1f, posX: 0f),
            (clip: "Walk Strafe Left",  posZ: 0f,  posX: -1f),
            (clip: "Walk Strafe Right", posZ: 0f,  posX: 1f),
        };

        var childMotions = new ChildMotion[5];
        for (int i = 0; i < 5; i++)
        {
            string path = $"Assets/_Game/Models/{motions[i].clip}.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).FirstOrDefault(a => a is AnimationClip) as AnimationClip;
            if (clip == null) { Debug.LogError($"Animation not found: {path}"); return; }
            childMotions[i] = new ChildMotion
            {
                motion = clip,
                position = new Vector2(motions[i].posX, motions[i].posZ),
                timeScale = 1f
            };
        }
        blendTree.children = childMotions;

        var state = sm.AddState(blendTree.name);
        state.motion = blendTree;
        sm.defaultState = state;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Player Animator setup complete!");
    }
}
