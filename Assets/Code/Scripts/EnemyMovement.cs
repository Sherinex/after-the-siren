using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody2D rb;

    [Header("Attributes")]
    [SerializeField] private float MoveSpeed = 2f;

    private Transform[] path;
    private float laneOffset;
    private Vector2 destination;
    private int waypointIndex;
    private Health health;
    private SpriteRenderer spriteRenderer;
    private Color unslowedColor;
    private float slowStrength;
    private float slowUntil;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        health = GetComponent<Health>();
        Hitbox = GetComponent<Collider2D>();
    }

    private void Start()
    {
        path = LevelManager.main.path;
        if (IsFollowingPath) destination = LaneWaypoint();
    }

    public Health Health => health;
    public Collider2D Hitbox { get; private set; }
    public Vector2 Velocity => rb.linearVelocity;
    public void SetLane(float offset) => laneOffset = offset;

    private Vector2 LaneWaypoint()
    {
        Vector2 center = path[waypointIndex].position;
        if (waypointIndex == path.Length - 1) return center;
        Vector2 previous = waypointIndex == 0 ? LevelManager.main.StartPoint.position : path[waypointIndex - 1].position;
        Vector2 incoming = (center - previous).normalized;
        Vector2 outgoing = ((Vector2)path[waypointIndex + 1].position - center).normalized;
        Vector2 bisector = Vector2.Perpendicular(incoming + outgoing);
        return center + laneOffset * bisector / Mathf.Max(1f, 1f + Vector2.Dot(incoming, outgoing));
    }

    public void SetRunnerSpeed() => MoveSpeed *= 1.32f;

    public bool IsFollowingPath => health.Alive && path != null && waypointIndex < path.Length;

    public bool IsAheadOf(EnemyMovement other)
    {
        if (waypointIndex != other.waypointIndex)
            return waypointIndex > other.waypointIndex;

        return (rb.position - destination).sqrMagnitude < (other.rb.position - other.destination).sqrMagnitude;
    }

    public void ApplySlow(float strength, float duration)
    {
        ClearExpiredSlow();
        if (slowStrength == 0f && spriteRenderer != null)
        {
            unslowedColor = spriteRenderer.color;
            spriteRenderer.color = Color.Lerp(unslowedColor, new Color(0.45f, 0.76f, 0.72f), 0.6f);
        }

        // Repeated shots extend the slow without multiplying it.
        slowStrength = Mathf.Max(slowStrength, strength);
        slowUntil = Mathf.Max(slowUntil, Time.time + duration);
    }

    private void ClearExpiredSlow()
    {
        if (slowStrength == 0f || Time.time < slowUntil) return;
        slowStrength = 0f;
        if (spriteRenderer != null) spriteRenderer.color = unslowedColor;
    }

    private void FixedUpdate()
    {
        if (!IsFollowingPath) return;
        ClearExpiredSlow();

        Vector2 toWaypoint = destination - rb.position;
        while (toWaypoint.sqrMagnitude <= 0.000001f)
        {
            waypointIndex++;
            if (waypointIndex >= path.Length)
            {
                rb.linearVelocity = Vector2.zero;
                health.ReachBase();
                Destroy(gameObject);
                return;
            }

            destination = LaneWaypoint();
            toWaypoint = destination - rb.position;
        }

        float maxSpeed = MoveSpeed * (1f - slowStrength);
        rb.linearVelocity = Vector2.ClampMagnitude(toWaypoint / Time.fixedDeltaTime, maxSpeed);
        rb.rotation = Mathf.Atan2(toWaypoint.y, toWaypoint.x) * Mathf.Rad2Deg;
    }
}
