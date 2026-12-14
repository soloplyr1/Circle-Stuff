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
    public GameObject deathParticlePrefab;

    private Rigidbody2D rb;
    private LineRenderer aimLine;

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
            aimLine.positionCount = 2;
            aimLine.enabled = false;
        }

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

        if (aimLine != null) aimLine.enabled = true;
    }

    void ContinueDrag()
    {
        currentJuice -= aimDrainRate * Time.unscaledDeltaTime;

        Vector2 clampedVector = GetPullVector();

        if (aimLine != null)
        {
            aimLine.SetPosition(0, transform.position);
            aimLine.SetPosition(1, (Vector2)transform.position + clampedVector);
        }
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

        if (aimLine != null) aimLine.enabled = false;
    }

    public void OnHitTarget(int points, float juiceReward, float upwardBoost)
    {
        score += points;
        currentJuice = Mathf.Min(maxJuice, currentJuice + juiceReward);
        canJump = true;
        UpdateScoreUI();
        UpdateJuiceUI();

        AudioManager.Instance?.PlayKill();

        if (upwardBoost > 0f)
        {
            float newY = Mathf.Max(rb.linearVelocity.y + upwardBoost * 0.5f, upwardBoost);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, newY);
        }
    }

    public void OnHitPurpleTarget(int points, float juiceReward, float randomBoostSpeed)
    {
        score += points;
        currentJuice = Mathf.Min(maxJuice, currentJuice + juiceReward);
        canJump = true;
        UpdateScoreUI();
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

        isDead = true; // Menghentikan input tarik & drain stamina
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

    void OnCollisionEnter2D(Collision2D collision)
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