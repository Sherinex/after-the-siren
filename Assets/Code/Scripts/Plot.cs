using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Plot : MonoBehaviour
{
    public const int SellRefundPercent = 75;
    public const int MaxTowerLevel = 3;

    [Header("References")]
    [SerializeField] private SpriteRenderer sr;
    [SerializeField] private Collider2D col;

    [Header("Colors")]
    [SerializeField] private Color normalColor = new(0.59f, 0.55f, 0.46f, 1f);
    [SerializeField] private Color hoverColor = new(1f, 0.9f, 0.55f, 1f);
    [SerializeField] private Color outOfRangeColor = new(0.9f, 0.35f, 0.28f, 1f);

    private GameObject tower;
    private Turret turret;
    private GoldPump pump;
    private int purchasePrice;
    private int invested;
    private bool touchStarted;
    private Vector2 touchOrigin;
    private static readonly List<RaycastResult> uiHits = new();

    public bool HasTower => tower != null;
    public string TowerName { get; private set; }
    public int TowerLevel { get; private set; }
    public int SellValue => invested * SellRefundPercent / 100;
    public int UpgradePrice => TowerLevel switch
    {
        1 => (purchasePrice + 1) / 2,
        2 => (3 * purchasePrice + 3) / 4,
        _ => 0
    };

    private void Awake()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (col == null) col = GetComponent<Collider2D>();
        sr.color = normalColor;
    }

    private void OnValidate()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr != null && !Application.isPlaying) sr.color = normalColor;
    }

    private void Update()
    {
        Camera cam = Camera.main;
        if (cam == null || col == null || LevelManager.main == null || LevelManager.main.Finished) return;

        if (HasTower && TowerLevel == 0) RestoreExistingTower();

        var touch = Touchscreen.current?.primaryTouch;
        if (touch != null && (touch.press.isPressed || touch.press.wasReleasedThisFrame))
        {
            Vector2 point = touch.position.ReadValue();
            if (touch.press.wasPressedThisFrame)
            {
                touchStarted = col.OverlapPoint(cam.ScreenToWorldPoint(point)) && !PointerHitsUI(point);
                touchOrigin = point;
            }
            if ((point - touchOrigin).sqrMagnitude > 400f) touchStarted = false;
            if (touch.press.wasReleasedThisFrame)
            {
                if (touchStarted && col.OverlapPoint(cam.ScreenToWorldPoint(point)) && !PointerHitsUI(point))
                    SelectOrBuild();
                touchStarted = false;
            }
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 screenPos = mouse.position.ReadValue();
        bool over = col.OverlapPoint(cam.ScreenToWorldPoint(screenPos));
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        bool sellClicked = mouse.rightButton.wasPressedThisFrame;
        if (over && (clicked || sellClicked) && !PointerHitsUI(screenPos))
        {
            if (sellClicked) TrySell();
            else SelectOrBuild();
        }

        Color color = normalColor;
        if (over)
            color = !HasTower && !CanReachPath(BuildManager.main?.GetSelectedTower())
                ? outOfRangeColor : hoverColor;
        if (sr.color != color) sr.color = color;
    }

    private static bool PointerHitsUI(Vector2 position)
    {
        if (EventSystem.current == null) return false;
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiHits);
        return uiHits.Count > 0;
    }

    private void SelectOrBuild()
    {
        if (HasTower)
        {
            Menu.Active?.OpenTowerDetails(this);
            return;
        }

        LevelManager level = LevelManager.main;
        Tower definition = BuildManager.main?.GetSelectedTower();
        if (level == null || !CanReachPath(definition) || !level.SpendCurrency(definition.cost)) return;
        tower = Instantiate(definition.prefab, transform.position, Quaternion.identity);
        tower.TryGetComponent(out turret);
        tower.TryGetComponent(out pump);
        TowerName = definition.name;
        TowerLevel = 1;
        invested = purchasePrice = definition.cost;
        if (pump != null) BuildManager.main.SetSelectedTower(0);
    }

    private void RestoreExistingTower()
    {
        if (TowerLevel != 0) return;

        tower.TryGetComponent(out turret);
        tower.TryGetComponent(out pump);
        Tower definition = BuildManager.main?.FindTowerDefinition(tower);
        TowerName = definition?.name ?? tower.name.Replace("(Clone)", "");
        TowerLevel = 1;
        invested = purchasePrice;
        Canvas oldCanvas = tower.GetComponentInChildren<Canvas>();
        if (oldCanvas != null) oldCanvas.gameObject.SetActive(false);
    }

    private bool CanReachPath(Tower towerToBuild)
    {
        if (towerToBuild?.prefab != null && towerToBuild.prefab.TryGetComponent<GoldPump>(out _))
            return GoldPump.Active == null;
        return LevelManager.main != null && towerToBuild?.prefab != null &&
            towerToBuild.prefab.TryGetComponent(out Turret candidate) &&
            LevelManager.main.IsPathInRange(transform.position, candidate.Range);
    }

    public string DescribeTower(int level)
    {
        if (turret != null)
        {
            string stats = FormattableString.Invariant(
                $"Damage          {turret.DamageAt(level):0.###}\nFire rate          {turret.RateAt(level):0.###}/s\nRange              {turret.RangeAt(level):0.###}");
            Bullet projectile = turret.Projectile;
            if (projectile.SlowStrength > 0f)
                stats += FormattableString.Invariant($"\nSlow                 {projectile.SlowStrength:0%} · {projectile.SlowDuration:0.#}s");
            return stats;
        }

        return FormattableString.Invariant(
            $"Payout             +{GoldPump.PayoutAt(level)} coins\nInterval             {GoldPump.IntervalAt(level):0.#}s");
    }

    public bool TryUpgrade()
    {
        LevelManager level = LevelManager.main;
        if (!HasTower || TowerLevel >= MaxTowerLevel || level == null || level.Finished) return false;
        RestoreExistingTower();
        int cost = UpgradePrice;
        if (!level.SpendCurrency(cost)) return false;

        invested += cost;
        TowerLevel++;
        if (turret != null) turret.SetUpgradeLevel(TowerLevel);
        if (pump != null) pump.SetUpgradeLevel(TowerLevel);
        return true;
    }

    public void TrySell()
    {
        LevelManager level = LevelManager.main;
        if (!HasTower || level == null || level.Finished) return;
        RestoreExistingTower();
        int refund = SellValue;
        tower.SetActive(false);
        Destroy(tower);
        tower = null;
        turret = null;
        pump = null;
        TowerName = null;
        TowerLevel = invested = purchasePrice = 0;
        level.IncreaseCurrency(refund);
    }

    internal static void ApplyUpgradeLook(SpriteRenderer sprite, int level, bool frost = false)
    {
        if (sprite == null) return;
        Color accent = frost ? new Color(.55f, .87f, 1f) : new Color(1f, .73f, .37f);
        sprite.color = Color.Lerp(Color.white, accent, level == 2 ? .5f : 1f);
        sprite.transform.localScale *= 1.06f;
    }
}
