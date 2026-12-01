using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Player/Settings/Lock On Spotlight", fileName = "PlayerLockOnSpotlightSettings")]
public sealed class PlayerLockOnSpotlightSettings : ScriptableObject
{
    [Tooltip("Tempo, em segundos, da troca de alvo e do movimento de antecipacao da luz. Zero responde imediatamente.")]
    [Min(0f)] public float transitionDuration = .3f;
    [Tooltip("Curva da troca de alvo: tempo de 0 a 1; valores acima de 1 ultrapassam o alvo. Termine em 1 para evitar saltos.")]
    public AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Tempo de entrada e saida da luz e do escurecimento, em segundos.")]
    [Min(0f)] public float fadeDuration = .2f;
    [Tooltip("Atraso suavizado, em segundos, para a luz acompanhar o movimento do inimigo. Zero acompanha imediatamente.")]
    [Min(0f)] public float followDelay = .15f;
    [Tooltip("Desvio maximo aproximado da luz em cada eixo horizontal, em metros. Zero remove a imprecisao.")]
    [Min(0f)] public float imprecisionAmplitude = .12f;
    [Tooltip("Rapidez da variacao suave e irregular da luz. Zero desativa a variacao.")]
    [Min(0f)] public float imprecisionFrequency = .8f;
    [Tooltip("Distancia maxima, em metros, que a luz se desloca na direcao do comando de troca antes de atingir o limiar.")]
    [Min(0f)] public float switchPreviewDistance = .8f;
    [Tooltip("Cor da luz e do cone visivel sobre o alvo.")]
    public Color lightColor = Color.red;
    [Tooltip("Intensidade da luz projetada sobre os objetos.")]
    [Min(0f)] public float lightIntensity = 3f;
    [Tooltip("Altura da origem da luz acima do ponto de mira do inimigo, em metros.")]
    [Min(.1f)] public float lightHeight = 6f;
    [Tooltip("Alcance da luz a partir de sua origem, em metros.")]
    [Min(.1f)] public float lightRange = 12f;
    [Tooltip("Abertura total do cone de luz, em graus.")]
    [Range(1f, 170f)] public float coneAngle = 40f;
    [Tooltip("Opacidade do feixe de luz visivel no ar. Zero deixa o feixe invisivel.")]
    [Range(0f, 1f)] public float beamOpacity = .12f;
    [Tooltip("Quanto o restante da cena escurece durante o foco. Zero desativa o escurecimento.")]
    [Range(0f, 1f)] public float darkness = .55f;
    [Tooltip("Largura da transicao suave entre a area iluminada e o restante da cena, em metros.")]
    [Min(.01f)] public float edgeSoftness = .8f;
}
