using UnityEngine;

public class PortalManager : MonoBehaviour
{
    [Header("Referensi")]
    public PlayerPull player;
    public GameObject portalPrefab;
    public PortalPointer pointerArrow;

    [Header("Syarat & Lokasi Spawn Portal")]
    public int targetScore = 300;        // Skor yang harus dikumpulkan agar portal muncul
    public float minSpawnDistance = 12f; // Jarak minimal portal dari player
    public float maxSpawnDistance = 22f; // Jarak maksimal portal dari player
    public float minPortalY = 4f;        // Batas minimal Y agar tidak spawn di Lava/Ground

    private bool hasSpawned = false;

    void Start()
    {
        if (player == null || !player.gameObject.scene.IsValid())
        {
            player = FindFirstObjectByType<PlayerPull>();
        }
    }

    void Update()
    {
        if (hasSpawned || player == null || portalPrefab == null) return;

        if (player.CurrentScore >= targetScore)
        {
            SpawnPortal();
        }
    }

    void SpawnPortal()
    {
        hasSpawned = true;

        Vector2 spawnPos = (Vector2)player.transform.position + Vector2.up * minSpawnDistance;

        for (int i = 0; i < 15; i++)
        {
            // Pilih sudut acak (cenderung ke samping atau ke atas)
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float dist = UnityEngine.Random.Range(minSpawnDistance, maxSpawnDistance);
            Vector2 candidate = (Vector2)player.transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

            if (candidate.y < minPortalY)
            {
                candidate.y = minPortalY + UnityEngine.Random.Range(1f, 6f);
            }

            spawnPos = candidate;
            break;
        }

        GameObject portal = Instantiate(portalPrefab, spawnPos, Quaternion.identity);

        if (pointerArrow != null)
        {
            pointerArrow.SetTarget(portal.transform);
        }
    }
}