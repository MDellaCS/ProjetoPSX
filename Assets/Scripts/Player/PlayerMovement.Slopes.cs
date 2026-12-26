using UnityEngine;

/// <summary>
/// Regras de inclinacao do jogador em um unico lugar: classificacao de chao e
/// apoio, limite de caminhada, projecao do deslocamento sobre superficies e
/// movimento de deslize em rampas ingremes. Os valores configuraveis ficam
/// no asset PlayerSlopeSettings, referenciado pelo PlayerMovementSettings.
/// </summary>
public static class PlayerSlopeMath
{
    public static bool IsGroundSupport(Vector3 normal)
    {
        return normal.sqrMagnitude > .0001f &&
            Vector3.Angle(normal, Vector3.up) < 89f;
    }

    public static bool IsWithinLimit(Vector3 normal, float slopeLimit)
    {
        return Vector3.Angle(normal, Vector3.up) <= slopeLimit;
    }

    public static bool IsWalkableGround(Vector3 normal, float slopeLimit)
    {
        return IsGroundSupport(normal) && IsWithinLimit(normal, slopeLimit);
    }

    public static Vector3 ProjectRemainingAlongSurface(Vector3 remaining,
        Vector3 surfaceNormal, float slopeLimit)
    {
        if (IsWithinLimit(surfaceNormal, slopeLimit))
            return Vector3.ProjectOnPlane(remaining, surfaceNormal);

        // Rampa ingreme (nao parede): desliza pela superficie real, como na
        // fisica, para que gravidade e movimento morro abaixo nao sejam
        // anulados. Se a projecao virasse subida, ela e descartada abaixo.
        if (surfaceNormal.y > .02f)
        {
            Vector3 along = Vector3.ProjectOnPlane(remaining, surfaceNormal);
            if (along.y <= Mathf.Max(remaining.y, 0f) + .0001f)
                return along;
        }

        // Normais de paredes obtidas por casts de capsula podem ter uma
        // pequena componente vertical. Ela nao deve converter movimento
        // horizontal em subida: superficies acima do limite de caminhada
        // restringem apenas o deslocamento horizontal.
        Vector3 horizontalNormal = Vector3.ProjectOnPlane(surfaceNormal,
            Vector3.up);
        if (horizontalNormal.sqrMagnitude <= .0001f)
            return Vector3.zero;

        Vector3 slide = Vector3.ProjectOnPlane(remaining,
            horizontalNormal.normalized);
        slide.y = Mathf.Min(slide.y, remaining.y);
        return slide;
    }

    /// <summary>Inclina o deslocamento no plano do chao mantendo o trecho horizontal.</summary>
    public static Vector3 FollowGround(Vector3 displacement, Vector3 groundNormal)
    {
        displacement.y = -(groundNormal.x * displacement.x +
            groundNormal.z * displacement.z) / groundNormal.y;
        return displacement;
    }

    /// <summary>Alcance do ground snap para nao decolar ao mudar de inclinacao em alta velocidade.</summary>
    public static float GetSnapDistance(Vector3 displacement, float baseSnap,
        float slopeLimit)
    {
        float horizontal = new Vector2(displacement.x, displacement.z).magnitude;
        return Mathf.Max(baseSnap, Mathf.Min(.6f,
            horizontal * Mathf.Tan(slopeLimit * Mathf.Deg2Rad)));
    }

    public static bool TryGetDownhillDirection(Vector3 groundNormal,
        out Vector3 downhillDirection)
    {
        downhillDirection = Vector3.ProjectOnPlane(Vector3.down, groundNormal);
        if (downhillDirection.sqrMagnitude <= 0.0001f)
            return false;

        downhillDirection.Normalize();
        return true;
    }
}

public partial class PlayerMovement
{
    private float slideSlopeAcceleration => settings.slopeSettings.slideSlopeAcceleration;
    private float steepSlopeSlideAcceleration => settings.slopeSettings.steepSlopeSlideAcceleration;
    private float steepSlopeMaximumSlideSpeed => settings.slopeSettings.steepSlopeMaximumSlideSpeed;

    private float steepSlideSpeed;
    private int steepSlideFrame = -2;

    private float GetDownhillSlideAcceleration(Vector3 direction)
    {
        if (!TryGetGroundNormal(out Vector3 groundNormal))
            return 0f;

        if (!PlayerSlopeMath.TryGetDownhillDirection(groundNormal,
            out Vector3 downhillDirection))
            return 0f;

        return Mathf.Max(
            0f,
            Vector3.Dot(direction, downhillDirection)
        ) * slideSlopeAcceleration;
    }

    private bool IsMovingDownhill(Vector3 velocity)
    {
        if (velocity.sqrMagnitude <= 0.0001f ||
            !TryGetGroundNormal(out Vector3 groundNormal) ||
            !PlayerSlopeMath.TryGetDownhillDirection(groundNormal,
                out Vector3 downhillDirection))
        {
            return false;
        }

        return Vector3.Dot(velocity.normalized, downhillDirection) > 0.1f;
    }

    private Vector3 CalculateSteepSlopeVelocity(Vector3 downhillDirection)
    {
        // A velocidade e medida ao longo da superficie, para que rampas quase
        // verticais deslizem tao rapido quanto as demais.
        Vector3 velocity = horizontalVelocity + Vector3.up * verticalVelocity;
        float speed = Mathf.Max(0f, Vector3.Dot(velocity, downhillDirection));
        speed = Mathf.MoveTowards(
            speed,
            Mathf.Max(steepSlopeMaximumSlideSpeed, speed),
            steepSlopeSlideAcceleration * Time.deltaTime
        );
        steepSlideSpeed = speed;
        steepSlideFrame = Time.frameCount;

        verticalVelocity = downhillDirection.y * speed;
        verticalDisplacementThisFrame =
            (verticalVelocity + GroundedDownwardBias) * Time.deltaTime;
        coyoteTimeRemaining = 0f;
        isJumpAscending = false;
        isStandardJump = false;
        isLaunched = false;
        isAerialDiving = false;

        return new Vector3(downhillDirection.x, 0f, downhillDirection.z) * speed;
    }

    /// <summary>
    /// Ao sair de uma rampa ingreme para o chao, a velocidade que seguia a
    /// superficie passa inteira para o plano horizontal.
    /// </summary>
    private void RestoreSteepSlideSpeed()
    {
        if (!IsGrounded)
            return;

        if (Time.frameCount - steepSlideFrame <= 1 &&
            horizontalVelocity.sqrMagnitude > 0.0001f)
        {
            horizontalVelocity = horizontalVelocity.normalized *
                Mathf.Max(steepSlideSpeed, horizontalVelocity.magnitude);
        }

        steepSlideFrame = -2;
    }

    private bool TryGetSteepSlopeDownhillDirection(
        out Vector3 downhillDirection)
    {
        downhillDirection = Vector3.zero;

        if (controller == null || !TryGetGroundNormal(out Vector3 groundNormal))
            return false;

        if (PlayerSlopeMath.IsWithinLimit(groundNormal, controller.slopeLimit))
            return false;

        return PlayerSlopeMath.TryGetDownhillDirection(groundNormal,
            out downhillDirection);
    }
}
