using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CommandPost : MonoBehaviour
{
    [SerializeField] private Texture2D survey;
    [SerializeField] private TMP_FontAsset heading;
    [SerializeField] private TMP_FontAsset lettering;

    private static readonly Color Ink = new Color32(32, 32, 27, 255);
    private static readonly Color Paper = new Color32(240, 226, 189, 255);
    private static readonly Color Amber = new Color32(244, 181, 85, 255);
    private static readonly Color Muted = new Color32(185, 179, 152, 255);
    private static readonly Vector2[] Stations = {
        new(275, 405), new(660, 315), new(1010, 213)
    };

    private enum Page { Signal, Title, Map, Loading }
    private Page page;
    private RectTransform sheet;
    private RectTransform content;
    private int selected;
    private Button deploy;
    private TextMeshProUGUI briefing;
    private TextMeshProUGUI actionLabel;
    private int screenWidth, screenHeight;
    private Rect safe;

    private void Start()
    {
        Time.timeScale = 1f;
        var canvas = new GameObject("Command desk", typeof(RectTransform), typeof(Canvas),
            typeof(GraphicRaycaster)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        new GameObject("Menu input", typeof(EventSystem), typeof(InputSystemUIInputModule))
            .transform.SetParent(transform, false);
        sheet = MakeRect("Survey sheet", canvas.transform);
        sheet.sizeDelta = new Vector2(1280, 720);
        Fit();
        var map = sheet.gameObject.AddComponent<RawImage>();
        map.texture = survey;
        map.raycastTarget = false;
        selected = Campaign.LastAvailable;
        if (Campaign.ShowMapOnArrival) OpenMap();
        else StartCoroutine(Signal());
    }

    private void Fit()
    {
        safe = Screen.safeArea;
        screenWidth = Screen.width;
        screenHeight = Screen.height;
        sheet.anchoredPosition = safe.center - new Vector2(screenWidth, screenHeight) * .5f;
        sheet.localScale = Vector3.one * Mathf.Min(safe.width / 1280f, safe.height / 720f);
    }

    private void Update()
    {
        if (sheet == null) return;
        if (screenWidth != Screen.width || screenHeight != Screen.height || safe != Screen.safeArea) Fit();
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (page == Page.Map) Title();
        else if (page == Page.Title) ExitGame();
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    // Positions use the top-left origin of the survey sheet.
    private RectTransform Place(string name, float x, float y, float w, float h)
    {
        RectTransform r = MakeRect(name, content);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    private Image Block(string name, float x, float y, float w, float h, Color tone)
    {
        var image = Place(name, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = tone;
        image.raycastTarget = false;
        return image;
    }

    private TextMeshProUGUI Label(string caption, float x, float y, float w, float h,
        float size, Color tone, bool display = false)
    {
        var label = Place(caption, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = display ? heading : lettering;
        label.fontSize = size;
        label.color = tone;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.text = caption;
        label.raycastTarget = false;
        return label;
    }

    private Button Action(string caption, int x, int y, int w, int h, bool primary,
        UnityEngine.Events.UnityAction click, out TextMeshProUGUI label)
    {
        var image = Block(caption + " button", x, y, w, h, Color.white);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = primary ? Amber : new Color32(65, 63, 51, 255);
        colors.highlightedColor = colors.selectedColor = primary ? Paper : new Color32(105, 94, 70, 255);
        colors.pressedColor = new Color32(191, 142, 73, 255);
        colors.disabledColor = new Color32(68, 66, 56, 255);
        button.colors = colors;
        button.targetGraphic = image;
        button.onClick.AddListener(click);
        label = Label(caption, x, y, w, h, 28, primary ? Ink : Paper, true);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private void Begin(Page next)
    {
        if (content != null)
        {
            content.gameObject.SetActive(false);
            Destroy(content.gameObject);
        }
        page = next;
        content = MakeRect(next.ToString(), sheet);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.sizeDelta = Vector2.zero;
    }

    private IEnumerator Signal()
    {
        Begin(Page.Signal);
        Block("Radio face", 0, 0, 1280, 720, new Color(.08f,.09f,.07f,.93f));
        for (int i = 0; i < 17; i++)
        {
            float h = 8 + Mathf.Abs(Mathf.Cos(i * 1.8f)) * (74 - Mathf.Abs(i - 8) * 8);
            Block("Signal", 519 + i * 15, 310 - h / 2, 8, h, Amber);
        }
        Label("AFTER THE SIREN", 0, 382, 1280, 60, 44, Paper, true).alignment = TextAlignmentOptions.Center;
        yield return new WaitForSecondsRealtime(1.25f);
        Title();
    }

    private void Title()
    {
        Begin(Page.Title);
        DrawRoute();
        Block("Title panel", 0, 0, 620, 720, new Color(.105f,.11f,.09f,.97f));
        Block("Spine", 612, 0, 8, 720, Amber);
        Label("MUNICIPAL CIVIL DEFENCE", 68, 105, 480, 40, 24, Amber);
        Label("AFTER THE", 63, 162, 550, 108, 91, Paper, true);
        Label("SIREN", 61, 253, 550, 144, 137, Paper, true);
        Block("Rule", 70, 426, 449, 2, Muted);
        var play = Action("PLAY", 70, 476, 268, 74, true, OpenMap, out _);
        Action("EXIT", 354, 476, 166, 74, false, ExitGame, out _);
        EventSystem.current.SetSelectedGameObject(play.gameObject);
    }

    private void DrawRoute()
    {
        for (int i = 1; i < Stations.Length; i++)
        {
            Vector2 a = Stations[i - 1], b = Stations[i];
            var bend = new Vector2(a.x + (b.x - a.x) * .48f, a.y);
            Line(a, bend);
            Line(bend, new Vector2(bend.x + a.y - b.y, b.y));
            Line(new Vector2(bend.x + a.y - b.y, b.y), b);
        }
        foreach (var p in Stations)
            Block("Survey pin", p.x - 7, p.y - 7, 14, 14, Amber);
    }

    private void Line(Vector2 a, Vector2 b)
    {
        Vector2 v = b - a;
        var rect = Block("Defence route", a.x, a.y, v.magnitude, 4, Amber).rectTransform;
        rect.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
    }

    private void OpenMap()
    {
        Begin(Page.Map);
        DrawRoute();
        Block("Map header", 0, 0, 1280, 110, Ink);
        Label("Defence sectors", 44, 18, 750, 78, 55, Paper, true);
        Action("BACK", 1090, 24, 144, 60, false, Title, out _);
        for (int i = 0; i < Stations.Length; i++)
        {
            int level = i + 1;
            Vector2 p = Stations[i];
            int x = (int)p.x, y = (int)p.y;
            bool available = level <= Campaign.LastAvailable;
            var pin = Action($"0{level}", x-38, y-38, 76, 76, available, () => SelectSector(level), out _);
            Block("Place name strip", x-117, y+43, 234, 48, Ink);
            Label(Campaign.NameOf(level), x-117, y+43, 234, 48, 25, available ? Paper : Muted)
                .alignment = TextAlignmentOptions.Center;
            if (level == selected) EventSystem.current.SetSelectedGameObject(pin.gameObject);
        }
        Block("Briefing", 0, 542, 1280, 178, Ink);
        Block("Rule", 0, 542, 1280, 3, Amber);
        briefing = Label("", 46, 561, 870, 137, 27, Paper);
        deploy = Action("DEPLOY", 945, 591, 288, 78, true, Deploy, out actionLabel);
        SelectSector(selected);
    }

    private void SelectSector(int level)
    {
        selected = level;
        bool available = selected <= Campaign.LastAvailable;
        string detail = level switch
        {
            1 => "Basic Turret + Gold Pump  /  Standard zombies",
            2 => "Frost Turret + Gold Pump  /  Runners",
            _ => "Full arsenal  /  Runners and armoured zombies"
        };
        briefing.text = $"SECTOR 0{level}   /   {Campaign.NameOf(level).ToUpperInvariant()}   /   {level * 4} WAVES\n{detail}";
        if (!available) briefing.text += $"\nClear sector 0{level - 1} to unlock.";
        deploy.interactable = available;
        actionLabel.text = !available ? "LOCKED" : level <= Campaign.Cleared ? "REPLAY" : "DEPLOY";
        actionLabel.color = available ? Ink : Muted;
    }

    private void Deploy()
    {
        if (page != Page.Map || !Campaign.Select(selected)) return;
        StartCoroutine(LoadBattle());
    }

    private IEnumerator LoadBattle()
    {
        Begin(Page.Loading);
        Block("Loading panel", 0, 194, 1280, 332, Ink);
        Label($"DEPLOYING TO SECTOR 0{selected}", 135, 233, 1000, 46, 26, Amber);
        Label(Campaign.NameOf(selected), 130, 278, 1000, 112, 80, Paper, true);
        Block("Progress track", 136, 431, 1008, 10, Muted);
        var progress = Block("Scene progress", 136, 431, 0, 10, Amber).rectTransform;
        yield return null;
        var operation = SceneManager.LoadSceneAsync(Campaign.BattleScene);
        operation.allowSceneActivation = false;
        float shownAt = Time.unscaledTime;
        while (operation.progress < .9f || Time.unscaledTime - shownAt < .45f)
        {
            progress.sizeDelta = new Vector2(1008 * Mathf.Clamp01(operation.progress / .9f), 10);
            yield return null;
        }
        operation.allowSceneActivation = true;
    }

    private static void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
