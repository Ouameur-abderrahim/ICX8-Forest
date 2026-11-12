using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Branching forest trail network (start → castle) used for wayfinding experiments.
/// - Computes the optimal route with Dijkstra (correct choice at every junction).
/// - Logs every junction decision, dead end, reset and arrival to CSV, plus the robot trajectory.
/// - P toggles an autopilot that drives the robot along the optimal route (demonstration).
/// Built by Tools/Forest/Build Castle and Path Network.
/// </summary>
[DisallowMultipleComponent]
public sealed class ForestPathNetwork : MonoBehaviour
{
    public enum NodeKind { Start, Junction, DeadEnd, Goal }

    [Serializable]
    public sealed class Node
    {
        public string name;
        public NodeKind kind;
        public Vector3 position;
    }

    [Serializable]
    public sealed class Edge
    {
        public int a;
        public int b;
        public Vector3[] points; // from node a to node b, on the ground
        public float length;
    }

    [Header("Experiment")]
    [SerializeField] string participantId = "P01";
    [SerializeField] float junctionRadius = 6f;
    [SerializeField] float trajectoryInterval = 0.5f;
    [SerializeField] bool showHud = true;

    [Header("Network (generated)")]
    public List<Node> nodes = new List<Node>();
    public List<Edge> edges = new List<Edge>();

    float[] m_DistanceToGoal;
    int m_GoalIndex = -1;
    ForestThirdPersonController m_Robot;

    // Trial state
    int m_Trial;
    float m_TrialStart;
    float m_Travelled;
    int m_Decisions;
    int m_Errors;
    int m_DeadEnds;
    bool m_TrialDone;
    int m_CurrentNode = -1;   // node zone the robot is in (-1 = on a trail)
    int m_LastNode = -1;      // last node zone it left
    Vector3 m_LastPosition;
    float m_NextSample;
    string m_LastEvent = "";
    string m_EventsPath;
    string m_TrajectoryPath;

    // Autopilot
    readonly List<Vector3> m_Route = new List<Vector3>();
    int m_RouteIndex;

    public string ParticipantId { get => participantId; set => participantId = value; }

    void Start()
    {
        ComputeDistances();
        string folder = Path.Combine(Application.persistentDataPath, "PathExperiment");
        Directory.CreateDirectory(folder);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        m_EventsPath = Path.Combine(folder, $"{participantId}_{stamp}_events.csv");
        m_TrajectoryPath = Path.Combine(folder, $"{participantId}_{stamp}_trajectory.csv");
        File.WriteAllText(m_EventsPath,
            "participant,trial,time_s,event,node,chosen_towards,optimal_towards,correct,distance_m,decisions,errors,dead_ends\n");
        File.WriteAllText(m_TrajectoryPath, "participant,trial,time_s,x,y,z,on_node,autopilot\n");
        Debug.Log($"[PathExperiment] Logging to {folder}");
    }

    void Update()
    {
        if (m_Robot == null)
        {
            m_Robot = FindAnyObjectByType<ForestThirdPersonController>();
            if (m_Robot == null)
                return;
            BeginTrial("start");
        }

        Vector3 position = m_Robot.transform.position;
        float step = Flat(position - m_LastPosition).magnitude;

        // R in the controller teleports back to the start: treat a jump as a new trial.
        if (step > 10f)
        {
            Log("reset", m_CurrentNode, -1);
            BeginTrial("reset");
            return;
        }
        m_Travelled += step;
        m_LastPosition = position;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.pKey.wasPressedThisFrame)
            SetAutopilot(!m_Robot.AutopilotActive);

        TrackNodes(position);
        if (m_Robot.AutopilotActive)
            DriveAutopilot(position);

        if (Time.time >= m_NextSample)
        {
            m_NextSample = Time.time + trajectoryInterval;
            File.AppendAllText(m_TrajectoryPath, string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2:F2},{3:F2},{4:F2},{5:F2},{6},{7}\n", participantId, m_Trial, Time.time - m_TrialStart,
                position.x, position.y, position.z, m_CurrentNode >= 0 ? nodes[m_CurrentNode].name : "",
                m_Robot.AutopilotActive ? 1 : 0));
        }
    }

    void BeginTrial(string reason)
    {
        m_Trial++;
        m_TrialStart = Time.time;
        m_Travelled = 0f;
        m_Decisions = m_Errors = m_DeadEnds = 0;
        m_TrialDone = false;
        m_CurrentNode = m_LastNode = -1;
        m_LastPosition = m_Robot.transform.position;
        m_Robot.AutopilotActive = false;
        m_Route.Clear();
        Log("trial_start", -1, -1);
        m_LastEvent = $"Essai {m_Trial} ({reason})";
    }

    void TrackNodes(Vector3 position)
    {
        int inside = -1;
        float best = junctionRadius;
        for (int i = 0; i < nodes.Count; i++)
        {
            float d = Flat(nodes[i].position - position).magnitude;
            if (d < best)
            {
                best = d;
                inside = i;
            }
        }

        if (inside == m_CurrentNode)
            return;

        if (m_CurrentNode >= 0)
        {
            // Leaving a node zone: the trail we are now closest to is the decision.
            int left = m_CurrentNode;
            int edge = ClosestEdgeFrom(left, position);
            if (edge >= 0 && Degree(left) > 2 && !m_TrialDone)
            {
                int towards = Other(edges[edge], left);
                int optimal = OptimalNext(left);
                bool correct = towards == optimal;
                m_Decisions++;
                if (!correct)
                    m_Errors++;
                Log("decision", left, towards, optimal);
                m_LastEvent = $"{nodes[left].name} → {nodes[towards].name} {(correct ? "✔ bon chemin" : "✘ mauvais chemin")}";
            }
            m_LastNode = left;
        }

        m_CurrentNode = inside;
        if (inside < 0 || m_TrialDone)
            return;

        var node = nodes[inside];
        if (node.kind == NodeKind.DeadEnd)
        {
            m_DeadEnds++;
            Log("dead_end", inside, -1);
            m_LastEvent = $"Impasse ({node.name})";
        }
        else if (node.kind == NodeKind.Goal)
        {
            m_TrialDone = true;
            Log("goal", inside, -1);
            m_LastEvent = $"Château atteint en {Time.time - m_TrialStart:F1} s — {m_Errors} erreur(s)";
            m_Robot.AutopilotActive = false;
        }
    }

    void Log(string evt, int node, int towards, int optimal = -1)
    {
        if (string.IsNullOrEmpty(m_EventsPath))
            return;
        string Name(int i) => i >= 0 && i < nodes.Count ? nodes[i].name : "";
        string correct = evt == "decision" ? (towards == optimal ? "1" : "0") : "";
        File.AppendAllText(m_EventsPath, string.Format(CultureInfo.InvariantCulture,
            "{0},{1},{2:F2},{3},{4},{5},{6},{7},{8:F1},{9},{10},{11}\n",
            participantId, m_Trial, Time.time - m_TrialStart, evt, Name(node), Name(towards), Name(optimal),
            correct, m_Travelled, m_Decisions, m_Errors, m_DeadEnds));
    }

    // ---------- Graph ----------

    void ComputeDistances()
    {
        int n = nodes.Count;
        m_DistanceToGoal = new float[n];
        m_GoalIndex = nodes.FindIndex(x => x.kind == NodeKind.Goal);
        for (int i = 0; i < n; i++)
            m_DistanceToGoal[i] = float.MaxValue;
        if (m_GoalIndex < 0)
            return;
        var done = new bool[n];
        m_DistanceToGoal[m_GoalIndex] = 0f;
        for (int iteration = 0; iteration < n; iteration++)
        {
            int u = -1;
            for (int i = 0; i < n; i++)
                if (!done[i] && (u < 0 || m_DistanceToGoal[i] < m_DistanceToGoal[u]))
                    u = i;
            if (u < 0 || m_DistanceToGoal[u] == float.MaxValue)
                break;
            done[u] = true;
            foreach (var e in edges)
            {
                if (e.a != u && e.b != u)
                    continue;
                int v = Other(e, u);
                float d = m_DistanceToGoal[u] + e.length;
                if (d < m_DistanceToGoal[v])
                    m_DistanceToGoal[v] = d;
            }
        }
    }

    public int OptimalNext(int node)
    {
        if (m_DistanceToGoal == null)
            ComputeDistances();
        int best = -1;
        float bestCost = float.MaxValue;
        foreach (var e in edges)
        {
            if (e.a != node && e.b != node)
                continue;
            int v = Other(e, node);
            float cost = e.length + m_DistanceToGoal[v];
            if (cost < bestCost)
            {
                bestCost = cost;
                best = v;
            }
        }
        return best;
    }

    int Degree(int node)
    {
        int count = 0;
        foreach (var e in edges)
            if (e.a == node || e.b == node)
                count++;
        return nodes[node].kind == NodeKind.Start ? count + 1 : count;
    }

    static int Other(Edge e, int node) => e.a == node ? e.b : e.a;

    int ClosestEdgeFrom(int node, Vector3 position)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < edges.Count; i++)
        {
            var e = edges[i];
            if (e.a != node && e.b != node)
                continue;
            float d = DistanceToPolyline(e.points, position, out _, out _);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    static float DistanceToPolyline(Vector3[] points, Vector3 position, out int segment, out float t)
    {
        segment = 0;
        t = 0f;
        float best = float.MaxValue;
        Vector3 p = Flat(position);
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector3 a = Flat(points[i]), b = Flat(points[i + 1]);
            Vector3 ab = b - a;
            float s = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            float d = (a + ab * s - p).sqrMagnitude;
            if (d < best)
            {
                best = d;
                segment = i;
                t = s;
            }
        }
        return Mathf.Sqrt(best);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ---------- Autopilot ----------

    void SetAutopilot(bool on)
    {
        m_Robot.AutopilotActive = on;
        if (on)
        {
            BuildRoute(m_Robot.transform.position);
            m_LastEvent = "Pilote auto : chemin optimal vers le château";
            Log("autopilot_on", m_CurrentNode, -1);
        }
        else
        {
            m_Robot.AutopilotDirection = Vector3.zero;
            Log("autopilot_off", m_CurrentNode, -1);
        }
    }

    void BuildRoute(Vector3 position)
    {
        m_Route.Clear();
        m_RouteIndex = 0;
        if (m_GoalIndex < 0)
            return;

        // Join the closest trail, then leave it through the end with the shortest remaining distance.
        int bestEdge = -1, bestSegment = 0;
        float bestT = 0f, bestDistance = float.MaxValue;
        for (int i = 0; i < edges.Count; i++)
        {
            float d = DistanceToPolyline(edges[i].points, position, out int segment, out float t);
            if (d < bestDistance)
            {
                bestDistance = d;
                bestEdge = i;
                bestSegment = segment;
                bestT = t;
            }
        }
        if (bestEdge < 0)
            return;

        var edge = edges[bestEdge];
        float along = 0f;
        for (int i = 0; i < bestSegment; i++)
            along += Vector3.Distance(edge.points[i], edge.points[i + 1]);
        along += Vector3.Distance(edge.points[bestSegment], edge.points[bestSegment + 1]) * bestT;
        bool towardsB = edge.length - along + m_DistanceToGoal[edge.b] < along + m_DistanceToGoal[edge.a];

        if (towardsB)
            for (int i = bestSegment + 1; i < edge.points.Length; i++)
                m_Route.Add(edge.points[i]);
        else
            for (int i = bestSegment; i >= 0; i--)
                m_Route.Add(edge.points[i]);

        int node = towardsB ? edge.b : edge.a;
        int guard = 0;
        while (node != m_GoalIndex && guard++ < nodes.Count)
        {
            int next = OptimalNext(node);
            if (next < 0)
                break;
            var e = edges.Find(x => (x.a == node && x.b == next) || (x.b == node && x.a == next));
            if (e.a == node)
                for (int i = 1; i < e.points.Length; i++) m_Route.Add(e.points[i]);
            else
                for (int i = e.points.Length - 2; i >= 0; i--) m_Route.Add(e.points[i]);
            node = next;
        }
    }

    void DriveAutopilot(Vector3 position)
    {
        if (m_Route.Count == 0 || m_TrialDone)
        {
            m_Robot.AutopilotActive = false;
            return;
        }
        while (m_RouteIndex < m_Route.Count - 1 && Flat(m_Route[m_RouteIndex] - position).magnitude < 2.5f)
            m_RouteIndex++;
        Vector3 to = m_Route[m_RouteIndex] - position;
        to.y = 0f;
        if (m_RouteIndex == m_Route.Count - 1 && to.magnitude < 1f)
        {
            m_Robot.AutopilotDirection = Vector3.zero;
            m_Robot.AutopilotActive = false;
            return;
        }
        m_Robot.AutopilotDirection = to.normalized;
    }

    // ---------- HUD & gizmos ----------

    void OnGUI()
    {
        if (!showHud || m_Robot == null)
            return;
        string text =
            $"EXPÉRIENCE CHEMINS — {participantId}  |  Essai {m_Trial}\n" +
            $"Temps {(m_TrialDone ? "terminé" : (Time.time - m_TrialStart).ToString("F1", CultureInfo.InvariantCulture) + " s")}" +
            $"  |  Distance {m_Travelled:F0} m\n" +
            $"Choix {m_Decisions}  |  Erreurs {m_Errors}  |  Impasses {m_DeadEnds}\n" +
            $"{m_LastEvent}\n" +
            (m_Robot.AutopilotActive ? "PILOTE AUTO (P pour reprendre)" : "P : pilote auto vers le château");
        GUI.Box(new Rect(Screen.width - 392f, 12f, 380f, 98f), text);
    }

    void OnDrawGizmos()
    {
        foreach (var e in edges)
        {
            if (e.points == null)
                continue;
            Gizmos.color = new Color(0.9f, 0.7f, 0.3f);
            for (int i = 0; i < e.points.Length - 1; i++)
                Gizmos.DrawLine(e.points[i] + Vector3.up * 0.5f, e.points[i + 1] + Vector3.up * 0.5f);
        }
        foreach (var n in nodes)
        {
            Gizmos.color = n.kind == NodeKind.Goal ? Color.green : n.kind == NodeKind.DeadEnd ? Color.red
                : n.kind == NodeKind.Start ? Color.cyan : Color.yellow;
            Gizmos.DrawWireSphere(n.position + Vector3.up, junctionRadius * 0.5f);
        }
    }
}
