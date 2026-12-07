using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static WastelandCanvas;

// Генерирует карту разрушенного города в минималистичном стиле под путь врагов из LevelManager:
// разбитая дорога, руины домов, сгоревшие машины, мусор, бочки и живой огонь.
// Запуск: меню Tools > Wasteland > Build Map (заодно перерисовывает турель).
public static class WastelandMapBuilder
{
    const float MapPpu = 96f;           // пикселей на юнит (чем больше, тем чётче)
    const float HalfWidth = 16f;        // карта по X: -16..16
    const float HalfHeight = 9f;        // карта по Y: -9..9
    const float ViewHalfWidth = 12.5f;  // примерно видимая камерой область
    const float ViewHalfHeight = 7f;
    const float RoadHalfWidth = 0.42f;
    const float CurbWidth = 0.06f;
    const float Outline = 0.03f;
    const float GlobalLightIntensity = 0.8f; // общая яркость сцены (1 = как было)
    const int Seed = 1337;              // поменяйте, чтобы всё расставилось по-другому

    const string MapFolder = "Assets/Art/Sprites/Map";
    const string GroundPath = MapFolder + "/WastelandGround.png";
    const string PadPath = MapFolder + "/BuildPad.png";
    const string FlamePath = MapFolder + "/Flame.png";
    const string GlowPath = MapFolder + "/Glow.png";
    const string PlotPrefabPath = "Assets/Art/Prefabs/Plot.prefab";
    const string UnlitMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
    const string MapObjectName = "WastelandMap";

    // Палитра
    static readonly Color GroundBase = Rgb(104, 92, 74), GroundDark = Rgb(94, 83, 66), GroundLight = Rgb(114, 101, 81);
    static readonly Color RoadOutline = Rgb(38, 35, 33), RoadCurb = Rgb(96, 90, 82), RoadAsphalt = Rgb(62, 60, 63), RoadLine = Rgb(176, 146, 70);
    static readonly Color Crack = Rgb(40, 38, 40), PotholeFill = Rgb(42, 40, 42), PotholeRim = Rgb(80, 76, 72);
    static readonly Color PadTintA = Rgb(150, 140, 118), PadTintB = Rgb(138, 128, 107);
    static readonly Color Shadow = new Color(0.08f, 0.05f, 0.03f, 1f);
    static readonly Color WallOutline = Rgb(40, 36, 33), WallFill = Rgb(120, 112, 100), Floor = Rgb(82, 76, 68), FloorLine = Rgb(74, 68, 61);
    static readonly Color RubbleLight = Rgb(132, 124, 112), RubbleDark = Rgb(100, 94, 85);
    static readonly Color CarOutline = Rgb(32, 30, 29), CarGlass = Rgb(46, 56, 64), CarGlassLight = Rgb(96, 110, 118), CarInterior = Rgb(36, 32, 30);
    static readonly Color CarBurned = Rgb(58, 52, 48), Rust = Rgb(112, 64, 40), Wheel = Rgb(28, 27, 27);
    static readonly Color[] CarColors = { Rgb(128, 62, 46), Rgb(70, 98, 98), Rgb(150, 136, 108), Rgb(92, 96, 64) };
    static readonly Color BarrelOutline = Rgb(60, 30, 20), BarrelFill = Rgb(150, 78, 40), BarrelRing = Rgb(118, 58, 30), BarrelLid = Rgb(170, 98, 58);
    static readonly Color ToxicBarrelFill = Rgb(82, 112, 64), ToxicBarrelRing = Rgb(62, 88, 48), ToxicBarrelLid = Rgb(104, 136, 82);
    static readonly Color TireOutline = Rgb(24, 23, 24), TireFill = Rgb(48, 46, 48), TireTread = Rgb(62, 60, 62);
    static readonly Color ToxicOutline = Rgb(44, 86, 40), ToxicFill = Rgb(104, 172, 64), ToxicLight = Rgb(170, 220, 120);
    static readonly Color TrashBag = Rgb(44, 46, 44);
    static readonly Color[] TrashColors = { Rgb(150, 140, 118), Rgb(84, 104, 124), Rgb(120, 70, 44), Rgb(60, 58, 56), Rgb(140, 120, 70) };
    static readonly Vector2 ShadowOffset = new Vector2(0.05f, -0.07f);

    static List<Vector2> road;
    static List<Vector3> bites;     // выбоины по краям дороги: x, y, радиус
    static List<Rect> plotRects;
    static List<Rect> buildings;
    static List<Vector3> occupied;  // занятые декорациями места: x, y, радиус
    static List<Vector3> fires;     // огонь: x, y, размер
    static WastelandCanvas canvas;
    static System.Random rng;
    static int burningBarrels;

    [MenuItem("Tools/Wasteland/Build Map")]
    public static void BuildMap()
    {
        LevelManager level = Object.FindAnyObjectByType<LevelManager>();
        if (level == null || level.StartPoint == null || level.path == null || level.path.Length == 0)
        {
            EditorUtility.DisplayDialog("Wasteland Map", "В сцене не найден LevelManager с заполненными StartPoint и path.", "OK");
            return;
        }

        try
        {
            rng = new System.Random(Seed);
            road = BuildRoadPolyline(level);
            Directory.CreateDirectory(MapFolder);

            GeneratePad().Save(PadPath);
            ApplyPadToPlotPrefab(ImportSprite(PadPath, 96f, new Vector2(0.5f, 0.5f)));
            plotRects = TintPlotsAndCollectRects();

            GenerateGround();
            canvas.Save(GroundPath);
            GameObject map = PlaceGround(ImportSprite(GroundPath, MapPpu, new Vector2(0.5f, 0.5f)));

            GenerateFlame().Save(FlamePath);
            GenerateGlow().Save(GlowPath);
            PlaceFires(map, ImportSprite(FlamePath, 200f, new Vector2(0.5f, 0.12f)), ImportSprite(GlowPath, 128f, new Vector2(0.5f, 0.5f)));

            DarkenGlobalLight();
            Camera cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "Wasteland camera");
                cam.backgroundColor = GroundBase;
            }

            TurretArtBuilder.Build();

            EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
            Debug.Log("Карта пустоши создана. Сохраните сцену (Ctrl+S).");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            canvas = null;
        }
    }

    // Путь врагов + продление за края экрана, чтобы дорога не обрывалась
    static List<Vector2> BuildRoadPolyline(LevelManager level)
    {
        var points = new List<Vector2> { level.StartPoint.position };
        foreach (Transform t in level.path)
        {
            if (t != null) points.Add(t.position);
        }

        if (points.Count >= 2)
        {
            Vector2 startDir = (points[0] - points[1]).normalized;
            points.Insert(0, points[0] + startDir * 8f);
            int n = points.Count;
            Vector2 endDir = (points[n - 1] - points[n - 2]).normalized;
            points.Add(points[n - 1] + endDir * 8f);
        }
        return points;
    }

    #region Земля и дорога

    static void GenerateGround()
    {
        canvas = new WastelandCanvas(new Vector2(-HalfWidth, -HalfHeight), new Vector2(HalfWidth * 2f, HalfHeight * 2f), MapPpu, GroundBase);
        buildings = new List<Rect>();
        occupied = new List<Vector3>();
        fires = new List<Vector3>();
        burningBarrels = 0;
        bites = MakeBites(55);

        for (int y = 0; y < canvas.Height; y++)
        {
            if (y % 64 == 0) EditorUtility.DisplayProgressBar("Wasteland Map", "Рисую землю и дорогу...", (float)y / canvas.Height);
            for (int x = 0; x < canvas.Width; x++)
            {
                Vector2 p = canvas.ToWorld(x, y);
                Color c = GroundAt(p);

                RoadInfo(p, out float dist, out float segPos, out float segLen, out int seg);
                if (dist < RoadHalfWidth + Outline + 0.02f)
                {
                    float cut = BiteCut(p);
                    float outer = Mathf.Max(dist - RoadHalfWidth, cut);
                    float asphalt = Mathf.Max(dist - RoadHalfWidth + CurbWidth, cut);
                    c = Color.Lerp(c, RoadOutline, canvas.Coverage(outer - Outline));
                    c = Color.Lerp(c, RoadCurb, canvas.Coverage(outer));
                    c = Color.Lerp(c, RoadAsphalt, canvas.Coverage(asphalt));
                    c = Color.Lerp(c, RoadLine, canvas.Coverage(Mathf.Max(DashSdf(dist, segPos, segLen, seg), asphalt)) * 0.8f);
                }
                canvas.Pixels[y * canvas.Width + x] = c;
            }
        }

        EditorUtility.DisplayProgressBar("Wasteland Map", "Ломаю дорогу...", 0.3f);
        DrawPotholes(12);
        DrawCracks(35);
        DrawBiteRubble();

        EditorUtility.DisplayProgressBar("Wasteland Map", "Строю руины...", 0.6f);
        LayoutCity();

        EditorUtility.DisplayProgressBar("Wasteland Map", "Раскидываю мусор...", 0.9f);
        ScatterInterior();
    }

    // Ровная земля с крупными мягкими пятнами двух оттенков
    static Color GroundAt(Vector2 p)
    {
        float dark = Fbm(p.x * 0.18f, p.y * 0.18f, 2);
        float light = Fbm(p.x * 0.22f + 70f, p.y * 0.22f + 70f, 2);
        Color c = GroundBase;
        c = Color.Lerp(c, GroundDark, Mathf.SmoothStep(0f, 1f, (dark - 0.58f) * 40f + 0.5f));
        c = Color.Lerp(c, GroundLight, Mathf.SmoothStep(0f, 1f, (light - 0.6f) * 40f + 0.5f));
        return c;
    }

    // Прерывистая разметка: часть штрихов стёрлась, на повороты не заходит
    static float DashSdf(float dist, float segPos, float segLen, int seg)
    {
        const float margin = 0.5f, period = 0.8f, halfDash = 0.2f, halfThickness = 0.035f;
        if (segPos < margin - halfDash || segPos > segLen - margin + halfDash) return 1f;
        float s = segPos - margin + halfDash;
        if (Hash(Mathf.FloorToInt(s / period), seg) < 0.3f) return 1f;
        float u = Mathf.Repeat(s, period) - halfDash;
        return Box(new Vector2(u, dist), Vector2.zero, new Vector2(halfDash, halfThickness), halfThickness);
    }

    // Выбоины по краям дороги: асфальт и бордюр отколоты
    static List<Vector3> MakeBites(int count)
    {
        var list = new List<Vector3>();
        for (int i = 0; i < count; i++)
        {
            float side = rng.NextDouble() < 0.5 ? -1f : 1f;
            Vector2 c = RandomRoadPoint(out Vector2 normal) + normal * side * (RoadHalfWidth + Range(-0.04f, 0.06f));
            list.Add(new Vector3(c.x, c.y, Range(0.08f, 0.2f)));
        }
        return list;
    }

    static float BiteCut(Vector2 p)
    {
        float cut = float.MinValue;
        foreach (Vector3 b in bites)
        {
            cut = Mathf.Max(cut, b.z - Vector2.Distance(p, b));
        }
        return cut;
    }

    static float AsphaltSdf(Vector2 p)
    {
        RoadInfo(p, out float dist, out _, out _, out _);
        return Mathf.Max(dist - RoadHalfWidth + CurbWidth, BiteCut(p));
    }

    static void DrawPotholes(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 c = RandomRoadPoint(out Vector2 normal) + normal * Range(-0.15f, 0.15f);
            Vector2 c2 = c + Rotate(Vector2.right, Range(0f, 6.28f)) * Range(0.04f, 0.1f);
            float r1 = Range(0.08f, 0.15f), r2 = Range(0.05f, 0.1f);
            Sdf hole = p => Mathf.Max(Mathf.Min(Circle(p, c, r1), Circle(p, c2, r2)), AsphaltSdf(p) + 0.02f);
            canvas.Fill(c, 0.35f, p => hole(p) - 0.025f, PotholeRim);
            canvas.Fill(c, 0.35f, hole, PotholeFill);
        }
    }

    static void DrawCracks(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 start = RandomRoadPoint(out Vector2 normal) + normal * Range(-0.3f, 0.3f);
            var points = new List<Vector2> { start };
            float angle = Range(0f, Mathf.PI * 2f);
            int steps = rng.Next(3, 6);
            for (int s = 0; s < steps; s++)
            {
                angle += Range(-0.8f, 0.8f);
                points.Add(points[points.Count - 1] + Rotate(Vector2.right, angle) * Range(0.07f, 0.16f));
            }
            Sdf crack = p =>
            {
                float d = float.MaxValue;
                for (int k = 1; k < points.Count; k++) d = Mathf.Min(d, Segment(p, points[k - 1], points[k], 0.009f));
                return Mathf.Max(d, AsphaltSdf(p));
            };
            canvas.Fill(start, 0.7f, crack, Crack);
        }
    }

    // Обломки асфальта возле отколотых краёв
    static void DrawBiteRubble()
    {
        foreach (Vector3 b in bites)
        {
            if (rng.NextDouble() < 0.5) continue;
            Vector2 c = b;
            int n = rng.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                Vector2 pos = c + Rotate(Vector2.right, Range(0f, 6.28f)) * Range(b.z * 0.8f, b.z * 1.6f);
                if (DistToRoad(pos) < RoadHalfWidth - CurbWidth || OverlapsPlot(pos, 0.05f)) continue;
                DrawChunk(pos, i % 2 == 0 ? RoadCurb : RoadAsphalt);
            }
        }
    }

    #endregion

    #region Город: руины, улицы, машины

    static void LayoutCity()
    {
        float top = 5.4f, bottom = -5.4f, left = -11.6f, right = 11.2f;
        if (plotRects.Count > 0)
        {
            top = float.MinValue; bottom = float.MaxValue; left = float.MaxValue; right = float.MinValue;
            foreach (Rect r in plotRects)
            {
                top = Mathf.Max(top, r.yMax); bottom = Mathf.Min(bottom, r.yMin);
                left = Mathf.Min(left, r.xMin); right = Mathf.Max(right, r.xMax);
            }
        }

        // Ряды руин сверху и снизу, между ними и площадками — улица с машинами
        BuildRow(true, -HalfWidth - 0.5f, HalfWidth + 0.5f, top + 0.95f, HalfHeight + 0.5f);
        BuildRow(true, -HalfWidth - 0.5f, HalfWidth + 0.5f, -HalfHeight - 0.5f, bottom - 0.95f);
        BuildRow(false, bottom - 0.85f, top + 0.85f, right + 0.2f, HalfWidth + 0.5f);
        BuildRow(false, bottom - 0.85f, top + 0.85f, -HalfWidth - 0.5f, left - 0.2f);

        Street(top + 0.1f, top + 0.85f);
        Street(bottom - 0.85f, bottom - 0.1f);
    }

    static void BuildRow(bool horizontal, float from, float to, float crossMin, float crossMax)
    {
        float cursor = from + Range(0f, 0.6f);
        while (cursor < to)
        {
            float length = Range(1.6f, 3.2f);
            Rect r = horizontal
                ? new Rect(cursor, crossMin, length, crossMax - crossMin)
                : new Rect(crossMin, cursor, crossMax - crossMin, length);
            if (!RectNearRoad(r, RoadHalfWidth + 0.35f)) DrawBuilding(r);
            cursor += length + Range(0.35f, 0.8f);
        }
    }

    // Руина сверху: пол с плиткой, стены с проломами, обломки
    static void DrawBuilding(Rect r)
    {
        Vector2 c = r.center, half = r.size * 0.5f;
        Vector2 extent = half + new Vector2(0.3f, 0.3f);
        const float wallHalf = 0.06f;
        Sdf floor = p => Box(p, c, half, 0.03f);

        canvas.Fill(c, extent, p => floor(p - ShadowOffset * 1.5f), Shadow, 0.3f);
        canvas.Fill(c, extent, floor, Floor);
        canvas.Fill(c, extent, p => Mathf.Max(floor(p) + wallHalf * 2f, GridLines(p - c, 0.3f)), FloorLine);

        // Проломы в стенах
        var gaps = new List<Vector3>();
        int gapCount = rng.Next(2, 5);
        for (int i = 0; i < gapCount; i++)
        {
            Vector2 g = RandomPointOnPerimeter(r);
            gaps.Add(new Vector3(g.x, g.y, Range(0.15f, 0.35f)));
        }

        // Внутренняя перегородка
        Vector2 pa = Vector2.zero, pb = Vector2.zero;
        bool hasPartition = half.x > 0.8f && half.y > 0.6f;
        if (hasPartition)
        {
            float px = c.x + Range(-0.4f, 0.4f) * half.x;
            pa = new Vector2(px, r.yMin);
            pb = new Vector2(px, r.yMin + r.height * Range(0.4f, 0.8f));
            Vector2 g = Vector2.Lerp(pa, pb, Range(0.3f, 0.7f));
            gaps.Add(new Vector3(g.x, g.y, Range(0.12f, 0.2f)));
        }

        Sdf walls = p =>
        {
            float w = Mathf.Abs(floor(p) + wallHalf) - wallHalf;
            if (hasPartition) w = Mathf.Min(w, Segment(p, pa, pb, 0.04f));
            foreach (Vector3 g in gaps) w = Mathf.Max(w, -Circle(p, g, g.z));
            return w;
        };
        canvas.Fill(c, extent, p => walls(p - ShadowOffset), Shadow, 0.3f);
        canvas.Fill(c, extent, p => walls(p) - Outline, WallOutline);
        canvas.Fill(c, extent, walls, WallFill);

        foreach (Vector3 g in gaps)
        {
            int n = rng.Next(3, 7);
            for (int i = 0; i < n; i++)
            {
                Vector2 pos = (Vector2)g + Rotate(Vector2.right, Range(0f, 6.28f)) * Range(0f, g.z * 1.4f);
                if (DistToRoad(pos) < RoadHalfWidth + 0.08f || OverlapsPlot(pos, 0.05f)) continue;
                DrawChunk(pos, rng.NextDouble() < 0.5 ? RubbleLight : RubbleDark);
            }
        }

        // Иногда внутри руины что-то горит (только в видимой части)
        if (rng.NextDouble() < 0.4)
        {
            float x0 = Mathf.Max(r.xMin + 0.3f, -ViewHalfWidth + 0.3f), x1 = Mathf.Min(r.xMax - 0.3f, ViewHalfWidth - 0.3f);
            float y0 = Mathf.Max(r.yMin + 0.3f, -ViewHalfHeight + 0.3f), y1 = Mathf.Min(r.yMax - 0.3f, ViewHalfHeight - 0.3f);
            if (x0 < x1 && y0 < y1) AddFire(new Vector2(Range(x0, x1), Range(y0, y1)), Range(0.8f, 1.1f));
        }

        buildings.Add(r);
    }

    // Улица вдоль ряда руин: машины, мусор, бочки, шины
    static void Street(float yMin, float yMax)
    {
        float x = -ViewHalfWidth + Range(0f, 1f);
        while (x < ViewHalfWidth)
        {
            float roll = (float)rng.NextDouble();
            if (roll < 0.45f)
            {
                var c = new Vector2(x, (yMin + yMax) * 0.5f + Range(-0.06f, 0.06f));
                float angle = Range(-0.3f, 0.3f) + (rng.NextDouble() < 0.5 ? 0f : Mathf.PI);
                if (IsFree(c, 0.5f, new Vector2(0.5f, 0.32f))) DrawCar(c, angle, rng.NextDouble() < 0.3);
                x += Range(1.6f, 2.6f);
            }
            else
            {
                var c = new Vector2(x, Range(yMin + 0.2f, yMax - 0.2f));
                if (IsFree(c, 0.25f, new Vector2(0.25f, 0.25f))) DrawRandomSmall(c);
                x += Range(0.7f, 1.4f);
            }
        }
    }

    static void DrawCar(Vector2 c, float angle, bool burned)
    {
        Color body = burned ? CarBurned : CarColors[rng.Next(CarColors.Length)];
        Sdf hull = p => Box(p, c, new Vector2(0.43f, 0.2f), 0.08f, angle);
        Vector2 At(float lx, float ly) => c + Rotate(new Vector2(lx, ly), angle);

        if (burned) canvas.SoftCircle(c, 0.8f, Shadow, 0.5f);
        canvas.Fill(c, 0.7f, p => hull(p - ShadowOffset), Shadow, 0.3f);

        foreach (float sx in new[] { -0.27f, 0.27f })
        {
            foreach (float sy in new[] { -0.2f, 0.2f })
            {
                if (rng.NextDouble() < 0.15) continue; // колесо потеряно
                Vector2 wc = At(sx, sy);
                canvas.Fill(wc, 0.15f, p => Box(p, wc, new Vector2(0.075f, 0.035f), 0.015f, angle), Wheel);
            }
        }

        canvas.Fill(c, 0.7f, p => hull(p) - 0.025f, CarOutline);
        canvas.Fill(c, 0.7f, hull, body);

        Vector2 roof = At(-0.05f, 0f), front = At(0.15f, 0f), rear = At(-0.25f, 0f);
        canvas.Fill(c, 0.7f, p => Box(p, roof, new Vector2(0.15f, 0.16f), 0.04f, angle), body * 1.12f);
        Color glass = burned ? CarInterior : CarGlass;
        canvas.Fill(c, 0.7f, p => Box(p, front, new Vector2(0.055f, 0.15f), 0.03f, angle), glass);
        canvas.Fill(c, 0.7f, p => Box(p, rear, new Vector2(0.035f, 0.14f), 0.025f, angle), glass);
        if (!burned)
        {
            Vector2 g0 = At(0.13f, 0.08f), g1 = At(0.17f, -0.02f);
            canvas.Fill(c, 0.7f, p => Segment(p, g0, g1, 0.008f), CarGlassLight);
        }

        int spots = rng.Next(1, 4);
        for (int i = 0; i < spots; i++)
        {
            Vector2 s = At(Range(-0.35f, 0.35f), Range(-0.16f, 0.16f));
            float sr = Range(0.025f, 0.05f);
            canvas.Fill(s, 0.1f, p => Mathf.Max(Circle(p, s, sr), hull(p)), Rust);
        }

        if (burned) AddFire(c, 0.9f);
        occupied.Add(new Vector3(c.x, c.y, 0.5f));
    }

    #endregion

    #region Мелкие декорации

    // Мусор, бочки и шины на свободных клетках между площадками
    static void ScatterInterior()
    {
        TryPlace(10, 0.2f, DrawBarrelMaybeBurning);
        TryPlace(14, 0.25f, DrawTrashPile);
        TryPlace(6, 0.22f, DrawTires);
        TryPlace(3, 0.35f, DrawToxicPuddle);
        TryPlace(10, 0.2f, c => { for (int i = 0; i < 3; i++) DrawChunk(c + RandomInCircle(0.12f), i % 2 == 0 ? RubbleLight : RubbleDark); });
    }

    static void DrawRandomSmall(Vector2 c)
    {
        double roll = rng.NextDouble();
        if (roll < 0.4) DrawTrashPile(c);
        else if (roll < 0.7) DrawBarrelMaybeBurning(c);
        else DrawTires(c);
    }

    static void TryPlace(int count, float radius, System.Action<Vector2> draw)
    {
        int done = 0;
        for (int attempt = 0; attempt < count * 60 && done < count; attempt++)
        {
            var c = new Vector2(Range(-ViewHalfWidth, ViewHalfWidth), Range(-ViewHalfHeight, ViewHalfHeight));
            if (!IsFree(c, radius, new Vector2(radius, radius))) continue;
            draw(c);
            occupied.Add(new Vector3(c.x, c.y, radius));
            done++;
        }
    }

    static void DrawBarrelMaybeBurning(Vector2 c)
    {
        bool burning = burningBarrels < 4 && rng.NextDouble() < 0.4;
        bool toxic = !burning && rng.NextDouble() < 0.3;
        if (burning) burningBarrels++;

        const float r = 0.17f;
        if (burning) canvas.SoftCircle(c, 0.5f, Shadow, 0.4f);
        canvas.Fill(c, 0.3f, p => Circle(p, c + ShadowOffset, r), Shadow, 0.3f);
        canvas.Fill(c, 0.3f, p => Circle(p, c, r + 0.022f), BarrelOutline);
        canvas.Fill(c, 0.3f, p => Circle(p, c, r), toxic ? ToxicBarrelFill : BarrelFill);
        canvas.Fill(c, 0.3f, p => Mathf.Abs(Circle(p, c, r * 0.68f)) - 0.013f, toxic ? ToxicBarrelRing : BarrelRing);
        if (burning)
        {
            canvas.Fill(c, 0.3f, p => Circle(p, c, r * 0.55f), CarInterior);
            AddFire(c, 0.55f);
        }
        else
        {
            canvas.Fill(c, 0.3f, p => Circle(p, c + new Vector2(r * 0.25f, r * 0.25f), r * 0.16f), toxic ? ToxicBarrelLid : BarrelLid);
        }
        occupied.Add(new Vector3(c.x, c.y, 0.22f));
    }

    static void DrawTires(Vector2 c)
    {
        int n = rng.Next(1, 3);
        for (int i = 0; i < n; i++)
        {
            Vector2 t = c + new Vector2(i * 0.14f, i * 0.1f);
            const float r = 0.15f;
            canvas.Fill(t, 0.3f, p => Circle(p, t + ShadowOffset, r), Shadow, 0.3f);
            canvas.Fill(t, 0.3f, p => Circle(p, t, r + 0.015f), TireOutline);
            canvas.Fill(t, 0.3f, p => Circle(p, t, r), TireFill);
            canvas.Fill(t, 0.3f, p => Mathf.Abs(Circle(p, t, r * 0.72f)) - 0.01f, TireTread);
            canvas.Fill(t, 0.3f, p => Circle(p, t, r * 0.4f), TireOutline);
        }
    }

    static void DrawTrashPile(Vector2 c)
    {
        canvas.Fill(c, 0.35f, p => Circle(p, c + ShadowOffset, 0.17f), Shadow, 0.2f);
        int n = rng.Next(6, 11);
        for (int i = 0; i < n; i++)
        {
            Vector2 pos = c + RandomInCircle(0.17f);
            Vector2 half = new Vector2(Range(0.025f, 0.06f), Range(0.015f, 0.04f));
            float angle = Range(0f, Mathf.PI);
            Color color = TrashColors[rng.Next(TrashColors.Length)];
            canvas.Fill(pos, 0.12f, p => Box(p, pos, half, 0.01f, angle) - 0.012f, CarOutline);
            canvas.Fill(pos, 0.12f, p => Box(p, pos, half, 0.01f, angle), color);
        }
        if (rng.NextDouble() < 0.6)
        {
            Vector2 bag = c + RandomInCircle(0.1f);
            float r = Range(0.06f, 0.09f);
            canvas.Fill(bag, 0.15f, p => Circle(p, bag, r + 0.012f), CarOutline);
            canvas.Fill(bag, 0.15f, p => Circle(p, bag, r), TrashBag);
            canvas.Fill(bag, 0.15f, p => Circle(p, bag + new Vector2(-r * 0.3f, r * 0.3f), r * 0.25f), TrashBag * 1.5f);
        }
    }

    static void DrawToxicPuddle(Vector2 c)
    {
        var blobs = new Vector3[3];
        for (int i = 0; i < blobs.Length; i++)
        {
            Vector2 o = i == 0 ? Vector2.zero : new Vector2(Range(-0.16f, 0.16f), Range(-0.1f, 0.1f));
            blobs[i] = new Vector3(c.x + o.x, c.y + o.y, Range(0.12f, 0.2f));
        }
        Sdf shape = p =>
        {
            float d = float.MaxValue;
            foreach (Vector3 b in blobs) d = Mathf.Min(d, Circle(p, b, b.z));
            return d;
        };
        canvas.Fill(c, 0.5f, p => shape(p) - Outline, ToxicOutline);
        canvas.Fill(c, 0.5f, shape, ToxicFill);
        canvas.Fill(c, 0.5f, p => Ellipse(p, c + new Vector2(-0.05f, 0.04f), 0.07f, 0.03f), ToxicLight);
    }

    // Обломок бетона или асфальта
    static void DrawChunk(Vector2 pos, Color color)
    {
        Vector2 half = new Vector2(Range(0.03f, 0.07f), Range(0.02f, 0.045f));
        float angle = Range(0f, Mathf.PI);
        canvas.Fill(pos, 0.15f, p => Box(p, pos + ShadowOffset * 0.5f, half, 0.012f, angle), Shadow, 0.3f);
        canvas.Fill(pos, 0.15f, p => Box(p, pos, half, 0.012f, angle) - 0.014f, WallOutline);
        canvas.Fill(pos, 0.15f, p => Box(p, pos, half, 0.012f, angle), color);
    }

    static void AddFire(Vector2 pos, float size)
    {
        fires.Add(new Vector3(pos.x, pos.y, size));
    }

    #endregion

    #region Огонь

    // Язык пламени (белый, цвет задаётся в сцене): капля с острым кончиком и боковым язычком
    static WastelandCanvas GenerateFlame()
    {
        var c = new WastelandCanvas(new Vector2(-0.2f, -0.08f), new Vector2(0.4f, 0.6f), 200f, Color.clear);
        Sdf tongue(Vector2 a, Vector2 b, float r0) => p =>
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) - r0 * (1f - t);
        };
        Sdf main = tongue(new Vector2(0f, 0.08f), new Vector2(0f, 0.48f), 0.13f);
        Sdf side = tongue(new Vector2(0.05f, 0.08f), new Vector2(0.11f, 0.3f), 0.07f);
        Sdf side2 = tongue(new Vector2(-0.05f, 0.06f), new Vector2(-0.1f, 0.24f), 0.06f);
        c.Fill(new Vector2(0f, 0.22f), new Vector2(0.2f, 0.3f), p => Mathf.Min(main(p), Mathf.Min(side(p), side2(p))), Color.white);
        return c;
    }

    static WastelandCanvas GenerateGlow()
    {
        var c = new WastelandCanvas(new Vector2(-0.5f, -0.5f), Vector2.one, 128f, Color.clear);
        c.SoftCircle(Vector2.zero, 0.5f, Color.white, 1f);
        return c;
    }

    static void PlaceFires(GameObject map, Sprite flame, Sprite glow)
    {
        Transform old = map.transform.Find("Fires");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var root = new GameObject("Fires");
        Undo.RegisterCreatedObjectUndo(root, "Create fires");
        root.transform.SetParent(map.transform, false);

        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
        foreach (Vector3 f in fires)
        {
            var fire = new GameObject("Fire");
            fire.transform.SetParent(root.transform, false);
            fire.transform.position = new Vector3(f.x, f.y, 0f);
            float size = f.z;

            AddSprite(fire.transform, "Glow", glow, new Color(1f, 0.5f, 0.15f, 0.3f), -92, unlit, size * 1.8f, Vector3.zero);
            var outer = AddSprite(fire.transform, "FlameOuter", flame, new Color(1f, 0.42f, 0.12f), -91, unlit, size, Vector3.zero);
            var inner = AddSprite(fire.transform, "FlameInner", flame, new Color(1f, 0.82f, 0.35f), -90, unlit, size * 0.55f, new Vector3(0f, -0.02f * size, 0f));

            var light = fire.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = new Color(1f, 0.55f, 0.25f);
            light.intensity = 1.1f;
            light.pointLightInnerRadius = 0.15f * size;
            light.pointLightOuterRadius = 2.2f * size;
            ApplyToAllSortingLayers(light);

            var flicker = fire.AddComponent<FireFlicker>();
            var so = new SerializedObject(flicker);
            SerializedProperty flames = so.FindProperty("flames");
            flames.arraySize = 2;
            flames.GetArrayElementAtIndex(0).objectReferenceValue = outer.transform;
            flames.GetArrayElementAtIndex(1).objectReferenceValue = inner.transform;
            so.FindProperty("fireLight").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, Color color, int order, Material material, float scale, Vector3 offset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (material != null) sr.sharedMaterial = material;
        return sr;
    }

    // Чтобы свет от огня падал на все слои сортировки (землю, площадки, турели)
    static void ApplyToAllSortingLayers(Light2D light)
    {
        var so = new SerializedObject(light);
        SerializedProperty layers = so.FindProperty("m_ApplyToSortingLayers");
        if (layers == null) return;
        layers.arraySize = SortingLayer.layers.Length;
        for (int i = 0; i < SortingLayer.layers.Length; i++)
        {
            layers.GetArrayElementAtIndex(i).intValue = SortingLayer.layers[i].id;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void DarkenGlobalLight()
    {
        foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Exclude))
        {
            if (light.lightType != Light2D.LightType.Global) continue;
            Undo.RecordObject(light, "Darken global light");
            light.intensity = GlobalLightIntensity;
        }
    }

    #endregion

    #region Площадки

    // Площадка: светлая плитка со скруглёнными углами и «толщиной» снизу.
    // Белая основа, а цвет задаётся тонировкой каждой площадки (шахматный порядок).
    static WastelandCanvas GeneratePad()
    {
        var c = new WastelandCanvas(new Vector2(-0.5f, -0.5f), Vector2.one, 96f, Color.clear);
        const float radius = 0.13f, lip = 0.06f;
        Sdf outer = p => Box(p, Vector2.zero, new Vector2(0.48f, 0.48f), radius);
        Sdf top = p => Box(p, new Vector2(0f, lip * 0.5f), new Vector2(0.45f, 0.45f - lip * 0.5f), radius - 0.02f);
        c.Fill(Vector2.zero, 0.5f, outer, new Color(0.62f, 0.58f, 0.52f));
        c.Fill(Vector2.zero, 0.5f, p => outer(p) + 0.02f, new Color(0.82f, 0.8f, 0.76f));
        c.Fill(Vector2.zero, 0.5f, top, Color.white);
        return c;
    }

    static void ApplyPadToPlotPrefab(Sprite pad)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PlotPrefabPath) == null)
        {
            Debug.LogWarning("Не найден префаб " + PlotPrefabPath + ", площадки не обновлены.");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(PlotPrefabPath);
        var sr = root.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sprite = pad;
            sr.color = PadTintA;
            PrefabUtility.SaveAsPrefabAsset(root, PlotPrefabPath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    // Красит площадки в шахматном порядке и запоминает, где они стоят (там не рисуем декорации)
    static List<Rect> TintPlotsAndCollectRects()
    {
        var rects = new List<Rect>();
        foreach (SpriteRenderer sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude))
        {
            if (PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(sr.gameObject) != PlotPrefabPath) continue;

            Vector3 pos = sr.transform.position;
            Vector3 scale = sr.transform.lossyScale;

            // Цвет больше не меняем: все площадки одинаковые (цвет берётся из префаба Plot).

            rects.Add(new Rect(pos.x - scale.x * 0.5f, pos.y - scale.y * 0.5f, scale.x, scale.y));
        }
        return rects;
    }

    #endregion

    #region Сцена

    static GameObject PlaceGround(Sprite sprite)
    {
        GameObject map = GameObject.Find(MapObjectName);
        if (map == null)
        {
            map = new GameObject(MapObjectName);
            Undo.RegisterCreatedObjectUndo(map, "Create wasteland map");
        }
        map.transform.position = Vector3.zero;

        var sr = map.GetComponent<SpriteRenderer>();
        if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(map);
        Undo.RecordObject(sr, "Wasteland map sprite");
        sr.sprite = sprite;
        sr.sortingOrder = -100;
        return map;
    }

    #endregion

    #region Вспомогательное

    static void RoadInfo(Vector2 p, out float dist, out float segPos, out float segLen, out int segment)
    {
        dist = float.MaxValue;
        segPos = 0f;
        segLen = 0f;
        segment = 0;
        for (int i = 1; i < road.Count; i++)
        {
            Vector2 a = road[i - 1], ab = road[i] - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            float d = Vector2.Distance(p, a + ab * t);
            if (d < dist)
            {
                dist = d;
                segLen = Mathf.Sqrt(len2);
                segPos = segLen * t;
                segment = i;
            }
        }
    }

    static float DistToRoad(Vector2 p)
    {
        RoadInfo(p, out float dist, out _, out _, out _);
        return dist;
    }

    static Vector2 RandomRoadPoint(out Vector2 normal)
    {
        int seg = rng.Next(1, road.Count);
        Vector2 a = road[seg - 1], b = road[seg];
        Vector2 dir = (b - a).normalized;
        normal = new Vector2(-dir.y, dir.x);
        return Vector2.Lerp(a, b, Range(0f, 1f));
    }

    static bool RectNearRoad(Rect r, float margin)
    {
        for (float x = r.xMin - margin; x <= r.xMax + margin; x += 0.15f)
        {
            for (float y = r.yMin - margin; y <= r.yMax + margin; y += 0.15f)
            {
                if (DistToRoad(new Vector2(x, y)) < 0.1f) return true;
            }
        }
        return false;
    }

    static bool OverlapsPlot(Vector2 c, float margin)
    {
        foreach (Rect r in plotRects)
        {
            if (c.x > r.xMin - margin && c.x < r.xMax + margin && c.y > r.yMin - margin && c.y < r.yMax + margin) return true;
        }
        return false;
    }

    // Место свободно: не на дороге, не на площадке, не в руинах и не на другой декорации
    static bool IsFree(Vector2 c, float radius, Vector2 halfSize)
    {
        if (DistToRoad(c) < RoadHalfWidth + radius + 0.1f) return false;
        foreach (Rect r in plotRects)
        {
            if (Mathf.Abs(c.x - r.center.x) < r.width * 0.5f + halfSize.x && Mathf.Abs(c.y - r.center.y) < r.height * 0.5f + halfSize.y) return false;
        }
        foreach (Rect r in buildings)
        {
            if (c.x > r.xMin - radius && c.x < r.xMax + radius && c.y > r.yMin - radius && c.y < r.yMax + radius) return false;
        }
        foreach (Vector3 o in occupied)
        {
            if (Vector2.Distance(c, o) < radius + o.z + 0.08f) return false;
        }
        return true;
    }

    static Vector2 RandomPointOnPerimeter(Rect r)
    {
        float t = Range(0f, (r.width + r.height) * 2f);
        if (t < r.width) return new Vector2(r.xMin + t, r.yMin);
        t -= r.width;
        if (t < r.height) return new Vector2(r.xMax, r.yMin + t);
        t -= r.height;
        if (t < r.width) return new Vector2(r.xMax - t, r.yMax);
        t -= r.width;
        return new Vector2(r.xMin, r.yMax - t);
    }

    static float GridLines(Vector2 q, float step)
    {
        float dx = step * 0.5f - Mathf.Abs(Mathf.Repeat(q.x, step) - step * 0.5f);
        float dy = step * 0.5f - Mathf.Abs(Mathf.Repeat(q.y, step) - step * 0.5f);
        return Mathf.Min(dx, dy) - 0.006f;
    }

    static Vector2 RandomInCircle(float radius)
    {
        return Rotate(Vector2.right, Range(0f, Mathf.PI * 2f)) * Range(0f, radius);
    }

    static float Range(float min, float max)
    {
        return min + (float)rng.NextDouble() * (max - min);
    }

    #endregion
}
