using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Scene-owned navigation and Rain Forest SFX references, included in player builds.</summary>
[DisallowMultipleComponent]
public sealed class ForestGameSetup : MonoBehaviour
{
    [Header("Rain Forest SFX")]
    [SerializeField] AudioClip breeze;
    [SerializeField] AudioClip crickets;
    [SerializeField] AudioClip[] wildlife;
    [SerializeField] AudioClip[] grass;
    [SerializeField] AudioClip[] branches;

    [Header("Volumes")]
    [SerializeField, Range(0f, 1f)] float ambienceVolume = 0.3f;
    [SerializeField, Range(0f, 1f)] float movementVolume = 0.3f;
    [SerializeField, Range(0f, 1f)] float wildlifeVolume = 0.35f;

    ForestThirdPersonController m_Robot;
    AudioSource m_Breeze;
    AudioSource m_Crickets;
    AudioSource m_Grass;
    AudioSource m_Branches;
    AudioSource m_Wildlife;
    float m_AmbienceFade;
    float m_Travelled;
    float m_BranchDistance;
    float m_NextWildlife;
    int m_LastGrass = -1;
    bool m_Muted;

    void Start()
    {
        m_Robot = ForestExplorerBootstrap.CreateExplorer(gameObject.scene);
        if (m_Robot == null)
        {
            enabled = false;
            return;
        }

        m_Breeze = CreateSource("Rain Forest — vent", transform, 0f);
        StartLoop(m_Breeze, breeze);
        m_Crickets = CreateSource("Rain Forest — grillons", transform, 0f);
        StartLoop(m_Crickets, crickets);
        m_Grass = CreateSource("Robot — herbes sous les roues", m_Robot.transform, 0.65f);
        m_Branches = CreateSource("Robot — brindilles", m_Robot.transform, 0.65f);
        m_Wildlife = CreateSource("Rain Forest — faune 3D", transform, 1f);
        m_Wildlife.minDistance = 8f;
        m_Wildlife.maxDistance = 45f;
        m_NextWildlife = Time.time + Random.Range(3f, 7f);
        m_BranchDistance = Random.Range(8f, 16f);
    }

    static AudioSource CreateSource(string sourceName, Transform parent, float spatialBlend)
    {
        var audioObject = new GameObject(sourceName);
        audioObject.transform.SetParent(parent, false);
        var source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 3f;
        source.maxDistance = 20f;
        return source;
    }

    static void StartLoop(AudioSource source, AudioClip clip)
    {
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        if (clip != null)
            source.Play();
    }

    void Update()
    {
        if (m_Robot == null)
            return;

        if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
        {
            m_Muted = !m_Muted;
            foreach (var source in new[] { m_Breeze, m_Crickets, m_Grass, m_Branches, m_Wildlife })
                source.mute = m_Muted;
        }

        m_AmbienceFade = Mathf.MoveTowards(m_AmbienceFade, 1f, Time.deltaTime / 3f);
        m_Breeze.volume = ambienceVolume * m_AmbienceFade;
        m_Crickets.volume = ambienceVolume * 0.3f * m_AmbienceFade;

        // Actual ground travel drives the sounds: no footsteps while stopped or pushing into a wall.
        if (m_Robot.IsGrounded && m_Robot.GroundSpeed > 0.15f)
        {
            float distance = m_Robot.GroundSpeed * Time.deltaTime;
            m_Travelled += distance;
            m_BranchDistance -= distance;
            if (m_Travelled >= 1.1f)
            {
                m_Travelled %= 1.1f;
                if (grass != null && grass.Length > 0 && !m_Grass.isPlaying)
                {
                    int index = Random.Range(0, grass.Length);
                    if (grass.Length > 1 && index == m_LastGrass)
                        index = (index + 1) % grass.Length;
                    m_LastGrass = index;
                    m_Grass.pitch = Random.Range(0.8f, 1f);
                    PlayClip(m_Grass, grass[index], movementVolume);
                }
            }
            if (m_BranchDistance <= 0f)
            {
                PlayRandom(m_Branches, branches, movementVolume * 0.65f);
                m_BranchDistance = Random.Range(8f, 16f);
            }
        }
        else
        {
            m_Travelled = 0f;
            m_Grass.Stop();
        }

        if (Time.time >= m_NextWildlife && !m_Wildlife.isPlaying)
        {
            var direction = Random.insideUnitCircle.normalized * Random.Range(8f, 18f);
            m_Wildlife.transform.position = m_Robot.transform.position + new Vector3(direction.x, 2f, direction.y);
            PlayRandom(m_Wildlife, wildlife, wildlifeVolume);
            m_NextWildlife = Time.time + Random.Range(12f, 24f);
        }
    }

    static void PlayRandom(AudioSource source, AudioClip[] clips, float volume)
    {
        if (clips != null && clips.Length > 0)
            PlayClip(source, clips[Random.Range(0, clips.Length)], volume);
    }

    static void PlayClip(AudioSource source, AudioClip clip, float volume)
    {
        if (clip != null)
            source.PlayOneShot(clip, volume);
    }

    void OnDisable()
    {
        foreach (var source in new[] { m_Breeze, m_Crickets, m_Grass, m_Branches, m_Wildlife })
            if (source != null)
                source.Stop();
    }

    void OnGUI()
    {
        if (m_Robot != null)
            GUI.Box(new Rect(12f, 122f, 340f, 26f), m_Muted ? "Son coupé — M pour réactiver" : "Ambiance : Rain Forest SFX");
    }
}
