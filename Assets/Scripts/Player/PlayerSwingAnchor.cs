using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>Marca um ponto fixo do mapa onde o jogador pode iniciar um balanco.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerSwingAnchor : MonoBehaviour
{
    public enum SwingMode { Pendulum, PullTo }

    private static readonly HashSet<PlayerSwingAnchor> activeAnchors = new();
    private static PlayerMovement cachedPlayerMovement;
    private static PlayerCharacterController cachedPlayerController;
    private static PlayerSwingController cachedPlayerSwingController;

    [Tooltip("Permite que o jogador se prenda a este ponto ao apertar a tecla de balanco.")]
    [SerializeField] private bool canAttach = true;
    [Tooltip("Pendulum faz o jogador balanÃ§ar em arco; Pull To puxa o jogador atÃ© o ponto e o mantÃ©m agarrado atÃ© soltar o swing.")]
    [SerializeField] private SwingMode swingMode = SwingMode.Pendulum;
    [Header("Origem e direÃ§Ã£o do swing")]
    [Tooltip("Origem do arco e ponto onde a corda fica presa. Se vazio, usa a posiÃ§Ã£o deste objeto.")]
    [SerializeField] private Transform anchorPoint;
    [Tooltip("ReferÃªncia antiga para a direÃ§Ã£o do swing. O vetor configurÃ¡vel abaixo tem prioridade quando nÃ£o Ã© zero.")]
    [SerializeField] private Transform swingPlaneReference;
    [Tooltip("DireÃ§Ã£o horizontal do swing em coordenadas globais. Pode ser alterada sem rotacionar este ponto. Se for zero, usa a referÃªncia antiga ou a direÃ§Ã£o deste objeto.")]
    [SerializeField] private Vector3 swingDirection;
    [Tooltip("Alcance proprio desta ancora, em metros. 0 usa o alcance global do gancho de movimento (GrappleSettings.Movement). Ancoras antigas mantem o valor salvo.")]
    [Min(0f)] [SerializeField] private float interactionRange;
    [Tooltip("Comprimento fixo da corda invisivel desta ancora durante todo o Swing.")]
    [Min(.1f)] [SerializeField] private float ropeLength = 7f;
    [Tooltip("Amplitude mÃ¡xima do arco para cada lado, em graus.")]
    [Range(0f, 85f)] [SerializeField] private float swingAngleAmplitude = 55.6f;
    public static HashSet<PlayerSwingAnchor> ActiveAnchors => activeAnchors;
    public bool CanAttach => canAttach && isActiveAndEnabled;
    public SwingMode Mode => swingMode;
    public float SwingAngleAmplitude => Mathf.Clamp(swingAngleAmplitude, 0f, 85f);
    public Vector3 Position => (anchorPoint != null ? anchorPoint : transform).position;
    public float InteractionRange => interactionRange > .01f
        ? interactionRange : GrappleSettings.Movement.range;
    public float RopeLength => Mathf.Max(.1f, ropeLength);

    public Vector3 SwingForward
    {
        get
        {
            Vector3 direction = swingDirection.sqrMagnitude > .0001f
                ? swingDirection
                : swingPlaneReference != null
                    ? swingPlaneReference.forward
                    : transform.forward;
            Vector3 forward = Vector3.ProjectOnPlane(direction, Vector3.up);
            return forward.sqrMagnitude > .0001f
                ? forward.normalized
                : Vector3.forward;
        }
    }

    private void OnEnable() => activeAnchors.Add(this);
    private void OnDisable() => activeAnchors.Remove(this);

    private void OnValidate()
    {
        interactionRange = Mathf.Max(0f, interactionRange);
        ropeLength = Mathf.Max(.1f, ropeLength);
        swingAngleAmplitude = Mathf.Clamp(swingAngleAmplitude, 0f, 85f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        activeAnchors.Clear();
        cachedPlayerMovement = null;
        cachedPlayerController = null;
        cachedPlayerSwingController = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RebuildRegistry()
    {
        foreach (PlayerSwingAnchor anchor in Object.FindObjectsByType<
            PlayerSwingAnchor>(FindObjectsInactive.Exclude))
            activeAnchors.Add(anchor);
    }

    private void OnDrawGizmos()
    {
        if (!DebugGizmoSettings.Enabled(DebugGizmoGroup.SwingAnchors)) return;
        Vector3 position = (anchorPoint != null ? anchorPoint : transform).position;
        DrawInteractionRangeGizmo(position);
        Color anchorColor = !canAttach
            ? Color.gray
            : IsPlayerWithinInteractionRange(position)
                ? new Color(.1f, 1f, .15f, 1f)
                : new Color(.15f, 1f, .9f, 1f);
        float visibleRadius = GetVisibleGizmoRadius(position);

        Gizmos.color = new Color(anchorColor.r, anchorColor.g,
            anchorColor.b, .78f);
        Gizmos.DrawSphere(position, visibleRadius);
        Gizmos.color = anchorColor;
        Gizmos.DrawWireSphere(position, visibleRadius);
        Gizmos.DrawLine(position, position + SwingForward *
            Mathf.Max(.8f, visibleRadius * 2.5f));

        if (swingMode == SwingMode.Pendulum)
        {
            DrawSwingPath();
        }
        DrawRopeGizmo(position);
    }

    private void DrawInteractionRangeGizmo(Vector3 center)
    {
        float range = InteractionRange;
        InteractionGizmos.DrawSphere(center, range,
            InteractionGizmos.ZoneFill, InteractionGizmos.ZoneLine);
#if UNITY_EDITOR
        VolumeGizmoText.DrawSphere(center, range, "SWING", ZoneTextColor);
#endif
    }

    private static readonly Color ZoneTextColor = new(.1f, .75f, 1f, .9f);

    private void DrawSwingPath()
    {
        const int segments = 64;
        const float wallWidth = .55f;
        const float wallThickness = .2f;
        float opening = cachedPlayerSwingController != null
            ? cachedPlayerSwingController.SwingFigureEightOpening
            : .25f;
#if UNITY_EDITOR
        if (cachedPlayerSwingController == null)
        {
            PlayerSwingControllerSettings settings =
                PlayerSwingControllerSettings.EditorDefaultSettings;
            if (settings != null)
            {
                opening = settings.swingFigureEightOpening;
            }
        }
#endif
        Vector3 previous = GetSwingPathPosition(0f, opening);
        Gizmos.color = new Color(.48f, .015f, .025f, .95f);
        for (int i = 1; i <= segments; i++)
        {
            float progress = i / (float)segments;
            Vector3 next = GetSwingPathPosition(progress, opening);
            Vector3 segment = next - previous;
            float segmentLength = segment.magnitude;
            if (segmentLength > .001f)
            {
                Vector3 tangent = segment / segmentLength;
                Vector3 side = Vector3.Cross(Vector3.up, SwingForward).normalized;
                Vector3 localUp = Vector3.Cross(tangent, side).normalized;
                Matrix4x4 previousMatrix = Gizmos.matrix;
                Gizmos.matrix = Matrix4x4.TRS(
                    (previous + next) * .5f,
                    Quaternion.LookRotation(tangent, localUp), Vector3.one);
                Gizmos.DrawCube(Vector3.zero, new Vector3(
                    wallWidth, wallThickness, segmentLength * 1.08f));
                Gizmos.matrix = previousMatrix;
            }
            previous = next;
        }
    }

    internal Vector3 GetSwingPathPosition(float progress,
        float figureEightOpening)
    {
        float curveValue = Mathf.Sin(progress * Mathf.PI * 2f);
        float angle = curveValue * SwingAngleAmplitude * Mathf.Deg2Rad;
        float forwardOffset = Mathf.Sin(angle) * RopeLength;
        float maxSideOffset = Mathf.Sqrt(Mathf.Max(0f,
            RopeLength * RopeLength - forwardOffset * forwardOffset));
        float sideOffset = Mathf.Sin(progress * Mathf.PI * 4f) *
            Mathf.Clamp01(figureEightOpening) * RopeLength;
        sideOffset = Mathf.Clamp(sideOffset, -maxSideOffset, maxSideOffset);
        float downOffset = Mathf.Sqrt(Mathf.Max(0f,
            RopeLength * RopeLength - forwardOffset * forwardOffset -
            sideOffset * sideOffset));
        Vector3 forward = SwingForward;
        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
        return Position + forward * forwardOffset + side * sideOffset -
            Vector3.up * downOffset;
    }

    private void DrawRopeGizmo(Vector3 anchorPosition)
    {
        if (!canAttach || !DebugGizmoSettings.Enabled(
                DebugGizmoGroup.SwingRope)) return;

        if (cachedPlayerMovement == null)
            cachedPlayerMovement = FindAnyObjectByType<PlayerMovement>();
        if (cachedPlayerMovement == null ||
            !cachedPlayerMovement.gameObject.activeInHierarchy)
            return;

        if (cachedPlayerController == null)
            cachedPlayerController = cachedPlayerMovement
                .GetComponent<PlayerCharacterController>();

        Vector3 centerOffset = cachedPlayerController != null
            ? cachedPlayerController.center
            : Vector3.zero;
        Vector3 playerPosition = cachedPlayerMovement.transform.position +
            cachedPlayerMovement.transform.rotation * centerOffset;
        Vector3 rope = playerPosition - anchorPosition;
        float length = rope.magnitude;
        if (length < .001f || length > InteractionRange) return;

        Matrix4x4 previousMatrix = Gizmos.matrix;
        Gizmos.color = new Color(.48f, .015f, .025f, 1f);
        Gizmos.matrix = Matrix4x4.TRS(
            anchorPosition, Quaternion.LookRotation(rope / length), Vector3.one);
        Gizmos.DrawCube(new Vector3(0f, 0f, length * .5f),
            new Vector3(.18f, .18f, length));
        Gizmos.matrix = previousMatrix;
    }

    private bool IsPlayerWithinInteractionRange(Vector3 anchorPosition)
    {
        if (cachedPlayerMovement == null)
        {
            cachedPlayerMovement = FindAnyObjectByType<PlayerMovement>();
        }

        if (cachedPlayerMovement == null ||
            !cachedPlayerMovement.gameObject.activeInHierarchy)
        {
            return false;
        }

        if (cachedPlayerController == null)
        {
            cachedPlayerController = cachedPlayerMovement
                .GetComponent<PlayerCharacterController>();
        }

        Vector3 centerOffset = cachedPlayerController != null
            ? cachedPlayerController.center
            : Vector3.zero;
        Vector3 playerCenter = cachedPlayerMovement.transform.position +
            cachedPlayerMovement.transform.rotation * centerOffset;
        return Vector3.Distance(playerCenter, anchorPosition) <=
            InteractionRange;
    }

    private float GetVisibleGizmoRadius(Vector3 position)
    {
        if (cachedPlayerMovement == null)
            cachedPlayerMovement = FindAnyObjectByType<PlayerMovement>();
        if (cachedPlayerSwingController == null &&
            cachedPlayerMovement != null)
            cachedPlayerSwingController = cachedPlayerMovement
                .GetComponent<PlayerSwingController>();

        float radius = cachedPlayerSwingController != null
            ? cachedPlayerSwingController.SwingDebugGizmoRadius
            : .18f;
#if UNITY_EDITOR
        SceneView sceneView = SceneView.currentDrawingSceneView;
        if (sceneView != null)
        {
            // Mantem o marcador legivel em qualquer zoom da Scene View.
            radius = Mathf.Max(radius,
                HandleUtility.GetHandleSize(position) * .14f);
            return radius;
        }
#endif

        // Em Game View, Gizmos.DrawSphere usa tamanho do mundo. Compensa a
        // distancia da camera para manter o marcador visivel durante o jogo.
        Camera viewCamera = Camera.main;
        if (viewCamera == null || viewCamera.pixelHeight <= 0)
            return radius;

        const float screenRadius = 16f;
        float cameraDistance = Vector3.Distance(
            viewCamera.transform.position, position);
        float worldRadius;
        if (viewCamera.orthographic)
        {
            worldRadius = 2f * viewCamera.orthographicSize *
                screenRadius / viewCamera.pixelHeight;
        }
        else
        {
            worldRadius = 2f * cameraDistance *
                Mathf.Tan(viewCamera.fieldOfView * .5f * Mathf.Deg2Rad) *
                screenRadius / viewCamera.pixelHeight;
        }

        radius = Mathf.Max(radius, worldRadius);
        return radius;
    }
}

