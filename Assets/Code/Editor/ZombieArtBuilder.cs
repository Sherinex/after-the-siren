using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Ставит спрайты зомби (вид сверху, смотрят вправо) в префаб Enemy.
// Картинки уже лежат в Assets/Art/Sprites/Zombie. Скрипт настраивает их импорт,
// кладёт первый кадр в SpriteRenderer, убирает красную покраску и добавляет ZombieAnimator.
// Коллайдер, Rigidbody2D и остальные скрипты не трогаются.
// Запуск: меню Tools > Wasteland > Build Zombie.
public static class ZombieArtBuilder
{
    const string Folder = "Assets/Art/Sprites/Zombie";
    const string PrefabPath = "Assets/Art/Prefabs/Enemy.prefab";
    const float TexelsPerUnit = 256f; // картинка 256x256 = 1 юнит в мире
    const int FramesPerSkin = 4;
    static readonly string[] Skins = { "Zombie_Green", "Zombie_Grey", "Zombie_Yellow" };

    [MenuItem("Tools/Wasteland/Build Zombie")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogWarning("Не найден префаб " + PrefabPath + ", зомби не обновлены.");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            // Корень префаба уменьшен (0.8), поэтому масштаб спрайтов подгоняем под него
            float scale = Mathf.Approximately(root.transform.localScale.x, 0f) ? 1f : root.transform.localScale.x;

            var frames = new List<Sprite>();
            foreach (string skin in Skins)
            {
                for (int f = 0; f < FramesPerSkin; f++)
                {
                    string path = Folder + "/" + skin + "_" + f + ".png";
                    Sprite sprite = WastelandCanvas.ImportSprite(path, TexelsPerUnit * scale, new Vector2(0.5f, 0.5f));
                    if (sprite == null)
                    {
                        Debug.LogWarning("Не найден спрайт " + path);
                        continue;
                    }
                    frames.Add(sprite);
                }
            }
            if (frames.Count == 0)
            {
                Debug.LogWarning("В папке " + Folder + " нет спрайтов зомби.");
                return;
            }

            var sr = root.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = frames[0];
                sr.color = Color.white; // раньше враг был покрашен в красный
            }

            var anim = root.GetComponent<ZombieAnimator>();
            if (anim == null) anim = root.AddComponent<ZombieAnimator>();

            var so = new SerializedObject(anim);
            SerializedProperty prop = so.FindProperty("frames");
            prop.arraySize = frames.Count;
            for (int i = 0; i < frames.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }
            so.FindProperty("framesPerSkin").intValue = FramesPerSkin;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("Зомби готовы: " + frames.Count + " кадров в префабе Enemy.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
