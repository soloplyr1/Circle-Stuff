using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public class GroundSpawner : MonoBehaviour
{
    [Header("Referensi")]
    public Transform player;
    public GameObject groundPrefab;

    [Header("Posisi & Ukuran Ground")]
    public float groundY = -6f;
    public float groundHeight = 10f;
    public float minGroundWidth = 15f; // Ubah ke 50f jika ingin selalu sepanjang ground awal
    public float maxGroundWidth = 50f;

    [Header("Lebar Celah Lava (Gap)")]
    public float minGap = 4f;
    public float maxGap = 10f; // Pastikan lebih kecil dari jarak lompat maksimal player

    [Header("Batas Spawn & Hapus")]
    public float spawnAheadDistance = 60f;
    public float destroyBehindDistance = 60f;

    // Ground awal di x = 0 dengan scale.x = 50 berarti tepi kanannya di x = 25
    private float nextSpawnEdgeX = 25f;
    private Queue<GameObject> spawnedGrounds = new Queue<GameObject>();

    void Update()
    {
        if (player == null || groundPrefab == null) return;

        // Spawn ground baru sebelum layar kamera mencapai ujung kanan
        while (player.position.x + spawnAheadDistance > nextSpawnEdgeX)
        {
            SpawnNextGround();
        }

        // Hapus ground lama di belakang player agar memori tidak penuh
        if (spawnedGrounds.Count > 0)
        {
            GameObject oldest = spawnedGrounds.Peek();
            float oldestRightEdge = oldest.transform.position.x + (oldest.transform.localScale.x / 2f);

            if (oldestRightEdge < player.position.x - destroyBehindDistance)
            {
                Destroy(spawnedGrounds.Dequeue());
            }
        }
    }

    void SpawnNextGround()
    {
        float gap = Random.Range(minGap, maxGap);
        float width = Random.Range(minGroundWidth, maxGroundWidth);

        // Hitung titik tengah ground baru berdasarkan tepi kanan sebelumnya + celah
        float centerX = nextSpawnEdgeX + gap + (width / 2f);
        Vector3 spawnPos = new Vector3(centerX, groundY, 0f);

        GameObject newGround = Instantiate(groundPrefab, spawnPos, Quaternion.identity);
        newGround.transform.localScale = new Vector3(width, groundHeight, 1f);

        spawnedGrounds.Enqueue(newGround);

        // Perbarui patokan tepi kanan untuk spawn berikutnya
        nextSpawnEdgeX = centerX + (width / 2f);
    }
}