using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Меню Tools > Wasteland > Make Plots Same:
// убирает у площадок на сцене разные цвета, чтобы все выглядели как префаб Plot.
public static class PlotTools
{
    const string PlotPrefabPath = "Assets/Art/Prefabs/Plot.prefab";

    [MenuItem("Tools/Wasteland/Make Plots Same")]
    static void MakePlotsSame()
    {
        int count = 0;
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
        {
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sr.gameObject) != PlotPrefabPath) continue;
            SerializedObject so = new SerializedObject(sr);
            SerializedProperty color = so.FindProperty("m_Color");
            if (color != null && color.prefabOverride)
            {
                PrefabUtility.RevertPropertyOverride(color, InteractionMode.UserAction);
            }
            count++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Площадок выровнено: " + count + ". Не забудьте сохранить сцену (Ctrl+S).");
    }
}
