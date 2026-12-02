using UnityEngine;

/// <summary>
/// Procedural behaviour for a static (non-rigged) hyena mesh:
/// rests, wanders around its home on the terrain, watches the robot when it gets close,
/// and trots away if it comes too near. The mesh child ("Body") gets breathing, gait bob,
/// sway and terrain-slope alignment so the motion reads naturally without a skeleton.
/// </summary>
[DisallowMultipleComponent]
public sealed class HyenaBehaviour : MonoBehaviour
{
    enum State { Rest, Wander, Alert, Flee }

    [SerializeField] Transform body;

    [Header("Territory")]
    [SerializeField] float wanderRadius = 25f;
    [SerializeField] Vector2 restDuration = new Vector2(4f, 10f);

    [Header("Speeds (m/s)")]
    [SerializeField] float walkSpeed = 1.3f;
    [SerializeField] float fleeSpeed = 5f;
    [SerializeField] float turnSpeed = 120f;

    [Header("Robot reactions (m)")]
    [SerializeField] float alertDistance = 12f;
    [SerializeField] float fleeDistance = 5f;

    State m_State;
    Vector3 m_Home;
    Vector3 m_Target;
    float m_StateTimer;
    float m_GaitPhase;
    float m_Speed;
    float m_Seed;
    Vector3 m_BodyBasePosition;
    Quaternion m_BodyBaseRotation;
    Vector3 m_BodyBaseScale;
    Quaternion m_Tilt = Quaternion.identity;
    Transform m_Robot;

    void Awake()
    {
        if (body == null && transform.childCount > 0)
            body = transform.GetChild(0);
        m_Home = transform.position;
        m_Seed = Random.value * 100f;
        if (body != null)
        {
            m_BodyBasePosition = body.localPosition;
            m_BodyBaseRotation = body.localRotation;
            m_BodyBaseScale = body.localScale;
        }
        EnterRest();
    }

    void Update()
    {
        if (m_Robot == null)
        {
            var robot = FindAnyObjectByType<ForestThirdPersonController>();
            if (robot != null)
                m_Robot = robot.transform;
        }

        float robotDistance = m_Robot != null ? FlatDistance(transform.position, m_Robot.position) : float.MaxValue;
        UpdateState(robotDistance);
        Move();
        SnapToGround();
        AnimateBody();
    }

    void UpdateState(float robotDistance)
    {
        m_StateTimer -= Time.deltaTime;

        if (robotDistance < fleeDistance && m_State != State.Flee)
        {
            Vector3 away = transform.position - m_Robot.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
                away = -transform.forward;
            m_Target = transform.position + away.normalized * (wanderRadius * 0.8f);
            m_State = State.Flee;
            m_StateTimer = 6f;
            return;
        }

        switch (m_State)
        {
            case State.Rest:
                if (robotDistance < alertDistance)
                    EnterAlert();
                else if (m_StateTimer <= 0f)
                    EnterWander();
                break;
            case State.Wander:
                if (robotDistance < alertDistance)
                    EnterAlert();
                else if (FlatDistance(transform.position, m_Target) < 0.6f || m_StateTimer <= 0f)
                    EnterRest();
                break;
            case State.Alert:
                if (robotDistance > alertDistance * 1.3f)
                    EnterRest();
                break;
            case State.Flee:
                if ((FlatDistance(transform.position, m_Target) < 1f || m_StateTimer <= 0f)
                    && robotDistance > fleeDistance * 1.5f)
                    EnterRest();
                break;
        }
    }

    void EnterRest()
    {
        m_State = State.Rest;
        m_StateTimer = Random.Range(restDuration.x, restDuration.y);
    }

    void EnterWander()
    {
        Vector2 offset = Random.insideUnitCircle * wanderRadius;
        m_Target = m_Home + new Vector3(offset.x, 0f, offset.y);
        m_State = State.Wander;
        m_StateTimer = wanderRadius * 2f / walkSpeed;
    }

    void EnterAlert()
    {
        m_State = State.Alert;
        m_StateTimer = 0f;
    }

    void Move()
    {
        float desiredSpeed = 0f;
        Vector3 lookTarget = transform.position + transform.forward;

        switch (m_State)
        {
            case State.Wander:
                desiredSpeed = walkSpeed;
                lookTarget = m_Target;
                break;
            case State.Flee:
                desiredSpeed = fleeSpeed;
                lookTarget = m_Target;
                break;
            case State.Alert:
                if (m_Robot != null)
                    lookTarget = m_Robot.position;
                break;
        }

        Vector3 direction = lookTarget - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            float turn = turnSpeed * (m_State == State.Flee ? 2.5f : 1f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turn * Time.deltaTime);
            // Slow down while still turning sharply, like a real quadruped.
            float facing = Mathf.Clamp01(Vector3.Dot(transform.forward, direction.normalized));
            desiredSpeed *= facing * facing;
        }

        m_Speed = Mathf.MoveTowards(m_Speed, desiredSpeed, (m_State == State.Flee ? 8f : 2f) * Time.deltaTime);
        transform.position += transform.forward * (m_Speed * Time.deltaTime);
    }

    void SnapToGround()
    {
        Vector3 position = transform.position;
        Vector3 normal = Vector3.up;
        var terrain = TerrainAt(position);
        if (terrain != null)
        {
            Vector3 local = position - terrain.transform.position;
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y;
            Vector3 size = terrain.terrainData.size;
            normal = terrain.terrainData.GetInterpolatedNormal(local.x / size.x, local.z / size.z);
        }
        else if (Physics.Raycast(position + Vector3.up * 5f, Vector3.down, out var hit, 50f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position.y = hit.point.y;
            normal = hit.normal;
        }
        transform.position = position;
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, transform.InverseTransformDirection(normal));
        m_Tilt = Quaternion.Slerp(m_Tilt, tilt, 4f * Time.deltaTime);
    }

    void AnimateBody()
    {
        if (body == null)
            return;

        float t = Time.time + m_Seed;
        float stride = m_State == State.Flee ? 1.6f : 0.9f; // metres per gait cycle
        m_GaitPhase += m_Speed / stride * Mathf.PI * 2f * Time.deltaTime;
        float moving = Mathf.Clamp01(m_Speed / walkSpeed);
        float running = Mathf.Clamp01((m_Speed - walkSpeed) / (fleeSpeed - walkSpeed));

        // Gait: vertical bob, side sway and pitch rocking scaled by speed.
        float bob = Mathf.Abs(Mathf.Sin(m_GaitPhase)) * Mathf.Lerp(0.03f, 0.09f, running) * moving;
        float sway = Mathf.Sin(m_GaitPhase * 0.5f) * 3f * moving * (1f - running);
        float pitch = Mathf.Sin(m_GaitPhase) * Mathf.Lerp(1.5f, 5f, running) * moving;

        // Idle: slow breathing and a little weight shift; alert: head up (pitch back) and stiller.
        float idle = 1f - moving;
        float breathing = Mathf.Sin(t * (m_State == State.Alert ? 3.2f : 1.6f)) * 0.012f * idle;
        float shift = Mathf.Sin(t * 0.35f) * 1.5f * idle * (m_State == State.Alert ? 0.2f : 1f);
        float alertLift = m_State == State.Alert ? -3f : 0f;

        body.localPosition = m_BodyBasePosition + new Vector3(0f, bob, 0f);
        body.localRotation = m_Tilt * Quaternion.Euler(pitch + alertLift, shift, sway) * m_BodyBaseRotation;
        body.localScale = new Vector3(
            m_BodyBaseScale.x * (1f + breathing),
            m_BodyBaseScale.y * (1f + breathing * 0.5f),
            m_BodyBaseScale.z);
    }

    static Terrain TerrainAt(Vector3 position)
    {
        foreach (var terrain in Terrain.activeTerrains)
        {
            Vector3 min = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (position.x >= min.x && position.x <= min.x + size.x &&
                position.z >= min.z && position.z <= min.z + size.z)
                return terrain;
        }
        return null;
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.4f);
        Gizmos.DrawWireSphere(Application.isPlaying ? m_Home : transform.position, wanderRadius);
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, alertDistance);
    }
}
