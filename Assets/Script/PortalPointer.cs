using UnityEngine;

public class PortalPointer : MonoBehaviour
{
    [Header("Pengaturan Panah UI")]
    public float edgePadding = 65f;       // Jarak panah dari pinggir layar (pixel)
    public float spriteAngleOffset = 0f;  // Isi 0 jika sprite panah menghadap KANAN, isi -90 jika menghadap ATAS
    public bool hideWhenVisible = true;   // Sembunyikan panah jika portal sudah terlihat di layar

    private RectTransform arrowRect;
    private Transform target;
    private Camera mainCam;

    void Awake()
    {
        arrowRect = GetComponent<RectTransform>();
        mainCam = Camera.main;
        gameObject.SetActive(false); // Tersembunyi sampai portal muncul
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        gameObject.SetActive(target != null);
    }

    void LateUpdate()
    {
        if (target == null || mainCam == null)
        {
            gameObject.SetActive(false);
            return;
        }

        Vector3 vp = mainCam.WorldToViewportPoint(target.position);
        bool isOnScreen = vp.z > 0f && vp.x > 0.04f && vp.x < 0.96f && vp.y > 0.04f && vp.y < 0.96f;

        if (hideWhenVisible && isOnScreen)
        {
            arrowRect.localScale = Vector3.zero;
            return;
        }

        arrowRect.localScale = Vector3.one;

        Vector3 screenPos = mainCam.WorldToScreenPoint(target.position);
        if (screenPos.z < 0f) screenPos *= -1f;

        Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Vector2 dir = ((Vector2)screenPos - screenCenter).normalized;

        // Putar panah mengarah ke portal
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        arrowRect.rotation = Quaternion.Euler(0f, 0f, angle + spriteAngleOffset);

        // Kunci posisi panah tepat di sepanjang 4 sisi pinggir layar
        float halfW = (Screen.width * 0.5f) - edgePadding;
        float halfH = (Screen.height * 0.5f) - edgePadding;

        float scaleX = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
        float scaleY = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
        float edgeDist = Mathf.Min(scaleX, scaleY);

        arrowRect.position = screenCenter + dir * edgeDist;
    }
}