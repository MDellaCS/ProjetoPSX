using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Systems/GroundEntitySeparationSystem", fileName = "GroundEntitySeparationSystemSettings")]
public sealed class GroundEntitySeparationSystemSettings : ScriptableObject
{
    [Header("Separacao de Entidades Terrestres")]
    [Tooltip("Espaco horizontal extra, em unidades do mundo, mantido entre as capsulas do player e dos inimigos terrestres.")]
    [Min(0f)] [SerializeField] internal float horizontalClearance = .06f;
    [Tooltip("Velocidade maxima, por entidade, usada para desfazer uma sobreposicao. Mantem a correcao como um empurrao em vez de teletransportar os corpos.")]
    [Min(0f)] [SerializeField] internal float separationSpeed = 6f;
    [Tooltip("Quantidade de passagens por frame. Mais passagens resolvem grupos comprimidos com maior firmeza, mas custam mais processamento.")]
    [Range(1, 8)] [SerializeField] internal int resolutionIterations = 3;
    [Tooltip("Margem vertical usada para reconhecer uma entidade apoiada sobre outra. Ela remove o empilhamento sem empurrar entidades que apenas passam muito acima.")]
    [Min(0f)] [SerializeField] internal float verticalContactTolerance = .3f;

    [Header("Deslizamento sobre a cabeca (domo)")]
    [Tooltip("Velocidade horizontal minima, em m/s, com que uma entidade que cai sobre a cabeca de outra e empurrada para fora do domo. Garante que ela nunca fique em equilibrio no topo.")]
    [Min(0f)] [SerializeField] internal float domeSlideSpeed = 5f;
    [Tooltip("Velocidade maxima de queda, em m/s, mantida enquanto a entidade desliza pelo domo. Evita atravessar a cabeca de outra entidade em quedas muito rapidas.")]
    [Min(0f)] [SerializeField] internal float domeMaxFallSpeed = 6f;
    [Tooltip("Fracao do deslize horizontal aplicada, no sentido oposto, a entidade de baixo. Impede que a de cima fique presa quando esta encostada em uma parede.")]
    [Range(0f, 1f)] [SerializeField] internal float domeLowerPushShare = .25f;

}
