using UnityEngine;

// Короткий эффект из нескольких кадров (вспышка выстрела, попадание).
// Показывает кадры по очереди один раз и удаляет объект.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteEffect : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float framesPerSecond = 20f;
    [SerializeField] private bool randomFlip = true; // чтобы эффекты не были одинаковыми

    private SpriteRenderer spriteRenderer;
    private float timer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Start()
    {
        if (frames == null || frames.Length == 0 || framesPerSecond <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        if (randomFlip) spriteRenderer.flipY = Random.value < 0.5f;
        spriteRenderer.sprite = frames[0];
    }

    private void Update()
    {
        timer += Time.deltaTime;
        int frame = Mathf.FloorToInt(timer * framesPerSecond);
        if (frame >= frames.Length)
        {
            Destroy(gameObject);
            return;
        }
        spriteRenderer.sprite = frames[frame];
    }
}
