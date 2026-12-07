using TMPro;
using UnityEngine;

public sealed class GoldPump : MonoBehaviour
{
    public const int Payout = 6;
    public const float Interval = 8f;
    public static GoldPump Active { get; private set; }

    [SerializeField] private Transform beam;
    [SerializeField] private GameObject payoutLamp;
    private int upgradeLevel = 1;
    private EnemySpawner waves;

    public static int PayoutAt(int level) => level switch { 2 => 7, 3 => 8, _ => Payout };
    public static float IntervalAt(int level) => level switch { 2 => 7.5f, 3 => 7f, _ => Interval };

    public void SetUpgradeLevel(int level)
    {
        upgradeLevel = level;
        Plot.ApplyUpgradeLook(beam.GetComponentInChildren<SpriteRenderer>(), level);
        if (receipt != null) receipt.text = "+" + PayoutAt(level);
    }
    private float elapsed;
    private float flash;
    private TextMeshPro receipt;

    private void OnEnable() => Active = this;
    private void OnDisable()
    {
        if (Active == this) Active = null;
    }

    private void Start()
    {
        waves = LevelManager.main.GetComponent<EnemySpawner>();
        receipt = new GameObject("Coin payout").AddComponent<TextMeshPro>();
        receipt.transform.SetParent(transform, false);
        receipt.rectTransform.sizeDelta = new Vector2(1.3f, .55f);
        receipt.text = "+" + PayoutAt(upgradeLevel);
        receipt.fontSize = 4;
        receipt.alignment = TextAlignmentOptions.Center;
        receipt.color = new Color32(255, 210, 105, 255);
        var renderer = receipt.GetComponent<MeshRenderer>();
        renderer.sortingLayerID = beam.GetComponentInChildren<SpriteRenderer>().sortingLayerID;
        renderer.sortingOrder = 20;
        receipt.gameObject.SetActive(false);
    }

    private void Update()
    {
        LevelManager level = LevelManager.main;
        if (!level || level.Finished || Time.timeScale == 0f) return;
        float delta = Time.deltaTime;
        if (!waves.Preparing)
        {
            elapsed += delta;
            float interval = IntervalAt(upgradeLevel);
            if (elapsed >= interval)
            {
                elapsed -= interval;
                level.IncreaseCurrency(PayoutAt(upgradeLevel));
                flash = 1f;
                payoutLamp.SetActive(true);
                receipt.gameObject.SetActive(true);
            }
            beam.localPosition = Vector3.up * (.022f * Mathf.Sin(elapsed * Mathf.PI));
        }
        if (flash <= 0f) return;
        flash = Mathf.Max(0f, flash - delta);
        receipt.transform.localPosition = new Vector3(0, .85f - .3f * flash, -.1f);
        receipt.alpha = Mathf.Min(1f, 3f * flash);
        if (flash == 0f)
        {
            receipt.gameObject.SetActive(false);
            payoutLamp.SetActive(false);
        }
    }
}
