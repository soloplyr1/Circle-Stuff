using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class PlayerPull : MonoBehaviour
{
    [Header("Kekuatan Tarik")]
    public float launchPower = 6f;
    public float maxPullDistance = 4f;
    public float dragSensitivity = 100f;

    [Header("Trajektori Titik Putih")]
    public GameObject dotPrefab;
    public int trajectoryDotCount = 15;     // Jumlah titik sepanjang lintasan
    public float dotTimeSpacing = 0.06f;    // Jeda waktu simulasi antar titik (makin besar makin panjang)
    public float dotStartScale = 0.25f;     // Ukuran titik dekat player
    public float dotEndScale = 0.08f;       // Ukuran titik di ujung lintasan
    public Color dotColor = Color.white;

    [Header("Sistem Kombo & Teks Skor Melayang")]
    public TMP_Text comboText;
    public GameObject floatingScorePrefab;
    public Color redEnemyScoreColor = new Color(1f, 0.35f, 0.35f, 1f);
    public Color purpleEnemyScoreColor = new Color(0.82f, 0.42f, 1f, 1f);
    public bool resetComboOnGround = true;  // Reset kombo saat menyentuh Ground
    public float comboTimeout = 0f;         // Isi > 0 (detik) jika ingin kombo juga reset karena terlalu lama

    [Header("Slow Motion & Juice / Stamina Bar")]
    public float slowMoScale = 0.15f;
    public float maxJuice = 100f;
    public float currentJuice = 100f;
    public float passiveDrainRate = 8f;     // Berkurang perlahan setiap detik (100 / 8 = 12.5 detik habis)
    public float aimDrainRate = 15f;        // Berkurang lebih cepat saat menahan bidikan (slow-mo)
    public float launchJuiceCost = 5f;      // Biaya sekali meluncur (isi 0 jika ingin hanya berkurang dari waktu)
    public bool refillOnGround = false;     // Matikan agar tidak bisa diam terus di tanah untuk mengisi bar
    public float groundRefillRate = 40f;

    [Header("Efek Squeeze & Rotasi")]
    public Transform visual;
    public float chargeSqueezeAmount = 0.35f;
    public float moveStretchFactor = 0.03f;
    public float maxMoveStretch = 0.35f;
    public float shapeSmoothSpeed = 16f;

    [Header("Referensi UI & Kematian")]
    public Slider juiceSlider;
    public TMP_Text scoreText;
    public GameObject deathUI;
    public GameObject winUI;
    public int CurrentScore => score;
    public int CurrentCombo => comboCount;
    public float CurrentMultiplier => GetComboMultiplier();
    public GameObject deathParticlePrefab;

    private Rigidbody2D rb;
    private LineRenderer aimLine;

    private GameObject trajectoryContainer;
    private Transform[] trajectoryDots;
    private SpriteRenderer[] trajectoryRenderers;

    private bool isDragging = false;
    private bool isGrounded = false;
    private bool canJump = true;
    private bool isDead = false;
    private float lastLaunchTime = -1f;
    private float deathTime = 0f;

    private Vector2 dragStartScreenPos;
    private Vector3 baseVisualScale = Vector3.one;
    private float defaultFixedDeltaTime;
    private int score = 0;
    private int comboCount = 0;
    private float comboTimer = 0f;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        aimLine = GetComponent<LineRenderer>();

        defaultFixedDeltaTime = Time.fixedDeltaTime;
        currentJuice = maxJuice;

        if (visual != null)
        {
            baseVisualScale = visual.localScale;
        }

        if (aimLine != null)
        {
            aimLine.enabled = false;
        }

        InitTrajectoryDots();

        if (juiceSlider != null)
        {
            juiceSlider.minValue = 0f;
            juiceSlider.maxValue = 1f;
            juiceSlider.value = 1f;
        }

        if (deathUI != null)
        {
            deathUI.SetActive(false);
        }

        if (winUI != null)
        {
            winUI.SetActive(false);
        }

        UpdateScoreUI();
        UpdateComboUI();
    }

    void OnDestroy()
    {
        if (trajectoryContainer != null)
        {
            Destroy(trajectoryContainer);
        }
    }

    void Update()
    {
        if (isDead)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Time.unscaledTime - deathTime > 0.25f)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = defaultFixedDeltaTime;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        // Opsional: reset kombo jika comboTimeout diisi lebih dari 0 detik
        if (comboTimeout > 0f && comboCount > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                ResetCombo();
            }
        }

        // Pengurangan bar sedikit demi sedikit saat tidak sedang membidik
        if (!isDragging)
        {
            if (refillOnGround && isGrounded)
            {
                currentJuice += groundRefillRate * Time.deltaTime;
            }
            else
            {
                currentJuice -= passiveDrainRate * Time.deltaTime;
            }
        }

        // Cek input mouse untuk tarik & luncur
        if (Mouse.current != null)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame && canJump && currentJuice > 0f)
            {
                StartDrag();
            }

            if (isDragging && Mouse.current.leftButton.isPressed)
            {
                ContinueDrag();
            }

            if (isDragging && Mouse.current.leftButton.wasReleasedThisFrame)
            {
                ReleaseDrag();
            }
        }

        // Batasi nilai juice, perbarui UI Slider, lalu cek apakah sudah 0
        currentJuice = Mathf.Clamp(currentJuice, 0f, maxJuice);
        UpdateJuiceUI();

        if (currentJuice <= 0f)
        {
            Die(HazardType.GreenSpike);
            return;
        }

        UpdateVisualFeedback();
    }

    void StartDrag()
    {
        isDragging = true;
        dragStartScreenPos = Mouse.current.position.ReadValue();

        Time.timeScale = slowMoScale;
        Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;

        AudioManager.Instance?.SetSlowMotionAudio(true);
    }

    void ContinueDrag()
    {
        currentJuice -= aimDrainRate * Time.unscaledDeltaTime;

        Vector2 clampedVector = GetPullVector();
        UpdateTrajectory(clampedVector);
    }

    void ReleaseDrag()
    {
        Vector2 clampedVector = GetPullVector();

        if (clampedVector.magnitude > 0.2f)
        {
            rb.linearVelocity = clampedVector * launchPower;
            currentJuice -= launchJuiceCost;

            canJump = false;
            lastLaunchTime = Time.time;

            AudioManager.Instance?.PlayDash();
        }

        CancelDrag();
    }

    void UpdateVisualFeedback()
    {
        if (visual == null) return;

        Vector3 targetScale = baseVisualScale;

        if (isDragging)
        {
            Vector2 pullVec = GetPullVector();
            float pullRatio = pullVec.magnitude / maxPullDistance;

            if (pullVec.sqrMagnitude > 0.01f)
            {
                float aimAngle = Mathf.Atan2(pullVec.y, pullVec.x) * Mathf.Rad2Deg;
                visual.rotation = Quaternion.Euler(0f, 0f, aimAngle);
            }

            float squeezeX = 1f - (pullRatio * chargeSqueezeAmount);
            float bulgeY = 1f + (pullRatio * chargeSqueezeAmount);
            targetScale = new Vector3(baseVisualScale.x * squeezeX, baseVisualScale.y * bulgeY, baseVisualScale.z);
        }
        else
        {
            Vector2 vel = rb.linearVelocity;
            float speed = vel.magnitude;

            if (speed > 0.5f)
            {
                float moveAngle = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg;
                visual.rotation = Quaternion.Euler(0f, 0f, moveAngle);

                float stretch = Mathf.Clamp(speed * moveStretchFactor, 0f, maxMoveStretch);
                float scaleX = 1f + stretch;
                float scaleY = 1f - (stretch * 0.5f);
                targetScale = new Vector3(baseVisualScale.x * scaleX, baseVisualScale.y * scaleY, baseVisualScale.z);
            }
        }

        visual.localScale = Vector3.Lerp(visual.localScale, targetScale, Time.unscaledDeltaTime * shapeSmoothSpeed);
    }

    Vector2 GetPullVector()
    {
        Vector2 currentScreenPos = Mouse.current.position.ReadValue();
        Vector2 pullVector = (dragStartScreenPos - currentScreenPos) / dragSensitivity;
        return Vector2.ClampMagnitude(pullVector, maxPullDistance);
    }

    void CancelDrag()
    {
        isDragging = false;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = defaultFixedDeltaTime;

        AudioManager.Instance?.SetSlowMotionAudio(false);

        SetTrajectoryVisible(false);
    }

    void InitTrajectoryDots()
    {
        if (dotPrefab == null || trajectoryDotCount <= 0) return;

        trajectoryContainer = new GameObject("TrajectoryDots");
        trajectoryDots = new Transform[trajectoryDotCount];
        trajectoryRenderers = new SpriteRenderer[trajectoryDotCount];

        for (int i = 0; i < trajectoryDotCount; i++)
        {
            GameObject dot = Instantiate(dotPrefab, trajectoryContainer.transform);
            trajectoryDots[i] = dot.transform;
            trajectoryRenderers[i] = dot.GetComponent<SpriteRenderer>();

            float ratio = trajectoryDotCount > 1 ? (float)i / (trajectoryDotCount - 1) : 0f;
            float scale = Mathf.Lerp(dotStartScale, dotEndScale, ratio);
            trajectoryDots[i].localScale = Vector3.one * scale;

            if (trajectoryRenderers[i] != null)
            {
                Color c = dotColor;
                c.a = Mathf.Lerp(1f, 0.15f, ratio);
                trajectoryRenderers[i].color = c;
            }

            dot.SetActive(false);
        }
    }

    void UpdateTrajectory(Vector2 pullVector)
    {
        if (trajectoryDots == null) return;

        if (pullVector.magnitude <= 0.2f)
        {
            SetTrajectoryVisible(false);
            return;
        }

        Vector2 startPos = transform.position;
        Vector2 launchVelocity = pullVector * launchPower;
        Vector2 gravity = Physics2D.gravity * rb.gravityScale;

        for (int i = 0; i < trajectoryDots.Length; i++)
        {
            float t = (i + 1) * dotTimeSpacing;
            Vector2 pointPos = startPos + (launchVelocity * t) + (0.5f * gravity * t * t);

            trajectoryDots[i].position = pointPos;
            trajectoryDots[i].gameObject.SetActive(true);
        }
    }

    void SetTrajectoryVisible(bool visible)
    {
        if (trajectoryDots == null) return;

        for (int i = 0; i < trajectoryDots.Length; i++)
        {
            if (trajectoryDots[i] != null)
            {
                trajectoryDots[i].gameObject.SetActive(visible);
            }
        }
    }

    public float GetComboMultiplier()
    {
        if (comboCount >= 50) return 2.0f;
        if (comboCount >= 30) return 1.5f;
        if (comboCount >= 10) return 1.25f;
        return 1.0f;
    }

    void ApplyKillComboAndPopup(int basePoints, Color popupColor, Vector3? popupPos)
    {
        comboCount++;
        comboTimer = comboTimeout;

        float multiplier = GetComboMultiplier();
        int finalPoints = Mathf.RoundToInt(basePoints * multiplier);

        score += finalPoints;
        UpdateScoreUI();
        UpdateComboUI();

        Vector3 spawnPosition = popupPos ?? transform.position;
        spawnPosition.z = 0f;
        SpawnFloatingScore(spawnPosition, finalPoints, multiplier, popupColor);
    }

    void SpawnFloatingScore(Vector3 spawnPos, int finalPoints, float multiplier, Color color)
    {
        if (floatingScorePrefab == null) return;

        GameObject obj = Instantiate(floatingScorePrefab, spawnPos, Quaternion.identity);
        FloatingScoreText popup = obj.GetComponent<FloatingScoreText>();
        if (popup != null)
        {
            popup.Setup(finalPoints, multiplier, color);
        }
    }

    public void ResetCombo()
    {
        if (comboCount == 0) return;

        comboCount = 0;
        comboTimer = 0f;
        UpdateComboUI();
    }

    public void OnHitTarget(int points, float juiceReward, float upwardBoost, Vector3? popupPos = null)
    {
        ApplyKillComboAndPopup(points, redEnemyScoreColor, popupPos);

        currentJuice = Mathf.Min(maxJuice, currentJuice + juiceReward);
        canJump = true;
        UpdateJuiceUI();

        AudioManager.Instance?.PlayKill();

        if (upwardBoost > 0f)
        {
            float newY = Mathf.Max(rb.linearVelocity.y + upwardBoost * 0.5f, upwardBoost);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, newY);
        }
    }

    public void OnHitPurpleTarget(int points, float juiceReward, float randomBoostSpeed, Vector3? popupPos = null)
    {
        ApplyKillComboAndPopup(points, purpleEnemyScoreColor, popupPos);

        currentJuice = Mathf.Min(maxJuice, currentJuice + juiceReward);
        canJump = true;
        UpdateJuiceUI();

        AudioManager.Instance?.PlayPurpleKill();
        AudioManager.Instance?.PlayPurpleDash();

        Vector2 randomDir = UnityEngine.Random.insideUnitCircle.normalized;
        if (randomDir == Vector2.zero) randomDir = Vector2.up;

        rb.linearVelocity = randomDir * randomBoostSpeed;
    }

    public void OnBossBounce(Vector2 newVelocity, float juiceDelta)
    {
        if (isDead) return;

        rb.linearVelocity = newVelocity;
        currentJuice = Mathf.Clamp(currentJuice + juiceDelta, 0f, maxJuice);
        canJump = true;
        UpdateJuiceUI();
    }

    public void Die(HazardType hazardType)
    {
        if (isDead) return;

        isDead = true;
        deathTime = Time.unscaledTime;
        ResetCombo();
        CancelDrag();

        if (hazardType == HazardType.Lava)
        {
            AudioManager.Instance?.PlayLavaDeath();
        }
        else
        {
            AudioManager.Instance?.PlaySpikeDeath();
        }

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        if (visual != null) visual.gameObject.SetActive(false);

        if (deathParticlePrefab != null)
        {
            Instantiate(deathParticlePrefab, transform.position, Quaternion.identity);
        }

        if (deathUI != null)
        {
            deathUI.SetActive(true);
        }
    }

    public void WinLevel()
    {
        if (isDead) return;

        isDead = true;
        deathTime = Time.unscaledTime;
        CancelDrag();

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        if (winUI != null)
        {
            winUI.SetActive(true);
        }
    }

    void UpdateJuiceUI()
    {
        if (juiceSlider != null)
        {
            juiceSlider.value = currentJuice / maxJuice;
        }
    }

    void UpdateScoreUI()
    {
        if (scoreText != null)
        {
            scoreText.text = "Score: " + score;
        }
    }

    void UpdateComboUI()
    {
        if (comboText == null) return;

        if (comboCount <= 0)
        {
            comboText.text = "";
            return;
        }

        float mult = GetComboMultiplier();
        if (mult > 1f)
        {
            comboText.text = $"Combo {comboCount}  (x{mult:0.##})";
        }
        else
        {
            comboText.text = $"Combo {comboCount}";
        }

        if (comboCount >= 50)
            comboText.color = new Color(1f, 0.35f, 0.2f, 1f);
        else if (comboCount >= 30)
            comboText.color = new Color(1f, 0.65f, 0.15f, 1f);
        else if (comboCount >= 10)
            comboText.color = new Color(1f, 0.92f, 0.25f, 1f);
        else
            comboText.color = Color.white;
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = true;
            if (Time.time - lastLaunchTime > 0.15f)
            {
                canJump = true;
                if (resetComboOnGround)
                {
                    ResetCombo();
                }
            }
        }
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = true;
            if (Time.time - lastLaunchTime > 0.15f)
            {
                canJump = true;
            }
        }
    }

    void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            isGrounded = false;
        }
    }
}