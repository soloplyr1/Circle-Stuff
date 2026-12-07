using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Volume")]
    [Range(0f, 1f)] public float musicVolume = 0.5f;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;

    [Header("Low Pass Filter (Slow Motion)")]
    public float normalCutoff = 22000f;   // Suara jernih normal
    public float slowMoCutoff = 650f;     // Suara teredam saat slow motion
    public float filterSmoothSpeed = 12f; // Kecepatan transisi filter

    [Header("Musik Latar")]
    public AudioClip bgMusic;

    [Header("Daftar SFX")]
    public AudioClip dashSfx;        // Dash.wav
    public AudioClip purpleDashSfx;  // Purple_Dash.wav
    public AudioClip killSfx;        // kill.wav
    public AudioClip purpleKillSfx;  // Purple_kill.wav
    public AudioClip lavaDeathSfx;   // Lava_death.wav
    public AudioClip spikeDeathSfx;  // Enemy_died.wav

    private AudioSource musicSource;
    private AudioSource sfxSource;
    private AudioLowPassFilter lowPassFilter;
    private bool isSlowMo = false;

    void Awake()
    {
        // Pastikan hanya ada 1 AudioManager dan musik tidak mati saat restart scene
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // Buat 2 pemutar audio otomatis (1 untuk musik, 1 untuk SFX)
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
    }

    void Start()
    {
        if (bgMusic != null)
        {
            musicSource.clip = bgMusic;
            musicSource.volume = musicVolume;
            musicSource.Play();
        }
    }

    void Update()
    {
        // Perbarui volume musik secara langsung jika diubah di Inspector
        musicSource.volume = musicVolume;

        // Cari Low Pass Filter di Main Camera (termasuk setelah scene restart)
        if (lowPassFilter == null)
        {
            lowPassFilter = FindFirstObjectByType<AudioLowPassFilter>();
        }

        if (lowPassFilter != null)
        {
            float targetCutoff = isSlowMo ? slowMoCutoff : normalCutoff;
            lowPassFilter.cutoffFrequency = Mathf.Lerp(
                lowPassFilter.cutoffFrequency,
                targetCutoff,
                Time.unscaledDeltaTime * filterSmoothSpeed
            );
        }
    }

    public void SetSlowMotionAudio(bool active)
    {
        isSlowMo = active;
    }

    public void PlayDash() => PlaySfx(dashSfx);
    public void PlayPurpleDash() => PlaySfx(purpleDashSfx);
    public void PlayKill() => PlaySfx(killSfx);
    public void PlayPurpleKill() => PlaySfx(purpleKillSfx);
    public void PlayLavaDeath() => PlaySfx(lavaDeathSfx);
    public void PlaySpikeDeath() => PlaySfx(spikeDeathSfx);

    void PlaySfx(AudioClip clip)
    {
        if (clip != null)
        {
            sfxSource.PlayOneShot(clip, sfxVolume);
        }
    }
}