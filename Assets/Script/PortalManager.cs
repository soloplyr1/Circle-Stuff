using UnityEngine;

public class PortalManager : MonoBehaviour
{
    [Header("Referensi")]
    public PlayerPull player;
    public GameObject portalPrefab;
    public PortalPointer pointerArrow;

    [Header("Lokasi Spawn Portal (relatif terhadap player)")]
    public float minSpawnDistance = 12f; // Jarak minimal portal dari player
    public float maxSpawnDistance = 22f; // Jarak maksimal portal dari player
    public float minPortalY = 4f;        // Batas minimal Y agar tidak spawn di Lava/Ground

    private bool hasSpawned = false;

    void OnEnable()
    {
        Boss.OnDefeated += SpawnPortal;
    }

    void OnDisable()
    {
        Boss.OnDefeated -= SpawnPortal;
    }

    void Start()
    {
        if (player == null || !player.gameObject.scene.IsValid())
        {
            player = FindAnyObjectByType<PlayerPull>();
        }
    }

    void SpawnPortal()
    {
        if (hasSpawned || player == null || portalPrefab == null) return;
        hasSpawned = true;

        // Pilih sudut acak di sekitar player
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        float dist = UnityEngine.Random.Range(minSpawnDistance, maxSpawnDistance);
        Vector2 spawnPos = (Vector2)player.transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

        if (spawnPos.y < minPortalY)
        {
            spawnPos.y = minPortalY + UnityEngine.Random.Range(1f, 6f);
        }

        GameObject portal = Instantiate(portalPrefab, spawnPos, Quaternion.identity);

        if (pointerArrow != null)
        {
            pointerArrow.SetTarget(portal.transform);
        }
    }
}