using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Systems/EnemyDirector", fileName = "EnemyDirectorSettings")]
public sealed class EnemyDirectorSettings : ScriptableObject
{
    [Header("Lead Budget")]
    [Tooltip("Ativa a escolha de atacantes, a alternancia de turnos e os modificadores de agressividade do Director.")]
    [SerializeField] internal bool controlAttackTurns = true;
    [Tooltip("Orcamento maximo inteiro ocupado simultaneamente pelos inimigos Lead. Aceita qualquer valor positivo.")]
    [Min(1)] [SerializeField] internal int maximumLeadWeight = 100;
    [Tooltip("Numero de frames de jogo que um ataque exclusivo aguarda antes de iniciar. A reserva impede que varios inimigos iniciem ataques do mesmo tipo ao mesmo tempo.")]
    [Min(0)] [SerializeField] internal int specialAttackQueueDelayFrames = 3;

    [Header("Spawn Weight Variation")]
    [Tooltip("Chance global de um inimigo nascer ocupando metade de seu Director Weight. O sorteio acontece uma vez por nascimento.")]
    [Range(0f, 100f)] [SerializeField] internal float halfWeightSpawnChance = 10f;
    [Tooltip("Chance global de um inimigo nascer ocupando o dobro de seu Director Weight. O resultado final nunca ultrapassa 100.")]
    [Range(0f, 100f)] [SerializeField] internal float doubleWeightSpawnChance = 10f;

    [Header("Focus")]
    [Tooltip("Pontos de agressividade temporarios dados ao atacante principal ou ao proximo escolhido.")]
    [Range(0f, 100f)] [SerializeField] internal float leadAggressionBonus = 25f;
    [Tooltip("Pontos de agressividade temporarios retirados dos demais inimigos enquanto existe um atacante principal.")]
    [Range(0f, 100f)] [SerializeField] internal float supportAggressionPenalty = 20f;
    [Tooltip("Quanto a proximidade do jogador pesa na escolha do proximo atacante. Cada unidade de distancia reduz esta pontuacao.")]
    [Min(0f)] [SerializeField] internal float proximityPriorityPerUnit = 8f;

    [Header("Lock-on")]
    [Tooltip("Multiplica a chance relativa do inimigo travado ser escolhido como proximo atacante. 1 mantem a prioridade normal.")]
    [Min(1f)] [SerializeField] internal float lockOnSelectionMultiplier = 3f;

    [Header("Global Dodge Rules")]
    [Tooltip("Inimigos nao esquivam de um golpe cujo dano bruto seja igual ou maior que esta porcentagem da vida maxima. Use 100 para bloquear apenas golpes capazes de remover uma barra inteira de uma vez.")]
    [Range(0f, 100f)] [SerializeField] internal float undodgeableDamagePercentOfMaximumHealth = 50f;
    [Tooltip("Multiplicador global aplicado a chance de esquiva enquanto o inimigo esta no ar. Por exemplo, 0.5 transforma uma chance de 60 por cento em 30 por cento.")]
    [Range(0f, 1f)] [SerializeField] internal float airborneDodgeChanceMultiplier = .5f;

    private void OnValidate()
    {
        maximumLeadWeight = Mathf.Max(1, maximumLeadWeight);
        specialAttackQueueDelayFrames = Mathf.Max(0,
            specialAttackQueueDelayFrames);
        halfWeightSpawnChance = Mathf.Clamp(halfWeightSpawnChance, 0f, 100f);
        doubleWeightSpawnChance = Mathf.Clamp(doubleWeightSpawnChance,
            0f, 100f - halfWeightSpawnChance);
        lockOnSelectionMultiplier = Mathf.Max(1f, lockOnSelectionMultiplier);
    }

}
