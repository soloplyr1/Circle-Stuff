using UnityEngine;

public class PurpleBall : MonoBehaviour
{
    public int pointValue = 100;
    public float juiceReward = 35f;
    public float randomBoostSpeed = 18f;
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

            player.OnHitPurpleTarget(pointValue, juiceReward, randomBoostSpeed);
            Destroy(gameObject);
        }
    }
}