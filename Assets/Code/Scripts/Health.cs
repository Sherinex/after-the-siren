using UnityEngine;

public class Health : MonoBehaviour
{
    [Header("Attributes")]
    [SerializeField] private int hitPoints = 3;
    [SerializeField] private int currencyWorth = 4;
    private bool isDestroyed = false;
    private float damageTaken;
    private float incomingDamage;
    public bool NeedsDamage => !isDestroyed && hitPoints - damageTaken > incomingDamage;
    public bool Alive => !isDestroyed;
    public void ReserveDamage(float amount) => incomingDamage += amount;
    public void ReleaseDamage(float amount) => incomingDamage = Mathf.Max(0f, incomingDamage - amount);

    public void SetWaveStats(int extraHealth, int armorHealth, bool runner)
    {
        hitPoints += extraHealth + armorHealth;
        if (runner) currencyWorth += 2;
        if (armorHealth > 0) currencyWorth += 4;
    }

    public void ReachBase()
    {
        if (isDestroyed) return;
        isDestroyed = true;
        LevelManager.main.EnemyReachedBase();
        EnemySpawner.onEnemyDestroy.Invoke();
    }

    public void TakeDamage(float dmg)
    {
        if (isDestroyed) return;
        damageTaken += dmg;

        if (damageTaken >= hitPoints)
        {
            isDestroyed = true;
            LevelManager.main.IncreaseCurrency(currencyWorth);
            EnemySpawner.onEnemyDestroy.Invoke();
            Destroy(gameObject);
        }
    }
}
