using System.Collections.Generic;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

/// <summary>
/// Ponte entre o gameplay e o rig Cinemachine. O Cinemachine resolve a camera
/// final; este componente fornece o centro correto do player, a orientacao
/// da camera e os modificadores produzidos pelas mecanicas do jogo.
/// </summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance { get; private set; }
    public bool LocksCursorOnStart => lockCursorOnStart;

    // Domain Reload desligado: sem este reset a instancia de uma sessao de
    // Play anterior sobreviveria (destruida) na proxima.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    [Header("Target")]
    [Tooltip("Transform raiz do player acompanhado pela camera.")]
    [SerializeField] private Transform target;
    private float targetHeightOffsetPercent => settings.targetHeightOffsetPercent;

    [Header("Cinemachine")]
    [Tooltip("Camera Cinemachine usada pelo gameplay. Se estiver vazia, uma camera configurada por este componente sera criada ao iniciar o jogo.")]
    [SerializeField] private CinemachineCamera gameplayCamera;
    private int gameplayCameraPriority => settings.gameplayCameraPriority;

    private CameraFollowProfile debugProfile;
    private bool debugProfileOverride;
    private PlayerMovesetController targetMoveset;
    private CameraFollowProfile previousActiveProfile;
    private CameraFollowProfile deferredMovesetProfile;
    private bool hasDeferredMovesetProfile;

    public CameraFollowProfile ActiveProfile => debugProfileOverride ? debugProfile :
        hasDeferredMovesetProfile ? deferredMovesetProfile :
        targetMoveset != null && targetMoveset.Moveset != null
            ? targetMoveset.Moveset.CameraFollowProfile : null;
    public bool IsDebugProfileOverride => debugProfileOverride;
    public bool IsCameraZoneActive => activeFixedCameraZone != null;
    public float ExitPaddingDistance => settings != null
        ? settings.cameraTriggerExitPaddingDistance
        : 6f;

    /// <summary>Seleciona temporariamente um perfil ou restaura o do moveset.</summary>
    public void DebugSetProfile(CameraFollowProfile profile, bool useOverride)
    {
        if (!Debug.isDebugBuild) return;
        debugProfile = profile;
        debugProfileOverride = useOverride && profile != null;
        followTransitionActive = false;
    }

    public void NotifyMovesetChanged(PlayerMovesetDefinition nextMoveset)
    {
        CameraFollowProfile nextProfile = nextMoveset != null
            ? nextMoveset.CameraFollowProfile : null;
        hasDeferredMovesetProfile = false;
        deferredMovesetProfile = null;
        if (debugProfileOverride)
        {
            previousActiveProfile = debugProfile;
            return;
        }
        if (nextProfile == previousActiveProfile)
            return;

        if (previousActiveProfile != null && nextProfile != null &&
            activeFixedCameraZone == null && hasLastAppliedFollowSettings)
            BeginProfileTransition(lastAppliedFollowSettings, nextMoveset);
        else
            followTransitionActive = false;

        previousActiveProfile = nextProfile;
    }

    public void DeferMovesetChange()
    {
        if (debugProfileOverride || hasDeferredMovesetProfile)
            return;
        deferredMovesetProfile = ActiveProfile;
        hasDeferredMovesetProfile = true;
    }

    // Fallback para movesets sem perfil atribuido.
    [HideInInspector] [SerializeField] private float distance = 5.7f;
    [FormerlySerializedAs("initialYaw")]
    [HideInInspector] [SerializeField] private float yaw;
    [FormerlySerializedAs("initialPitch")]
    [HideInInspector] [SerializeField] private float pitch = 18f;

    private float horizontalMouseSensitivity => settings.horizontalMouseSensitivity;
    private float gamepadLookSpeed => settings.gamepadLookSpeed;

    // Valores antigos preservados para nao descartar configuracoes serializadas.
#pragma warning disable 0414
    [HideInInspector] [SerializeField] private float verticalMouseSensitivity = .04f;
    [HideInInspector] [SerializeField] private bool invertVerticalInput;
#pragma warning restore 0414

    private bool lockCursorOnStart => settings.lockCursorOnStart;

    private float followSmoothTime => settings.followSmoothTime;
    private float teleportSnapDistance => settings.teleportSnapDistance;

    private LayerMask cinemachineCollisionLayers => settings.cinemachineCollisionLayers;
    private float collisionRadius => settings.collisionRadius;
    private float collisionInSmoothTime => settings.collisionInSmoothTime;
    private float collisionOutSmoothTime => settings.collisionOutSmoothTime;

    [HideInInspector] [SerializeField] private float baseFieldOfView = 60f;

    private float ProfileDistance => ActiveProfile != null ? Mathf.Max(.1f, ActiveProfile.distance) : distance;
    private float ProfileYaw => ActiveProfile != null ? ActiveProfile.yaw : yaw;
    private float ProfilePitch => ActiveProfile != null ? ActiveProfile.pitch : pitch;
    private float ProfileFieldOfView => ActiveProfile != null ? Mathf.Clamp(ActiveProfile.fieldOfView, 1f, 179f) : baseFieldOfView;
    private float ProfileSmoothTime => ActiveProfile != null
        ? Mathf.Max(0f, ActiveProfile.followSmoothTime) : followSmoothTime;
    private Vector3 ProfilePositionOffset => ActiveProfile != null
        ? ActiveProfile.positionOffset : Vector3.zero;

    private PlayerCharacterController targetController;
    private CinemachineBrain brain;
    private CinemachineThirdPersonFollow thirdPersonFollow;
    private CinemachineCamera menuCamera;
    private bool ownsMenuCamera;
    private CinemachineBlendDefinition gameplayDefaultBlend;
    private bool hasSavedDefaultBlend;
    private CameraEffectStack effectStack;
    private CameraGameplayEffects gameplayEffects;
    private Transform trackingPivot;
    private bool ownsGameplayCamera;
    private bool ownsTrackingPivot;
    private bool initialized;
    private bool fixedCameraActive;
    private Coroutine fixedCameraBlendRestoreRoutine;
    private Vector3 previousTargetCenter;
    private PlayerMovement targetMovement;
    private PlayerLockOn targetLockOn;
    private FixedCameraZone activeFixedCameraZone;
    private int movementCameraVersion;
    private FollowCameraSettings followTransitionFrom;
    private FollowCameraSettings followTransitionTo;
    private AnimationCurve followTransitionCurve;
    private float followTransitionDuration;
    private float followTransitionElapsed;
    private bool followTransitionActive;
    private float freeCameraYawOffset;
    private float zoneFollowYaw;
    private FollowCameraSettings lastAppliedFollowSettings;
    private bool hasLastAppliedFollowSettings;

    private struct FollowCameraSettings
    {
        public float yaw;
        public float pitch;
        public float smoothTime;
        public Vector3 positionOffset;
        public float distance;
        public float fieldOfView;
    }

    public Transform Target => target;
    public Vector3 TargetCenter => GetTargetCenter();
    public CinemachineCamera GameplayCamera => gameplayCamera;
    /// <summary>
    /// Ponto que representa o centro do player para outras cameras (zonas de
    /// camera estatica/trilho). Acompanha o mesmo centro usado pela camera de
    /// gameplay, sem a rotacao da orbita.
    /// </summary>
    public Transform TrackingTarget => trackingPivot;
    /// <summary>Atraso de acompanhamento (em segundos) da camera de gameplay.</summary>
    public float FollowSmoothTime => followSmoothTime;
    internal int GameplayCameraPriority => gameplayCameraPriority;
    internal int MovementCameraVersion => movementCameraVersion;

    /// <summary>
    /// Reassocia a camera persistente ao Player depois de uma troca de cena e
    /// invalida o estado anterior do Cinemachine para nao interpolar da fase
    /// antiga ate a nova.
    /// </summary>
    public void RefreshAfterSceneLoad(Transform persistentPlayer = null)
    {
        if (persistentPlayer != null)
            target = persistentPlayer;
        if (target == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
                target = playerObject.transform;
        }

        // A Virtual Camera procedural e o pivot sao criados em runtime. Se a
        // camera principal sobreviveu a uma troca de fase, mas esses objetos
        // eram raiz da cena anterior, o Unity os destroi. Recrie-os antes de
        // reinicializar o follow.
        EnsureCinemachineRig();
        targetController = target != null
            ? target.GetComponent<PlayerCharacterController>() : null;
        targetMovement = null;
        targetLockOn = null;
        initialized = false;
        Initialize();
        if (gameplayCamera != null)
            gameplayCamera.PreviousStateIsValid = false;
    }

    [Tooltip("Arquivo com os ajustes de acompanhamento usados pela camera.")]
    [SerializeField] private CameraFollowSettings settings;

    private void Awake()
    {
        Instance = this;
        EnsureCinemachineRig();

        effectStack = GetComponent<CameraEffectStack>();
        if (effectStack == null)
            effectStack = gameObject.AddComponent<CameraEffectStack>();

        gameplayEffects = GetComponent<CameraGameplayEffects>();
        if (gameplayEffects == null)
            gameplayEffects = gameObject.AddComponent<CameraGameplayEffects>();

    }

    private void Start()
    {
        Initialize();
        if (lockCursorOnStart)
            LockCursor();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (ownsMenuCamera && menuCamera != null)
            Destroy(menuCamera.gameObject);
        if (ownsGameplayCamera && gameplayCamera != null)
            Destroy(gameplayCamera.gameObject);
        if (ownsTrackingPivot && trackingPivot != null)
            Destroy(trackingPivot.gameObject);
    }

    private void OnValidate()
    {
        // As configuracoes de colisao deixaram de ser reaplicadas a cada
        // frame; ajustes no Inspector durante o Play entram por aqui.
        if (Application.isPlaying && thirdPersonFollow != null &&
            gameplayCamera != null)
            ConfigureCinemachineComponents();
    }

    private void Update()
    {
        if (!initialized)
            Initialize();
        if (GamePauseController.IsPaused)
            return;
        if (fixedCameraActive)
        {
            if (lockCursorOnStart)
                HandleCursorLock();
            return;
        }
        if (lockCursorOnStart) HandleCursorLock();
    }

    private void LateUpdate()
    {
        if (!initialized || target == null || trackingPivot == null ||
            thirdPersonFollow == null || gameplayCamera == null)
            return;

        UpdateFreeCameraYaw();
        UpdateTrackingPivot();
        ApplyCameraState();
    }

    internal void RegisterFixedCameraZone(FixedCameraZone zone)
    {
        // Mantido para componentes ja habilitados; a selecao agora acontece
        // somente no evento de entrada do trigger.
    }

    internal void UnregisterFixedCameraZone(FixedCameraZone zone)
    {
        if (zone == null)
            return;

        if (activeFixedCameraZone == zone)
        {
            movementCameraVersion++;
            PrepareInstantCameraSwitch();
            activeFixedCameraZone.SetCameraSelected(false);
            activeFixedCameraZone = null;
            fixedCameraActive = false;
            ScheduleGameplayBlendRestore();
        }
    }

    internal void ActivateCameraTrigger(FixedCameraZone trigger)
    {
        if (trigger == null || !trigger.isActiveAndEnabled)
            return;
        FixedCameraZone nextCamera = trigger.ReturnsToFreeCamera ? null : trigger;
        if (nextCamera == activeFixedCameraZone)
            return;

        bool blendSameFollowCamera = trigger.UseCameraTransition &&
            trigger.CameraTransition.BlendTime > 0f &&
            (activeFixedCameraZone == null ||
             activeFixedCameraZone.CameraMode == CameraZoneMode.FollowWithOverrides) &&
            (nextCamera == null ||
             nextCamera.CameraMode == CameraZoneMode.FollowWithOverrides);
        if (blendSameFollowCamera)
            BeginFollowCameraTransition(nextCamera, trigger.CameraTransition);
        else
            followTransitionActive = false;
        if (nextCamera != null)
            zoneFollowYaw = nextCamera.FollowYaw;

        movementCameraVersion++;

        if (trigger.UseCameraTransition)
            PrepareCameraSwitch(trigger.CameraTransition);
        else
            PrepareInstantCameraSwitch();

        if (activeFixedCameraZone != null)
            activeFixedCameraZone.SetCameraSelected(false);

        activeFixedCameraZone = nextCamera;
        fixedCameraActive = activeFixedCameraZone != null;
        if (activeFixedCameraZone != null)
            activeFixedCameraZone.SetCameraSelected(true);
        else
            ScheduleGameplayBlendRestore();
    }

    internal void DeactivateCameraTrigger(FixedCameraZone trigger)
    {
        if (trigger == null || activeFixedCameraZone != trigger)
            return;

        if (trigger.UseCameraTransition &&
            trigger.CameraMode == CameraZoneMode.FollowWithOverrides &&
            trigger.CameraTransition.BlendTime > 0f)
            BeginFollowCameraTransition(null, trigger.CameraTransition);
        else
            followTransitionActive = false;

        movementCameraVersion++;
        if (trigger.UseCameraTransition)
            PrepareCameraSwitch(trigger.CameraTransition);
        else
            PrepareInstantCameraSwitch();

        trigger.SetCameraSelected(false);
        activeFixedCameraZone = null;
        fixedCameraActive = false;
        ScheduleGameplayBlendRestore();
    }

    private void EnsureCinemachineRig()
    {
        if (brain == null && !TryGetComponent(out brain))
            brain = gameObject.AddComponent<CinemachineBrain>();

        if (gameplayCamera == null)
        {
            GameObject cameraObject = new("Gameplay Cinemachine Camera (Runtime)");
            ParentRuntimeObjectToPersistentRoot(cameraObject);
            gameplayCamera = cameraObject.AddComponent<CinemachineCamera>();
            ownsGameplayCamera = true;
        }

        gameplayCamera.Priority = gameplayCameraPriority;
        thirdPersonFollow = gameplayCamera.GetComponent<CinemachineThirdPersonFollow>();
        if (thirdPersonFollow == null)
            thirdPersonFollow = gameplayCamera.gameObject.AddComponent<CinemachineThirdPersonFollow>();

        ConfigureCinemachineComponents();
    }

    /// <summary>Exibe a cena do menu por uma camera Cinemachine estatica.</summary>
    public void EnterStaticMenuCamera(Vector3 worldPosition,
        Vector3 worldEulerAngles)
    {
        EnsureCinemachineRig();
        PrepareInstantCameraSwitch();

        if (menuCamera != null && !ownsMenuCamera)
        {
            menuCamera.Priority = 0;
            menuCamera = null;
        }

        if (menuCamera == null)
        {
            GameObject cameraObject = new("Main Menu Camera (Runtime)");
            ParentRuntimeObjectToPersistentRoot(cameraObject);
            menuCamera = cameraObject.AddComponent<CinemachineCamera>();
            ownsMenuCamera = true;
        }

        menuCamera.Follow = null;
        menuCamera.LookAt = null;
        menuCamera.transform.SetPositionAndRotation(worldPosition,
            Quaternion.Euler(worldEulerAngles));
        menuCamera.Lens.FieldOfView = ProfileFieldOfView;
        menuCamera.PreviousStateIsValid = false;
        menuCamera.Priority = gameplayCameraPriority + 1;
    }

    /// <summary>Ativa uma CinemachineCamera da cena como camera estatica do menu.</summary>
    public void EnterMenuCamera(CinemachineCamera sceneCamera)
    {
        if (sceneCamera == null)
            return;

        EnsureCinemachineRig();
        PrepareInstantCameraSwitch();
        if (menuCamera != null && menuCamera != sceneCamera)
        {
            if (ownsMenuCamera)
                Destroy(menuCamera.gameObject);
            else
                menuCamera.Priority = 0;
        }

        menuCamera = sceneCamera;
        ownsMenuCamera = false;
        menuCamera.Follow = null;
        menuCamera.LookAt = null;
        menuCamera.PreviousStateIsValid = false;
        menuCamera.Priority = gameplayCameraPriority + 1;
    }

    private void PrepareInstantCameraSwitch()
    {
        PrepareCameraSwitch(new CinemachineBlendDefinition(
            CinemachineBlendDefinition.Styles.Cut, 0f));
    }

    private void PrepareCameraSwitch(CinemachineBlendDefinition blend)
    {
        if (fixedCameraBlendRestoreRoutine != null)
        {
            StopCoroutine(fixedCameraBlendRestoreRoutine);
            fixedCameraBlendRestoreRoutine = null;
        }

        if (brain == null)
            return;

        if (!hasSavedDefaultBlend)
        {
            gameplayDefaultBlend = brain.DefaultBlend;
            hasSavedDefaultBlend = true;
        }

        brain.DefaultBlend = blend;
    }

    private void ScheduleGameplayBlendRestore()
    {
        if (fixedCameraBlendRestoreRoutine != null)
            StopCoroutine(fixedCameraBlendRestoreRoutine);
        fixedCameraBlendRestoreRoutine =
            StartCoroutine(RestoreGameplayBlendAfterTransition());
    }

    private IEnumerator RestoreGameplayBlendAfterTransition()
    {
        // Aguarda o Brain confirmar que a camera de follow ja foi escolhida.
        // A coroutine retoma em Update, antes de o Brain avaliar LateUpdate;
        // restaurar imediatamente faria a saida ignorar o blend configurado.
        int waitedFrames = 0;
        while (!fixedCameraActive && brain != null && gameplayCamera != null &&
            !System.Object.ReferenceEquals(brain.ActiveVirtualCamera,
                gameplayCamera) && waitedFrames < 4)
        {
            waitedFrames++;
            yield return null;
        }

        // Garante que pelo menos um frame recebeu a configuracao deste trigger
        // antes de devolver ao gameplay o blend padrao.
        yield return new WaitForEndOfFrame();
        if (!fixedCameraActive && hasSavedDefaultBlend)
        {
            if (brain != null)
                brain.DefaultBlend = gameplayDefaultBlend;
            hasSavedDefaultBlend = false;
        }

        fixedCameraBlendRestoreRoutine = null;
    }

    /// <summary>Retoma o follow do jogador depois de sair do menu.</summary>
    public void ExitStaticMenuCamera(Transform persistentPlayer = null)
    {
        if (brain != null && hasSavedDefaultBlend)
        {
            brain.DefaultBlend = gameplayDefaultBlend;
            hasSavedDefaultBlend = false;
        }

        if (menuCamera != null)
        {
            if (ownsMenuCamera)
                Destroy(menuCamera.gameObject);
            else
                menuCamera.Priority = 0;
            menuCamera = null;
            ownsMenuCamera = false;
        }

        if (gameplayCamera != null)
            gameplayCamera.Priority = gameplayCameraPriority;
        RefreshAfterSceneLoad(persistentPlayer);
    }

    private void ConfigureCinemachineComponents()
    {
        thirdPersonFollow.Damping = Vector3.one * ProfileSmoothTime;
        thirdPersonFollow.ShoulderOffset = ProfilePositionOffset;
        thirdPersonFollow.VerticalArmLength = 0f;
        // CinemachineThirdPersonFollow interpola ShoulderOffset.x de -x a +x
        // usando CameraSide. Em .5, o resultado e sempre zero, anulando o eixo
        // X de Follow With Overrides (e qualquer offset lateral de camera).
        thirdPersonFollow.CameraSide = 1f;
        thirdPersonFollow.CameraDistance = ProfileDistance;
        thirdPersonFollow.AvoidObstacles.Enabled =
            cinemachineCollisionLayers.value != 0;
        thirdPersonFollow.AvoidObstacles.CollisionFilter =
            cinemachineCollisionLayers;
        thirdPersonFollow.AvoidObstacles.CameraRadius = collisionRadius;
        thirdPersonFollow.AvoidObstacles.DampingIntoCollision = collisionInSmoothTime;
        thirdPersonFollow.AvoidObstacles.DampingFromCollision = collisionOutSmoothTime;
        gameplayCamera.Lens.FieldOfView = ProfileFieldOfView;
    }

    private void Initialize()
    {
        if (target == null || gameplayCamera == null || thirdPersonFollow == null)
            return;

        targetController = target.GetComponent<PlayerCharacterController>();
        targetMoveset = target.GetComponent<PlayerMovesetController>();
        targetLockOn = target.GetComponent<PlayerLockOn>();
        previousActiveProfile = ActiveProfile;
        previousTargetCenter = GetTargetCenter();

        if (trackingPivot == null)
        {
            GameObject pivotObject = new("Camera Tracking Pivot (Runtime)");
            ParentRuntimeObjectToPersistentRoot(pivotObject);
            trackingPivot = pivotObject.transform;
            ownsTrackingPivot = true;
        }

        trackingPivot.SetPositionAndRotation(
            previousTargetCenter,
            Quaternion.Euler(ProfilePitch, ProfileYaw, 0f)
        );
        gameplayCamera.Follow = trackingPivot;
        gameplayCamera.LookAt = trackingPivot;
        gameplayCamera.PreviousStateIsValid = false;

        if (effectStack != null)
            effectStack.Initialize(gameplayCamera);
        if (gameplayEffects != null)
            gameplayEffects.Initialize(target, effectStack);
        initialized = true;
    }

    private void ParentRuntimeObjectToPersistentRoot(GameObject runtimeObject)
    {
        PersistentGameRoot gameRoot = GetComponentInParent<PersistentGameRoot>();
        if (gameRoot != null)
        {
            runtimeObject.transform.SetParent(gameRoot.transform, false);
            return;
        }

        // Mantem o comportamento seguro tambem para cenas antigas que ainda
        // usam CameraFollow sem um GameRoot.
        DontDestroyOnLoad(runtimeObject);
    }

    private void UpdateTrackingPivot()
    {
        Vector3 center = GetTargetCenter();
        Vector3 displacement = center - previousTargetCenter;
        if (targetLockOn == null && targetMovement != null)
            targetLockOn = targetMovement.GetComponent<PlayerLockOn>();
        previousTargetCenter = center;
        if (CanFrameLockTarget())
        {
            Vector3 targetPoint = targetLockOn.Target.LockOnAimPoint;
            targetPoint.y = center.y;
            center = Vector3.Lerp(center, targetPoint, targetLockOn.CameraTargetWeight);
        }
        trackingPivot.position = center;

        if (teleportSnapDistance > 0f &&
            displacement.sqrMagnitude >= teleportSnapDistance * teleportSnapDistance)
        {
            gameplayCamera.OnTargetObjectWarped(trackingPivot, displacement);
            gameplayCamera.PreviousStateIsValid = false;
        }

    }

    private bool CanFrameLockTarget() =>
        (activeFixedCameraZone == null ||
         activeFixedCameraZone.CameraMode == CameraZoneMode.FollowWithOverrides) &&
        targetLockOn != null && targetLockOn.Target != null;

    private void UpdateFreeCameraYaw()
    {
        if (GamePauseController.IsPaused ||
            (targetLockOn != null && targetLockOn.IsActive))
            return;

        Vector2 look = GameInput.Look;
        bool mouseInput = GameInput.LookIsMouseDelta;
        if (mouseInput && lockCursorOnStart && Cursor.lockState != CursorLockMode.Locked)
            return;

        float delta = mouseInput
            ? look.x * horizontalMouseSensitivity
            : look.x * gamepadLookSpeed * Time.deltaTime;

        if (activeFixedCameraZone != null)
        {
            if (!mouseInput || activeFixedCameraZone.CameraMode != CameraZoneMode.FollowWithOverrides ||
                !activeFixedCameraZone.AllowMouseControl)
                return;
            zoneFollowYaw = Mathf.Repeat(zoneFollowYaw + delta, 360f);
            if (followTransitionActive)
                followTransitionTo.yaw += delta;
            return;
        }

        freeCameraYawOffset = Mathf.Repeat(freeCameraYawOffset + delta, 360f);
        if (followTransitionActive)
            followTransitionTo.yaw += delta;
    }

    private void ApplyCameraState()
    {
        CameraEffectFrame effects = effectStack != null
            ? effectStack.Evaluate() : CameraEffectFrame.Identity;
        FollowCameraSettings settings = EvaluateFollowCameraSettings();
        lastAppliedFollowSettings = settings;
        hasLastAppliedFollowSettings = true;

        trackingPivot.rotation = Quaternion.Euler(
            settings.pitch + effects.pitchOffset,
            settings.yaw + effects.yawOffset,
            effects.rollOffset
        );
        thirdPersonFollow.Damping = Vector3.one * settings.smoothTime;
        thirdPersonFollow.ShoulderOffset = effects.cameraLocalOffset + settings.positionOffset;
        thirdPersonFollow.CameraDistance = Mathf.Max(
            .1f, settings.distance + effects.distanceOffset);
        gameplayCamera.Lens.FieldOfView = Mathf.Clamp(
            settings.fieldOfView + effects.fieldOfViewOffset,
            1f,
            179f
        );
        gameplayCamera.Priority = gameplayCameraPriority;
    }

    private FollowCameraSettings EvaluateFollowCameraSettings()
    {
        FollowCameraSettings settings = activeFixedCameraZone != null &&
            activeFixedCameraZone.CameraMode == CameraZoneMode.FollowWithOverrides
            ? new FollowCameraSettings
            {
                yaw = activeFixedCameraZone.AllowMouseControl
                    ? zoneFollowYaw
                    : activeFixedCameraZone.FollowYaw,
                pitch = activeFixedCameraZone.FollowPitch,
                smoothTime = ProfileSmoothTime,
                positionOffset = activeFixedCameraZone.FollowPositionOffset,
                distance = activeFixedCameraZone.FollowDistance,
                fieldOfView = ProfileFieldOfView
            }
            : new FollowCameraSettings
            {
                yaw = ProfileYaw + freeCameraYawOffset,
                pitch = ProfilePitch,
                smoothTime = ProfileSmoothTime,
                positionOffset = ProfilePositionOffset,
                distance = ProfileDistance,
                fieldOfView = ProfileFieldOfView
            };

        if (!followTransitionActive)
            return settings;

        followTransitionElapsed += Time.deltaTime;
        float linearT = Mathf.Clamp01(followTransitionElapsed / followTransitionDuration);
        float t = followTransitionCurve != null
            ? Mathf.Clamp01(followTransitionCurve.Evaluate(linearT))
            : Mathf.SmoothStep(0f, 1f, linearT);
        FollowCameraSettings blended = new()
        {
            yaw = Mathf.LerpAngle(followTransitionFrom.yaw, followTransitionTo.yaw, t),
            pitch = Mathf.Lerp(followTransitionFrom.pitch, followTransitionTo.pitch, t),
            smoothTime = Mathf.Lerp(followTransitionFrom.smoothTime, followTransitionTo.smoothTime, t),
            positionOffset = Vector3.Lerp(followTransitionFrom.positionOffset,
                followTransitionTo.positionOffset, t),
            distance = Mathf.Lerp(followTransitionFrom.distance, followTransitionTo.distance, t),
            fieldOfView = Mathf.Lerp(followTransitionFrom.fieldOfView,
                followTransitionTo.fieldOfView, t)
        };
        if (linearT >= 1f)
            followTransitionActive = false;
        return blended;
    }

    private void BeginFollowCameraTransition(FixedCameraZone nextCamera,
        CinemachineBlendDefinition blend)
    {
        followTransitionFrom = EvaluateFollowCameraSettings();
        followTransitionTo = nextCamera != null
            ? new FollowCameraSettings
            {
                yaw = nextCamera.FollowYaw,
                pitch = nextCamera.FollowPitch,
                smoothTime = ProfileSmoothTime,
                positionOffset = nextCamera.FollowPositionOffset,
                distance = nextCamera.FollowDistance,
                fieldOfView = ProfileFieldOfView
            }
            : new FollowCameraSettings
            {
                yaw = ProfileYaw + freeCameraYawOffset,
                pitch = ProfilePitch,
                smoothTime = ProfileSmoothTime,
                positionOffset = ProfilePositionOffset,
                distance = ProfileDistance,
                fieldOfView = ProfileFieldOfView
            };
        followTransitionDuration = blend.BlendTime;
        followTransitionCurve = blend.BlendCurve;
        followTransitionElapsed = 0f;
        followTransitionActive = followTransitionDuration > 0f;
    }

    private void BeginProfileTransition(FollowCameraSettings from,
        PlayerMovesetDefinition nextMoveset)
    {
        followTransitionFrom = from;
        CameraFollowProfile nextProfile = nextMoveset != null
            ? nextMoveset.CameraFollowProfile : null;
        followTransitionTo = new FollowCameraSettings
        {
            yaw = (nextProfile != null ? nextProfile.yaw : yaw) + freeCameraYawOffset,
            pitch = nextProfile != null ? nextProfile.pitch : pitch,
            smoothTime = nextProfile != null
                ? Mathf.Max(0f, nextProfile.followSmoothTime) : followSmoothTime,
            positionOffset = nextProfile != null
                ? nextProfile.positionOffset : Vector3.zero,
            distance = nextProfile != null ? Mathf.Max(.1f, nextProfile.distance) : distance,
            fieldOfView = nextProfile != null
                ? Mathf.Clamp(nextProfile.fieldOfView, 1f, 179f) : baseFieldOfView
        };
        float transitionDuration = nextMoveset != null
            ? nextMoveset.CameraProfileTransitionDuration : 0f;
        followTransitionDuration = Mathf.Max(0f, transitionDuration);
        followTransitionCurve = null;
        followTransitionElapsed = 0f;
        followTransitionActive = followTransitionDuration > 0f;
    }

    private Vector3 GetTargetCenter()
    {
        if (target == null)
            return transform.position;
        if (targetController == null)
            targetController = target.GetComponent<PlayerCharacterController>();
        if (targetController != null)
        {
            Bounds bounds = targetController.bounds;
            // Agachar e deslizar encolhem a capsula mantendo os pes no chao.
            // A camera deve seguir sempre o centro da capsula EM PE, para nao
            // descer junto com o encolhimento.
            if (targetMovement == null)
                target.TryGetComponent(out targetMovement);
            if (targetMovement != null && targetMovement.DebugFlyNoclipEnabled)
            {
                float flyHeight = targetController.height *
                    Mathf.Abs(target.lossyScale.y);
                Vector3 flyCenter = target.TransformPoint(targetController.center);
                float flyHeightOffset = flyHeight *
                    (targetHeightOffsetPercent / 100f);
                return flyCenter + Vector3.up * flyHeightOffset;
            }
            float standingHeight = bounds.size.y *
                (targetMovement != null ? targetMovement.StandingHeightRatio : 1f);
            Vector3 standingCenter = new(bounds.center.x,
                bounds.min.y + standingHeight * .5f, bounds.center.z);
            float heightOffset = standingHeight *
                (targetHeightOffsetPercent / 100f);
            return standingCenter + Vector3.up * heightOffset;
        }

        return target.position;
    }

    private bool HandleCursorLock()
    {
        // The debug menu owns the mouse while open. In particular, never let
        // this handler interpret a UI click as a request to recapture the cursor.
        if (PlayerDebugToolkitHUD.IsDebugMenuVisible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return false;
        }

        if (GameInput.UnlockCursorPressed)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return false;
        }
        if (Cursor.lockState == CursorLockMode.Locked)
            return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            LockCursor();
        return Cursor.lockState == CursorLockMode.Locked;
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}

