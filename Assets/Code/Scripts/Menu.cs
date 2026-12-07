using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Menu : MonoBehaviour
{
    [Serializable]
    private class TowerCard
    {
        public TextMeshProUGUI title;
        public TextMeshProUGUI price;
        public TextMeshProUGUI rate;
        public TextMeshProUGUI damage;
        public TextMeshProUGUI damageCaption;
        public TextMeshProUGUI range;
        public GameObject selectedEdge;
    }

    [SerializeField] private BuildManager buildManager;
    [SerializeField] private TextMeshProUGUI currencyUI;
    [SerializeField] private RectTransform cardRow;
    [SerializeField] private TowerCard[] cards;

    private RectTransform panel;
    private LevelManager level;
    private EnemySpawner spawner;
    private TextMeshProUGUI waveStatus;
    private GameObject resultPanel;
    private TextMeshProUGUI resultText;
    private TextMeshProUGUI runStats;
    private TextMeshProUGUI restartLabel;
    private Button restartButton;
    private Button pumpButton;
    private TextMeshProUGUI pumpLimit;
    private bool mapPrompt;
    private int displayedCurrency = int.MinValue;
    private Tower displayedTower;
    private GameObject towerOverlay;
    private RectTransform towerWindow;
    private TextMeshProUGUI towerTitle;
    private TextMeshProUGUI currentTowerStats;
    private TextMeshProUGUI nextTowerStats;
    private TextMeshProUGUI upgradeCaption;
    private TextMeshProUGUI sellCaption;
    private Button upgradeButton;
    private Button sellButton;
    private Button closeTowerButton;
    private Button dismissTowerButton;
    private Plot inspectedTower;
    private GameObject previousSelection;

    internal static Menu Active { get; private set; }

    private void OnDisable()
    {
        if (Active == this) Active = null;
        CloseTowerDetails();
    }

    private void OnEnable()
    {
        Active = this;
        BindTowerButtons();
        // UnityEvent runtime listeners are recreated when scripts reload.
        if (resultPanel != null)
            BindRestartButton();
    }

    private bool TryInitialize()
    {
        if (buildManager == null) buildManager = BuildManager.main;
        if (level == null) level = LevelManager.main;
        if (level == null || buildManager == null ||
            !level.TryGetComponent(out spawner)) return false;

        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null || currencyUI == null || cardRow == null || cards == null)
        {
            Debug.LogError("Menu needs a Canvas, currency label, card row and tower cards.", this);
            enabled = false;
            return false;
        }

        panel = (RectTransform)transform;
        CreateWaveHud(canvas.rootCanvas.transform);
        CreateTowerDetails(canvas.rootCanvas.transform);
        for (int i = 0; i < cards.Length; i++)
        {
            Tower tower = buildManager.GetTower(i);
            TowerCard card = cards[i];
            Button cardButton = card.title.GetComponentInParent<Button>();
            bool available = tower != null && tower.prefab != null;
            cardButton.gameObject.SetActive(available);
            if (!available)
            {
                card.selectedEdge.SetActive(false);
                continue;
            }

            Turret turret = tower.prefab.GetComponent<Turret>();

            card.title.text = tower.name;
            card.price.text = tower.cost.ToString();
            if (tower.prefab.TryGetComponent<GoldPump>(out _))
            {
                pumpButton = cardButton;
                pumpLimit = card.range;
                card.rate.text = "+" + GoldPump.Payout;
                card.damage.text = GoldPump.Interval.ToString("0.#", CultureInfo.InvariantCulture) + "s";
                continue;
            }
            card.rate.text = turret.ShotsPerSecond.ToString("0.##", CultureInfo.InvariantCulture) + "/s";
            card.damage.text = turret.DamagePerShot.ToString();
            Bullet projectile = turret.Projectile;
            if (card.damageCaption != null && projectile.SlowStrength > 0f)
            {
                card.damageCaption.text = "DMG / " + projectile.SlowDuration.ToString("0.#", CultureInfo.InvariantCulture) + "s SLOW";
                card.damage.text += " / " + Mathf.RoundToInt(projectile.SlowStrength * 100f) + "%";
            }
            card.range.text = turret.Range.ToString("0.##", CultureInfo.InvariantCulture);
        }

        var grid = cardRow.GetComponent<GridLayoutGroup>();
        int count = 0;
        foreach (TowerCard card in cards)
            if (card.title.gameObject.activeInHierarchy) count++;
        if (grid != null && count > 0)
        {
            grid.constraintCount = count;
            cardRow.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                count * grid.cellSize.x + (count - 1) * grid.spacing.x + grid.padding.horizontal);
        }
        return true;
    }

    private void LateUpdate()
    {
        if (resultPanel == null && !TryInitialize()) return;
        if (towerOverlay == null) CreateTowerDetails(resultPanel.transform.parent);
        if (level == null) level = LevelManager.main;
        if (level == null || !level.isActiveAndEnabled || buildManager == null || spawner == null) return;

        float scale = Mathf.Clamp01((panel.rect.width - 32f) / cardRow.rect.width);
        cardRow.localScale = new Vector3(scale, scale, 1f);

        UpdateWaveHud();
        if (inspectedTower != null)
        {
            if (level.Finished || mapPrompt || !inspectedTower.HasTower ||
                Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                CloseTowerDetails();
            else
                UpdateTowerWindow();
        }
        if (pumpButton != null)
        {
            bool built = GoldPump.Active != null;
            if (pumpButton.interactable == built)
            {
                pumpButton.interactable = !built;
                pumpLimit.text = built ? "1/1" : "0/1";
            }
        }
        int currency = level.currency;
        if (displayedCurrency != currency)
        {
            displayedCurrency = currency;
            currencyUI.text = currency.ToString();
        }

        Tower selectedTower = buildManager.GetSelectedTower();
        if (displayedTower == selectedTower) return;

        displayedTower = selectedTower;
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].selectedEdge.SetActive(selectedTower != null && buildManager.GetTower(i) == selectedTower);
        }
    }

    private void CreateWaveHud(Transform canvas)
    {
        waveStatus = CreateLabel("Wave status", canvas, new Vector2(0f, 1f),
            new Vector2(20f, -14f), new Vector2(500f, 54f), 28f);
        waveStatus.alignment = TextAlignmentOptions.Left;
        waveStatus.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        TextMeshProUGUI sellHint = CreateLabel("Sell hint", canvas, new Vector2(0f, 1f),
            new Vector2(20f, -61f), new Vector2(425f, 48f), 18f);
        sellHint.alignment = TextAlignmentOptions.Left;
        sellHint.text = Application.isMobilePlatform ? "TAP A TOWER TO MANAGE" : $"RIGHT-CLICK TO SELL ({Plot.SellRefundPercent}%)\nRED PLOTS ARE OUT OF RANGE";
        CreateAction(canvas, "Map", new Vector2(.5f, 1f), new Vector2(0f, -32f),
            new Vector2(140f, 52f), "MAP", AskToLeave);

        resultPanel = new GameObject("Battle result", typeof(RectTransform), typeof(Image));
        RectTransform backdrop = (RectTransform)resultPanel.transform;
        backdrop.SetParent(canvas, false);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.sizeDelta = Vector2.zero;
        resultPanel.GetComponent<Image>().color = new Color(0.10f, 0.08f, 0.06f, 0.93f);

        resultText = CreateLabel("Result", backdrop, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 112f), new Vector2(460f, 68f), 48f);
        runStats = CreateLabel("Run stats", backdrop, new Vector2(0.5f, 0.5f),
            new Vector2(0f, 22f), new Vector2(460f, 90f), 24f);
        restartLabel = CreateLabel("Restart", backdrop, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(280f, 64f), 30f);
        GameObject buttonObject = new GameObject("Play again button", typeof(RectTransform), typeof(Image));
        RectTransform buttonRect = (RectTransform)buttonObject.transform;
        buttonRect.SetParent(backdrop, false);
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(0f, -65f);
        buttonRect.sizeDelta = new Vector2(280f, 64f);
        restartLabel.transform.SetParent(buttonRect, false);
        restartLabel.rectTransform.anchoredPosition = Vector2.zero;
        Image buttonImage = buttonObject.GetComponent<Image>();
        buttonImage.color = new Color(0.29f, 0.23f, 0.16f);
        restartButton = buttonImage.gameObject.AddComponent<Button>();
        restartButton.targetGraphic = buttonImage;
        BindRestartButton();
        CreateAction(backdrop, "Return to map", new Vector2(.5f, .5f), new Vector2(0f, -145f),
            new Vector2(280f, 64f), "LEVEL MAP", Campaign.ReturnToMap);
        resultPanel.SetActive(false);
    }

    private void CreateTowerDetails(Transform canvas)
    {
        towerOverlay = new GameObject("Tower details", typeof(RectTransform), typeof(Image), typeof(Button));
        RectTransform backdrop = (RectTransform)towerOverlay.transform;
        backdrop.SetParent(canvas, false);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        Image backdropImage = towerOverlay.GetComponent<Image>();
        backdropImage.color = new Color(.06f, .05f, .04f, .32f);
        dismissTowerButton = towerOverlay.GetComponent<Button>();
        dismissTowerButton.targetGraphic = backdropImage;
        dismissTowerButton.transition = Selectable.Transition.None;
        dismissTowerButton.navigation = new Navigation { mode = Navigation.Mode.None };

        var window = new GameObject("Tower window", typeof(RectTransform), typeof(Image));
        towerWindow = (RectTransform)window.transform;
        towerWindow.SetParent(backdrop, false);
        towerWindow.sizeDelta = new Vector2(510f, 308f);
        window.GetComponent<Image>().color = new Color(.15f, .12f, .09f, .98f);
        // Consume clicks over the window; only its backdrop dismisses it.
        window.AddComponent<EventTrigger>();
        Vector2 center = new(.5f, .5f);
        towerTitle = CreateLabel("Tower name", towerWindow, center, new Vector2(-22f, 111f), new Vector2(390f, 52f), 30f);
        currentTowerStats = CreateLabel("Current stats", towerWindow, center, new Vector2(-110f, 18f), new Vector2(204f, 150f), 21f);
        nextTowerStats = CreateLabel("Next stats", towerWindow, center, new Vector2(110f, 18f), new Vector2(204f, 150f), 21f);
        currentTowerStats.alignment = nextTowerStats.alignment = TextAlignmentOptions.MidlineLeft;
        upgradeButton = CreateAction(towerWindow, "Upgrade tower", center, new Vector2(-112f, -106f),
            new Vector2(220f, 58f), "", UpgradeInspectedTower);
        sellButton = CreateAction(towerWindow, "Sell tower", center, new Vector2(112f, -106f),
            new Vector2(208f, 58f), "", SellInspectedTower);
        closeTowerButton = CreateAction(towerWindow, "Close tower details", center, new Vector2(213f, 109f),
            new Vector2(54f, 52f), "×", CloseTowerDetails);
        upgradeCaption = upgradeButton.GetComponentInChildren<TextMeshProUGUI>();
        sellCaption = sellButton.GetComponentInChildren<TextMeshProUGUI>();
        upgradeCaption.fontSize = sellCaption.fontSize = 23f;
        SetTowerNavigation(upgradeButton, sellButton, closeTowerButton);
        SetTowerNavigation(sellButton, upgradeButton, closeTowerButton);
        SetTowerNavigation(closeTowerButton, sellButton, upgradeButton);
        BindTowerButtons();
        towerOverlay.SetActive(false);
    }

    private static void SetTowerNavigation(Button button, Button horizontal, Button vertical)
    {
        button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = horizontal,
            selectOnRight = horizontal,
            selectOnUp = vertical,
            selectOnDown = vertical
        };
    }

    private void BindTowerButtons()
    {
        if (upgradeButton == null) return;
        upgradeButton.onClick.RemoveListener(UpgradeInspectedTower);
        upgradeButton.onClick.AddListener(UpgradeInspectedTower);
        sellButton.onClick.RemoveListener(SellInspectedTower);
        sellButton.onClick.AddListener(SellInspectedTower);
        closeTowerButton.onClick.RemoveListener(CloseTowerDetails);
        closeTowerButton.onClick.AddListener(CloseTowerDetails);
        dismissTowerButton.onClick.RemoveListener(CloseTowerDetails);
        dismissTowerButton.onClick.AddListener(CloseTowerDetails);
    }

    internal void OpenTowerDetails(Plot plot)
    {
        if (towerOverlay == null || !plot.HasTower || level.Finished || mapPrompt) return;
        previousSelection = EventSystem.current?.currentSelectedGameObject;
        inspectedTower = plot;
        towerOverlay.SetActive(true);
        towerOverlay.transform.SetAsLastSibling();
        RefreshTowerDetails();
        UpdateTowerWindow();
        EventSystem.current?.SetSelectedGameObject((upgradeButton.interactable ? upgradeButton : sellButton).gameObject);
    }

    private void CloseTowerDetails()
    {
        inspectedTower = null;
        if (towerOverlay == null || !towerOverlay.activeSelf) return;
        towerOverlay.SetActive(false);
        if (!mapPrompt && level != null && !level.Finished && previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current?.SetSelectedGameObject(previousSelection);
        previousSelection = null;
    }

    private void UpdateTowerWindow()
    {
        Rect safe = Screen.safeArea;
        RectTransform backdrop = (RectTransform)towerOverlay.transform;
        if (Screen.width > 0 && Screen.height > 0)
        {
            towerWindow.anchorMin = towerWindow.anchorMax =
                new Vector2(safe.center.x / Screen.width, safe.center.y / Screen.height);
            float width = backdrop.rect.width * safe.width / Screen.width;
            float height = backdrop.rect.height * safe.height / Screen.height;
            towerWindow.localScale = Vector3.one * Mathf.Clamp01(Mathf.Min((width - 16f) / 510f, (height - 16f) / 308f));
        }

        upgradeButton.interactable = inspectedTower.TowerLevel < Plot.MaxTowerLevel && level.currency >= inspectedTower.UpgradePrice;
    }

    private void RefreshTowerDetails()
    {
        int rank = inspectedTower.TowerLevel;
        towerTitle.text = inspectedTower.TowerName;
        currentTowerStats.text = $"<b>LEVEL {rank} / {Plot.MaxTowerLevel}</b>\n" + inspectedTower.DescribeTower(rank);
        bool hasUpgrade = rank < Plot.MaxTowerLevel;
        nextTowerStats.text = hasUpgrade ? $"<b>LEVEL {rank + 1}</b>\n" + inspectedTower.DescribeTower(rank + 1) : "";
        upgradeCaption.text = hasUpgrade ? $"UPGRADE · {inspectedTower.UpgradePrice} COINS" : "MAX LEVEL";
        sellCaption.text = $"SELL · +{inspectedTower.SellValue} COINS";
    }

    private void UpgradeInspectedTower()
    {
        if (inspectedTower == null || !inspectedTower.TryUpgrade()) return;
        RefreshTowerDetails();
        UpdateTowerWindow();
        if (!upgradeButton.interactable) EventSystem.current?.SetSelectedGameObject(sellButton.gameObject);
    }

    private void SellInspectedTower()
    {
        inspectedTower?.TrySell();
        CloseTowerDetails();
    }

    private Button CreateAction(Transform parent, string name, Vector2 anchor, Vector2 position,
        Vector2 size, string caption, UnityEngine.Events.UnityAction action)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        obj.GetComponent<Image>().color = new Color(.29f, .23f, .16f);
        Button button = obj.GetComponent<Button>();
        button.targetGraphic = obj.GetComponent<Image>();
        button.onClick.AddListener(action);
        CreateLabel(name + " label", rect, new Vector2(.5f, .5f), Vector2.zero, size, 27f).text = caption;
        return button;
    }

    private void AskToLeave()
    {
        if (level.Finished || mapPrompt) return;
        mapPrompt = true;
        Time.timeScale = 0f;
        resultText.text = "LEAVE THIS LEVEL?";
        runStats.text = "Returning to the map ends this attempt.";
        restartLabel.text = "RESUME";
        resultPanel.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(restartButton.gameObject);
    }

    private void BindRestartButton()
    {
        if (restartButton == null) restartButton = resultPanel.GetComponentInChildren<Button>(true);
        if (restartButton == null) return;
        restartButton.onClick.RemoveListener(Restart);
        restartButton.onClick.AddListener(Restart);
    }

    private void Restart()
    {
        if (mapPrompt)
        {
            mapPrompt = false;
            resultPanel.SetActive(false);
            Time.timeScale = 1f;
            return;
        }
        if (level != null) level.Restart();
    }

    private TextMeshProUGUI CreateLabel(string labelName, Transform parent, Vector2 anchor,
        Vector2 position, Vector2 size, float fontSize)
    {
        GameObject label = new GameObject(labelName, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rect = (RectTransform)label.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(anchor.x, anchor.y);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
        text.font = currencyUI.font;
        text.fontSize = fontSize;
        text.color = currencyUI.color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private void UpdateWaveHud()
    {
        if (level.Finished)
        {
            if (resultPanel.activeSelf) return;
            resultText.text = level.Won ? (Campaign.Level == 3 ? "CITY SECURED" : "SECTOR SECURED") : "DEFEAT";
            runStats.text = $"WAVES CLEARED  {level.WavesCleared}/{spawner.TotalWaves}\n" +
                $"PERSONAL BEST  {level.BestWavesCleared}/{spawner.TotalWaves}";
            if (!level.Won) runStats.text += $"\nBASE OVERRUN ON WAVE {spawner.CurrentWave}";
            restartLabel.text = level.Won ? "PLAY AGAIN" : "TRY AGAIN";
            resultPanel.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(restartButton.gameObject);
            return;
        }

        string progress = spawner.Preparing
            ? $"IN {Mathf.CeilToInt(spawner.PreparationTime)}s"
            : $"{spawner.Remaining} LEFT";
        string warning = spawner.Preparing ? spawner.CurrentWave switch
        {
            3 when Campaign.Armor => "   ARMOR",
            4 when Campaign.Runners => "   RUNNERS",
            _ when spawner.IsHordeWave => "   HORDE",
            _ => ""
        } : "";
        string status = $"WAVE {spawner.CurrentWave}/{spawner.TotalWaves}   {progress}   |   " +
            $"BASE {level.BaseIntegrity}/{LevelManager.BaseCapacity}{warning}";
        if (waveStatus.text != status) waveStatus.text = status;
    }
}
