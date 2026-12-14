using UnityEngine;

public class BossSpawner : MonoBehaviour
{
    [Header("Referensi")]
    public PlayerPull player;

    [Header("Syarat & Lokasi Spawn")]
    public int scoreToSpawn = 150;
    public Vector2 spawnOffset = new Vector2(14f, 4f);
    public float minSpawnY = 3f;

    private bool spawned = false;

    void Start()
    {
        if (player == null || !player.gameObject.scene.IsValid())
        {
            player = FindAnyObjectByType<PlayerPull>();
        }
    }

    void Update()
    {
        if (spawned || player == null) return;

        if (player.CurrentScore >= scoreToSpawn)
        {
            SpawnBoss();
        }
    }

    void SpawnBoss()
    {
        spawned = true;

        Vector2 pos = (Vector2)player.transform.position + spawnOffset;
        pos.y = Mathf.Max(pos.y, minSpawnY);

        var go = new GameObject("Boss");
        var boss = go.AddComponent<Boss>();
        boss.Init(player, pos);
    }
}