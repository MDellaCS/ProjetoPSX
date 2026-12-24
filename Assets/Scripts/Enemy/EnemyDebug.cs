using UnityEngine;

/// <summary>Dados do inimigo para F3 e visualizacao das hitboxes.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class EnemyDebug : MonoBehaviour
{
    private static GUIStyle aggressionStyle;
    private static GUIStyle aggressionShadowStyle;
    private static GUIStyle leadArrowStyle;

    private EnemyBase owner;
    private EnemyDecisions brain;
    private EnemyAttackController attacks;
    private EnemyMovement movement;
    private EnemyHealth health;
    private CharacterController characterController;

    internal void Initialize(EnemyBase enemy, EnemyDecisions enemyDecisions,
        EnemyAttackController attackController, EnemyMovement locomotion,
        EnemyHealth enemyHealth)
    {
        owner = enemy;
        brain = enemyDecisions;
        attacks = attackController;
        movement = locomotion;
        health = enemyHealth;
        characterController = GetComponent<CharacterController>();
    }

    private void OnGUI()
    {
        if (!Application.isPlaying || !DebugGizmoSettings.Enabled(DebugGizmoGroup.EnemyAggression) ||
            owner == null || owner.IsDead || brain == null)
        {
            return;
        }

        Camera gameCamera = Camera.main;
        if (gameCamera == null)
            return;

        Vector3 headPosition = characterController != null
            ? new Vector3(characterController.bounds.center.x,
                characterController.bounds.max.y + .35f,
                characterController.bounds.center.z)
            : transform.position + Vector3.up * 2f;
        Vector3 screenPosition = gameCamera.WorldToScreenPoint(headPosition);
        if (screenPosition.z <= 0f)
            return;

        EnsureWorldDebugStyles();
        const float width = 260f;
        float clipLeft = PlayerDebugToolkitHUD.BeginWorldDebugClip();
        float x = screenPosition.x - clipLeft - width * .5f;
        float y = Screen.height - screenPosition.y;
        string realAggressionText =
            "\u2694 REAL " + brain.CurrentAggressionPercent.ToString("0.0") + "%";
        string effectiveAggressionText =
            "\u26A1 EFETIVA " + brain.EffectiveAggressionPercent.ToString("0.0") + "%";
        string directorWeightText = "\u2696 PESO " +
            EnemyDirector.GetAssignedWeight(owner).ToString("0.#");

        int previousDepth = GUI.depth;
        Color previousColor = GUI.color;
        GUI.depth = -110;

        Rect realAggressionRect = new Rect(x, y, width, 38f);
        Rect effectiveAggressionRect = new Rect(x, y + 31f, width, 38f);
        Rect directorWeightRect = new Rect(x, y + 62f, width, 38f);
        DrawWorldDebugText(realAggressionRect, realAggressionText,
            Color.white);
        DrawWorldDebugText(effectiveAggressionRect, effectiveAggressionText,
            new Color(.3f, .9f, 1f, 1f));
        DrawWorldDebugText(directorWeightRect, directorWeightText,
            new Color(1f, .82f, .3f, 1f));

        if (EnemyDirector.IsLeadEnemy(owner))
        {
            GUI.color = new Color(1f, .8f, .1f, 1f);
            GUI.Label(new Rect(x, y - 46f, width, 48f), "â–¼",
                leadArrowStyle);
        }

        GUI.color = previousColor;
        GUI.depth = previousDepth;
        PlayerDebugToolkitHUD.EndWorldDebugClip(clipLeft);
    }

    private static void DrawWorldDebugText(Rect rect, string text, Color color)
    {
        GUI.color = Color.black;
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width, rect.height), text, aggressionShadowStyle);
        GUI.color = color;
        GUI.Label(rect, text, aggressionStyle);
    }

    private static void EnsureWorldDebugStyles()
    {
        if (aggressionStyle != null)
            return;

        aggressionStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            font = DamageNumberSettings.Instance.Style.font,
            fontStyle = FontStyle.Bold,
            fontSize = 24
        };
        aggressionShadowStyle = new GUIStyle(aggressionStyle);
        leadArrowStyle = new GUIStyle(aggressionStyle)
        {
            fontSize = 38
        };
    }

    public void DrawGizmos()
    {
        if (!Application.isPlaying || !DebugGizmoSettings.Enabled(DebugGizmoGroup.EnemyDistance))
            return;
        if (brain == null || attacks == null)
            return;

        DrawPlayerFarAggressionDistance();

        // As formas ativas sao desenhadas pelo EnemyAttackHitboxController.
    }

    /// <summary>
    /// Mostra a leitura espacial do modificador "Player Far": verde dentro
    /// do alcance configurado e laranja depois dele. Gizmos nao possuem
    /// espessura, por isso cada trecho e desenhado em linhas paralelas.
    /// </summary>
    private void DrawPlayerFarAggressionDistance()
    {
        if (brain.Target == null)
            return;

        Vector3 enemyCenter = characterController != null
            ? characterController.bounds.center
            : transform.position;
        PlayerCharacterController playerController =
            brain.Target.GetComponent<PlayerCharacterController>();
        Vector3 playerCenter = playerController != null
            ? playerController.bounds.center
            : brain.Target.position;
        Vector3 horizontal = playerCenter - enemyCenter;
        horizontal.y = 0f;
        float distance = horizontal.magnitude;
        if (distance <= .001f)
            return;

        float greenFraction = Mathf.Clamp01(
            brain.PlayerFarAggressionDistance / distance);
        Vector3 split = Vector3.Lerp(enemyCenter, playerCenter, greenFraction);
        DrawThickGizmoLine(enemyCenter, split, new Color(.15f, 1f, .2f, .95f));
        if (greenFraction < 1f)
            DrawThickGizmoLine(split, playerCenter,
                new Color(1f, .45f, .05f, .95f));
    }

    private static void DrawThickGizmoLine(Vector3 from, Vector3 to,
        Color color)
    {
        Vector3 direction = to - from;
        if (direction.sqrMagnitude <= .000001f)
            return;

        Vector3 side = Vector3.Cross(direction.normalized, Vector3.up);
        if (side.sqrMagnitude <= .000001f)
            side = Vector3.right;
        side.Normalize();
        const float halfThickness = .035f;
        Gizmos.color = color;
        Gizmos.DrawLine(from, to);
        Gizmos.DrawLine(from + side * halfThickness, to + side * halfThickness);
        Gizmos.DrawLine(from - side * halfThickness, to - side * halfThickness);
    }

    public string GetStatusText()
    {
        if (brain == null || attacks == null || movement == null || health == null)
            return "Enemy: aguardando inicializacao";

        EnemyAttackDefinition attack = attacks.CurrentAttack?.Definition;
        string attackName = attack != null ? attack.attackId : "-";
        EnemyAttackRuntime runtime = attacks.CurrentAttack;
        string timings = runtime != null
            ? runtime.WindupDuration.ToString("0.00") + " / " +
                runtime.ActiveDuration.ToString("0.00") + " / " +
                runtime.RecoveryDuration.ToString("0.00")
            : "-";
        string status = movement.IsLaunchedForwards ? "LAUNCHED FORWARDS" :
            movement.IsLaunched ? "LAUNCHED" :
            "GROUND";
        string cameraStatus = brain.IsCameraVisible ? "VISIBLE" : "HIDDEN";
        return owner.GetType().Name + "\n" +
            "HP: " + health.CurrentHealth + " / " + health.MaxHealth +
            "   POISE: " + Mathf.CeilToInt(health.CurrentPoise) +
                " / " + health.MaxPoise + "\n" +
            "STATE: " + owner.CurrentState + "   " + status +
                (brain.IsTacticalIdle
                    ? "   PAUSE: " + brain.TacticalIdleRemaining.ToString("0.00") + "s"
                    : string.Empty) + "\n" +
            "AGGRO: " + brain.CurrentAggressionPercent.ToString("0.0") +
                "% (" + brain.CurrentAggressionVelocity.ToString("+0.0;-0.0;0.0") +
                "/s)\n" +
            "DIRECTOR: " + EnemyDirector.GetRoleLabel(owner) +
                "   WEIGHT: " +
                EnemyDirector.GetAssignedWeight(owner).ToString("0.#") +
                "   BUDGET: " +
                EnemyDirector.GetCurrentLeadWeight().ToString("0.#") +
                " / " + EnemyDirector.GetMaximumLeadWeight().ToString("0.#") +
                "\n" +
                "   EFFECTIVE AGGRO: " +
                brain.EffectiveAggressionPercent.ToString("0.0") + "%\n" +
            "MOOD: " + brain.AggressionChangeTimer.ToString("0.00") +
                "s   BACK: " + (brain.IsPlayerBackTurned ? "YES" : "NO") + "\n" +
            "CAMERA: " + cameraStatus + "\n" +
            "COMMIT: " + brain.CommitmentTimer.ToString("0.00") +
                "s   CD: " + brain.CommitmentCooldownTimer.ToString("0.00") + "s\n" +
            "GROUP: " + (brain.UsesCohesiveGroupPositioning ? "COHESIVE" : "CLASSIC") +
                "   SEP: " + brain.GroupSeparationRadius.ToString("0.0") +
                "/" + brain.GroupSeparationStrength.ToString("0.00") +
                "   ORBIT: " + brain.PreferredOrbitDistance.ToString("0.0") +
                " / " + brain.OrbitStrength.ToString("0.00") +
                "   DIR: " + (brain.OrbitDirection >= 0f ? "CW" : "CCW") +
                " / " + brain.OrbitChangeInterval.ToString("0.0") + "s" +
                "   REPOS: " + brain.RepositionChancePercent.ToString("0") + "%\n" +
            "MOVE SLOW/STANDARD/FAST: " + movement.SlowSpeed.ToString("0.00") + "/" +
                movement.StandardSpeed.ToString("0.00") + "/" +
                movement.FastSpeed.ToString("0.00") +
                "\n" +
            "ATTACK: " + attackName + "\n" +
            "W/A/R: " + timings + "\n" +
            "TARGET: " + (brain.Target != null ? brain.Target.name : "None");
    }
}

