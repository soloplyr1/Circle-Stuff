using UnityEngine;
using UnityEngine.SceneManagement;

public class EndPortal : MonoBehaviour
{
    [Header("Opsional: Isi nama scene level berikutnya (kosongkan jika hanya tampilkan Win UI)")]
    public string nextSceneName = "";

    private bool triggered = false;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered) return;

        PlayerPull player = other.GetComponent<PlayerPull>();
        if (player != null)
        {
            triggered = true;

            if (!string.IsNullOrEmpty(nextSceneName))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(nextSceneName);
            }
            else
            {
                player.WinLevel();
            }
        }
    }
}