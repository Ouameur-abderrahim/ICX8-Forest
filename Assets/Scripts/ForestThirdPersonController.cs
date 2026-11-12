using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class ForestThirdPersonController : MonoBehaviour
{
    internal const float PlayerHeight = 1.4f;
    internal const float PlayerRadius = 0.48f;
    const float Gravity = -20f;

    CharacterController m_CharacterController;
    Transform m_CameraTransform;
    float m_MoveSpeed = 4f;
    float m_RunSpeed = 7f;
    float m_MouseSensitivity = 0.12f;
    float m_CameraDistance = 4.5f;
    float m_CameraHeight = 1.5f;
    float m_CameraPitch = 15f;
    float m_CameraYaw;
    float m_VerticalVelocity;
    Vector3 m_Velocity;
    Vector3 m_StartPosition;
    Transform[] m_Wheels;
    Camera m_SourceCamera;
    string m_SourceTag;
    bool m_SourceListenerEnabled;
    readonly System.Collections.Generic.List<Behaviour> m_DisabledSceneViews = new System.Collections.Generic.List<Behaviour>();

    public float GroundSpeed { get; private set; }
    /// <summary>When true, the robot drives itself along <see cref="AutopilotDirection"/> (set by ForestPathNetwork).</summary>
    public bool AutopilotActive { get; set; }
    public Vector3 AutopilotDirection { get; set; }
    public Vector3 StartPosition => m_StartPosition;
    public bool IsGrounded => m_CharacterController != null && m_CharacterController.isGrounded;

    internal void Initialize(Camera sourceCamera, float? startYaw = null)
    {
        m_StartPosition = transform.position;
        m_SourceCamera = sourceCamera;
        m_SourceTag = sourceCamera.tag;
        var wheels = new System.Collections.Generic.List<Transform>();
        foreach (var child in GetComponentsInChildren<Transform>())
            if (child.name == "All-terrain wheel" || child.name == "Wheel hub")
                wheels.Add(child);
        m_Wheels = wheels.ToArray();
        m_CharacterController = gameObject.AddComponent<CharacterController>();
        m_CharacterController.height = PlayerHeight;
        m_CharacterController.radius = PlayerRadius;
        m_CharacterController.center = Vector3.up * (PlayerHeight * 0.5f);
        m_CharacterController.skinWidth = 0.08f;
        m_CharacterController.stepOffset = 0.3f;
        m_CharacterController.slopeLimit = 45f;

        m_CameraYaw = startYaw ?? sourceCamera.transform.eulerAngles.y;
        transform.rotation = Quaternion.Euler(0f, m_CameraYaw, 0f);
        var cameraObject = new GameObject("Forest Explorer Camera");
        SceneManager.MoveGameObjectToScene(cameraObject, gameObject.scene);
        var camera = cameraObject.AddComponent<Camera>();
        camera.CopyFrom(sourceCamera);
        camera.fieldOfView = 65f;
        camera.nearClipPlane = 0.08f;
        camera.enabled = true;
        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<AudioListener>();
        m_CameraTransform = cameraObject.transform;

        sourceCamera.enabled = false;
        sourceCamera.gameObject.tag = "Untagged";
        var sourceListener = sourceCamera.GetComponent<AudioListener>();
        if (sourceListener != null)
        {
            m_SourceListenerEnabled = sourceListener.enabled;
            sourceListener.enabled = false;
        }
        // The scene can contain screenshot cameras as well as the player's source camera.
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var otherCamera in root.GetComponentsInChildren<Camera>())
                if (otherCamera != camera && otherCamera.enabled)
                {
                    m_DisabledSceneViews.Add(otherCamera);
                    otherCamera.enabled = false;
                }
            foreach (var listener in root.GetComponentsInChildren<AudioListener>())
                if (listener.gameObject != cameraObject && listener.enabled)
                {
                    m_DisabledSceneViews.Add(listener);
                    listener.enabled = false;
                }
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        if (m_CharacterController == null || m_CameraTransform == null)
            return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null &&
                 Mouse.current.leftButton.wasPressedThisFrame &&
                 Cursor.lockState != CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
        {
            var look = Mouse.current.delta.ReadValue();
            m_CameraYaw += look.x * m_MouseSensitivity;
            m_CameraPitch = Mathf.Clamp(m_CameraPitch - look.y * m_MouseSensitivity, -10f, 65f);
        }

        bool canDrive = keyboard != null && Cursor.lockState == CursorLockMode.Locked && Application.isFocused;
        var input = canDrive ? new Vector2(
            (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f) -
            (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f),
            (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f) -
            (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f)) : Vector2.zero;
        input = Vector2.ClampMagnitude(input, 1f);

        var yawRotation = Quaternion.Euler(0f, m_CameraYaw, 0f);
        var moveDirection = yawRotation * new Vector3(input.x, 0f, input.y);
        var speed = canDrive && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
            ? m_RunSpeed : m_MoveSpeed;
        bool autopilot = AutopilotActive && AutopilotDirection.sqrMagnitude > 0.0001f;
        if (autopilot)
        {
            moveDirection = new Vector3(AutopilotDirection.x, 0f, AutopilotDirection.z).normalized;
            speed = m_MoveSpeed;
            // Camera follows the heading so observers see where the robot is going.
            float heading = Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg;
            m_CameraYaw = Mathf.MoveTowardsAngle(m_CameraYaw, heading, 90f * Time.deltaTime);
        }
        m_Velocity = Vector3.MoveTowards(m_Velocity, moveDirection * speed, 14f * Time.deltaTime);
        if (!canDrive && !autopilot)
            m_Velocity = Vector3.zero;

        if (m_CharacterController.isGrounded)
        {
            if (m_VerticalVelocity < 0f)
                m_VerticalVelocity = -2f;

        }

        if ((canDrive && keyboard.rKey.wasPressedThisFrame) || transform.position.y < m_StartPosition.y - 50f)
            ReturnToStart();

        m_VerticalVelocity += Gravity * Time.deltaTime;
        var previousPosition = transform.position;
        m_CharacterController.Move(
            (m_Velocity + Vector3.up * m_VerticalVelocity) * Time.deltaTime);
        var displacement = transform.position - previousPosition;
        displacement.y = 0f;
        GroundSpeed = displacement.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        if (IsGrounded)
            foreach (var wheel in m_Wheels)
                wheel.Rotate(Vector3.up, -displacement.magnitude / 0.19f * Mathf.Rad2Deg, Space.Self);

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            var targetRotation = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, targetRotation, 12f * Time.deltaTime);
        }
    }

    public void ReturnToStart()
    {
        m_CharacterController.enabled = false;
        transform.position = m_StartPosition;
        m_CharacterController.enabled = true;
        m_Velocity = Vector3.zero;
        m_VerticalVelocity = 0f;
        GroundSpeed = 0f;
    }

    void LateUpdate()
    {
        if (m_CameraTransform == null)
            return;

        var pivot = transform.position + Vector3.up * m_CameraHeight;
        var rotation = Quaternion.Euler(m_CameraPitch, m_CameraYaw, 0f);
        var desiredOffset = rotation * (Vector3.back * m_CameraDistance);
        var cameraDistance = m_CameraDistance;

        if (Physics.SphereCast(
                pivot,
                0.2f,
                desiredOffset.normalized,
                out var hit,
                m_CameraDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
        {
            cameraDistance = Mathf.Max(0.2f, hit.distance - 0.15f);
        }

        m_CameraTransform.SetPositionAndRotation(
            pivot + rotation * (Vector3.back * cameraDistance),
            rotation);
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void OnDestroy()
    {
        if (m_CameraTransform != null)
            Destroy(m_CameraTransform.gameObject);
        if (m_SourceCamera != null)
        {
            m_SourceCamera.enabled = true;
            m_SourceCamera.tag = m_SourceTag;
            var listener = m_SourceCamera.GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = m_SourceListenerEnabled;
        }
        foreach (var view in m_DisabledSceneViews)
            if (view != null)
                view.enabled = true;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    void OnGUI()
    {
        GUI.Box(new Rect(12f, 12f, 360f, 108f),
            "ROBOT EXPLORATEUR — FORÊT\n" +
            "ZQSD / WASD / Flèches : conduire\n" +
            "Souris : caméra  |  Maj : accélérer\n" +
            "R : retour au départ  |  M : son  |  P : pilote auto\n" +
            (Cursor.lockState == CursorLockMode.Locked
                ? "Échap : libérer la souris" : "Cliquez dans la vue pour reprendre"));
    }
}

static class ForestExplorerBootstrap
{
    internal const string PlayerStartName = "Player Start";

    // Keep the pre-existing automatic explorer in the other forest demo scenes.
    // Main owns its setup explicitly, including the serialized audio references.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene != SceneManager.GetActiveScene() || string.IsNullOrEmpty(scene.path) ||
            scene.path.IndexOf("Forest", System.StringComparison.OrdinalIgnoreCase) < 0)
            return;
        foreach (var root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<ForestGameSetup>(true) != null)
                return;
        CreateExplorer(scene);
    }

    internal static ForestThirdPersonController CreateExplorer(Scene scene)
    {
        if (!scene.IsValid())
            return null;

        Camera sourceCamera = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            var existingController = root.GetComponentInChildren<ForestThirdPersonController>(true);
            if (existingController != null)
                return existingController;

            var cameras = root.GetComponentsInChildren<Camera>(true);
            foreach (var candidate in cameras)
            {
                if (!candidate.isActiveAndEnabled)
                    continue;

                if (sourceCamera == null || candidate.CompareTag("MainCamera"))
                    sourceCamera = candidate;

                if (candidate.CompareTag("MainCamera"))
                    break;
            }
        }

        if (sourceCamera == null)
        {
            Debug.LogError("Forest navigation requires an enabled camera in the scene.");
            return null;
        }

        // An optional "Player Start" object overrides the camera as spawn point and facing.
        Transform playerStart = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == PlayerStartName)
                playerStart = root.transform;
        var startPosition = FindStartPosition(scene,
            playerStart != null ? playerStart.position : sourceCamera.transform.position);
        var player = new GameObject("Robot terrestre — Forest Explorer");
        SceneManager.MoveGameObjectToScene(player, scene);
        player.layer = 2;
        player.transform.position = startPosition;

        CreateRobotVisual(player.transform);

        var controller = player.AddComponent<ForestThirdPersonController>();
        controller.Initialize(sourceCamera, playerStart != null ? playerStart.eulerAngles.y : (float?)null);
        return controller;
    }

    static void CreateRobotVisual(Transform parent)
    {
        var bodyColor = new Color(0.16f, 0.32f, 0.36f);
        var panelColor = new Color(0.25f, 0.58f, 0.54f);
        var darkColor = new Color(0.09f, 0.12f, 0.14f);
        var accentColor = new Color(0.95f, 0.56f, 0.18f);
        var lightColor = new Color(0.75f, 0.95f, 0.85f);

        CreateRobotPart(parent, "Chassis", PrimitiveType.Cube,
            new Vector3(0f, 0.48f, 0f), new Vector3(0.62f, 0.28f, 0.82f), bodyColor);
        CreateRobotPart(parent, "Top housing", PrimitiveType.Cube,
            new Vector3(0f, 0.72f, -0.02f), new Vector3(0.46f, 0.24f, 0.48f), panelColor);
        CreateRobotPart(parent, "Front bumper", PrimitiveType.Cube,
            new Vector3(0f, 0.34f, 0.46f), new Vector3(0.7f, 0.12f, 0.12f), accentColor);

        foreach (var side in new[] { -1f, 1f })
        {
            foreach (var axle in new[] { -1f, 1f })
            {
                var wheel = CreateRobotPart(parent, "All-terrain wheel", PrimitiveType.Cylinder,
                    new Vector3(side * 0.34f, 0.23f, axle * 0.27f),
                    new Vector3(0.38f, 0.14f, 0.38f), darkColor);
                wheel.localRotation = Quaternion.Euler(0f, 0f, 90f);

                var hub = CreateRobotPart(parent, "Wheel hub", PrimitiveType.Cylinder,
                    new Vector3(side * 0.415f, 0.23f, axle * 0.27f),
                    new Vector3(0.19f, 0.035f, 0.19f), accentColor);
                hub.localRotation = Quaternion.Euler(0f, 0f, 90f);
                CreateRobotPart(hub, "Hub spoke", PrimitiveType.Cube,
                    new Vector3(0f, -side * 0.55f, 0f), new Vector3(0.2f, 0.12f, 0.9f), darkColor);
            }
        }

        foreach (var side in new[] { -1f, 1f })
        {
            CreateRobotPart(parent, "Headlight", PrimitiveType.Sphere,
                new Vector3(side * 0.2f, 0.48f, 0.48f), new Vector3(0.1f, 0.08f, 0.06f), lightColor);
        }

        CreateRobotPart(parent, "Sensor mast", PrimitiveType.Cylinder,
            new Vector3(0f, 1.02f, -0.08f), new Vector3(0.055f, 0.14f, 0.055f), darkColor);
        CreateRobotPart(parent, "Sensor head", PrimitiveType.Cube,
            new Vector3(0f, 1.25f, -0.08f), new Vector3(0.3f, 0.16f, 0.25f), bodyColor);
        CreateRobotPart(parent, "Sensor lens", PrimitiveType.Sphere,
            new Vector3(0f, 1.25f, 0.06f), new Vector3(0.1f, 0.1f, 0.06f), lightColor);
    }

    static Transform CreateRobotPart(
        Transform parent,
        string partName,
        PrimitiveType shape,
        Vector3 localPosition,
        Vector3 localScale,
        Color color)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = partName;
        part.layer = 2;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        UnityEngine.Object.Destroy(part.GetComponent<Collider>());

        var renderer = part.GetComponent<Renderer>();
        renderer.material.color = color;
        return part.transform;
    }

    static Vector3 FindStartPosition(Scene scene, Vector3 cameraPosition)
    {
        var terrain = FindTerrain(scene, cameraPosition);
        var origin = cameraPosition;
        if (terrain != null)
        {
            origin.y = terrain.SampleHeight(cameraPosition) + terrain.transform.position.y;
        }
        else if (Physics.Raycast(
                     cameraPosition + Vector3.up * 100f,
                     Vector3.down,
                     out var groundHit,
                     300f,
                     Physics.DefaultRaycastLayers,
                     QueryTriggerInteraction.Ignore))
        {
            origin.y = groundHit.point.y;
        }
        else
        {
            origin.y = 0f;
        }

        var offsets = new[]
        {
            Vector3.zero,
            Vector3.forward * 2f,
            Vector3.right * 2f,
            Vector3.back * 2f,
            Vector3.left * 2f,
            Vector3.forward * 4f,
            Vector3.right * 4f,
            Vector3.back * 4f,
            Vector3.left * 4f
        };

        foreach (var offset in offsets)
        {
            var candidate = origin + offset;
            var candidateTerrain = FindTerrain(scene, candidate);
            if (candidateTerrain != null)
                candidate.y = candidateTerrain.SampleHeight(candidate) + candidateTerrain.transform.position.y;

            candidate.y += 0.1f;
            var bottom = candidate + Vector3.up * ForestThirdPersonController.PlayerRadius;
            var top = candidate + Vector3.up *
                (ForestThirdPersonController.PlayerHeight - ForestThirdPersonController.PlayerRadius);
            if (!Physics.CheckCapsule(
                    bottom,
                    top,
                    ForestThirdPersonController.PlayerRadius,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
                return candidate;
        }

        return origin;
    }

    static Terrain FindTerrain(Scene scene, Vector3 position)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var terrains = root.GetComponentsInChildren<Terrain>(true);
            foreach (var terrain in terrains)
            {
                if (terrain.terrainData == null)
                    continue;

                var terrainPosition = terrain.transform.position;
                var terrainSize = terrain.terrainData.size;
                if (position.x >= terrainPosition.x &&
                    position.x <= terrainPosition.x + terrainSize.x &&
                    position.z >= terrainPosition.z &&
                    position.z <= terrainPosition.z + terrainSize.z)
                    return terrain;
            }
        }

        return null;
    }
}
