using UnityEngine;

public enum HazardType
{
    GreenSpike,
    Lava
}

public class Hazard : MonoBehaviour
{
    [Header("Jenis Bahaya (Menentukan SFX Kematian)")]
    public HazardType hazardType = HazardType.GreenSpike;

    [Header("Kecepatan Putar (isi 0 untuk objek diam seperti Lava)")]
    public float rotationSpeed = 120f;

    void Update()
    {
        if (rotationSpeed != 0f)
        {
            transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerPull player = other.GetComponent<PlayerPull>();
        if (player != null)
        {
            player.Die(hazardType);
        }
    }
}