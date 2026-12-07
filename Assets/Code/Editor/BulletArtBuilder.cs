using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Ставит спрайт пули, вспышку выстрела и эффект попадания.
// Картинки уже лежат в Assets/Art/Sprites/Bullet. Скрипт:
//  1) настраивает импорт картинок;
//  2) создаёт префабы MuzzleFlash и HitEffect в Assets/Art/Prefabs;
//  3) ставит спрайт в префаб Bullet и подключает к нему HitEffect;
//  4) подключает MuzzleFlash к префабу Turret.
// Коллайдеры, Rigidbody2D, урон и скорость не трогаются.
// Запуск: меню Tools > Wasteland > Build Bullet FX.
public static class BulletArtBuilder
{
    const string Folder = "Assets/Art/Sprites/Bullet";
    const string PrefabFolder = "Assets/Art/Prefabs";
    const string BulletPath = PrefabFolder + "/Bullet.prefab";
    const string TurretPath = PrefabFolder + "/Turret.prefab";
    const string FlashPath = PrefabFolder + "/MuzzleFlash.prefab";
    const string HitPath = PrefabFolder + "/HitEffect.prefab";
    const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    const float TexelsPerUnit = 512f; // картинки нарисованы с разрешением 512 точек на юнит
    const float HitScale = 1.35f;      // во сколько раз увеличить эффект попадания
    const int FlashOrder = 11;         // пуля = 10, вспышка поверх неё
    const int HitOrder = 20;           // попадание поверх всего на слое Turrets

    [MenuItem("Tools/Wasteland/Build Bullet FX")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BulletPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(TurretPath) == null)
        {
            Debug.LogWarning("Не найден префаб Bullet или Turret в " + PrefabFolder + ", ничего не изменено.");
            return;
        }

        // Слой сортировки и материал берём у пули, чтобы эффекты были поверх карты
        int sortingLayer = 0;
        Material lit = null;
        var bulletAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPath);
        var bulletSr = bulletAsset.GetComponent<SpriteRenderer>();
        if (bulletSr != null)
        {
            sortingLayer = bulletSr.sortingLayerID;
            lit = bulletSr.sharedMaterial;
        }
        // Вспышки светятся сами, поэтому им лучше материал без освещения
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
        Material fxMaterial = unlit != null ? unlit : lit;

        // 1. Картинки
        GameObject bulletRoot = PrefabUtility.LoadPrefabContents(BulletPath);
        float bulletScale = Mathf.Approximately(bulletRoot.transform.localScale.x, 0f) ? 1f : bulletRoot.transform.localScale.x;
        PrefabUtility.UnloadPrefabContents(bulletRoot);

        Sprite bulletSprite = WastelandCanvas.ImportSprite(Folder + "/Bullet.png", TexelsPerUnit * bulletScale, new Vector2(0.17f / 0.26f, 0.5f));
        List<Sprite> flashFrames = LoadFrames("MuzzleFlash", 3, TexelsPerUnit, new Vector2(0.5f, 0.03f / 0.26f));
        List<Sprite> hitFrames = LoadFrames("HitEffect", 6, TexelsPerUnit / HitScale, new Vector2(0.5f, 0.5f));
        if (bulletSprite == null || flashFrames.Count == 0 || hitFrames.Count == 0)
        {
            Debug.LogWarning("Не все картинки найдены в " + Folder + ", ничего не изменено.");
            return;
        }

        // 2. Префабы эффектов
        GameObject flashPrefab = MakeEffect("MuzzleFlash", FlashPath, flashFrames, 30f, false, sortingLayer, FlashOrder, fxMaterial);
        GameObject hitPrefab = MakeEffect("HitEffect", HitPath, hitFrames, 18f, true, sortingLayer, HitOrder, fxMaterial);

        // 3. Пуля
        GameObject root = PrefabUtility.LoadPrefabContents(BulletPath);
        try
        {
            var sr = root.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.sprite = bulletSprite;
                sr.color = Color.white; // раньше пуля была покрашена в жёлтый
            }
            var bullet = root.GetComponent<Bullet>();
            if (bullet != null) SetReference(bullet, "hitEffectPrefab", hitPrefab);
            PrefabUtility.SaveAsPrefabAsset(root, BulletPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 4. Турель
        root = PrefabUtility.LoadPrefabContents(TurretPath);
        try
        {
            var turret = root.GetComponent<Turret>();
            if (turret != null) SetReference(turret, "muzzleFlashPrefab", flashPrefab);
            PrefabUtility.SaveAsPrefabAsset(root, TurretPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Пуля, вспышка выстрела и попадание готовы.");
    }

    static List<Sprite> LoadFrames(string name, int count, float ppu, Vector2 pivot)
    {
        var frames = new List<Sprite>();
        for (int i = 0; i < count; i++)
        {
            string path = Folder + "/" + name + "_" + i + ".png";
            Sprite sprite = WastelandCanvas.ImportSprite(path, ppu, pivot);
            if (sprite == null)
            {
                Debug.LogWarning("Не найден спрайт " + path);
                continue;
            }
            frames.Add(sprite);
        }
        return frames;
    }

    static GameObject MakeEffect(string name, string path, List<Sprite> frames, float fps, bool randomFlip,
                                 int sortingLayer, int order, Material material)
    {
        var go = new GameObject(name);
        try
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.sortingLayerID = sortingLayer;
            sr.sortingOrder = order;
            if (material != null) sr.sharedMaterial = material;

            var fx = go.AddComponent<SpriteEffect>();
            var so = new SerializedObject(fx);
            SerializedProperty prop = so.FindProperty("frames");
            prop.arraySize = frames.Count;
            for (int i = 0; i < frames.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }
            so.FindProperty("framesPerSecond").floatValue = fps;
            so.FindProperty("randomFlip").boolValue = randomFlip;
            so.ApplyModifiedPropertiesWithoutUndo();

            return PrefabUtility.SaveAsPrefabAsset(go, path);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    static void SetReference(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty prop = so.FindProperty(field);
        if (prop == null)
        {
            Debug.LogWarning("У " + target.GetType().Name + " нет поля " + field + ". Обновлены ли скрипты?");
            return;
        }
        prop.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
