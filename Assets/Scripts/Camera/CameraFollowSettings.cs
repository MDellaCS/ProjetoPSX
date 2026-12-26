using UnityEngine;

[CreateAssetMenu(menuName = "Projeto PSX/Settings/CameraFollowSettings", fileName = "CameraFollowSettings") ]
public sealed class CameraFollowSettings : ScriptableObject
{
    [Tooltip("Porcentagem da altura real do Character Controller somada ao seu centro. Por exemplo, 10 desloca o alvo para cima em 10% da altura do player.")]
    [Range(-100f, 100f)] public float targetHeightOffsetPercent;
    [Tooltip("Prioridade da camera de gameplay perante outras cameras Cinemachine. Valores maiores vencem.")]
    public int gameplayCameraPriority = 10;
    [Tooltip("Graus de rotacao lateral por unidade de movimento do mouse quando a camera esta livre e sem lock-on.")]
    [Min(0f)] public float horizontalMouseSensitivity = .05f;
    [Tooltip("Velocidade maxima de rotacao lateral, em graus por segundo, ao inclinar o analogico direito na camera livre sem lock-on.")]
    [Min(0f)] public float gamepadLookSpeed = 180f;
    [Tooltip("Prende o cursor ao iniciar. Escape libera e clique esquerdo prende novamente.")]
    public bool lockCursorOnStart = true;
    [Tooltip("Tempo aproximado para a camera acompanhar o centro do player. Valores menores respondem mais rapido.")]
    [Min(0f)] public float followSmoothTime = .08f;
    [Tooltip("Distancia instantanea tratada como teleporte, removendo o atraso da suavizacao.")]
    [Min(0f)] public float teleportSnapDistance = 12f;
    [Tooltip("Margem padrao de saida das zonas de camera, em metros. Cada Camera Trigger pode substitui-la; valor zero no trigger usa este padrao.")]
    [Min(0f)] public float cameraTriggerExitPaddingDistance = 6f;
    [Tooltip("Camadas exclusivas do cenario capazes de empurrar a camera. Use uma layer CameraObstacle e nao inclua Player nem Enemy.")]
    public LayerMask cinemachineCollisionLayers;
    [Tooltip("Raio usado pelo Cinemachine para impedir que a camera atravesse paredes.")]
    [Min(.01f)] public float collisionRadius = .2f;
    [Tooltip("Tempo para aproximar a camera quando uma parede bloqueia sua posicao.")]
    [Min(0f)] public float collisionInSmoothTime = .03f;
    [Tooltip("Tempo para a camera voltar para longe depois que a parede deixa de bloquear.")]
    [Min(0f)] public float collisionOutSmoothTime = .25f;
}
