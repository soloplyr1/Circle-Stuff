using UnityEngine;

public class EndlessLava : MonoBehaviour
{
    public Transform player;
    public float lavaY = -6.5f;

    void LateUpdate()
    {
        if (player == null) return;

        // Ikuti posisi X player, kunci posisi Y di -6.5
        transform.position = new Vector3(player.position.x, lavaY, transform.position.z);
    }
}