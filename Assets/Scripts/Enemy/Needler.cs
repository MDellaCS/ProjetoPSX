using UnityEngine;

/// <summary>Atirador que mantem distancia e dispara pela linha fixada na mira.</summary>
public sealed class Needler : EnemyBase
{
    [Header("Posicionamento")]
    [Tooltip("Distancia horizontal desejada do jogador, em metros.")]
    [Min(0f)] [SerializeField] private float preferredDistance = 20f;
    [Tooltip("Margem em metros ao redor da distancia desejada em que o inimigo pode parar e atirar.")]
    [Min(0f)] [SerializeField] private float distanceTolerance = 2f;
    [Tooltip("Intervalo entre tentativas de reservar um tiro enquanto estiver posicionado.")]
    [Min(.01f)] [SerializeField] private float attackAttemptInterval = .3f;
    [Tooltip("Tempo de deslocamento lateral ao perder a linha de visao, em segundos.")]
    [Min(0f)] [SerializeField] private float blockedRepositionDuration = 1.5f;
    [Tooltip("Tempo de movimentacao orbital entre tiros, em segundos.")]
    [SerializeField] private EnemyFloatRange betweenShotsMoveDuration = new() { min = 1f, max = 2f };

    [Header("Mira e disparo")]
    [Tooltip("Tempo de suavizacao, em segundos, para a mira acompanhar o player antes de travar. Zero acompanha imediatamente.")]
    [Min(0f)] [SerializeField] private float aimTrackingDelay = .25f;
    [Tooltip("Tempo final da preparacao em que a direcao da mira fica travada, em segundos.")]
    [Min(0f)] [SerializeField] private float lockedAimDuration = .5f;
    [Tooltip("Raio de tolerancia do tiro instantaneo ao redor da linha, em metros.")]
    [Min(0f)] [SerializeField] private float shotRadius = .1f;
    [Tooltip("Camadas de cenario e jogador usadas para verificar visao e acerto do tiro.")]
    [SerializeField] private LayerMask shotLayers = ~0;

    [Header("Gizmos da mira")]
    [Tooltip("Amplitude horizontal inicial da oscilacao da mira, em metros.")]
    [Min(0f)] [SerializeField] private float spiralAmplitude = .4f;
    [Tooltip("Curva de alinhamento da mira durante a preparacao: 0 mantem a amplitude inicial e 1 deixa a linha reta. O ataque acontece no fim da preparacao.")]
    [SerializeField] private AnimationCurve aimAlignmentCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Quantidade de oscilacoes horizontais ao longo da linha de mira.")]
    [Min(0f)] [SerializeField] private float spiralTurns = 8f;
    [Tooltip("Ponto onde a oscilacao comeca, como porcentagem da distancia do Needler ao player: 0 perto do inimigo e 100 perto do player.")]
    [Range(0f, 100f)] [SerializeField] private float amplitudeStartPercent;
    [Tooltip("Distancia adicional em metros que o gizmo continua alem do player, sem alterar o alcance do tiro.")]
    [Min(0f)] [SerializeField] private float gizmoExtensionDistance = 20f;
    [Tooltip("Numero de segmentos usados para desenhar a oscilacao no F3.")]
    [Min(2)] [SerializeField] private int spiralSegments = 96;
    [Tooltip("Duracao do destaque do disparo no F3, em segundos.")]
    [Min(0f)] [SerializeField] private float shotFlashDuration = .15f;
    [Tooltip("Espessura aproximada do destaque de disparo no F3, em metros.")]
    [Min(0f)] [SerializeField] private float shotFlashRadius = .08f;

    private RaycastHit[] hits = new RaycastHit[16];
    private Vector3 aimDirection;
    private Vector3 aimTrackingPoint;
    private Vector3 aimTrackingVelocity;
    private Vector3 shotOrigin;
    private Vector3 shotEnd;
    private float flashRemaining;
    private float nextAttackAttempt;
    private float repositionRemaining;
    private float repositionSide = 1f;
    private float betweenShotsRemaining;
    private float orbitSide = 1f;
    private bool aimLocked;

    protected override bool TickSpecificCombat()
    {
        if (Brain == null || Movement == null || Brain.Target == null)
            return true;
        nextAttackAttempt = Mathf.Max(0f, nextAttackAttempt - Time.deltaTime);
        betweenShotsRemaining = Mathf.Max(0f, betweenShotsRemaining - Time.deltaTime);
        Vector3 toTarget = Brain.Target.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        Vector3 radial = distance > .001f ? toTarget / distance : transform.forward;
        Vector3 desired = Brain.GetGroupSeparationDirection() * Brain.GroupSeparationStrength;
        float speed = Movement.StandardSpeed;
        if (repositionRemaining > 0f)
        {
            repositionRemaining = Mathf.Max(0f, repositionRemaining - Time.deltaTime);
            desired += new Vector3(-radial.z, 0f, radial.x) * repositionSide;
            speed = Movement.FastSpeed;
        }
        else if (!HasLineOfSight())
        {
            BeginBlockedReposition();
            desired += new Vector3(-radial.z, 0f, radial.x) * repositionSide;
            speed = Movement.FastSpeed;
        }
        else if (distance > preferredDistance + distanceTolerance)
            desired += radial;
        else if (distance < preferredDistance - distanceTolerance)
        {
            desired -= radial;
            speed = Movement.FastSpeed;
        }
        else if (betweenShotsRemaining > 0f)
            desired += new Vector3(-radial.z, 0f, radial.x) * orbitSide;
        else if (nextAttackAttempt <= 0f)
        {
            nextAttackAttempt = Mathf.Max(.01f, attackAttemptInterval);
            if (AttackController != null && AttackController.TryBeginSelectedOpening())
            {
                Movement.Move(Vector3.zero);
                return true;
            }
        }
        Movement.MoveWithTargetFacing(desired, speed);
        return true;
    }

    protected override bool CanUseAttack(EnemyAttackDefinition attack)
    {
        return base.CanUseAttack(attack) && betweenShotsRemaining <= 0f &&
            Brain != null && Brain.Target != null &&
            Brain.DistanceToTarget() >= Mathf.Max(0f, preferredDistance - distanceTolerance) &&
            Brain.DistanceToTarget() <= preferredDistance + distanceTolerance &&
            HasLineOfSight();
    }

    protected override void TickEnemySpecificSystems()
    {
        flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
        if (CurrentState != State.Windup || AttackController?.CurrentAttack == null)
            return;
        if (Brain == null || Brain.Target == null || !HasLineOfSight())
        {
            AttackController.CancelAttack();
            CurrentState = State.Combat;
            BeginBlockedReposition();
            return;
        }
        float duration = AttackController.CurrentAttack.WindupDuration;
        float elapsed = AttackController.PhaseProgress * duration;
        if (!aimLocked)
        {
            UpdateAimDirection();
            if (elapsed >= Mathf.Max(0f, duration - lockedAimDuration))
                aimLocked = true;
        }
    }

    protected override void OnAttackEnded(EnemyAttackDefinition attack)
    {
        if (CurrentState != State.Recovery) return;
        betweenShotsRemaining = Mathf.Max(0f, betweenShotsMoveDuration.RandomValue());
        orbitSide = Random.value < .5f ? -1f : 1f;
    }

    protected override void OnAttackStarted(EnemyAttackDefinition attack)
    {
        aimLocked = false;
        flashRemaining = 0f;
        if (Brain != null && Brain.Target != null)
            aimTrackingPoint = TargetCenter();
        aimTrackingVelocity = Vector3.zero;
        UpdateAimDirection();
    }

    protected override void OnAttackActiveStarted(EnemyAttackDefinition attack)
    {
        EnemyAttackRuntime runtime = AttackController.CurrentAttack;
        if (runtime == null || Brain == null || Brain.Target == null || !HasLineOfSight())
            return;
        shotOrigin = AttackOrigin;
        float range = Mathf.Max(0f, attack.requirements.maximumRange);
        float wallDistance = FindBlockingDistance(shotOrigin, aimDirection, range);
        shotEnd = shotOrigin + aimDirection * wallDistance;
        flashRemaining = shotFlashDuration;
        int count = Cast(shotOrigin, aimDirection, wallDistance, shotRadius);
        PlayerHealth player = Brain.PlayerHealth;
        bool hitPlayer = false;
        for (int i = 0; i < count; i++)
            if (hits[i].collider != null && player != null &&
                hits[i].collider.GetComponentInParent<PlayerHealth>() == player)
            {
                hitPlayer = true;
                break;
            }
        if (!hitPlayer || player == null)
            return;
        int damage = runtime.Damage;
        int poise = runtime.PoiseDamage;
        Vector3 origin = shotOrigin;
        Transform attacker = transform;
        runtime.HitTargetPosition = player.transform.position;
        bool scheduled = player.CanReceiveCombatDamage &&
            CombatImpactSystem.TryScheduleEnemyImpact(attacker, player.transform, damage, () =>
            {
                if (player != null && player.TakeDamage(damage, origin, poise,
                    attack.reaction, true, attacker, attack.causesHeavyStagger, true))
                    runtime.HitConfirmed = true;
            });
        if (!scheduled && player.TakeDamage(damage, origin, poise, attack.reaction,
            true, attacker, attack.causesHeavyStagger))
            runtime.HitConfirmed = true;
    }

    private void BeginBlockedReposition()
    {
        repositionSide = -repositionSide;
        repositionRemaining = blockedRepositionDuration;
    }

    private Vector3 TargetCenter() => Brain.TargetCharacterController != null
        ? Brain.TargetCharacterController.bounds.center : Brain.Target.position;

    private void UpdateAimDirection()
    {
        if (Brain == null || Brain.Target == null) return;
        Vector3 targetPoint = TargetCenter();
        if (aimTrackingDelay <= 0f)
        {
            aimTrackingPoint = targetPoint;
            aimTrackingVelocity = Vector3.zero;
        }
        else if (Time.deltaTime > 0f)
            aimTrackingPoint = Vector3.SmoothDamp(aimTrackingPoint, targetPoint,
                ref aimTrackingVelocity, aimTrackingDelay, Mathf.Infinity, Time.deltaTime);
        Vector3 direction = aimTrackingPoint - AttackOrigin;
        if (direction.sqrMagnitude > .000001f) aimDirection = direction.normalized;
        else aimDirection = transform.forward;
    }

    private bool HasLineOfSight()
    {
        if (Brain == null || Brain.Target == null) return false;
        Vector3 origin = AttackOrigin;
        Vector3 offset = TargetCenter() - origin;
        float distance = offset.magnitude;
        return distance <= .001f || FindBlockingDistance(origin, offset / distance, distance) >= distance;
    }

    private float FindBlockingDistance(Vector3 origin, Vector3 direction, float distance)
    {
        int count = Cast(origin, direction, distance, 0f);
        float nearest = distance;
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null || collider.isTrigger || collider.GetComponentInParent<EnemyBase>() != null ||
                collider.GetComponentInParent<PlayerHealth>() != null)
                continue;
            nearest = Mathf.Min(nearest, hits[i].distance);
        }
        return nearest;
    }

    private int Cast(Vector3 origin, Vector3 direction, float distance, float radius)
    {
        int count;
        do
        {
            count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance, shotLayers, QueryTriggerInteraction.Collide)
                : Physics.RaycastNonAlloc(origin, direction, hits, distance, shotLayers, QueryTriggerInteraction.Collide);
            if (count == hits.Length) System.Array.Resize(ref hits, hits.Length * 2);
            else break;
        } while (true);
        return count;
    }

    private void OnDrawGizmos()
    {
        if (!Application.isPlaying || !DebugGizmoSettings.Enabled(DebugGizmoGroup.EnemyHitboxes)) return;
        if (CurrentState == State.Windup && AttackController != null && Brain != null && Brain.Target != null)
        {
            float progress = AttackController.PhaseProgress;
            Vector3 origin = AttackOrigin;
            float playerDistance = Vector3.Distance(origin, TargetCenter());
            float length = playerDistance + Mathf.Max(0f, gizmoExtensionDistance);
            float amplitudeStart = playerDistance * Mathf.Clamp01(amplitudeStartPercent / 100f);
            Vector3 axis = aimDirection;
            Vector3 right = Vector3.Cross(Vector3.up, axis);
            right = right.sqrMagnitude > .000001f ? right.normalized : Vector3.right;
            float alignment = aimAlignmentCurve != null && aimAlignmentCurve.length > 0
                ? Mathf.Clamp01(aimAlignmentCurve.Evaluate(progress)) : progress;
            if (progress >= 1f) alignment = 1f;
            Vector3 previous = origin;
            Gizmos.color = Color.red;
            int segments = Mathf.Max(2, spiralSegments);
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                float position = length * t;
                float waveProgress = Mathf.Clamp01((position - amplitudeStart) /
                    Mathf.Max(.0001f, length - amplitudeStart));
                float angle = waveProgress * spiralTurns * Mathf.PI * 2f;
                float envelope = Mathf.Sin(waveProgress * Mathf.PI);
                Vector3 point = origin + axis * (length * t) +
                    right * (Mathf.Sin(angle) * spiralAmplitude * (1f - alignment) * envelope);
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
        }
        if (flashRemaining > 0f)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawLine(shotOrigin, shotEnd);
            Gizmos.DrawWireSphere(shotOrigin, shotFlashRadius);
            Gizmos.DrawWireSphere(shotEnd, shotFlashRadius);
        }
    }
}
