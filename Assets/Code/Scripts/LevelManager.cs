using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelManager : MonoBehaviour
{
    public static LevelManager main { get; private set; }

    public Transform StartPoint;
    public Transform[] path;
    public int currency;

    public const int BaseCapacity = 3;
    public int BaseIntegrity { get; private set; } = BaseCapacity;

    public bool Won { get; private set; }
    public bool Finished { get; private set; }
    public int WavesCleared { get; private set; }
    public int BestWavesCleared { get; private set; }

    // The original twelve-wave record belongs to the final mission.
    private string BestWavesKey => Campaign.Level == 3 ? $"BestWavesCleared:{gameObject.scene.path}"
        : $"BestWavesCleared:Campaign:{Campaign.Level}";

    private void Awake()
    {
        main = this;
        currency = 200;
        BestWavesCleared = PlayerPrefs.GetInt(BestWavesKey);
    }

    // Unity can reload scripts during Play Mode without calling Awake again.
    private void OnEnable() => main = this;

    public void IncreaseCurrency(int amount)
    {
        if (!Finished) currency += amount;
    }

    public bool SpendCurrency(int amount)
    {
        if (Finished || amount < 0 || amount > currency) return false;
        currency -= amount;
        return true;
    }

    public bool IsPathInRange(Vector2 position, float range)
    {
        Vector2 start = StartPoint.position;
        float rangeSquared = range * range;
        foreach (Transform waypoint in path)
        {
            Vector2 end = waypoint.position;
            Vector2 segment = end - start;
            float along = segment.sqrMagnitude > 0f
                ? Mathf.Clamp01(Vector2.Dot(position - start, segment) / segment.sqrMagnitude)
                : 0f;
            if ((position - (start + along * segment)).sqrMagnitude < rangeSquared) return true;
            start = end;
        }

        return false;
    }

    public void EnemyReachedBase()
    {
        if (Finished) return;
        BaseIntegrity--;
        if (BaseIntegrity == 0) FinishRun(false);
    }

    public void Win() => FinishRun(true);

    private void FinishRun(bool won)
    {
        if (Finished) return;
        Won = won;
        if (won) Campaign.RecordVictory();
        Finished = true;
        Time.timeScale = 0f;

        EnemySpawner spawner = GetComponent<EnemySpawner>();
        WavesCleared = won ? spawner.TotalWaves : spawner.CurrentWave - 1;
        if (WavesCleared <= BestWavesCleared) return;

        BestWavesCleared = WavesCleared;
#if UNITY_EDITOR
        if (Campaign.IsPreview) return;
#endif
        PlayerPrefs.SetInt(BestWavesKey, BestWavesCleared);
        PlayerPrefs.Save();
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    private void OnDestroy()
    {
        if (main == this)
        {
            main = null;
            Time.timeScale = 1f;
        }
    }
}
