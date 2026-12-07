using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Target & Ikuti")]
    public Transform target;
    public float smoothSpeed = 6f;
    public Vector3 offset = new Vector3(0f, 0f, -10f);

    [Header("Dynamic Zoom")]
    public float baseZoom = 5f;            // Ukuran kamera normal saat di tanah
    public float maxZoom = 12f;            // Batas maksimal zoom out
    public float groundHeightY = -4f;      // Samakan dengan posisi Y lantai (Ground)
    public float heightZoomFactor = 0.25f; // Pengaruh ketinggian ke zoom out
    public float speedZoomFactor = 0.15f;  // Pengaruh kecepatan ke zoom out
    public float zoomSmoothSpeed = 4f;

    private Camera cam;
    private Rigidbody2D targetRb;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (target != null)
        {
            targetRb = target.GetComponent<Rigidbody2D>();
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        // 1. Kamera mengikuti posisi player dengan halus
        Vector3 desiredPosition = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.unscaledDeltaTime);

        // 2. Hitung zoom out berdasarkan ketinggian dan kecepatan
        if (cam != null && cam.orthographic)
        {
            float heightAboveGround = Mathf.Max(0f, target.position.y - groundHeightY);
            float currentSpeed = (targetRb != null) ? targetRb.linearVelocity.magnitude : 0f;

            float targetZoom = baseZoom + (heightAboveGround * heightZoomFactor) + (currentSpeed * speedZoomFactor);
            targetZoom = Mathf.Clamp(targetZoom, baseZoom, maxZoom);

            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, zoomSmoothSpeed * Time.unscaledDeltaTime);
        }
    }
}