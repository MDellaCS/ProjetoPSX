using System;
using System.Collections.Generic;
using UnityEngine;

public enum PlayerAttackInput
{
    [InspectorName("Left Click")]
    Light,
    [InspectorName("Right Click")]
    Heavy
}

[Serializable]
public class PlayerMoveTransition
{
    [Tooltip("Botao que escolhe esta transicao.")]
    public PlayerAttackInput input;
    [Tooltip("ID do Node de destino.")]
    public string targetNodeId;
    [Tooltip("Exige que o mesmo clique que iniciou o ataque atual continue pressionado ate esta transicao. Cada clique so pode selecionar uma transicao segurada.")]
    public bool requiresHeldInput;
    [Tooltip("Exige que ao menos um Strike tenha conectado em um inimigo.")]
    public bool requiresHitConfirm;
}

[Serializable]
public class PlayerTransitionTimingSettings
{
    [Tooltip("Tempo minimo desde o fim do Windup antes de aceitar uma transicao desta categoria.")]
    [Min(0f)] public float minimumDelayAfterWindup;
    [Tooltip("Janela total, contada a partir do fim do Windup, em que uma transicao desta categoria pode ser iniciada.")]
    [Min(0f)] public float continuationWindow = .5f;
}

[Serializable]
public class PlayerMoveNode
{
    [Tooltip("ID estavel usado pelas Entries e Transitions.")]
    public string nodeId;
    [Tooltip("Ataque executado ao entrar neste Node.")]
    public PlayerAttackDefinition attack;
    [Tooltip("Caminhos disponiveis a partir deste Node.")]
    public List<PlayerMoveTransition> transitions = new();
}

[Serializable]
public class PlayerMovesetEntry
{
    [Tooltip("Input que inicia esta rota quando nenhum Node esta sendo continuado.")]
    public PlayerAttackInput input;
    [Tooltip("Contexto necessario para esta entrada.")]
    public PlayerAttackContext context = PlayerAttackContext.Ground;
    [Tooltip("ID do primeiro Node da rota.")]
    public string targetNodeId;
}

[CreateAssetMenu(
    fileName = "PlayerMoveset",
    menuName = "Projeto PSX/Player/Moveset Definition")]
public sealed class PlayerMovesetDefinition : ScriptableObject
{
    [Tooltip("Nome curto exibido no F3 para identificar este moveset durante os testes.")]
    public string displayName = "Moveset";
    [Tooltip("Perfil de enquadramento usado pela camera enquanto este moveset estiver ativo. Sem perfil, a camera usa seus valores padrao.")]
    [SerializeField] private CameraFollowProfile cameraFollowProfile;
    public CameraFollowProfile CameraFollowProfile => cameraFollowProfile;
    [Tooltip("Duracao da transicao da camera ao entrar neste moveset, em segundos. Zero aplica o perfil instantaneamente.")]
    [Min(0f)] [SerializeField] private float cameraProfileTransitionDuration = .35f;
    public float CameraProfileTransitionDuration => cameraProfileTransitionDuration;
    [Tooltip("Ponto do ataque de troca, de 0% a 100%, em que a camera comeca a transicao para este moveset. 100% espera o fim do ataque.")]
    [Range(0f, 100f)] [SerializeField] private float cameraProfileTransitionStartPercent = 100f;
    public float CameraProfileTransitionStartPercent => cameraProfileTransitionStartPercent;
    [Tooltip("Perfil de luz local do jogador enquanto este moveset estiver ativo. Sem perfil, o jogador nao emite luz local.")]
    [SerializeField] private LocalLightProfile lightProfile;
    public LocalLightProfile LightProfile => lightProfile;
    [Tooltip("Substitui o Heat global por Health neste moveset e desativa o pity mechanic, como no modo Human.")]
    public bool usesHealthInsteadOfHeat;
    [Tooltip("Formato do aumento de dano dos ataques Heavy conforme os notches de Heat gastos.")]
    public PlayerHeat.DamageScalingMode dealtDamageScaling = PlayerHeat.DamageScalingMode.Linear;
    [Tooltip("Coeficiente do aumento de dano Heavy por notch de Heat, segundo o formato escolhido.")]
    [Min(0f)] public float damageMultiplierPerNotch = .5f;
    [Tooltip("Multiplicador global do poise de ataques Heavy deste moveset, antes do bonus por notch.")]
    [Min(0f)] public float heavyPoiseMultiplier = 1f;
    [Tooltip("Curva que multiplica o poise Heavy conforme os notches de Heat gastos. X representa notches; Y multiplica o poise.")]
    public AnimationCurve heavyPoiseByHeatNotch = AnimationCurve.Linear(0f, 1f, 10f, 1f);
    [Tooltip("Heat gerado por cada ponto de dano causado por ataques leves deste moveset marcados para gerar Heat.")]
    [Min(0f)] public float heatGeneratedPerDamageDealt = .3f;
    [Tooltip("Ataque executado automaticamente durante o slide deste moveset. Vazio deixa o slide sem ataque.")]
    public PlayerAttackDefinition slideAttack;
    [Tooltip("Ataque com dano e hitbox executado ao trocar para outra arma a partir deste moveset. A troca de moveset ocorre assim que o ataque comeca.")]
    [SerializeField] private PlayerAttackDefinition weaponSwitchAttack;
    public PlayerAttackDefinition WeaponSwitchAttack => weaponSwitchAttack;

    [Tooltip("Faz os cliques direitos usarem o mesmo grafo de combo dos cliques esquerdos, escolhendo a versao Heavy a cada golpe e gastando Heat proporcional ao dano base.")]
    [SerializeField] private bool heavyInputUsesLightComboGraph;
    public bool HeavyInputUsesLightComboGraph => heavyInputUsesLightComboGraph;
    [Tooltip("Multiplicador do Heat gasto por dano base nos golpes iniciados pelo clique direito. 1 gasta ate o dano base; 0 nao gasta Heat.")]
    [Min(0f)] public float heavyInputHeatCostMultiplier = 1f;
    [Tooltip("Multiplicador da velocidade de caminhada base do PlayerMovement para este moveset. 1 mantem a velocidade base; valores menores ou maiores ajustam apenas este moveset.")]
    [Min(0f)] public float movementSpeedMultiplier = 1f;
    [Tooltip("Multiplicador da aceleracao base do PlayerMovement para este moveset. 1 mantem a aceleracao base; valores maiores fazem a velocidade responder mais rapido ao comando.")]
    [Min(0f)] public float accelerationMultiplier = 1f;
    [Tooltip("Multiplicador da desaceleracao ao soltar o comando de movimento para este moveset. 1 mantem o valor base; valores maiores param o jogador mais rapido.")]
    [Min(0f)] public float releaseDecelerationMultiplier = 1f;
    [Tooltip("Multiplicador da desaceleracao ao inverter a direcao para este moveset. 1 mantem o valor base; valores maiores permitem inverter o movimento mais rapido.")]
    [Min(0f)] public float reverseDecelerationMultiplier = 1f;
    [Tooltip("Multiplicador da desaceleracao do momentum para este moveset. 1 mantem o valor base; valores maiores reduzem o momentum mais rapido.")]
    [Min(0f)] public float momentumDecelerationMultiplier = 1f;
    [Tooltip("Multiplicador da velocidade de rotacao base do PlayerMovement para este moveset. 1 mantem a velocidade base; valores menores ou maiores ajustam apenas este moveset.")]
    [Min(0f)] public float rotationSpeedMultiplier = 1f;
    [Tooltip("Multiplicador da gravidade base do PlayerMovement para este moveset. 1 mantem a gravidade base; valores menores ou maiores ajustam a queda e a duracao do salto.")]
    [Min(0f)] public float gravityMultiplier = 1f;
    [Tooltip("Permite iniciar dash no chao ou no ar. Quando desativado, o input de dash nao inicia nem cancela ataques para executar um dash.")]
    public bool allowDash = true;
    [Tooltip("Permite um segundo pulo no ar. Desativado, o jogador só pode pular uma vez antes de tocar o chão.")]
    public bool allowAirJump = true;
    [Tooltip("Permite que o jogador execute a acao de pulo enquanto este moveset estiver ativo, inclusive durante ataques.")]
    public bool allowJump = true;
    [Tooltip("Permite iniciar um dash enquanto o jogador está no ar.")]
    public bool allowAirDash = true;
    [Tooltip("Multiplica a altura global do pulo configurada no PlayerMovement. 1 mantem a altura global; valores maiores ou menores ajustam este moveset.")]
    [Min(0f)] public float jumpHeightMultiplier = 1f;
    [Tooltip("Multiplica a janela global em que segurar o pulo reduz a gravidade, configurada no PlayerMovement. 1 mantem a janela global; valores maiores ou menores alteram quanto segurar pode estender o salto neste moveset.")]
    [Min(.01f)] public float jumpDurationMultiplier = 1f;
    [Tooltip("Impulso horizontal fixo aplicado pelo dash, em unidades por segundo. Soma-se ao momentum atual do jogador.")]
    [Min(0f)] public float dashImpulse = 12.8f;
    [Tooltip("Tempo, em segundos, até o próximo dash poder ser iniciado.")]
    [Min(0f)] public float dashCooldown = 1.3f;

    [Tooltip("Porcentagem da velocidade normal disponivel ao caminhar durante ataques que permitem movimento. Zero impede o movimento por comando; 100 usa a velocidade normal.")]
    [Range(0f, 100f)] public float attackMovementSpeedPercent = 50f;
    [Tooltip("Multiplica a distancia dos ataques normais e do grapple deste moveset. 1 preserva as distancias dos ataques; 2 dobra e 0 impede o deslocamento. Slide e efeitos externos mantem suas regras.")]
    [Min(0f)] public float attackMovementDistanceMultiplier = 1f;

    [Tooltip("Velocidade global de giro dos ataques leves durante Windup + Active, em graus por segundo. Zero impede o giro.")]
    [Min(0f)] public float lightWindupActiveRotationSpeed = 1500f;
    [Tooltip("Velocidade global de giro dos ataques pesados durante Windup + Active, em graus por segundo. Zero impede o giro.")]
    [Min(0f)] public float heavyWindupActiveRotationSpeed = 1500f;

    [Tooltip("Tempo minimo que o clique original precisa permanecer pressionado para habilitar uma transicao marcada como Held Input. Soltar o botao invalida essa branch.")]
    [Min(0f)] public float heldAttackBranchThreshold = .18f;

    [Tooltip("Tempo maximo em segundos apos o fim da fase Active para manter a sequencia, inclusive durante Recovery. Zero encerra imediatamente; continuacoes ja enfileiradas sao preservadas.")]
    [Min(0f)] public float comboResetDelay = 1f;

    [Tooltip("Tempos de transicao compartilhados por todos os ataques leves.")]
    public PlayerTransitionTimingSettings lightTransitionTiming = new();
    [Tooltip("Tempos de transicao compartilhados por todos os ataques pesados.")]
    public PlayerTransitionTimingSettings heavyTransitionTiming = new();

    [Tooltip("Raio global da linha de colisao criada entre o centro do player e a hitbox de ataques com Extended Arm Hitbox. Representa metade da grossura total.")]
    [Min(.01f)] public float extendedArmHitboxRadius = .25f;
    [Tooltip("Deslocamento vertical global do ponto inicial da linha Extended Arm Hitbox em relação ao centro do jogador. Aplica-se a todos os ataques deste moveset que usam essa extensão.")]
    public float extendedArmHitboxHeightOffset;
    [Tooltip("Percentual do dano aplicado quando apenas a hitbox extendida acerta. A hitbox propria do ataque sempre tem prioridade.")]
    [SerializeField, Range(0f, 100f)] private float extendedArmHitboxDamagePercent = 100f;
    public float ExtendedArmHitboxDamagePercent => extendedArmHitboxDamagePercent;

    [Tooltip("Regras de cancelamento compartilhadas por todos os ataques leves deste moveset.")]
    public List<PlayerAttackCancelRule> lightCancelRules = CreateLightCancelRules();
    [Tooltip("Regras de cancelamento compartilhadas por todos os ataques pesados deste moveset.")]
    public List<PlayerAttackCancelRule> heavyCancelRules = CreateHeavyCancelRules();

    [Tooltip("Entradas contextuais para iniciar ataques fora de uma sequencia.")]
    public List<PlayerMovesetEntry> entries = new();
    [Tooltip("Nodes e transicoes que formam todas as rotas do moveset.")]
    public List<PlayerMoveNode> nodes = new();

    public PlayerMoveNode FindNode(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId))
            return null;
        return nodes.Find(node => node != null && node.nodeId == nodeId);
    }

    public static PlayerMoveTransition FindTransition(
        List<PlayerMoveTransition> transitions, PlayerAttackInput input,
        bool requiresHeldInput)
    {
        if (transitions == null)
            return null;
        foreach (PlayerMoveTransition transition in transitions)
            if (transition != null && transition.input == input &&
                transition.requiresHeldInput == requiresHeldInput)
                return transition;
        return null;
    }

    public List<PlayerAttackCancelRule> GetCancelRules(PlayerAttackKind kind) =>
        kind == PlayerAttackKind.Heavy ? heavyCancelRules : lightCancelRules;

    public float GetWindupActiveRotationSpeed(PlayerAttackKind kind) =>
        kind == PlayerAttackKind.Heavy
            ? heavyWindupActiveRotationSpeed
            : lightWindupActiveRotationSpeed;

    public PlayerTransitionTimingSettings GetTransitionTiming(
        PlayerAttackKind kind) => kind == PlayerAttackKind.Heavy
            ? heavyTransitionTiming
            : lightTransitionTiming;

    private static List<PlayerAttackCancelRule> CreateLightCancelRules() => new()
    {
        CreateRule(PlayerAttackCancelAction.Jump,
            PlayerAttackCancelPhases.Active | PlayerAttackCancelPhases.Recovery, true),
        CreateRule(PlayerAttackCancelAction.Dash,
            PlayerAttackCancelPhases.Active | PlayerAttackCancelPhases.Recovery, true),
        CreateRule(PlayerAttackCancelAction.HeavyAttack,
            PlayerAttackCancelPhases.All, false),
        CreateRule(PlayerAttackCancelAction.RevolverShot,
            PlayerAttackCancelPhases.All, false)
    };

    private static List<PlayerAttackCancelRule> CreateHeavyCancelRules() => new()
    {
        CreateRule(PlayerAttackCancelAction.Jump,
            PlayerAttackCancelPhases.Active | PlayerAttackCancelPhases.Recovery, true),
        CreateRule(PlayerAttackCancelAction.Dash,
            PlayerAttackCancelPhases.Active | PlayerAttackCancelPhases.Recovery, true),
        CreateRule(PlayerAttackCancelAction.RevolverShot,
            PlayerAttackCancelPhases.All, false)
    };

    private static PlayerAttackCancelRule CreateRule(PlayerAttackCancelAction action,
        PlayerAttackCancelPhases phases, bool finishActive) => new()
    {
        action = action,
        allowedPhases = phases,
        finishActiveBeforeCancelling = finishActive
    };
}

public static class PlayerHeldBranchRules
{
    public static bool IsEligible(int originalPressSequence,
        int latestPressSequence, bool buttonStillHeld, bool alreadyConsumed,
        float heldDuration, float requiredDuration) =>
        originalPressSequence > 0 &&
        originalPressSequence == latestPressSequence &&
        buttonStillHeld &&
        !alreadyConsumed &&
        heldDuration >= Mathf.Max(0f, requiredDuration);
}
