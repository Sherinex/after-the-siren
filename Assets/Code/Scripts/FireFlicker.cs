using UnityEngine;
using UnityEngine.Rendering.Universal;

// Анимация огня: языки пламени колышутся, свет мерцает
public class FireFlicker : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform[] flames;
    [SerializeField] private Light2D fireLight;

    [Header("Attributes")]
    [SerializeField] private float speed = 6f;

    private Vector3[] baseScales;
    private float baseIntensity;
    private float seed;

    private void Start()
    {
        seed = Random.value * 100f;
        baseScales = new Vector3[flames.Length];
        for (int i = 0; i < flames.Length; i++)
        {
            baseScales[i] = flames[i].localScale;
        }
        if (fireLight != null) baseIntensity = fireLight.intensity;
    }

    private void Update()
    {
        float t = Time.time * speed;
        for (int i = 0; i < flames.Length; i++)
        {
            float height = Mathf.PerlinNoise(t + i * 3.7f, seed);
            float sway = Mathf.PerlinNoise(seed, t * 1.3f + i);
            Vector3 s = baseScales[i];
            flames[i].localScale = new Vector3(s.x * (0.92f + 0.16f * sway), s.y * (0.8f + 0.4f * height), s.z);
            flames[i].localRotation = Quaternion.Euler(0f, 0f, (sway - 0.5f) * 14f);
        }

        if (fireLight != null)
        {
            fireLight.intensity = baseIntensity * (0.75f + 0.5f * Mathf.PerlinNoise(t * 0.8f, seed + 10f));
        }
    }
}
