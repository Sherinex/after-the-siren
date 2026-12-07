using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(LevelManager))]
public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private GameObject[] enemyPrefabs;
    [SerializeField] private int baseEnemies = 12;
    [SerializeField] private int totalWaves = 12;
    [SerializeField] private float timeBetweenWaves = 6f;

    public static UnityEvent onEnemyDestroy = new UnityEvent();
    public int CurrentWave { get; private set; } = 1;
    public int TotalWaves => Campaign.WaveLimit(totalWaves);
    public int Remaining => enemiesAlive + enemiesLeftToSpawn;
    public bool Preparing { get; private set; } = true;
    public float PreparationTime { get; private set; } = 5f;

    private float spawnTimer;
    private int enemiesAlive;
    private int spawnedThisWave;
    private int enemiesLeftToSpawn;
    private LevelManager level;

    private void OnEnable()
    {
        level = GetComponent<LevelManager>();
        onEnemyDestroy.AddListener(EnemyDestroyed);
    }

    private void OnDisable() => onEnemyDestroy.RemoveListener(EnemyDestroyed);
    private void EnemyDestroyed() => enemiesAlive--;

    private void Update()
    {
        if (level == null || !level.isActiveAndEnabled || level.Finished) return;

        if (Preparing)
        {
            PreparationTime -= Time.deltaTime;
            if (PreparationTime > 0f) return;

            Preparing = false;
            int completedWaves = CurrentWave - 1;
            enemiesLeftToSpawn = baseEnemies + 3 * completedWaves + completedWaves * completedWaves / 8;
            spawnTimer = 0f;
            spawnedThisWave = 0;
        }

        if (enemiesLeftToSpawn > 0)
        {
            spawnTimer -= Time.deltaTime;
            while (spawnTimer <= 0f && enemiesLeftToSpawn > 0)
            {
                SpawnEnemy();
                enemiesLeftToSpawn--;
                enemiesAlive++;
                spawnTimer += NextSpawnDelay();
            }
        }

        if (Remaining > 0) return;

        if (CurrentWave == TotalWaves)
        {
            level.Win();
            return;
        }

        level.IncreaseCurrency(14);
        CurrentWave++;
        Preparing = true;
        PreparationTime = timeBetweenWaves;
    }

    public bool IsHordeWave => WaveCadence(CurrentWave).size > 1;

    private float NextSpawnDelay()
    {
        var (spacing, size, within) = WaveCadence(CurrentWave);
        if (size == 1) return spacing;

        int abreast = size >= 12 ? 3 : size == 8 ? 2 : 1;
        const float sideStep = 0.09f;
        float delay = spawnedThisWave % abreast == 0 ? within * abreast - sideStep * (abreast - 1) : sideStep;
        if (spawnedThisWave % size == 0) delay += size * (spacing - within);
        return delay;
    }

    private static (float spacing, int size, float within) WaveCadence(int wave) => wave switch
    {
        1 => (1.90f, 1, 0f),
        2 => (1.72f, 1, 0f),
        3 => (1.58f, 1, 0f),
        4 => (1.70f, 1, 0f),
        5 => (1.10f, 5, 0.74f),
        6 => (1.35f, 1, 0f),
        7 => (1.24f, 1, 0f),
        8 => (0.82f, 8, 0.44f),
        9 => (0.90f, 1, 0f),
        10 => (0.72f, 12, 0.31f),
        11 => (0.66f, 12, 0.33f),
        _ => (0.60f, 12, 0.30f)
    };

    private void SpawnEnemy()
    {
        GameObject enemy = Instantiate(enemyPrefabs[0], level.StartPoint.position, Quaternion.identity);
        spawnedThisWave++;
        bool armored = Campaign.Armor && ((CurrentWave == 3 && spawnedThisWave % 6 == 0) ||
            (CurrentWave >= 4 && spawnedThisWave % 4 == 0));
        bool runner = Campaign.Runners && CurrentWave >= 4 && spawnedThisWave % 6 == 1;
        EnemyMovement movement = enemy.GetComponent<EnemyMovement>();
        movement.SetLane(((spawnedThisWave + 1) % 3 - 1) * 0.32f);
        int extraHealth = CurrentWave >= 6 ? 1 + (CurrentWave - 6) / 3 : 0;
        if (runner)
        {
            movement.SetRunnerSpeed();
            if (extraHealth > 0) extraHealth--;
        }

        int armorHealth = armored ? (CurrentWave == 3 ? 2 : 3) : 0;
        enemy.GetComponent<Health>().SetWaveStats(extraHealth, armorHealth, runner);
        enemy.GetComponent<ZombieAnimator>().SetVariant(armored, runner);
    }
}
