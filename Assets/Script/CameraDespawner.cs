using UnityEngine;

public class CameraDespawner : MonoBehaviour
{
    [Header("Jarak Aman di Luar Tepi Layar (kelipatan ukuran kamera)")]
    public float marginX = 1.5f;        // 1.5x lebar layar di kiri & kanan
    public float bottomMargin = 2.0f;   // 2x tinggi layar di bawah kamera
    public float topMargin = 2.5f;      // 2.5x tinggi layar di atas kamera

    [Header("Pengaturan Despawn")]
    public bool despawnAboveCamera = false; // Matikan agar musuh di atas tidak hilang sebelum tersusul
    public float graceTime = 2.5f;

    // Menjaga kompatibilitas dengan EnemySpawner.cs (baris 363)
    // tanpa mempersempit batas aman 2x kamera.
    public float viewportMargin
    {
        get => bottomMargin;
        set
        {
            marginX = Mathf.Max(marginX, value);
            bottomMargin = Mathf.Max(bottomMargin, value);
        }
    }

    private Camera mainCam;
    private float spawnTime;

    void Start()
    {
        mainCam = Camera.main;
        spawnTime = Time.time;
    }

    void Update()
    {
        if (mainCam == null) return;
        if (Time.time - spawnTime < graceTime) return;

        Vector3 vp = mainCam.WorldToViewportPoint(transform.position);

        bool outsideX = vp.x < -marginX || vp.x > 1f + marginX;
        bool outsideBottom = vp.y < -bottomMargin;
        bool outsideTop = despawnAboveCamera && vp.y > 1f + topMargin;

        if (outsideX || outsideBottom || outsideTop)
        {
            Destroy(gameObject);
        }
    }
}