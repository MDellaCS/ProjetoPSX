using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Systems/Combat Hitstop", fileName = "CombatHitstopSettings")]
public sealed class CombatHitstopSettings : ScriptableObject, ISerializationCallbackReceiver
{
    public enum HitstopMode { Participantes = 0, Global = 2 }
    public enum HitstopTiming { Durante, Antes }

    [Serializable]
    public struct HitstopProfile
    {
        [Tooltip("Tempo base em segundos reais da pausa no impacto. Zero desativa a pausa, a menos que haja bonus por dano.")]
        [Min(0f)] public float duration;
        [Tooltip("Aplica hitstop ao atacante. Com Timejump, sua imagem fica parada enquanto a logica continua. Ignorado no modo Global.")]
        public bool affectAttacker;
        [Tooltip("Aplica hitstop ao alvo. Com Timejump, sua imagem fica parada enquanto a logica continua. Ignorado no modo Global.")]
        public bool affectTarget;
        [Tooltip("Dano necessario para atingir o bonus maximo de duracao. Valores menores escalam o bonus proporcionalmente.")]
        [Min(1f)] public float damageForMaximumBonus;
        [Tooltip("Segundos adicionais ao atingir o dano de referencia. Zero desativa o bonus por dano.")]
        [Min(0f)] public float maximumDamageBonus;
    }

    [Header("Momento do impacto")]
    [Tooltip("Durante: dano, sons e tremor acontecem junto com o hitstop. Antes: o contato inicia o hitstop e esses efeitos sao resolvidos ao final. O bonus por dano usa o dano previsto no contato.")]
    [SerializeField] internal HitstopTiming timing = HitstopTiming.Durante;

    [Header("Modo")]
    [Tooltip("Participantes aplica o efeito apenas ao atacante e ao alvo. Global aplica o efeito a imagem ou ao tempo do jogo inteiro.")]
    [SerializeField] internal HitstopMode mode = HitstopMode.Participantes;
    [Tooltip("Ativo: congela a imagem enquanto o jogo continua e salta para o estado atual ao terminar. Desativado: pausa a simulacao conforme o modo selecionado.")]
    [SerializeField] internal bool timejump;

    public void OnBeforeSerialize() { }
    public void OnAfterDeserialize()
    {
        // O valor 1 era o antigo modo Timejump local.
        if ((int)mode == 1)
        {
            mode = HitstopMode.Participantes;
            timejump = true;
        }
    }
    [Header("Golpes leves do jogador")]
    [Tooltip("Configuracoes de hitstop ao acertar com golpes leves.")]
    [SerializeField] internal HitstopProfile lightAttack = new HitstopProfile
    {
        duration = .005f, affectAttacker = true, affectTarget = true,
        damageForMaximumBonus = 30f
    };
    [Header("Golpes pesados do jogador")]
    [Tooltip("Configuracoes de hitstop ao acertar com golpes pesados ou em impactos contra o cenario.")]
    [SerializeField] internal HitstopProfile heavyAttack = new HitstopProfile
    {
        duration = .2f, affectAttacker = true, affectTarget = true,
        damageForMaximumBonus = 30f
    };
    [Header("Dano recebido")]
    [Tooltip("Configuracoes de hitstop quando um ataque inimigo acerta o jogador.")]
    [SerializeField] internal HitstopProfile receivedDamage = new HitstopProfile
    {
        duration = .035f, affectAttacker = true, affectTarget = true,
        damageForMaximumBonus = 30f, maximumDamageBonus = .025f
    };
}
