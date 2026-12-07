using UnityEngine;

public class BlackHole : MonoBehaviour
{
    [Header("Gravitasi Black Hole")]
    public float pullRadius = 7f;           // Jangkauan area tarikan
    public float pullForce = 30f;           // Kekuatan tarikan dasar
    public float closeBoostMultiplier = 2f; // Tarikan makin kuat saat makin dekat pusat

    [Header("Suara Kematian")]
    public HazardType deathSoundType = HazardType.GreenSpike;

    private Rigidbody2D playerRb;

    void Start()
    {
        PlayerPull player = FindFirstObjectByType<PlayerPull>();
        if (player != null)
        {
            playerRb = player.GetComponent<Rigidbody2D>();
        }
    }

    void FixedUpdate()
    {
        if (playerRb == null || !playerRb.simulated) return;

        Vector2 directionToCenter = (Vector2)transform.position - playerRb.position;
        float distance = directionToCenter.magnitude;

        if (distance < pullRadius && distance > 0.05f)
        {
            float proximity = 1f - (distance / pullRadius);
            float finalForce = pullForce * (1f + proximity * closeBoostMultiplier);

            playerRb.AddForce(directionToCenter.normalized * finalForce, ForceMode2D.Force);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerPull player = other.GetComponent<PlayerPull>();
        if (player != null)
        {
            player.Die(deathSoundType);
        }
    }

    // Lingkaran biru muda di panel Scene untuk melihat batas jangkauan gravitasi
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, pullRadius);
    }
}