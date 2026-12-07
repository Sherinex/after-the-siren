using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class Turret : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform turretRotationPoint;
    [SerializeField] private LayerMask enemyMask;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firingPoint;
    [SerializeField] private GameObject muzzleFlashPrefab;
    [Header("Attributes")]
    [SerializeField] private float targetingRange = 3f;
    [SerializeField] private float rotationSpeed = 200f;
    [SerializeField] private float bps = 1f;
    [SerializeField] private int bonusDamage;
    private int upgradeLevel = 1;

    public float ShotsPerSecond => RateAt(upgradeLevel);
    public float Range => RangeAt(upgradeLevel);
    public Bullet Projectile => bulletPrefab.GetComponent<Bullet>();
    public float DamagePerShot => DamageAt(upgradeLevel);

    public float RateAt(int level) => bps * (level switch { 2 => 1.18f, 3 => 1.40f, _ => 1f });
    public float RangeAt(int level) => targetingRange * (level switch { 2 => 1.12f, 3 => 1.25f, _ => 1f });
    public float DamageAt(int level) => Projectile.Damage + BonusDamageAt(level);
    private float BonusDamageAt(int level) => bonusDamage + Mathf.Max(0, level - 1) * (Projectile.Damage + bonusDamage) * .375f;

    public void SetUpgradeLevel(int level)
    {
        upgradeLevel = level;
        Plot.ApplyUpgradeLook(turretRotationPoint.GetComponentInChildren<SpriteRenderer>(), level, Projectile.SlowStrength > 0f);
        nextShot = Mathf.Min(nextShot, Time.time + 1f / ShotsPerSecond);
    }

    private EnemyMovement target;
    private float nextShot;
    private float projectileSpeed;
    private readonly List<Collider2D> candidates = new List<Collider2D>(32);
    private ContactFilter2D targetFilter;

    private void Awake()
    {
        projectileSpeed = Projectile.Speed;
        targetFilter.SetLayerMask(enemyMask);
    }

    private void Update()
    {
        if (target == null || !target.Health.NeedsDamage || !target.IsFollowingPath ||
            ((Vector2)(target.transform.position - transform.position)).sqrMagnitude > Range * Range)
            FindTarget();
        if (target == null) return;

        Vector2 direction = (Vector2)(target.transform.position - turretRotationPoint.position);
        float flight = Vector2.Distance(firingPoint.position, target.transform.position) / projectileSpeed;
        direction += target.Velocity * Mathf.Min(flight, 0.15f);
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Quaternion aim = Quaternion.Euler(0f, 0f, angle);
        turretRotationPoint.rotation = Quaternion.RotateTowards(turretRotationPoint.rotation, aim, rotationSpeed * Time.deltaTime);
        if (Time.time < nextShot || Quaternion.Angle(turretRotationPoint.rotation, aim) > 8f) return;

        Bullet round = Instantiate(bulletPrefab, firingPoint.position, firingPoint.rotation).GetComponent<Bullet>();
        round.Launch(target, BonusDamageAt(upgradeLevel));
        nextShot = Time.time + 1f / ShotsPerSecond;
        if (muzzleFlashPrefab != null)
        {
            GameObject flash = Instantiate(muzzleFlashPrefab, firingPoint.position, firingPoint.rotation);
            flash.transform.SetParent(firingPoint, true);
        }
    }

    private void FindTarget()
    {
        target = null;
        Physics2D.OverlapCircle(transform.position, Range, targetFilter, candidates);
        foreach (Collider2D hit in candidates)
        {
            if (!hit.TryGetComponent(out EnemyMovement enemy) || !enemy.IsFollowingPath || !enemy.Health.NeedsDamage) continue;
            if (((Vector2)(enemy.transform.position - transform.position)).sqrMagnitude > Range * Range) continue;
            if (target == null || enemy.IsAheadOf(target)) target = enemy;
        }
    }
#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Handles.color = Color.cyan;
        Handles.DrawWireDisc(transform.position, transform.forward, Range);
    }
#endif
}
