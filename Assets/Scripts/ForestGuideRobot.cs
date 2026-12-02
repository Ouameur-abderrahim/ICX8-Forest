using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// RoboSphère, the forest guide. Offers three discovery routes on the trail network (keys 1/2/3),
/// leads the explorer robot to the museum (castle) at the forest centre, waits when it falls behind,
/// announces the direction at every junction, makes discovery stops with forest sounds and light,
/// brings a dark "night" moment mid-route (flashlight + fireflies) and lights up the museum on arrival.
/// </summary>
[DisallowMultipleComponent]
public sealed class ForestGuideRobot : MonoBehaviour
{
    enum State { Intro, Leading, Waiting, Stop, Arrived }

    [Header("Scene")]
    [SerializeField] ForestPathNetwork network;
    [SerializeField] MuseumLighting museum;
    [SerializeField] Animator animator;
    [SerializeField] Light eyeLight;
    [SerializeField] Light flashlight;
    [SerializeField] AudioSource voice;

    [Header("Discovery stops (sound + text, same order)")]
    [SerializeField] AudioClip[] discoveryClips;
    [SerializeField] string[] discoveryTexts;
    [SerializeField] AudioClip nightAmbience;

    [Header("Behaviour")]
    [SerializeField] float walkSpeed = 2.4f;
    [SerializeField] float waitDistance = 12f;
    [SerializeField] float resumeDistance = 6f;
    [SerializeField] float stopEvery = 110f;
    [SerializeField] Vector2 nightWindow = new Vector2(0.4f, 0.68f); // fraction of the route

    // Routes
    readonly List<List<int>> m_RouteNodes = new List<List<int>>();
    readonly List<string> m_RouteNames = new List<string>();
    readonly List<float> m_RouteLengths = new List<float>();
    List<Vector3> m_Path = new List<Vector3>();
    List<int> m_PathNodeAt = new List<int>();   // node index reached at each path point (-1 otherwise)
    int m_PathIndex;
    float m_RouteLength;
    float m_Travelled;
    float m_SinceStop;
    int m_ChosenRoute = -1;

    // State
    State m_State;
    State m_ResumeState;
    float m_StateTimer;
    string m_Message = "";
    float m_MessageTime;
    Transform m_Player;
    Vector3 m_LastPlayerPosition;
    Vector3 m_Home;
    Quaternion m_HomeRotation;
    bool m_Moving;

    // Night
    bool m_NightStarted, m_NightEnded;
    float m_Night;            // 0 = day, 1 = night
    float m_NightTarget;
    Light m_Sun;
    float m_SunIntensity;
    Color m_SunColor;
    Color m_AmbientLight, m_AmbientSky, m_AmbientEquator, m_AmbientGround;
    float m_AmbientIntensity;
    bool m_Fog;
    Color m_FogColor;
    FogMode m_FogMode;
    float m_FogDensity, m_FogStart, m_FogEnd;
    Material m_SkyOriginal, m_SkyInstance;
    float m_SkyExposure = 1f;
    AudioSource m_NightSource;
    readonly List<Light> m_Fireflies = new List<Light>();

    // Generated sounds
    AudioClip m_Beep, m_Turn, m_Wait, m_Chime, m_Night_Sting;

    // Graph
    List<int>[] m_Adjacent;
    Dictionary<long, int> m_EdgeByPair;
    int m_StartNode = -1, m_GoalNode = -1;

    void Start()
    {
        m_Home = transform.position;
        m_HomeRotation = transform.rotation;
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.SetBool("Open_Anim", true);
        }
        m_Beep = Tone(new[] { 880f, 1320f }, 0.09f);
        m_Turn = Tone(new[] { 660f, 990f, 1320f }, 0.08f);
        m_Wait = Tone(new[] { 520f, 390f }, 0.14f);
        m_Night_Sting = Tone(new[] { 330f, 247f, 196f }, 0.28f);
        m_Chime = Tone(new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f }, 0.22f);

        CaptureLighting();
        m_NightSource = gameObject.AddComponent<AudioSource>();
        m_NightSource.loop = true;
        m_NightSource.playOnAwake = false;
        m_NightSource.spatialBlend = 0f;
        m_NightSource.volume = 0f;
        m_NightSource.clip = nightAmbience;

        if (flashlight != null) flashlight.intensity = 0f;
        BuildGraph();
        BuildRoutes();
        EnterIntro();
    }

    void OnDestroy() => RestoreLighting();

    // ------------------------------------------------------------------ main loop

    void Update()
    {
        if (m_Player == null)
        {
            var player = FindAnyObjectByType<ForestThirdPersonController>();
            if (player == null) return;
            m_Player = player.transform;
            m_LastPlayerPosition = m_Player.position;
        }

        // R (back to start) → restart the guided visit.
        if ((m_Player.position - m_LastPlayerPosition).magnitude > 10f)
            ResetVisit();
        m_LastPlayerPosition = m_Player.position;

        float playerDistance = Flat(m_Player.position - transform.position).magnitude;
        m_Moving = false;

        switch (m_State)
        {
            case State.Intro: UpdateIntro(); break;
            case State.Leading:
                if (playerDistance > waitDistance)
                {
                    m_ResumeState = State.Leading;
                    m_State = State.Waiting;
                    Say("Je t'attends… suis-moi !", m_Wait);
                }
                else Lead();
                break;
            case State.Waiting:
                Face(m_Player.position);
                if (playerDistance < resumeDistance)
                {
                    m_State = m_ResumeState;
                    Say("C'est reparti !", m_Beep);
                }
                break;
            case State.Stop:
                Face(m_Player.position);
                m_StateTimer -= Time.deltaTime;
                if (m_StateTimer <= 0f) m_State = State.Leading;
                break;
            case State.Arrived:
                Face(museum != null ? museum.transform.position : transform.position + transform.forward);
                break;
        }

        UpdateNight();
        AnimateLights();
        if (animator != null) animator.SetBool("Walk_Anim", m_Moving);
        SnapToGround();
    }

    // ------------------------------------------------------------------ intro & route choice

    void EnterIntro()
    {
        m_State = State.Intro;
        m_ChosenRoute = -1;
        Say("Bonjour ! Je suis RoboSphère, ton guide. Choisis un parcours de découverte pour aller au musée du château.", m_Beep);
    }

    void UpdateIntro()
    {
        if (m_Player != null) Face(m_Player.position);
        var keyboard = Keyboard.current;
        if (keyboard == null || m_RouteNodes.Count == 0) return;
        int choice = -1;
        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) choice = 0;
        if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) choice = 1;
        if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) choice = 2;
        if (choice < 0 || choice >= m_RouteNodes.Count) return;

        m_ChosenRoute = choice;
        BuildPath(m_RouteNodes[choice]);
        m_State = State.Leading;
        Say($"Parcours « {m_RouteNames[choice]} » : {m_RouteLengths[choice]:F0} m jusqu'au musée. Suis-moi !", m_Turn);
    }

    void BuildGraph()
    {
        if (network == null) return;
        int n = network.nodes.Count;
        m_Adjacent = new List<int>[n];
        for (int i = 0; i < n; i++) m_Adjacent[i] = new List<int>();
        m_EdgeByPair = new Dictionary<long, int>();
        for (int e = 0; e < network.edges.Count; e++)
        {
            var edge = network.edges[e];
            m_Adjacent[edge.a].Add(edge.b);
            m_Adjacent[edge.b].Add(edge.a);
            m_EdgeByPair[Pair(edge.a, edge.b)] = e;
        }
        m_StartNode = network.nodes.FindIndex(x => x.kind == ForestPathNetwork.NodeKind.Start);
        m_GoalNode = network.nodes.FindIndex(x => x.kind == ForestPathNetwork.NodeKind.Goal);
    }

    static long Pair(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

    void Dijkstra(int source, out float[] dist, out int[] parent, HashSet<int> blocked = null,
        Dictionary<long, float> penalty = null)
    {
        int n = network.nodes.Count;
        dist = new float[n];
        parent = new int[n];
        var done = new bool[n];
        for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; parent[i] = -1; }
        dist[source] = 0f;
        for (int k = 0; k < n; k++)
        {
            int u = -1;
            for (int i = 0; i < n; i++)
                if (!done[i] && dist[i] < float.MaxValue && (u < 0 || dist[i] < dist[u])) u = i;
            if (u < 0) break;
            done[u] = true;
            foreach (int v in m_Adjacent[u])
            {
                if (blocked != null && blocked.Contains(v)) continue;
                float cost = network.edges[m_EdgeByPair[Pair(u, v)]].length;
                if (penalty != null && penalty.TryGetValue(Pair(u, v), out float factor)) cost *= factor;
                float d = dist[u] + cost;
                if (d < dist[v]) { dist[v] = d; parent[v] = u; }
            }
        }
    }

    static List<int> Trace(int[] parent, int target)
    {
        var path = new List<int>();
        for (int v = target; v >= 0; v = parent[v]) path.Add(v);
        path.Reverse();
        return path;
    }

    /// <summary>Direct route + two discovery loops (one on each side) through distant junctions.</summary>
    void BuildRoutes()
    {
        if (network == null || m_StartNode < 0 || m_GoalNode < 0) return;
        Dijkstra(m_StartNode, out var fromStart, out var parentStart);
        if (fromStart[m_GoalNode] == float.MaxValue) return;

        float direct = fromStart[m_GoalNode];
        AddRoute("Sentier direct", Trace(parentStart, m_GoalNode), direct);

        // 2. Variant: shortest path when the direct route's trails cost 4x (takes the side loops).
        var directPath = Trace(parentStart, m_GoalNode);
        var penalty = new Dictionary<long, float>();
        for (int i = 0; i < directPath.Count - 1; i++) penalty[Pair(directPath[i], directPath[i + 1])] = 4f;
        Dijkstra(m_StartNode, out _, out var variantParent, null, penalty);
        var variant = Trace(variantParent, m_GoalNode);
        if (!SameRoute(variant, directPath))
            AddRoute("Sentier des clairières", variant, RouteLength(variant));

        // 3. Discovery loop through the forest: a way out that avoids the museum, then a way back that never
        //    reuses the way out (a true loop, no out-and-back).
        Vector3 s = Flat(network.nodes[m_StartNode].position), g = Flat(network.nodes[m_GoalNode].position);
        Vector3 axis = (g - s).normalized;
        Dijkstra(m_StartNode, out var outbound, out var outParent, new HashSet<int> { m_GoalNode });
        List<int> bestPath = null;
        float bestScore = float.MinValue, bestLength = 0f;
        for (int v = 0; v < network.nodes.Count; v++)
        {
            if (network.nodes[v].kind != ForestPathNetwork.NodeKind.Junction || outbound[v] == float.MaxValue) continue;
            float lateral = Mathf.Abs(Vector3.Cross(axis, Flat(network.nodes[v].position) - s).y);
            if (lateral < 20f || outbound[v] > 1000f) continue;
            var first = Trace(outParent, v);
            var blocked = new HashSet<int>(first);
            blocked.Remove(v);
            Dijkstra(v, out var back, out var backParent, blocked);
            if (back[m_GoalNode] == float.MaxValue) continue;
            float total = outbound[v] + back[m_GoalNode];
            if (total < direct * 1.3f || total > Mathf.Min(direct * 6f, 1600f)) continue;
            float score = lateral - Mathf.Abs(total - direct * 2.5f) * 0.3f;
            if (score <= bestScore) continue;
            var second = Trace(backParent, m_GoalNode);
            var path = new List<int>(first);
            path.AddRange(second.GetRange(1, second.Count - 1));
            bool duplicate = false;
            foreach (var r in m_RouteNodes) duplicate |= SameRoute(r, path);
            if (duplicate) continue;
            bestScore = score;
            bestLength = total;
            bestPath = path;
        }
        if (bestPath != null)
            AddRoute("Boucle de la forêt profonde", bestPath, bestLength);
    }

    static bool SameRoute(List<int> a, List<int> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }

    float RouteLength(List<int> nodes)
    {
        float length = 0f;
        for (int i = 0; i < nodes.Count - 1; i++) length += network.edges[m_EdgeByPair[Pair(nodes[i], nodes[i + 1])]].length;
        return length;
    }

    void AddRoute(string name, List<int> nodes, float length)
    {
        m_RouteNames.Add(name);
        m_RouteNodes.Add(nodes);
        m_RouteLengths.Add(length);
    }

    void BuildPath(List<int> nodes)
    {
        m_Path = new List<Vector3> { transform.position };
        m_PathNodeAt = new List<int> { -1 };
        for (int i = 0; i < nodes.Count - 1; i++)
        {
            var edge = network.edges[m_EdgeByPair[Pair(nodes[i], nodes[i + 1])]];
            bool forward = edge.a == nodes[i];
            int count = edge.points.Length;
            for (int k = 0; k < count; k++)
            {
                int j = forward ? k : count - 1 - k;
                if (i > 0 && k == 0) continue; // shared node point
                m_Path.Add(edge.points[j]);
                m_PathNodeAt.Add(k == 0 ? nodes[i] : k == count - 1 ? nodes[i + 1] : -1);
            }
        }
        m_RouteLength = 0f;
        for (int i = 1; i < m_Path.Count; i++) m_RouteLength += Flat(m_Path[i] - m_Path[i - 1]).magnitude;
        m_PathIndex = 1;
        m_Travelled = 0f;
        m_SinceStop = 0f;
    }

    // ------------------------------------------------------------------ leading

    void Lead()
    {
        if (m_PathIndex >= m_Path.Count)
        {
            Arrive();
            return;
        }
        Vector3 target = m_Path[m_PathIndex];
        Vector3 to = Flat(target - transform.position);
        float step = walkSpeed * Time.deltaTime;
        if (to.magnitude <= step + 0.05f)
        {
            transform.position = new Vector3(target.x, transform.position.y, target.z);
            m_Travelled += to.magnitude;
            m_SinceStop += to.magnitude;
            int node = m_PathNodeAt[m_PathIndex];
            m_PathIndex++;
            if (node >= 0) OnNodeReached(node);
            return;
        }
        Vector3 dir = to.normalized;
        transform.position += dir * step;
        m_Travelled += step;
        m_SinceStop += step;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
        m_Moving = true;
    }

    void OnNodeReached(int node)
    {
        if (node == m_GoalNode) return;
        // Discovery stop.
        if (m_SinceStop > stopEvery && discoveryClips != null && discoveryClips.Length > 0)
        {
            m_SinceStop = 0f;
            int i = Random.Range(0, discoveryClips.Length);
            if (discoveryClips[i] != null) voice.PlayOneShot(discoveryClips[i], 0.9f);
            voice.PlayOneShot(m_Beep, 0.5f);
            Say(discoveryTexts != null && i < discoveryTexts.Length ? discoveryTexts[i] : "Écoute la forêt…", null);
            m_State = State.Stop;
            m_StateTimer = 4.5f;
            m_EyePulse = 1f;
            return;
        }
        // Junction: announce the direction taken.
        if (m_Adjacent[node].Count >= 3 && m_PathIndex < m_Path.Count)
        {
            Vector3 incoming = Flat(transform.forward);
            Vector3 next = Flat(m_Path[Mathf.Min(m_PathIndex + 3, m_Path.Count - 1)] - transform.position).normalized;
            float angle = Vector3.SignedAngle(incoming, next, Vector3.up);
            string dir = angle > 30f ? "à droite" : angle < -30f ? "à gauche" : "tout droit";
            Say($"Carrefour {network.nodes[node].name} : on continue {dir}.", m_Turn);
            m_EyePulse = 1f;
        }
    }

    void Arrive()
    {
        m_State = State.Arrived;
        if (museum != null) museum.Activate();
        voice.PlayOneShot(m_Chime, 1f);
        if (animator != null) animator.SetBool("Roll_Anim", false);
        Say("Bienvenue au musée du château ! Les lumières s'allument pour toi : traverse le pont pour la visite.", null);
        if (m_NightStarted && !m_NightEnded) EndNight();
    }

    void ResetVisit()
    {
        transform.SetPositionAndRotation(m_Home, m_HomeRotation);
        if (museum != null) museum.Deactivate();
        m_NightStarted = m_NightEnded = false;
        m_NightTarget = 0f;
        ClearFireflies();
        EnterIntro();
    }

    // ------------------------------------------------------------------ night moment

    void UpdateNight()
    {
        if (m_State != State.Intro && m_State != State.Arrived && m_RouteLength > 0f)
        {
            float progress = m_Travelled / m_RouteLength;
            if (!m_NightStarted && progress >= nightWindow.x) StartNight();
            else if (m_NightStarted && !m_NightEnded && progress >= nightWindow.y) EndNight();
        }

        m_Night = Mathf.MoveTowards(m_Night, m_NightTarget, Time.deltaTime / 6f);
        ApplyLighting(Mathf.SmoothStep(0f, 1f, m_Night));
        if (flashlight != null) flashlight.intensity = Mathf.SmoothStep(0f, 1f, m_Night) * 9f;
        if (m_NightSource.clip != null)
        {
            m_NightSource.volume = m_Night * 0.6f;
            if (m_Night > 0f && !m_NightSource.isPlaying) m_NightSource.Play();
            if (m_Night <= 0f && m_NightSource.isPlaying) m_NightSource.Stop();
        }
        for (int i = 0; i < m_Fireflies.Count; i++)
        {
            var f = m_Fireflies[i];
            if (f == null) continue;
            f.intensity = m_Night * (0.6f + 0.6f * Mathf.PerlinNoise(i * 1.7f, Time.time * 2.2f)) * 1.8f;
            f.transform.position += new Vector3(Mathf.Sin(Time.time * 1.3f + i), Mathf.Sin(Time.time * 2.1f + i * 0.5f), Mathf.Cos(Time.time * 1.1f + i)) * (0.15f * Time.deltaTime);
        }
    }

    void StartNight()
    {
        m_NightStarted = true;
        m_NightTarget = 1f;
        voice.PlayOneShot(m_Night_Sting, 0.8f);
        Say("Oh… la nuit tombe sur la forêt ! Reste près de moi, j'allume ma lampe. Suis les lucioles.", null);
        SpawnFireflies();
    }

    void EndNight()
    {
        m_NightEnded = true;
        m_NightTarget = 0f;
        Say("Le jour revient ! Continuons vers le musée.", m_Beep);
        ClearFireflies();
    }

    void SpawnFireflies()
    {
        ClearFireflies();
        float distance = 0f;
        float nextAt = 6f;
        for (int i = m_PathIndex; i < m_Path.Count - 1 && m_Fireflies.Count < 18; i++)
        {
            distance += Flat(m_Path[i + 1] - m_Path[i]).magnitude;
            if (distance < nextAt) continue;
            nextAt += 9f;
            var go = new GameObject("Luciole");
            var side = Vector3.Cross(Vector3.up, Flat(m_Path[i + 1] - m_Path[i]).normalized) * (m_Fireflies.Count % 2 == 0 ? 1.6f : -1.6f);
            go.transform.position = m_Path[i] + side + Vector3.up * Random.Range(0.8f, 1.8f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 5f;
            light.color = new Color(0.75f, 1f, 0.45f);
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            m_Fireflies.Add(light);
        }
    }

    void ClearFireflies()
    {
        foreach (var f in m_Fireflies) if (f != null) Destroy(f.gameObject);
        m_Fireflies.Clear();
    }

    void CaptureLighting()
    {
        foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional && (m_Sun == null || light.intensity > m_Sun.intensity))
                m_Sun = light;
        if (m_Sun != null) { m_SunIntensity = m_Sun.intensity; m_SunColor = m_Sun.color; }
        m_AmbientLight = RenderSettings.ambientLight;
        m_AmbientSky = RenderSettings.ambientSkyColor;
        m_AmbientEquator = RenderSettings.ambientEquatorColor;
        m_AmbientGround = RenderSettings.ambientGroundColor;
        m_AmbientIntensity = RenderSettings.ambientIntensity;
        m_Fog = RenderSettings.fog;
        m_FogColor = RenderSettings.fogColor;
        m_FogMode = RenderSettings.fogMode;
        m_FogDensity = RenderSettings.fogDensity;
        m_FogStart = RenderSettings.fogStartDistance;
        m_FogEnd = RenderSettings.fogEndDistance;
        m_SkyOriginal = RenderSettings.skybox;
        if (m_SkyOriginal != null && m_SkyOriginal.HasProperty("_Exposure"))
        {
            m_SkyInstance = new Material(m_SkyOriginal);
            m_SkyExposure = m_SkyOriginal.GetFloat("_Exposure");
            RenderSettings.skybox = m_SkyInstance;
        }
    }

    void ApplyLighting(float night)
    {
        float k = Mathf.Lerp(1f, 0.08f, night);
        Color moon = new Color(0.45f, 0.55f, 0.85f);
        if (m_Sun != null)
        {
            m_Sun.intensity = m_SunIntensity * Mathf.Lerp(1f, 0.04f, night);
            m_Sun.color = Color.Lerp(m_SunColor, moon, night);
        }
        RenderSettings.ambientLight = Color.Lerp(m_AmbientLight, m_AmbientLight * 0.08f * moon, night);
        RenderSettings.ambientSkyColor = Color.Lerp(m_AmbientSky, m_AmbientSky * 0.08f * moon, night);
        RenderSettings.ambientEquatorColor = Color.Lerp(m_AmbientEquator, m_AmbientEquator * 0.08f * moon, night);
        RenderSettings.ambientGroundColor = Color.Lerp(m_AmbientGround, m_AmbientGround * 0.08f * moon, night);
        RenderSettings.ambientIntensity = m_AmbientIntensity * k;
        if (night > 0.001f)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Color.Lerp(m_FogColor, new Color(0.03f, 0.04f, 0.08f), night);
            RenderSettings.fogDensity = Mathf.Lerp(m_FogMode == FogMode.Exponential ? m_FogDensity : 0.002f, 0.035f, night);
        }
        else
        {
            RenderSettings.fog = m_Fog;
            RenderSettings.fogMode = m_FogMode;
            RenderSettings.fogColor = m_FogColor;
            RenderSettings.fogDensity = m_FogDensity;
            RenderSettings.fogStartDistance = m_FogStart;
            RenderSettings.fogEndDistance = m_FogEnd;
        }
        if (m_SkyInstance != null) m_SkyInstance.SetFloat("_Exposure", m_SkyExposure * Mathf.Lerp(1f, 0.06f, night));
    }

    void RestoreLighting()
    {
        if (m_SkyOriginal == null && m_Sun == null) return;
        ApplyLighting(0f);
        if (m_SkyInstance != null)
        {
            RenderSettings.skybox = m_SkyOriginal;
            Destroy(m_SkyInstance);
        }
    }

    // ------------------------------------------------------------------ lights, sound, helpers

    float m_EyePulse;

    void AnimateLights()
    {
        if (eyeLight == null) return;
        m_EyePulse = Mathf.MoveTowards(m_EyePulse, 0f, Time.deltaTime);
        Color color;
        switch (m_State)
        {
            case State.Intro: color = Color.Lerp(new Color(0.2f, 1f, 0.4f), Color.white, Mathf.PingPong(Time.time * 1.5f, 1f)); break;
            case State.Waiting: color = new Color(1f, 0.55f, 0.1f); break;
            case State.Arrived: color = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.25f, 1f), 0.7f, 1f); break;
            default: color = m_Night > 0.3f ? new Color(1f, 0.75f, 0.35f) : new Color(0.3f, 0.75f, 1f); break;
        }
        eyeLight.color = color;
        eyeLight.intensity = 1.2f + m_EyePulse * 4f + (m_State == State.Waiting ? Mathf.PingPong(Time.time * 4f, 1f) * 2f : 0f);
    }

    void Say(string message, AudioClip sound)
    {
        m_Message = message;
        m_MessageTime = Time.time;
        if (sound != null && voice != null) voice.PlayOneShot(sound, 0.6f);
    }

    void Face(Vector3 target)
    {
        Vector3 d = Flat(target - transform.position);
        if (d.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), 5f * Time.deltaTime);
    }

    void SnapToGround()
    {
        Vector3 p = transform.position;
        foreach (var terrain in Terrain.activeTerrains)
        {
            Vector3 min = terrain.transform.position, size = terrain.terrainData.size;
            if (p.x >= min.x && p.x <= min.x + size.x && p.z >= min.z && p.z <= min.z + size.z)
            {
                p.y = terrain.SampleHeight(p) + min.y;
                transform.position = p;
                return;
            }
        }
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    static AudioClip Tone(float[] notes, float noteLength)
    {
        const int rate = 44100;
        int perNote = Mathf.RoundToInt(rate * noteLength);
        var data = new float[perNote * notes.Length];
        for (int n = 0; n < notes.Length; n++)
            for (int i = 0; i < perNote; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, i / (rate * 0.008f)) * Mathf.Exp(-4f * i / perNote);
                float s = Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * t);
                data[n * perNote + i] = s * env * 0.35f;
            }
        var clip = AudioClip.Create("RoboSphere tone", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void OnGUI()
    {
        if (m_Player == null) return;
        float width = Mathf.Min(680f, Screen.width - 40f);
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 150f, width, 132f);
        string text = "RoboSphère — guide de la forêt\n" + m_Message;
        if (m_State == State.Intro)
        {
            for (int i = 0; i < m_RouteNames.Count; i++)
                text += $"\n  {i + 1} · {m_RouteNames[i]} ({m_RouteLengths[i]:F0} m)";
        }
        else if (m_State != State.Arrived && m_RouteLength > 0f)
        {
            text += $"\nMusée : {Mathf.Max(0f, m_RouteLength - m_Travelled):F0} m";
        }
        GUI.Box(rect, text);
    }
}
