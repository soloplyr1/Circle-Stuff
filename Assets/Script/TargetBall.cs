using UnityEngine;

public class TargetBall : MonoBehaviour
{
    public int pointValue = 100;
    public float juiceReward = 35f;
    public float upwardBoost = 7f;
    public GameObject hitParticlePrefab;

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerPull player = other.GetComponent<PlayerPull>();
        if (player != null)
        {
            if (hitParticlePrefab != null)
            {
                Instantiate(hitParticlePrefab, transform.position, Quaternion.identity);
            }

            player.OnHitTarget(pointValue, juiceReward, upwardBoost);
            Destroy(gameObject);
        }
    }
}