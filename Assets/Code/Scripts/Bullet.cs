using UnityEngine;

public class Bullet : MonoBehaviour
{
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private float bulletSpeed = 12f;
    [SerializeField] private int bulletDamage = 1;
    [SerializeField] private float lifeTime = 3f;
    [SerializeField, Range(0f, 0.9f)] private float slowStrength;
    [SerializeField, Min(0f)] private float slowDuration;

    public int Damage => bulletDamage;
    public float Speed => bulletSpeed;
    public float SlowStrength => slowStrength;
    public float SlowDuration => slowDuration;

    private float launchedDamage;
    private float ActiveDamage => launchedDamage > 0f ? launchedDamage : bulletDamage;
    private EnemyMovement target;
    private Health reservedHealth;

    public void Launch(EnemyMovement enemy, float bonusDamage)
    {
        target = enemy;
        launchedDamage = bulletDamage + bonusDamage;
        reservedHealth = enemy.Health;
        reservedHealth.ReserveDamage(launchedDamage);
        Aim(enemy.transform.position - transform.position);
        Destroy(gameObject, lifeTime);
    }

    private void FixedUpdate()
    {
        if (target == null || !target.IsFollowingPath)
        {
            Destroy(gameObject);
            return;
        }

        // Test the whole step so even a fast round cannot jump over its target.
        Vector2 contact = target.Hitbox.ClosestPoint(rb.position);
        Vector2 travel = contact - rb.position;
        float step = bulletSpeed * Time.fixedDeltaTime;
        if (travel.sqrMagnitude <= step * step)
        {
            if (slowStrength > 0f) target.ApplySlow(slowStrength, slowDuration);
            ReleaseDamage();
            target.Health.TakeDamage(ActiveDamage);
            if (hitEffectPrefab != null) Instantiate(hitEffectPrefab, contact, transform.rotation);
            enabled = false;
            Destroy(gameObject);
            return;
        }

        Aim(travel);
        rb.MovePosition(rb.position + travel.normalized * step);
    }

    private void Aim(Vector2 direction)
    {
        rb.rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
    }

    private void ReleaseDamage()
    {
        if (reservedHealth != null) reservedHealth.ReleaseDamage(ActiveDamage);
        reservedHealth = null;
    }

    private void OnDestroy() => ReleaseDamage();
}
