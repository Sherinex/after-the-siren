using System.IO;
using UnityEditor;
using UnityEngine;
using static WastelandCanvas;

// Рисует турель-пулемёт (вид сверху) и ставит спрайты в префаб Turret.
// Основание: кольцо мешков с песком и стальная плита. Пушка: спаренный пулемёт с коробом патронов.
// Запуск: меню Tools > Wasteland > Build Turret (также вызывается из Build Map).
public static class TurretArtBuilder
{
    const string Folder = "Assets/Art/Sprites/Turret";
    const string BasePath = Folder + "/TurretBase.png";
    const string GunPath = Folder + "/TurretGun.png";
    const string PrefabPath = "Assets/Art/Prefabs/Turret.prefab";
    const float TexelsPerUnit = 256f;   // разрешение спрайтов турели
    const float MuzzleY = 0.58f;        // кончик стволов (отсюда вылетают пули)
    const float Outline = 0.014f;

    static readonly Color Sand = Rgb(150, 132, 96), SandDark = Rgb(136, 118, 84), SandOutline = Rgb(70, 58, 42);
    static readonly Color Steel = Rgb(74, 78, 80), SteelLight = Rgb(104, 108, 110), SteelOutline = Rgb(34, 36, 38);
    static readonly Color Olive = Rgb(88, 98, 66), OliveLight = Rgb(110, 122, 82), OliveOutline = Rgb(36, 40, 28);
    static readonly Color Ammo = Rgb(118, 98, 58), Brass = Rgb(200, 164, 84);
    static readonly Color Barrel = Rgb(64, 66, 68), Muzzle = Rgb(40, 40, 42);
    static readonly Color Shadow = new Color(0.08f, 0.05f, 0.03f, 1f);

    [MenuItem("Tools/Wasteland/Build Turret")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogWarning("Не найден префаб " + PrefabPath + ", турель не обновлена.");
            return;
        }

        Directory.CreateDirectory(Folder);
        DrawBase().Save(BasePath);
        DrawGun().Save(GunPath);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            // Корень префаба уменьшен, поэтому масштаб спрайтов подгоняем под него
            float scale = Mathf.Approximately(root.transform.localScale.x, 0f) ? 1f : root.transform.localScale.x;
            Sprite baseSprite = ImportSprite(BasePath, TexelsPerUnit * scale, new Vector2(0.5f, 0.5f));
            Sprite gunSprite = ImportSprite(GunPath, TexelsPerUnit * scale, new Vector2(0.5f, 0.2f / 0.82f));

            Transform baseT = root.transform.Find("Base");
            Transform rotate = root.transform.Find("RotatePoint");
            Transform gun = rotate != null ? rotate.Find("Gun") : null;

            if (baseT != null) baseT.GetComponent<SpriteRenderer>().sprite = baseSprite;
            if (gun != null)
            {
                gun.GetComponent<SpriteRenderer>().sprite = gunSprite;
                gun.localPosition = Vector3.zero;
                gun.localRotation = Quaternion.identity;
                gun.localScale = Vector3.one;
            }

            SetupFiringPoint(root, rotate, gun, scale);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // Точка вылета пуль на кончике стволов
    static void SetupFiringPoint(GameObject root, Transform rotate, Transform gun, float scale)
    {
        var turret = root.GetComponent<Turret>();
        if (turret == null || rotate == null) return;

        var so = new SerializedObject(turret);
        SerializedProperty prop = so.FindProperty("firingPoint");
        if (prop == null) return;

        var firingPoint = prop.objectReferenceValue as Transform;
        if (firingPoint == null)
        {
            firingPoint = new GameObject("FiringPoint").transform;
            firingPoint.SetParent(rotate, false);
            prop.objectReferenceValue = firingPoint;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        if (firingPoint.parent == rotate || firingPoint.parent == gun)
        {
            firingPoint.localPosition = new Vector3(0f, MuzzleY / scale, 0f);
        }
    }

    static WastelandCanvas DrawBase()
    {
        var c = new WastelandCanvas(new Vector2(-0.4f, -0.4f), new Vector2(0.8f, 0.8f), TexelsPerUnit, Color.clear);
        c.Fill(Vector2.zero, 0.4f, p => Circle(p, new Vector2(0.03f, -0.04f), 0.36f), Shadow, 0.3f);

        // Кольцо мешков с песком
        const int bags = 10;
        for (int i = 0; i < bags; i++)
        {
            float a = i * Mathf.PI * 2f / bags;
            Vector2 pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.29f;
            float angle = a + Mathf.PI * 0.5f;
            Vector2 half = new Vector2(0.085f, 0.048f);
            c.Fill(pos, 0.12f, p => Box(p, pos, half, 0.045f, angle) - Outline, SandOutline);
            c.Fill(pos, 0.12f, p => Box(p, pos, half, 0.045f, angle), i % 2 == 0 ? Sand : SandDark);
        }

        // Стальная восьмиугольная плита с болтами
        Sdf plate = p => Mathf.Max(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), (Mathf.Abs(p.x) + Mathf.Abs(p.y)) * 0.7071f) - 0.19f;
        c.Fill(Vector2.zero, 0.25f, p => plate(p) - Outline, SteelOutline);
        c.Fill(Vector2.zero, 0.25f, plate, Steel);
        foreach (Vector2 d in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
        {
            Vector2 bolt = d * 0.1f;
            c.Fill(bolt, 0.03f, p => Circle(p, bolt, 0.014f), SteelLight);
        }
        return c;
    }

    // Пулемёт смотрит вверх (+Y), центр вращения в (0, 0)
    static WastelandCanvas DrawGun()
    {
        var c = new WastelandCanvas(new Vector2(-0.22f, -0.2f), new Vector2(0.44f, 0.82f), TexelsPerUnit, Color.clear);

        // Поворотное кольцо
        c.Fill(Vector2.zero, 0.16f, p => Circle(p, Vector2.zero, 0.13f + Outline), SteelOutline);
        c.Fill(Vector2.zero, 0.16f, p => Circle(p, Vector2.zero, 0.13f), Steel);

        // Стволы: кожух с отверстиями, тонкий ствол, дульный срез
        foreach (float x in new[] { -0.035f, 0.035f })
        {
            Vector2 jacket = new Vector2(x, 0.27f), tube = new Vector2(x, 0.45f), muzzle = new Vector2(x, 0.56f);
            c.Fill(tube, 0.15f, p => Box(p, tube, new Vector2(0.016f, 0.1f), 0.012f) - Outline, SteelOutline);
            c.Fill(tube, 0.15f, p => Box(p, tube, new Vector2(0.016f, 0.1f), 0.012f), Barrel);
            c.Fill(muzzle, 0.05f, p => Box(p, muzzle, new Vector2(0.022f, 0.022f), 0.008f) - Outline, SteelOutline);
            c.Fill(muzzle, 0.05f, p => Box(p, muzzle, new Vector2(0.022f, 0.022f), 0.008f), Muzzle);
            c.Fill(jacket, 0.15f, p => Box(p, jacket, new Vector2(0.028f, 0.1f), 0.02f) - Outline, SteelOutline);
            c.Fill(jacket, 0.15f, p => Box(p, jacket, new Vector2(0.028f, 0.1f), 0.02f), Steel);
            for (int i = 0; i < 3; i++)
            {
                Vector2 hole = new Vector2(x, 0.21f + i * 0.06f);
                c.Fill(hole, 0.02f, p => Circle(p, hole, 0.009f), SteelOutline);
            }
        }

        // Короб с патронами и лента
        Vector2 box = new Vector2(-0.14f, 0f);
        c.Fill(box, 0.1f, p => Box(p, box, new Vector2(0.045f, 0.065f), 0.015f) - Outline, OliveOutline);
        c.Fill(box, 0.1f, p => Box(p, box, new Vector2(0.045f, 0.065f), 0.015f), Ammo);
        for (int i = 0; i < 3; i++)
        {
            Vector2 round = new Vector2(-0.09f + i * 0.025f, 0.045f + i * 0.012f);
            c.Fill(round, 0.03f, p => Box(p, round, new Vector2(0.008f, 0.016f), 0.006f, 0.4f), Brass);
        }

        // Корпус
        Vector2 body = new Vector2(0f, 0.04f);
        c.Fill(body, 0.2f, p => Box(p, body, new Vector2(0.1f, 0.13f), 0.04f) - Outline, OliveOutline);
        c.Fill(body, 0.2f, p => Box(p, body, new Vector2(0.1f, 0.13f), 0.04f), Olive);
        c.Fill(body, 0.2f, p => Box(p, body, new Vector2(0.06f, 0.09f), 0.03f), OliveLight);
        foreach (float x in new[] { -0.065f, 0.065f })
        {
            Vector2 rivet = new Vector2(x, -0.06f);
            c.Fill(rivet, 0.02f, p => Circle(p, rivet, 0.01f), OliveOutline);
        }
        return c;
    }
}
