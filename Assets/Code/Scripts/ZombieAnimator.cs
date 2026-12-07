using UnityEngine;

// Анимация ходьбы зомби: по очереди показывает кадры спрайта.
// Кадры лежат подряд: скин 1 (4 кадра), скин 2 (4 кадра) и т.д.
// При появлении каждый зомби случайно выбирает себе скин.
[RequireComponent(typeof(SpriteRenderer))]
public class ZombieAnimator : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private Sprite[] armoredFrames;
    [SerializeField] private Sprite[] runnerFrames;
    [SerializeField] private int framesPerSkin = 4;
    [SerializeField] private float framesPerSecond = 6f;

    private SpriteRenderer spriteRenderer;
    private int skinStart;
    private int frame;
    private float timer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void SetVariant(bool armored, bool runner)
    {
        if (!armored && !runner) return;

        Sprite[] variantFrames = armored ? armoredFrames : runnerFrames;
        if (variantFrames == null || variantFrames.Length == 0) return;

        frames = variantFrames;
        framesPerSkin = variantFrames.Length;
        framesPerSecond = armored ? 5f : 10f;
    }

    private void Start()
    {
        if (frames == null || frames.Length == 0 || framesPerSkin <= 0)
        {
            enabled = false;
            return;
        }

        int skins = Mathf.Max(1, frames.Length / framesPerSkin);
        skinStart = Random.Range(0, skins) * framesPerSkin;
        frame = Random.Range(0, framesPerSkin); // чтобы зомби шагали не в ногу
        ShowFrame();
    }

    private void Update()
    {
        if (framesPerSecond <= 0f) return;

        timer += Time.deltaTime;
        float step = 1f / framesPerSecond;
        while (timer >= step)
        {
            timer -= step;
            frame = (frame + 1) % framesPerSkin;
            ShowFrame();
        }
    }

    private void ShowFrame()
    {
        int i = skinStart + frame;
        if (i < frames.Length && frames[i] != null)
        {
            spriteRenderer.sprite = frames[i];
        }
    }
}
