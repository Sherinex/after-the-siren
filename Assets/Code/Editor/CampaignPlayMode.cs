using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class CampaignPlayMode
{
    static CampaignPlayMode()
    {
        EditorApplication.delayCall += SetEntryPoint;
        EditorSceneManager.activeSceneChangedInEditMode += (_, _) => SetEntryPoint();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !Campaign.IsPreview) return;
            SessionState.EraseBool(Campaign.PreviewKey);
            EditorSceneManager.playModeStartScene = null;
            SetEntryPoint();
        };
    }

    [MenuItem("Tools/Wasteland/Play Level 3")]
    private static void PlayLevelThree()
    {
        var battle = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/SampleScene.unity");
        if (battle == null || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.playModeStartScene = battle;
        SessionState.SetBool(Campaign.PreviewKey, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/Wasteland/Play Level 3", true)]
    private static bool CanPreview() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static void SetEntryPoint()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Scene active = SceneManager.GetActiveScene();
        var front = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/CommandPost.unity");
        if (active.path == "Assets/Scenes/SampleScene.unity" || active.path == "Assets/Scenes/CommandPost.unity")
            EditorSceneManager.playModeStartScene = front;
        else if (EditorSceneManager.playModeStartScene == front)
            EditorSceneManager.playModeStartScene = null;
    }
}
