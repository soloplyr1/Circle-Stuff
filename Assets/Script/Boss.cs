using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class Boss : MonoBehaviour
{
    public static event System.Action OnDefeated;

    [Header("Stats")]
    public int maxHealth = 5;
    public float size = 3f;
    public int killScore = 100;
    public float killJuiceReward = 50f;

    [Header("Gerakan (mengikuti player)")]
    public float followOffsetX = 10f;
    public float minY = 3f;
    public float heightAbovePlayer = 3f;
    public float followSmooth = 2f;
    public float bobAmount = 1f;
    public float bobSpeed = 1.5f;

    [Header("Siklus Kerentanan")]
    public float invulnerableTime = 3.5f;   // harus cukup untuk dash (delay + telegraph + dash)
    public float warningTime = 0.6f;
    public float vulnerableTime = 3f;

    [Header("Serangan Dash (saat kebal)")]
    public bool enableDash = true;
    public float dashStartDelay = 0.8f;     // jeda sebelum mulai telegraph
    public float dashTelegraphTime = 0.6f;  // waktu getar peringatan
    public float dashDistance = 25f;         // jarak dash (stud / unit)
    public float dashDuration = 0.25f;      // makin kecil = makin cepat
    public float dashRecoverTime = 0.4f;    // jeda setelah dash
    public float dashShake = 0.12f;         // kekuatan getar saat telegraph
    public float dashJuiceDamage = 25f;     // juice berkurang jika player kena dash
    public float dashKnockback = 18f;
    public bool dashKillsPlayer = false;    // true = player langsung mati jika kena dash

    [Header("Serangan Player ke Boss")]
    public float bounceSpeed = 14f;
    public float hitJuiceReward = 10f;
    public float wrongHitJuicePenalty = 15f;
    public float hitCooldown = 0.4f;

    [Header("Tampilan")]
    public float outlineWidth = 0.08f;
    public int bodySortingOrder = 1;
    public int outlineSortingOrder = 2;

    [Header("After Image (saat dash)")]
    public bool enableAfterImage = true;
    public float afterImageInterval = 0.03f;   // makin kecil = bayangan makin rapat
    public float afterImageFadeTime = 0.35f;   // lama bayangan memudar
    public Color afterImageColor = new Color(1f, 0.15f, 0.15f, 0.6f);

    PlayerPull player;
    int health;
    bool vulnerable;
    bool dead;
    bool isDashing;      // true selama telegraph + dash + recover (menghentikan gerak mengikuti)
    bool dashActive;     // true hanya saat boss benar-benar melesat
    float nextHitTime;
    float currentY;
    Coroutine cycleRoutine;

    SpriteRenderer body;
    LineRenderer outline;

    static readonly Color BodyColor = new Color(0.8f, 0.05f, 0.05f);
    static readonly Color HitFlashColor = new Color(1f, 0.35f, 0.35f);
    static readonly Color WrongFlashColor = new Color(0.45f, 0.02f, 0.02f);

    public void Init(PlayerPull p, Vector2 startPos)
    {
        player = p;
        transform.position = startPos;
        currentY = startPos.y;
    }

    void Awake()
    {
        health = maxHealth;
        transform.localScale = Vector3.one * size;

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = sprite;
        body.color = BodyColor;
        body.sortingOrder = bodySortingOrder;

        var col = GetComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = Vector2.one;

        GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;

        var go = new GameObject("Outline");
        go.transform.SetParent(transform, false);
        outline = go.AddComponent<LineRenderer>();
        outline.material = new Material(Shader.Find("Sprites/Default"));
        outline.useWorldSpace = false;
        outline.loop = true;
        outline.startColor = outline.endColor = Color.white;
        outline.startWidth = outline.endWidth = outlineWidth;
        outline.numCornerVertices = 4;
        outline.sortingOrder = outlineSortingOrder;
        outline.positionCount = 4;

        float h = 0.5f - outlineWidth * 0.5f;
        outline.SetPosition(0, new Vector3(-h, h, 0));
        outline.SetPosition(1, new Vector3(h, h, 0));
        outline.SetPosition(2, new Vector3(h, -h, 0));
        outline.SetPosition(3, new Vector3(-h, -h, 0));

        outline.enabled = false;
    }

    void Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerPull>();
        cycleRoutine = StartCoroutine(VulnerabilityCycle());
    }

    void Update()
    {
        if (player == null || dead || isDashing) return;

        float targetY = Mathf.Max(player.transform.position.y + heightAbovePlayer, minY);
        currentY = Mathf.Lerp(currentY, targetY, followSmooth * Time.deltaTime);

        float targetX = player.transform.position.x + followOffsetX;
        float x = Mathf.Lerp(transform.position.x, targetX, followSmooth * Time.deltaTime);
        float y = currentY + Mathf.Sin(Time.time * bobSpeed) * bobAmount;

        transform.position = new Vector3(x, y, 0f);
    }

    IEnumerator VulnerabilityCycle()
    {
        while (!dead)
        {
            // 1. Kebal (tanpa garis putih) + serangan dash
            vulnerable = false;
            outline.enabled = false;

            float phaseStart = Time.time;

            if (enableDash && player != null)
            {
                yield return new WaitForSeconds(dashStartDelay);
                yield return DashAttack();
            }

            float remaining = invulnerableTime - (Time.time - phaseStart);
            if (remaining > 0f) yield return new WaitForSeconds(remaining);

            // 2. Peringatan: garis putih berkedip
            float t = 0f;
            while (t < warningTime)
            {
                outline.enabled = !outline.enabled;
                yield return new WaitForSeconds(0.08f);
                t += 0.08f;
            }

            // 3. Rentan: garis putih menyala solid
            outline.enabled = true;
            vulnerable = true;
            yield return new WaitForSeconds(vulnerableTime);
        }
    }

    IEnumerator DashAttack()
    {
        isDashing = true;
        Vector3 anchor = transform.position;

        // Telegraph: getar + berkedip merah terang
        float t = 0f;
        while (t < dashTelegraphTime)
        {
            Vector2 shake = UnityEngine.Random.insideUnitCircle * dashShake;
            transform.position = anchor + (Vector3)shake;
            body.color = (Mathf.FloorToInt(t / 0.08f) % 2 == 0) ? HitFlashColor : BodyColor;
            t += Time.deltaTime;
            yield return null;
        }
        body.color = BodyColor;
        transform.position = anchor;

        // Kunci arah ke posisi player saat ini
        Vector2 dir = player != null
            ? ((Vector2)player.transform.position - (Vector2)anchor)
            : Vector2.down;
        dir = dir.sqrMagnitude < 0.001f ? Vector2.down : dir.normalized;

        Vector3 end = anchor + (Vector3)(dir * dashDistance);
        end.y = Mathf.Max(end.y, minY);   // jangan sampai menembus tanah/lava

        // Dash
        dashActive = true;
        float elapsed = 0f;
        float ghostTimer = 0f;
        while (elapsed < dashDuration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / dashDuration);
            k = 1f - (1f - k) * (1f - k);   // ease-out: cepat di awal
            transform.position = Vector3.Lerp(anchor, end, k);

            // After image
            if (enableAfterImage)
            {
                ghostTimer -= Time.deltaTime;
                if (ghostTimer <= 0f)
                {
                    SpawnAfterImage();
                    ghostTimer = afterImageInterval;
                }
            }

            yield return null;
        }
        transform.position = end;
        dashActive = false;

        // Jeda sebelum kembali mengikuti player
        yield return new WaitForSeconds(dashRecoverTime);

        currentY = transform.position.y;
        isDashing = false;
    }

    void OnTriggerEnter2D(Collider2D other) { HandleContact(other); }
    void OnTriggerStay2D(Collider2D other) { HandleContact(other); }

    void HandleContact(Collider2D other)
    {
        if (dead || Time.time < nextHitTime) return;

        PlayerPull p = other.GetComponent<PlayerPull>();
        if (p == null) return;

        Vector2 dir = (Vector2)p.transform.position - (Vector2)transform.position;
        dir = dir.sqrMagnitude < 0.001f ? Vector2.up : dir.normalized;

        // A. Player terkena dash boss
        if (dashActive)
        {
            nextHitTime = Time.time + hitCooldown;

            if (dashKillsPlayer)
                p.Die(HazardType.GreenSpike);
            else
                p.OnBossBounce(dir * dashKnockback, -dashJuiceDamage);

            return;
        }

        // B. Player menabrak boss saat kebal (serangan gagal)
        if (!vulnerable)
        {
            nextHitTime = Time.time + hitCooldown;
            p.OnBossBounce(dir * bounceSpeed, -wrongHitJuicePenalty);
            StartCoroutine(Flash(WrongFlashColor));
            return;
        }

        // C. Serangan berhasil
        nextHitTime = Time.time + hitCooldown;
        health--;
        p.OnBossBounce(dir * bounceSpeed, hitJuiceReward);
        AudioManager.Instance?.PlayKill();
        StartCoroutine(Flash(HitFlashColor));

        if (health <= 0)
        {
            dead = true;
            p.OnHitTarget(killScore, killJuiceReward, 0f);
            OnDefeated?.Invoke();
            Destroy(gameObject);
            return;
        }

        // Boss kembali kebal dan siklus diulang
        if (cycleRoutine != null) StopCoroutine(cycleRoutine);
        isDashing = false;
        dashActive = false;
        cycleRoutine = StartCoroutine(VulnerabilityCycle());
    }

    void SpawnAfterImage()
    {
        var go = new GameObject("BossAfterImage");
        go.transform.position = transform.position;
        go.transform.rotation = transform.rotation;
        go.transform.localScale = transform.localScale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = body.sprite;
        sr.color = afterImageColor;
        sr.sortingOrder = bodySortingOrder - 1;   // di belakang boss

        var fade = go.AddComponent<AfterImageFade>();
        fade.duration = afterImageFadeTime;
    }

    IEnumerator Flash(Color c)
    {
        body.color = c;
        yield return new WaitForSeconds(0.1f);
        body.color = BodyColor;
    }

    void OnGUI()
    {
        float pct = Mathf.Clamp01((float)health / maxHealth);
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(Screen.width / 2f - 152, 18, 304, 24), Texture2D.whiteTexture);
        GUI.color = Color.red;
        GUI.DrawTexture(new Rect(Screen.width / 2f - 150, 20, 300 * pct, 20), Texture2D.whiteTexture);
    }
}
public class AfterImageFade : MonoBehaviour
{
    public float duration = 0.35f;

    SpriteRenderer sr;
    float startAlpha;
    float timer;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        startAlpha = sr.color.a;
    }

    void Update()
    {
        timer += Time.deltaTime;
        float k = Mathf.Clamp01(timer / duration);

        Color c = sr.color;
        c.a = Mathf.Lerp(startAlpha, 0f, k);
        sr.color = c;

        // Mengecil sedikit supaya terasa lebih halus
        transform.localScale *= 1f - (0.6f * Time.deltaTime);

        if (k >= 1f) Destroy(gameObject);
    }
}