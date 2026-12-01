using UnityEngine;

/// <summary>Configuracoes compartilhadas de stagger dos inimigos.</summary>
[CreateAssetMenu(menuName = "Projeto PSX/Enemy/Stagger Profile", fileName = "EnemyStaggerProfile")]
public sealed class EnemyStaggerProfile : ScriptableObject
{
    [Tooltip("Tempo em segundos que o stagger impede o inimigo de agir. O super stagger dura o dobro.")]
    [Min(0f)] public float staggerDuration = 1f;
    [Tooltip("Distancia horizontal em unidades que o inimigo recua ao sofrer stagger ou quebra de guarda, limitada por obstaculos.")]
    [Min(0f)] public float staggerKnockbackDistance = .14f;
}
