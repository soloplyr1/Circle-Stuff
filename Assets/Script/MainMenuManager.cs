using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static System.Net.Mime.MediaTypeNames;

public class MainMenuManager : MonoBehaviour
{
    [Header("Pengaturan Scene")]
    [Tooltip("Isi nama scene gameplay persis seperti di Build Profiles, atau biarkan kosong untuk memuat index 1")]
    public string gameplaySceneName = "";

    [Header("Panel UI")]
    public GameObject mainPanel;
    public GameObject optionsPanel;

    [Header("Pengaturan Audio")]
    public Slider volumeSlider;

    private const string VolumePrefKey = "MasterVolume";

    void Start()
    {
        // Pastikan waktu & audio normal setiap kali masuk Main Menu
        Time.timeScale = 1f;
        AudioManager.Instance?.SetSlowMotionAudio(false);

        if (mainPanel != null) mainPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);

        // Muat volume tersimpan (default 1.0 = 100%)
        float savedVolume = PlayerPrefs.GetFloat(VolumePrefKey, 1f);
        AudioListener.volume = savedVolume;

        if (volumeSlider != null)
        {
            volumeSlider.value = savedVolume;
            volumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }
    }

    public void PlayGame()
    {
        Time.timeScale = 1f;

        if (!string.IsNullOrEmpty(gameplaySceneName))
        {
            SceneManager.LoadScene(gameplaySceneName);
        }
        else
        {
            SceneManager.LoadScene(1);
        }
    }

    public void OpenOptions()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(true);
    }

    public void CloseOptions()
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
    }

    public void SetMasterVolume(float volume)
    {
        AudioListener.volume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(VolumePrefKey, AudioListener.volume);
        PlayerPrefs.Save();
    }

    public void QuitGame()
    {
        UnityEngine.Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}