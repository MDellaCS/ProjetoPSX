using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public partial class PlayerMovement
{
    // TEMPORARY DEBUG DATA: coleta pausada; preservar o CSV existente.
    private const bool JumpDistanceCollectionEnabled = false;

    private enum JumpDistanceKind
    {
        SingleJump,
        DoubleJump,
        DashJump,
        JumpThenAirDash,
        DoubleJumpThenAirDash,
        DashJumpThenAirDash
    }

    private const string JumpDistanceLogFileName = "player_jump_distances.csv";
    private const string JumpDistanceLogHeader =
        "timestamp_utc,type,takeoff_x,takeoff_y,takeoff_z,landing_x,landing_y,landing_z," +
        "forward_distance_m,max_forward_distance_m,lateral_distance_m,horizontal_distance_m," +
        "airtime_s,interrupted\n";

    private bool jumpDistanceLogActive;
    private bool jumpDistanceLogInterrupted;
    private Vector3 jumpDistanceLogStart;
    private Vector3 jumpDistanceLogForward;
    private float jumpDistanceLogMaxForward;
    private float jumpDistanceLogStartTime;
    private JumpDistanceKind jumpDistanceLogKind;

    private void BeginJumpDistanceLog(JumpDistanceKind kind)
    {
        if (!JumpDistanceCollectionEnabled || !Debug.isDebugBuild)
            return;

        Vector3 forward = DesiredDirection;
        forward.y = 0f;
        if (forward.sqrMagnitude < .0001f)
            forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < .0001f)
            forward = Vector3.forward;

        jumpDistanceLogActive = true;
        jumpDistanceLogInterrupted = false;
        jumpDistanceLogKind = kind;
        jumpDistanceLogStart = transform.position;
        jumpDistanceLogForward = forward.normalized;
        jumpDistanceLogMaxForward = 0f;
        jumpDistanceLogStartTime = Time.time;
    }

    private void MarkSecondJumpInDistanceLog()
    {
        if (!JumpDistanceCollectionEnabled || !jumpDistanceLogActive)
            return;

        jumpDistanceLogKind = jumpDistanceLogKind switch
        {
            JumpDistanceKind.JumpThenAirDash =>
                JumpDistanceKind.DoubleJumpThenAirDash,
            _ => JumpDistanceKind.DoubleJump
        };
    }

    private void MarkAirDashInDistanceLog()
    {
        if (!JumpDistanceCollectionEnabled || !jumpDistanceLogActive)
            return;

        jumpDistanceLogKind = jumpDistanceLogKind switch
        {
            JumpDistanceKind.DoubleJump =>
                JumpDistanceKind.DoubleJumpThenAirDash,
            JumpDistanceKind.DashJump =>
                JumpDistanceKind.DashJumpThenAirDash,
            _ => JumpDistanceKind.JumpThenAirDash
        };
    }

    private void SampleJumpDistanceLog()
    {
        if (!JumpDistanceCollectionEnabled || !jumpDistanceLogActive)
            return;

        Vector3 displacement = transform.position - jumpDistanceLogStart;
        displacement.y = 0f;
        float forwardDistance = Vector3.Dot(displacement, jumpDistanceLogForward);
        jumpDistanceLogMaxForward = Mathf.Max(
            jumpDistanceLogMaxForward,
            forwardDistance
        );

        if (isLaunched || (playerState != null &&
            (playerState.IsStaggered() || playerState.IsHeavyStaggered())))
        {
            jumpDistanceLogInterrupted = true;
        }
    }

    private void CompleteJumpDistanceLog()
    {
        if (!JumpDistanceCollectionEnabled || !jumpDistanceLogActive)
            return;

        Vector3 landing = transform.position;
        Vector3 displacement = landing - jumpDistanceLogStart;
        displacement.y = 0f;
        Vector3 right = Vector3.Cross(Vector3.up, jumpDistanceLogForward);
        float forwardDistance = Vector3.Dot(displacement, jumpDistanceLogForward);
        float lateralDistance = Vector3.Dot(displacement, right);
        float horizontalDistance = displacement.magnitude;
        float airtime = Mathf.Max(0f, Time.time - jumpDistanceLogStartTime);
        string row = string.Join(",",
            DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            jumpDistanceLogKind.ToString(),
            Number(jumpDistanceLogStart.x),
            Number(jumpDistanceLogStart.y),
            Number(jumpDistanceLogStart.z),
            Number(landing.x),
            Number(landing.y),
            Number(landing.z),
            Number(forwardDistance),
            Number(jumpDistanceLogMaxForward),
            Number(lateralDistance),
            Number(horizontalDistance),
            Number(airtime),
            jumpDistanceLogInterrupted ? "true" : "false"
        ) + "\n";

        jumpDistanceLogActive = false;
        AppendJumpDistanceLog(row);
    }

    private static string Number(float value) =>
        value.ToString("F3", CultureInfo.InvariantCulture);

    private static void AppendJumpDistanceLog(string row)
    {
        string path = Path.Combine(
            Application.persistentDataPath,
            JumpDistanceLogFileName
        );

        try
        {
            bool needsHeader = !File.Exists(path) || new FileInfo(path).Length == 0;
            using StreamWriter writer = new(path, true, new UTF8Encoding(false));
            if (needsHeader)
                writer.Write(JumpDistanceLogHeader);
            writer.Write(row);

            if (needsHeader)
                Debug.Log("Registro de distancias de pulo: " + path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Nao foi possivel gravar o CSV de distancias de pulo: " +
                exception.Message);
        }
    }
}
