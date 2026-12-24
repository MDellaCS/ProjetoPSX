using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
internal static class PlayerFlatGroundCheck
{
    private const string ReportPath = "Library/PlayerFlatGroundCheck.txt";
    private const int RequiredGroundedFrames = 15;
    private const int MovementFrames = 90;
    private static int lastFrame = -1;
    private static int groundedFrames;
    private static int movementFrames;
    private static int blockedFrames;
    private static Vector3 startPosition;
    private static float maximumVerticalDrift;

    static PlayerFlatGroundCheck()
    {
        EditorApplication.delayCall += Begin;
    }

    private static void Begin()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.isDirty ||
            !activeScene.path.EndsWith("0. Bootstrap.unity"))
        {
            Finish("ABORTED: active scene was not a clean Bootstrap scene.");
            return;
        }

        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || Time.frameCount == lastFrame)
            return;
        lastFrame = Time.frameCount;

        PlayerCharacterController controller = null;
        foreach (PlayerCharacterController candidate in
            Object.FindObjectsByType<PlayerCharacterController>())
        {
            if (candidate.GetComponent<PlayerHealth>() == null)
                continue;
            controller = candidate;
            break;
        }

        if (controller == null)
            return;

        if (groundedFrames < RequiredGroundedFrames)
        {
            groundedFrames = controller.isGrounded ? groundedFrames + 1 : 0;
            if (groundedFrames == RequiredGroundedFrames)
            {
                startPosition = controller.transform.position;
                maximumVerticalDrift = 0f;
            }
            return;
        }

        Vector3 before = controller.transform.position;
        controller.Move(Vector3.right * .01f);
        Vector3 after = controller.transform.position;
        if (new Vector2(after.x - before.x, after.z - before.z).magnitude < .0005f)
            blockedFrames++;
        maximumVerticalDrift = Mathf.Max(maximumVerticalDrift,
            Mathf.Abs(after.y - startPosition.y));
        movementFrames++;
        if (movementFrames < MovementFrames)
            return;

        float horizontalDistance = Vector2.Distance(
            new Vector2(startPosition.x, startPosition.z),
            new Vector2(after.x, after.z));
        Finish($"horizontal={horizontalDistance:F3}; verticalDrift={maximumVerticalDrift:F3}; grounded={controller.isGrounded}; blockedFrames={blockedFrames}/{MovementFrames}");
    }

    private static void Finish(string result)
    {
        File.WriteAllText(ReportPath, result);
        Debug.Log("Player flat ground check: " + result);
        EditorApplication.update -= Tick;
        if (EditorApplication.isPlaying)
            EditorApplication.isPlaying = false;
        if (Application.isBatchMode)
            EditorApplication.Exit(0);
    }
}

