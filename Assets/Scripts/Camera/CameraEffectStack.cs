using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Mistura modificadores persistentes sem conhecer as mecanicas que os
/// produziram e envia impactos temporarios ao sistema de Impulse do Cinemachine.
/// </summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class CameraEffectStack : MonoBehaviour
{
    private sealed class YawImpulse
    {
        public float degrees;
        public float duration;
        public float elapsed;
        public AnimationCurve intensity;
    }

    public static CameraEffectStack Instance { get; private set; }

    private static readonly System.Random shakeRandom = new();
    private readonly Dictionary<string, CameraModifier> modifiers = new();
    private readonly List<YawImpulse> yawImpulses = new();
    private CinemachineCamera gameplayCamera;
    private CinemachineImpulseListener impulseListener;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake() => Instance = this;

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    internal void Initialize(CinemachineCamera camera)
    {
        gameplayCamera = camera;
        if (gameplayCamera == null)
            return;

        impulseListener = gameplayCamera.GetComponent<CinemachineImpulseListener>();
        if (impulseListener == null)
            impulseListener = gameplayCamera.gameObject.AddComponent<CinemachineImpulseListener>();

        impulseListener.ChannelMask = 1;
        impulseListener.Gain = 1f;
        impulseListener.Use2DDistance = false;
        impulseListener.UseCameraSpace = false;
        impulseListener.SignalCombinationMode =
            CinemachineImpulseListener.SignalCombinationModes.UseLargest;
    }

    public void SetModifier(string id, CameraModifier modifier)
    {
        if (string.IsNullOrEmpty(id))
            return;
        modifiers[id] = modifier;
    }

    public void RemoveModifier(string id)
    {
        if (!string.IsNullOrEmpty(id))
            modifiers.Remove(id);
    }

    public void AddDirectionalImpulse(
        Vector3 direction,
        float distance,
        float yawDegrees,
        float duration,
        AnimationCurve intensity,
        float oscillation = 0f,
        float oscillationFrequency = 0f)
    {
        float shakeScale = GameSettingsService.Applied.cameraShake;
        distance *= shakeScale;
        yawDegrees *= shakeScale;
        direction.y = 0f;
        if (gameplayCamera == null || direction.sqrMagnitude <= .0001f ||
            duration <= 0f || (distance <= 0f && yawDegrees <= 0f))
            return;

        direction.Normalize();
        intensity = CreateImpactCurve(intensity, duration, oscillation,
            oscillationFrequency);

        if (distance > 0f)
        {
            CinemachineImpulseDefinition definition = new()
            {
                ImpulseChannel = 1,
                ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Custom,
                CustomImpulseShape = intensity ??
                    AnimationCurve.Linear(0f, 1f, 1f, 0f),
                ImpulseDuration = duration,
                ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform
            };
            definition.CreateEvent(
                gameplayCamera.State.GetFinalPosition(),
                direction * distance
            );
        }

        Vector3 cameraRight = gameplayCamera.State.RawOrientation * Vector3.right;
        float horizontalDirection = Vector3.Dot(cameraRight, direction);
        float signedYaw = yawDegrees * horizontalDirection;
        if (Mathf.Abs(signedYaw) > .0001f)
        {
            yawImpulses.Add(new YawImpulse
            {
                degrees = signedYaw,
                duration = duration,
                intensity = intensity
            });
        }
    }

    private static AnimationCurve CreateImpactCurve(AnimationCurve envelope,
        float duration, float oscillation, float frequency)
    {
        float amount = Mathf.Clamp01(oscillation);
        if (amount <= 0f || frequency <= 0f)
            return envelope;

        int segments = Mathf.Clamp(Mathf.CeilToInt(duration * frequency * 8f), 16, 128);
        float phase = (float)shakeRandom.NextDouble() * Mathf.PI * 2f;
        Keyframe[] keys = new Keyframe[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float progress = (float)i / segments;
            float baseStrength = envelope != null
                ? envelope.Evaluate(progress) : 1f - progress;
            float wave = Mathf.Sin(phase + progress * duration * frequency * Mathf.PI * 2f);
            float strength = i == segments ? 0f : baseStrength * (1f - amount + amount * wave);
            keys[i] = new Keyframe(progress, strength);
        }
        for (int i = 0; i <= segments; i++)
        {
            float incoming = i > 0 ? (keys[i].value - keys[i - 1].value) * segments :
                (keys[1].value - keys[0].value) * segments;
            float outgoing = i < segments ? (keys[i + 1].value - keys[i].value) * segments : incoming;
            keys[i].inTangent = incoming;
            keys[i].outTangent = outgoing;
        }
        return new AnimationCurve(keys);
    }

    internal CameraEffectFrame Evaluate()
    {
        CameraEffectFrame frame = CameraEffectFrame.Identity;
        foreach (CameraModifier modifier in modifiers.Values)
        {
            frame.cameraLocalOffset += modifier.cameraLocalOffset;
            frame.distanceOffset += modifier.distanceOffset;
            frame.pitchOffset += modifier.pitchOffset;
            frame.yawOffset += modifier.yawOffset;
            frame.rollOffset += modifier.rollOffset;
            frame.fieldOfViewOffset += modifier.fieldOfViewOffset;
        }
        EvaluateYawImpulses(ref frame);
        return frame;
    }

    private void EvaluateYawImpulses(ref CameraEffectFrame frame)
    {
        float strongestYaw = 0f;
        for (int index = yawImpulses.Count - 1; index >= 0; index--)
        {
            YawImpulse impulse = yawImpulses[index];
            impulse.elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(impulse.elapsed / impulse.duration);
            float strength = impulse.intensity != null
                ? impulse.intensity.Evaluate(progress)
                : 1f - progress;
            float currentYaw = impulse.degrees * strength;
            if (Mathf.Abs(currentYaw) > Mathf.Abs(strongestYaw))
                strongestYaw = currentYaw;

            if (impulse.elapsed >= impulse.duration)
                yawImpulses.RemoveAt(index);
        }

        frame.yawOffset += strongestYaw;
    }
}

[Serializable]
public struct CameraModifier
{
    [Tooltip("Deslocamento local aplicado no rig da camera.")]
    public Vector3 cameraLocalOffset;
    [Tooltip("Metros somados a distancia base da camera.")]
    public float distanceOffset;
    [Tooltip("Graus somados ao Pitch da orbita.")]
    public float pitchOffset;
    [Tooltip("Graus somados ao Yaw da orbita.")]
    public float yawOffset;
    [Tooltip("Graus somados ao Roll da camera.")]
    public float rollOffset;
    [Tooltip("Valor somado ao campo de visao base.")]
    public float fieldOfViewOffset;

    public static CameraModifier Identity => new();
}

internal struct CameraEffectFrame
{
    public Vector3 cameraLocalOffset;
    public float distanceOffset;
    public float pitchOffset;
    public float yawOffset;
    public float rollOffset;
    public float fieldOfViewOffset;

    public static CameraEffectFrame Identity => new();
}

