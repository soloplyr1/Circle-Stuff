using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    private enum EnemyType { RedSphere, PurpleSphere, GreenSpike, BlackHole }

    [Header("Referensi")]
    public Transform player;
    public Transform spawnContainer; // Opsional: seret objek Gameplay agar Hierarchy tetap rapi

    [Header("Prefab Musuh")]
    public GameObject redSpherePrefab;
    public GameObject purpleSpherePrefab;
    public GameObject greenSpikePrefab;
    public GameObject blackHolePrefab;

    [Header("Sistem Chunk 2D (Merata Atas, Bawah, Kiri, Kanan)")]
    public float chunkSize = 14f;              // Ukuran sisi kotak chunk (unit Unity)
    public float baseEnemiesPerChunk = 5f;     // Jumlah musuh normal (100%) per kotak chunk
    public float spawnMarginScreens = 0.85f;   // Area persiapan spawn di luar ke-4 tepi kamera
    public float despawnMarginScreens = 2.0f;  // Zona aman 2x kamera sebelum chunk dihapus
    public int maxChunksPerFrame = 6;          // Batas chunk baru per frame agar boost tidak lag
    public float playerSafeRadius = 3.5f;      // Jarak minimal spawn dari posisi player

    [Header("Potongan 30% Awal & Pengurangan Ketinggian")]
    [Range(0.1f, 1f)]
    public float earlyDensityMultiplier = 0.7f; // 0.7 = potong 30% musuh di awal
    public float earlyRampUpHeight = 150f;      // Ketinggian saat kepadatan kembali 100% (0 = permanen 70%)
    public float decayStartHeight = 1500f;      // Ketinggian saat spawn mulai berkurang
    public float decayHeightStep = 200f;        // Setiap kenaikan 200 unit, spawn berkurang
    [Range(0.05f, 0.9f)]
    public float decayPercentPerStep = 0.20f;   // Pengurangan 20% per step ketinggian

    [Header("Pengaman Area Ground (Agar Player Bisa Naik Lagi)")]
    public float groundLevelMaxY = 20f;        // Batas atas zona ground
    public int minGroundEnemies = 30;          // Minimal musuh area ground (otomatis dikali 0.7 di awal)
    public float groundSpawnHalfWidth = 35f;   // Lebar area kiri-kanan player untuk pengaman ground
    public bool groundOnlySafeSpheres = true;  // Centang agar musuh ground hanya Merah/Ungu (bisa dipantulkan)
    public int maxGroundRefillPerFrame = 3;

    [Header("Sistem Cluster (1:200 & 10% Giant Black Hole)")]
    public int clusterChanceDenominator = 200; // Peluang 1 banding 200
    [Range(0f, 1f)]
    public float clusterBlackHoleChance = 0.10f; // 10% dari cluster menjadi 1 Black Hole 2x
    public float giantBlackHoleScaleMultiplier = 2f;
    public int clusterMinCount = 5;            // Jumlah minimal musuh merah & ungu dalam 1 cluster
    public int clusterMaxCount = 9;            // Jumlah maksimal musuh merah & ungu dalam 1 cluster
    public float clusterSpreadRadius = 3.2f;   // Radius sebaran cluster
    public float clusterMinSpacing = 0.9f;     // Jarak rapat antar musuh di dalam cluster
    [Range(0f, 1f)]
    public float clusterPurpleRatio = 0.30f;   // 30% Ungu, 70% Merah di dalam cluster

    [Header("Sistem Black Hole Reguler (33% -> 66% -> 100%)")]
    public int spheresPerBlackHoleRoll = 50;   // Hitungan bola (Merah/Ungu) per undian

    [Header("Area & Jarak Aman Spawn")]
    public float minSpawnY = 2f;               // Batas bawah agar tidak spawn di dalam Ground/Lava
    public float minSpacing = 1.6f;            // Jarak minimal antar musuh normal
    public float despawnGraceTime = 3f;

    private Camera mainCam;
    private Vector2 lastPlayerPos;

    private readonly List<EnemyType> shuffleBag = new List<EnemyType>();
    private readonly Dictionary<Vector2Int, List<GameObject>> loadedChunks = new Dictionary<Vector2Int, List<GameObject>>();
    private readonly List<Vector2Int> pendingChunks = new List<Vector2Int>();
    private readonly List<Vector2Int> chunksToUnload = new List<Vector2Int>();

    // Pelacakan Black Hole reguler
    private int sphereCountSinceLastRoll = 0;
    private int blackHolePityStage = 0;        // 0 = 33%, 1 = 66%, 2 = 100%
    private bool pendingBlackHole = false;
    private GameObject activeRegularBlackHole = null;

    void Start()
    {
        mainCam = Camera.main;

        if (player == null || !player.gameObject.scene.IsValid())
        {
            PlayerPull found = FindFirstObjectByType<PlayerPull>();
            if (found != null) player = found.transform;
        }

        if (player != null)
        {
            lastPlayerPos = player.position;
        }

        RefillShuffleBag();

        // Langsung isi semua chunk di sekitar kamera sejak frame pertama (atas, kiri, kanan, ground)
        if (mainCam != null)
        {
            UpdateChunks(Vector2.up, int.MaxValue);
            MaintainGroundSafety(GetTargetGroundEnemies());
        }
    }

    void Update()
    {
        if (player == null || mainCam == null) return;

        Vector2 currentPos = player.position;
        Vector2 delta = currentPos - lastPlayerPos;
        lastPlayerPos = currentPos;

        Vector2 moveDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector2.zero;

        // 1. Kelola spawn & despawn chunk secara merata ke 4 arah
        UpdateChunks(moveDir, maxChunksPerFrame);

        // 2. Pengaman ground jika player jatuh ke bawah setelah banyak menghancurkan bola ground
        if (currentPos.y <= groundLevelMaxY + 12f)
        {
            MaintainGroundSafety(maxGroundRefillPerFrame);
        }
    }

    void UpdateChunks(Vector2 moveDir, int spawnBudget)
    {
        float safeChunkSize = Mathf.Max(4f, chunkSize);
        float camHalfH = mainCam.orthographicSize;
        float camHalfW = camHalfH * mainCam.aspect;
        float camW = camHalfW * 2f;
        float camH = camHalfH * 2f;
        Vector2 camPos = mainCam.transform.position;

        // Pastikan batas despawn selalu lebih lebar dari batas spawn agar tidak berkedip
        float safeSpawnMargin = Mathf.Max(0.25f, spawnMarginScreens);
        float safeDespawnMargin = Mathf.Max(despawnMarginScreens, safeSpawnMargin + 0.5f);

        // Area zona aman 2x kamera
        float keepMinX = camPos.x - camHalfW - (camW * safeDespawnMargin);
        float keepMaxX = camPos.x + camHalfW + (camW * safeDespawnMargin);
        float keepMinY = camPos.y - camHalfH - (camH * safeDespawnMargin);
        float keepMaxY = camPos.y + camHalfH + (camH * safeDespawnMargin);

        // 1. Hapus chunk yang sudah sepenuhnya keluar dari zona aman 2x kamera
        chunksToUnload.Clear();
        foreach (var kvp in loadedChunks)
        {
            Vector2Int coord = kvp.Key;
            float cMinX = coord.x * safeChunkSize;
            float cMaxX = cMinX + safeChunkSize;
            float cMinY = coord.y * safeChunkSize;
            float cMaxY = cMinY + safeChunkSize;

            bool outsideKeep = cMaxX < keepMinX || cMinX > keepMaxX || cMaxY < keepMinY || cMinY > keepMaxY;
            if (outsideKeep)
            {
                chunksToUnload.Add(coord);
            }
        }

        for (int i = 0; i < chunksToUnload.Count; i++)
        {
            Vector2Int coord = chunksToUnload[i];
            List<GameObject> enemies = loadedChunks[coord];

            for (int j = 0; j < enemies.Count; j++)
            {
                GameObject enemy = enemies[j];
                if (enemy == null) continue;

                // Hanya hapus musuh yang memang sudah berada di luar zona aman 2x kamera
                Vector2 pos = enemy.transform.position;
                bool enemyOutsideKeep = pos.x < keepMinX || pos.x > keepMaxX || pos.y < keepMinY || pos.y > keepMaxY;
                if (enemyOutsideKeep)
                {
                    Destroy(enemy);
                }
            }

            loadedChunks.Remove(coord);
        }

        // 2. Cari semua chunk yang masuk area spawn (kiri, kanan, atas, bawah)
        float spawnMinX = camPos.x - camHalfW - (camW * safeSpawnMargin);
        float spawnMaxX = camPos.x + camHalfW + (camW * safeSpawnMargin);
        float spawnMinY = Mathf.Max(minSpawnY, camPos.y - camHalfH - (camH * safeSpawnMargin));
        float spawnMaxY = camPos.y + camHalfH + (camH * safeSpawnMargin);

        int minCX = Mathf.FloorToInt(spawnMinX / safeChunkSize);
        int maxCX = Mathf.FloorToInt(spawnMaxX / safeChunkSize);
        int minCY = Mathf.FloorToInt(spawnMinY / safeChunkSize);
        int maxCY = Mathf.FloorToInt(spawnMaxY / safeChunkSize);

        pendingChunks.Clear();
        for (int cx = minCX; cx <= maxCX; cx++)
        {
            for (int cy = minCY; cy <= maxCY; cy++)
            {
                float cMaxY = (cy + 1) * safeChunkSize;
                if (cMaxY <= minSpawnY) continue;

                Vector2Int coord = new Vector2Int(cx, cy);
                if (!loadedChunks.ContainsKey(coord))
                {
                    pendingChunks.Add(coord);
                }
            }
        }

        if (pendingChunks.Count == 0) return;

        // Prioritaskan chunk terdekat di arah gerak player agar boost / gerak menyamping selalu terisi dulu
        Vector2 focusPoint = camPos + moveDir * Mathf.Max(camHalfW, camHalfH);
        pendingChunks.Sort((a, b) =>
        {
            Vector2 centerA = new Vector2((a.x + 0.5f) * safeChunkSize, (a.y + 0.5f) * safeChunkSize);
            Vector2 centerB = new Vector2((b.x + 0.5f) * safeChunkSize, (b.y + 0.5f) * safeChunkSize);
            return (centerA - focusPoint).sqrMagnitude.CompareTo((centerB - focusPoint).sqrMagnitude);
        });

        int toLoad = Mathf.Min(pendingChunks.Count, spawnBudget);
        for (int i = 0; i < toLoad; i++)
        {
            SpawnChunk(pendingChunks[i], safeChunkSize, safeDespawnMargin);
        }
    }

    void SpawnChunk(Vector2Int coord, float safeChunkSize, float safeDespawnMargin)
    {
        List<GameObject> chunkEnemies = new List<GameObject>();
        loadedChunks[coord] = chunkEnemies;

        float minX = coord.x * safeChunkSize;
        float maxX = minX + safeChunkSize;
        float rawMinY = coord.y * safeChunkSize;
        float maxY = rawMinY + safeChunkSize;
        float validMinY = Mathf.Max(minSpawnY, rawMinY);

        if (validMinY >= maxY) return;

        float validHeightRatio = (maxY - validMinY) / safeChunkSize;
        float centerY = (validMinY + maxY) * 0.5f;

        float density = GetDensityFactor(centerY);
        float expectedCount = baseEnemiesPerChunk * density * validHeightRatio;

        // Pembulatan probabilistik agar pengurangan kepadatan tetap halus di semua ketinggian
        int targetCount = Mathf.FloorToInt(expectedCount);
        if (UnityEngine.Random.value < (expectedCount - targetCount))
        {
            targetCount++;
        }

        for (int i = 0; i < targetCount; i++)
        {
            if (!FindValidPositionInRect(minX, maxX, validMinY, maxY, out Vector2 spawnPos))
                continue;

            bool isGroundZone = spawnPos.y <= groundLevelMaxY;

            // Peluang Cluster (1:200) di luar zona ground aman
            if (!isGroundZone && clusterChanceDenominator > 0 && UnityEngine.Random.Range(0, clusterChanceDenominator) == 0)
            {
                SpawnCluster(spawnPos, chunkEnemies, safeDespawnMargin);
                continue;
            }

            EnemyType type;
            if (isGroundZone && groundOnlySafeSpheres)
            {
                type = UnityEngine.Random.value < 0.15f ? EnemyType.PurpleSphere : EnemyType.RedSphere;
                RegisterSphereSpawned();
            }
            else
            {
                type = DrawNextEnemyType();
            }

            SpawnSingleEnemy(type, spawnPos, 1f, false, chunkEnemies, safeDespawnMargin);
        }
    }

    bool FindValidPositionInRect(float minX, float maxX, float minY, float maxY, out Vector2 resultPos)
    {
        float pad = Mathf.Min(minSpacing * 0.5f, (maxX - minX) * 0.2f);
        float x0 = minX + pad;
        float x1 = maxX - pad;
        float y0 = minY;
        float y1 = maxY;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 candidate = new Vector2(
                UnityEngine.Random.Range(x0, x1),
                UnityEngine.Random.Range(y0, y1)
            );

            if (candidate.y < minSpawnY) continue;
            if (player != null && Vector2.Distance(candidate, player.position) < playerSafeRadius) continue;

            if (Physics2D.OverlapCircle(candidate, minSpacing) == null)
            {
                resultPos = candidate;
                return true;
            }
        }

        resultPos = Vector2.zero;
        return false;
    }

    void MaintainGroundSafety(int spawnBudget)
    {
        if (player == null) return;

        int currentGroundCount = 0;
        float minX = player.position.x - groundSpawnHalfWidth;
        float maxX = player.position.x + groundSpawnHalfWidth;

        foreach (var kvp in loadedChunks)
        {
            List<GameObject> enemies = kvp.Value;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                GameObject enemy = enemies[i];
                if (enemy == null)
                {
                    enemies.RemoveAt(i);
                    continue;
                }

                Vector2 pos = enemy.transform.position;
                if (pos.y <= groundLevelMaxY && pos.x >= minX && pos.x <= maxX)
                {
                    currentGroundCount++;
                }
            }
        }

        int missing = GetTargetGroundEnemies() - currentGroundCount;
        int toSpawn = Mathf.Min(missing, spawnBudget);
        if (toSpawn <= 0) return;

        float safeChunkSize = Mathf.Max(4f, chunkSize);
        float safeDespawnMargin = Mathf.Max(despawnMarginScreens, spawnMarginScreens + 0.5f);

        for (int i = 0; i < toSpawn; i++)
        {
            if (FindValidGroundSpawnPosition(out Vector2 groundPos))
            {
                EnemyType type;
                if (groundOnlySafeSpheres)
                {
                    type = UnityEngine.Random.value < 0.15f ? EnemyType.PurpleSphere : EnemyType.RedSphere;
                    RegisterSphereSpawned();
                }
                else
                {
                    type = DrawNextEnemyType();
                }

                Vector2Int coord = new Vector2Int(
                    Mathf.FloorToInt(groundPos.x / safeChunkSize),
                    Mathf.FloorToInt(groundPos.y / safeChunkSize)
                );

                if (!loadedChunks.TryGetValue(coord, out List<GameObject> ownerList))
                {
                    ownerList = new List<GameObject>();
                    loadedChunks[coord] = ownerList;
                }

                SpawnSingleEnemy(type, groundPos, 1f, false, ownerList, safeDespawnMargin);
            }
        }
    }

    float GetEarlyFactor(float yPos)
    {
        if (earlyRampUpHeight <= 0f) return earlyDensityMultiplier;
        if (yPos >= earlyRampUpHeight) return 1f;

        float progress = Mathf.Clamp01(yPos / earlyRampUpHeight);
        return Mathf.Lerp(earlyDensityMultiplier, 1f, progress);
    }

    float GetDecayFactor(float yPos)
    {
        if (yPos < decayStartHeight) return 1f;

        float stepsAbove = (yPos - decayStartHeight) / Mathf.Max(1f, decayHeightStep);
        return Mathf.Pow(1f - decayPercentPerStep, stepsAbove);
    }

    float GetDensityFactor(float yPos)
    {
        return Mathf.Max(0.15f, GetEarlyFactor(yPos) * GetDecayFactor(yPos));
    }

    int GetTargetGroundEnemies()
    {
        return Mathf.Max(1, Mathf.RoundToInt(minGroundEnemies * earlyDensityMultiplier));
    }

    void RefillShuffleBag()
    {
        shuffleBag.Clear();

        // 15 Red Sphere
        for (int i = 0; i < 15; i++)
            shuffleBag.Add(EnemyType.RedSphere);

        // 2 sampai 3 Purple Sphere per 15 Red Sphere
        int purpleCount = UnityEngine.Random.Range(2, 4);
        for (int i = 0; i < purpleCount; i++)
            shuffleBag.Add(EnemyType.PurpleSphere);

        // 3 sampai 5 Green Spike per 15 Red Sphere
        int spikeCount = UnityEngine.Random.Range(3, 6);
        for (int i = 0; i < spikeCount; i++)
            shuffleBag.Add(EnemyType.GreenSpike);

        // Acak urutan kantong (Fisher-Yates Shuffle)
        for (int i = shuffleBag.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            EnemyType temp = shuffleBag[i];
            shuffleBag[i] = shuffleBag[j];
            shuffleBag[j] = temp;
        }
    }

    float GetCurrentBlackHoleChance()
    {
        if (blackHolePityStage <= 0) return 0.33f;
        if (blackHolePityStage == 1) return 0.66f;
        return 1.0f;
    }

    void RegisterSphereSpawned()
    {
        // Hanya hitung & undi Black Hole reguler jika belum ada Black Hole reguler yang aktif
        if (activeRegularBlackHole != null || pendingBlackHole) return;

        sphereCountSinceLastRoll++;
        if (sphereCountSinceLastRoll >= spheresPerBlackHoleRoll)
        {
            sphereCountSinceLastRoll -= spheresPerBlackHoleRoll;
            float chance = GetCurrentBlackHoleChance();

            if (UnityEngine.Random.value <= chance)
            {
                pendingBlackHole = true;
                blackHolePityStage = 0; // Reset kembali ke 33% setelah berhasil
            }
            else
            {
                // Gagal spawn: naikkan peluang 33% -> 66% -> 100%
                blackHolePityStage = Mathf.Min(blackHolePityStage + 1, 2);
            }
        }
    }

    EnemyType DrawNextEnemyType()
    {
        // Hanya keluarkan Black Hole reguler jika belum ada Black Hole reguler aktif
        if (pendingBlackHole && activeRegularBlackHole == null)
        {
            pendingBlackHole = false;
            return EnemyType.BlackHole;
        }

        if (shuffleBag.Count == 0)
        {
            RefillShuffleBag();
        }

        int lastIndex = shuffleBag.Count - 1;
        EnemyType chosen = shuffleBag[lastIndex];
        shuffleBag.RemoveAt(lastIndex);

        if (chosen == EnemyType.RedSphere || chosen == EnemyType.PurpleSphere)
        {
            RegisterSphereSpawned();
        }

        return chosen;
    }

    void SpawnCluster(Vector2 centerPos, List<GameObject> ownerChunkList, float safeDespawnMargin)
    {
        // 10% peluang cluster berubah menjadi 1 Black Hole berukuran 2x (mengabaikan batas 1 Black Hole reguler)
        if (UnityEngine.Random.value < clusterBlackHoleChance)
        {
            SpawnSingleEnemy(EnemyType.BlackHole, centerPos, giantBlackHoleScaleMultiplier, true, ownerChunkList, safeDespawnMargin);
            return;
        }

        // 90% peluang spawn sekelompok musuh Merah & Ungu secara berdekatan
        int count = UnityEngine.Random.Range(clusterMinCount, clusterMaxCount + 1);
        for (int i = 0; i < count; i++)
        {
            Vector2 memberPos = centerPos;
            bool foundSpot = false;

            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * clusterSpreadRadius;
                Vector2 candidate = centerPos + offset;

                if (candidate.y < minSpawnY) candidate.y = minSpawnY + 0.5f;

                if (Physics2D.OverlapCircle(candidate, clusterMinSpacing) == null)
                {
                    memberPos = candidate;
                    foundSpot = true;
                    break;
                }
            }

            if (foundSpot)
            {
                EnemyType sphereType = UnityEngine.Random.value < clusterPurpleRatio
                    ? EnemyType.PurpleSphere
                    : EnemyType.RedSphere;

                RegisterSphereSpawned();
                SpawnSingleEnemy(sphereType, memberPos, 1f, true, ownerChunkList, safeDespawnMargin);
            }
        }
    }

    GameObject SpawnSingleEnemy(
        EnemyType type,
        Vector2 spawnPos,
        float scaleMultiplier,
        bool fromCluster,
        List<GameObject> ownerChunkList,
        float safeDespawnMargin)
    {
        GameObject prefab = GetPrefab(type);
        if (prefab == null) return null;

        GameObject spawned = Instantiate(prefab, spawnPos, Quaternion.identity, spawnContainer);

        if (!Mathf.Approximately(scaleMultiplier, 1f))
        {
            spawned.transform.localScale *= scaleMultiplier;
        }

        // CameraDespawner dipasang sebagai pengaman cadangan sedikit di luar zona aman chunk (2.35x)
        // agar tidak menghapus musuh sebelum chunk-nya sendiri keluar dari 2x kamera.
        CameraDespawner despawner = spawned.GetComponent<CameraDespawner>();
        if (despawner == null) despawner = spawned.AddComponent<CameraDespawner>();
        float backupMargin = safeDespawnMargin + 0.35f;
        despawner.marginX = backupMargin;
        despawner.bottomMargin = backupMargin;
        despawner.topMargin = backupMargin;
        despawner.despawnAboveCamera = true;
        despawner.graceTime = despawnGraceTime;

        if (ownerChunkList != null)
        {
            ownerChunkList.Add(spawned);
        }

        // Catat sebagai Black Hole reguler hanya jika bukan berasal dari cluster
        if (type == EnemyType.BlackHole && !fromCluster)
        {
            activeRegularBlackHole = spawned;
        }

        return spawned;
    }

    bool FindValidGroundSpawnPosition(out Vector2 resultPos)
    {
        for (int attempt = 0; attempt < 15; attempt++)
        {
            float x = player.position.x + UnityEngine.Random.Range(-groundSpawnHalfWidth, groundSpawnHalfWidth);
            float y = UnityEngine.Random.Range(minSpawnY, groundLevelMaxY);
            Vector2 candidate = new Vector2(x, y);

            if (Vector2.Distance(candidate, player.position) < 2.8f) continue;

            if (Physics2D.OverlapCircle(candidate, minSpacing) == null)
            {
                resultPos = candidate;
                return true;
            }
        }

        resultPos = Vector2.zero;
        return false;
    }

    GameObject GetPrefab(EnemyType type)
    {
        switch (type)
        {
            case EnemyType.RedSphere: return redSpherePrefab;
            case EnemyType.PurpleSphere: return purpleSpherePrefab;
            case EnemyType.GreenSpike: return greenSpikePrefab;
            case EnemyType.BlackHole: return blackHolePrefab;
            default: return redSpherePrefab;
        }
    }
}