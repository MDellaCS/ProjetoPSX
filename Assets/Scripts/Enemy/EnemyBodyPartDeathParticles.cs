using System.Collections.Generic;
using UnityEngine;

/// <summary>Lanca cada Renderer segmentado do modelo uma vez quando o inimigo morre.</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Projeto PSX/Enemy Body Part Death Particles")]
public sealed class EnemyBodyPartDeathParticles : MonoBehaviour
{
    [Tooltip("Perfil exclusivo que define impulso, gravidade, massa e duracao das partes. Sem perfil, o componente nao emite particulas.")]
    [SerializeField] private EnemyBodyPartProfile profile;

    private readonly List<Renderer> bodyPartRenderers = new();

    public void EmitDeathParts(Vector3 attackDirection, int lethalDamage,
        Vector3 inheritedVelocity = default)
    {
        EmitParts(transform, profile, attackDirection, lethalDamage,
            inheritedVelocity, bodyPartRenderers);
    }

    /// <summary>
    /// Lanca os Renderers segmentados de <paramref name="root"/> usando
    /// <paramref name="profile"/>. Preenche <paramref name="emittedRenderers"/>
    /// com as origens usadas, para que o dono possa ocultar o modelo.
    /// </summary>
    public static void EmitParts(Transform root, EnemyBodyPartProfile profile,
        Vector3 attackDirection, int lethalDamage, Vector3 inheritedVelocity,
        List<Renderer> emittedRenderers)
    {
        if (profile == null || root == null)
            return;

        emittedRenderers.Clear();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            SteppedSkinnedMesh stepped = renderer.GetComponentInParent<SteppedSkinnedMesh>();
            if (stepped != null && stepped.IsDisplay(renderer))
                continue;

            if (renderer is SkinnedMeshRenderer skinned &&
                skinned.sharedMesh != null)
            {
                emittedRenderers.Add(renderer);
            }
            else if (renderer is MeshRenderer meshRenderer &&
                meshRenderer.TryGetComponent(out MeshFilter meshFilter) &&
                meshFilter.sharedMesh != null)
            {
                emittedRenderers.Add(renderer);
            }
        }

        Vector3 direction = attackDirection.sqrMagnitude > .0001f
            ? attackDirection.normalized
            : root.forward;

        foreach (Renderer source in emittedRenderers)
        {
            if (!TryCreateDetachedMesh(source, out Mesh mesh,
                out bool ownsMesh, out Vector3 worldScale))
            {
                continue;
            }

            Vector3 scatter = Random.insideUnitSphere * profile.spawnScatterRadius;
            Vector3 velocity = inheritedVelocity + direction * (profile.launchSpeed +
                lethalDamage * profile.speedPerDamage) +
                Vector3.up * CombatParticleSystem.ResolveVerticalLift(
                    profile.upwardSpeed, direction,
                    profile.verticalDirectionInfluence) +
                Random.insideUnitSphere * profile.randomSpeed;

            CombatParticleSystem.Instance.EmitBodyPart(mesh, ownsMesh,
                source.transform.position + scatter,
                source.transform.rotation, worldScale, velocity,
                source.sharedMaterials, profile);
        }
    }

    private static bool TryCreateDetachedMesh(Renderer source, out Mesh mesh,
        out bool ownsMesh, out Vector3 worldScale)
    {
        if (source is SkinnedMeshRenderer skinned)
        {
            mesh = new Mesh { name = $"{source.name} Body Part Snapshot" };
            // Mantem a escala do Transform fora do snapshot. A conversao
            // abaixo aplica a matriz mundial completa exatamente uma vez.
            // Com false, BakeMesh ja incorpora essa escala e a matriz a
            // aplicaria novamente, deixando a peca maior que o modelo.
            skinned.BakeMesh(mesh, true);
            TransformMeshIntoParticleSpace(mesh, source.transform);
            ownsMesh = true;
            worldScale = Vector3.one;
            return true;
        }

        MeshFilter filter = source.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            mesh = null;
            ownsMesh = false;
            worldScale = Vector3.one;
            return false;
        }

        if (!filter.sharedMesh.isReadable)
        {
            mesh = filter.sharedMesh;
            ownsMesh = false;
            worldScale = source.transform.lossyScale;
            return true;
        }

        mesh = Object.Instantiate(filter.sharedMesh);
        mesh.name = $"{source.name} Body Part Snapshot";
        TransformMeshIntoParticleSpace(mesh, source.transform);
        ownsMesh = true;
        worldScale = Vector3.one;
        return true;
    }

    private static void TransformMeshIntoParticleSpace(Mesh mesh,
        Transform sourceTransform)
    {
        Vector3[] vertices = mesh.vertices;
        Matrix4x4 localToWorld = sourceTransform.localToWorldMatrix;
        Matrix4x4 normalToWorld = localToWorld.inverse.transpose;
        Quaternion worldToParticleRotation =
            Quaternion.Inverse(sourceTransform.rotation);
        Vector3 particlePosition = sourceTransform.position;

        for (int index = 0; index < vertices.Length; index++)
        {
            Vector3 worldPosition = localToWorld.MultiplyPoint3x4(vertices[index]);
            vertices[index] = worldToParticleRotation *
                (worldPosition - particlePosition);
        }

        mesh.vertices = vertices;
        Vector3[] normals = mesh.normals;
        if (normals.Length == vertices.Length)
        {
            for (int index = 0; index < normals.Length; index++)
            {
                Vector3 worldNormal = normalToWorld.MultiplyVector(normals[index]);
                normals[index] = (worldToParticleRotation * worldNormal).normalized;
            }
            mesh.normals = normals;
        }
        else
        {
            mesh.RecalculateNormals();
        }

        mesh.RecalculateBounds();
    }
}
