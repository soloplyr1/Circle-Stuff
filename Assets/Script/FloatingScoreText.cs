using UnityEngine;
using TMPro;

public class FloatingScoreText : MonoBehaviour
{
    [Header("Animasi Gerak & Pudar")]
    public float floatSpeed = 2.2f;
    public float lifetime = 0.85f;
    public float randomHorizontalSpread = 0.6f;
    public float popScalePeak = 1.35f;
    public float popDuration = 0.14f;
    public bool showMultiplierTag = true;

    private TMP_Text textMesh;
    private Vector3 moveDirection;
    private Vector3 baseScale;
    private Color baseColor;
    private float elapsed = 0f;

    void Awake()
    {
        textMesh = GetComponentInChildren<TMP_Text>();
        baseScale = transform.localScale;
    }

    public void Setup(int finalScore, float multiplier, Color color)
    {
        if (textMesh == null) textMesh = GetComponentInChildren<TMP_Text>();
        if (textMesh == null) return;

        baseColor = color;
        textMesh.color = baseColor;

        if (showMultiplierTag && multiplier > 1f)
        {
            textMesh.text = $"+{finalScore}\n<size=55%>x{multiplier:0.##}</size>";
        }
        else
        {
            textMesh.text = $"+{finalScore}";
        }

        // Sedikit perbesar ukuran teks saat multiplier aktif agar terasa makin puas
        float multiplierBoost = 1f + (multiplier - 1f) * 0.25f;
        baseScale = transform.localScale * multiplierBoost;

        float driftX = UnityEngine.Random.Range(-randomHorizontalSpread, randomHorizontalSpread);
        moveDirection = new Vector3(driftX, floatSpeed, 0f);
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, lifetime));

        // Gerak naik sedikit melambat di akhir
        transform.position += moveDirection * (1f - t * 0.5f) * Time.deltaTime;

        // Efek pop (membesar cepat lalu kembali ke ukuran normal)
        if (elapsed < popDuration)
        {
            float popT = elapsed / popDuration;
            float scaleFactor = Mathf.Lerp(0.4f, popScalePeak, popT);
            transform.localScale = baseScale * scaleFactor;
        }
        else
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * 12f);
        }

        // Mulai memudar pada 45% sisa waktu hidup
        if (textMesh != null && t > 0.55f)
        {
            float fadeT = (t - 0.55f) / 0.45f;
            Color c = baseColor;
            c.a = Mathf.Lerp(1f, 0f, fadeT);
            textMesh.color = c;
        }

        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}