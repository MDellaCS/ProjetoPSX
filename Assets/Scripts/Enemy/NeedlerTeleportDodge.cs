using UnityEngine;

/// <summary>Esquiva do Needler que escolhe um destino seguro antes de desaparecer.</summary>
[DisallowMultipleComponent]
public sealed class NeedlerTeleportDodge : EnemyDodgeMovement
{
    [Tooltip("Menor distancia horizontal entre o destino do teleporte e o player, em metros.")]
    [Min(0f)] [SerializeField] private float minimumPlayerDistance = 12f;
    [Tooltip("Maior distancia horizontal entre o destino do teleporte e o player, em metros.")]
    [Min(0f)] [SerializeField] private float maximumPlayerDistance = 20f;
    [Tooltip("Quantidade de pontos candidatos verificados em cada tentativa de esquiva.")]
    [Min(1)] [SerializeField] private int candidateCount = 24;
    [Tooltip("Tempo em segundos que o Needler permanece invisivel antes de reaparecer.")]
    [Min(0f)] [SerializeField] private float invisibleDuration = .2f;
    [Tooltip("Altura em metros acima dos pes atuais usada para procurar o chao no destino.")]
    [Min(.01f)] [SerializeField] private float groundProbeHeight = 3f;
    [Tooltip("Distancia em metros abaixo dos pes atuais em que um chao pode ser encontrado.")]
    [Min(0f)] [SerializeField] private float maximumGroundDrop = 4f;
    [Tooltip("Margem em metros entre a capsula e as superficies ao verificar o destino e o caminho.")]
    [Min(.001f)] [SerializeField] private float clearance = .05f;
    [Tooltip("Camadas solidas que podem sustentar ou bloquear o teleporte.")]
    [SerializeField] private LayerMask obstacleLayers = ~0;

    private EnemyBase owner;
    private CharacterController controller;
    private Transform player;
    private Vector3 destination;
    private float remaining;
    private bool hidden;
    private Renderer[] renderers;
    private bool[] rendererStates;
    private RaycastHit[] rayHits = new RaycastHit[32];
    private Collider[] overlaps = new Collider[32];

    public override bool CanBegin(EnemyBase enemy, EnemyMovement movement,
        Transform target, float attackReach)
    {
        owner = enemy;
        player = target;
        controller = movement != null ? movement.EntityCharacterController : null;
        return FindDestination(out destination);
    }

    public override void Begin(EnemyBase enemy, EnemyMovement movement,
        Transform target, float attackReach)
    {
        owner = enemy;
        player = target;
        controller = movement.EntityCharacterController;
        renderers = enemy.GetComponentsInChildren<Renderer>(true);
        if (rendererStates == null || rendererStates.Length != renderers.Length)
            rendererStates = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            rendererStates[i] = renderers[i] != null && renderers[i].enabled;
            if (renderers[i] != null) renderers[i].enabled = false;
        }
        owner.SetTemporarilyUntargetable(true);
        hidden = true;
        remaining = Mathf.Max(0f, invisibleDuration);
    }

    public override Vector3 Tick(out bool finished)
    {
        remaining -= Time.deltaTime;
        finished = remaining <= 0f;
        if (finished && owner != null && !owner.IsDead && controller != null &&
            controller.enabled && player != null)
        {
            if (TryValidateDestination(destination, out Vector3 validated) ||
                FindDestination(out validated))
            {
                controller.enabled = false;
                owner.transform.position = validated;
                controller.enabled = true;
            }
        }
        return Vector3.zero;
    }

    public override void End(bool interrupted) => RestorePresentation();
    private void OnDisable() => RestorePresentation();

    private void RestorePresentation()
    {
        if (!hidden) return;
        if (renderers != null)
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].enabled = rendererStates[i];
        if (owner != null) owner.SetTemporarilyUntargetable(false);
        hidden = false;
    }

    private bool FindDestination(out Vector3 result)
    {
        result = default;
        if (owner == null || player == null || controller == null || !controller.enabled)
            return false;
        float min = Mathf.Max(0f, minimumPlayerDistance);
        float max = Mathf.Max(min, maximumPlayerDistance);
        int attempts = Mathf.Max(1, candidateCount);
        float startAngle = Random.Range(0f, Mathf.PI * 2f);
        for (int i = 0; i < attempts; i++)
        {
            float angle = startAngle + (Mathf.PI * 2f * i / attempts);
            float distance = Random.Range(min, max);
            Vector3 candidate = player.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            if (TryValidateDestination(candidate, out result)) return true;
        }
        return false;
    }

    private bool TryValidateDestination(Vector3 candidate, out Vector3 result)
    {
        result = default;
        if (owner == null || player == null || controller == null || !controller.enabled) return false;
        Vector3 offset = candidate - player.position;
        offset.y = 0f;
        float distance = offset.magnitude;
        float min = Mathf.Max(0f, minimumPlayerDistance);
        float max = Mathf.Max(min, maximumPlayerDistance);
        if (distance < min || distance > max) return false;

        Vector3 scale = controller.transform.lossyScale;
        float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float height = Mathf.Max(radius * 2f, controller.height * Mathf.Abs(scale.y));
        Vector3 center = controller.transform.TransformPoint(controller.center);
        float currentBottom = center.y - height * .5f;
        Vector3 rayOrigin = new(candidate.x, currentBottom + groundProbeHeight, candidate.z);
        int count = RaycastGround(rayOrigin, groundProbeHeight + maximumGroundDrop);
        float nearest = float.PositiveInfinity;
        RaycastHit ground = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = rayHits[i];
            if (hit.collider == null || IsEntity(hit.collider) || hit.distance >= nearest) continue;
            nearest = hit.distance;
            ground = hit;
        }
        if (float.IsPositiveInfinity(nearest) ||
            !PlayerSlopeMath.IsWithinLimit(ground.normal, controller.slopeLimit)) return false;

        result = new Vector3(candidate.x, owner.transform.position.y + ground.point.y - currentBottom + clearance, candidate.z);
        float queryRadius = Mathf.Max(.01f, radius - clearance);
        float axisHalf = Mathf.Max(0f, height * .5f - radius);
        Vector3 originCenter = center + Vector3.up * clearance;
        Vector3 destinationCenter = originCenter + (result - owner.transform.position);
        Vector3 a = destinationCenter - Vector3.up * axisHalf;
        Vector3 b = destinationCenter + Vector3.up * axisHalf;
        count = Overlap(a, b, queryRadius);
        for (int i = 0; i < count; i++)
            if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(owner.transform))
                return false;

        Vector3 direction = destinationCenter - originCenter;
        float length = direction.magnitude;
        if (length <= .001f) return true;
        count = CastCapsule(originCenter - Vector3.up * axisHalf,
            originCenter + Vector3.up * axisHalf, queryRadius, direction / length, length);
        for (int i = 0; i < count; i++)
            if (rayHits[i].collider != null && !IsEntity(rayHits[i].collider)) return false;
        return true;
    }

    private bool IsEntity(Collider collider) => collider.transform.IsChildOf(owner.transform) ||
        collider.GetComponentInParent<EnemyBase>() != null || collider.GetComponentInParent<PlayerHealth>() != null;

    private int RaycastGround(Vector3 origin, float distance)
    {
        int count;
        while ((count = Physics.RaycastNonAlloc(origin, Vector3.down, rayHits, distance,
            obstacleLayers, QueryTriggerInteraction.Ignore)) == rayHits.Length)
            System.Array.Resize(ref rayHits, rayHits.Length * 2);
        return count;
    }

    private int Overlap(Vector3 a, Vector3 b, float radius)
    {
        int count;
        while ((count = Physics.OverlapCapsuleNonAlloc(a, b, radius, overlaps,
            obstacleLayers, QueryTriggerInteraction.Ignore)) == overlaps.Length)
            System.Array.Resize(ref overlaps, overlaps.Length * 2);
        return count;
    }

    private int CastCapsule(Vector3 a, Vector3 b, float radius, Vector3 direction, float distance)
    {
        int count;
        while ((count = Physics.CapsuleCastNonAlloc(a, b, radius, direction, rayHits, distance,
            obstacleLayers, QueryTriggerInteraction.Ignore)) == rayHits.Length)
            System.Array.Resize(ref rayHits, rayHits.Length * 2);
        return count;
    }
}
