using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public partial class PlayerMovement
{
    private const bool PlayerJumpHeightCollectionEnabled = false;

    private enum PlayerJumpHeightKind
    {
        SingleJump,
        DoubleJump
    }

    private bool playerJumpHeightLogActive;
    private bool playerJumpHeightLogHasSecondJump;
    private bool playerJumpHeightLogInterrupted;
    private float playerJumpHeightLogStartY;
    private float playerJumpHeightLogPeakY;
    private float playerJumpHeightLogSecondJumpY;
    private float playerJumpHeightLogSecondPeakY;
    private float playerJumpHeightLogStartTime;
    private float playerJumpHeightLogSecondJumpTime;
    private float playerJumpHeightLogPeakTime;
    private PlayerJumpHeightKind playerJumpHeightLogKind;

    private void BeginPlayerJumpHeightLog(PlayerJumpHeightKind kind)
    {
        if (!PlayerJumpHeightCollectionEnabled || !Debug.isDebugBuild)
            return;

        if (playerJumpHeightLogActive)
            CompletePlayerJumpHeightLog(true);

        playerJumpHeightLogActive = true;
        playerJumpHeightLogHasSecondJump = false;
        playerJumpHeightLogInterrupted = false;
        playerJumpHeightLogKind = kind;
        playerJumpHeightLogStartY = transform.position.y;
        playerJumpHeightLogPeakY = playerJumpHeightLogStartY;
        playerJumpHeightLogSecondJumpY = playerJumpHeightLogStartY;
        playerJumpHeightLogSecondPeakY = playerJumpHeightLogStartY;
        playerJumpHeightLogStartTime = Time.time;
        playerJumpHeightLogSecondJumpTime = 0f;
        playerJumpHeightLogPeakTime = 0f;
    }

    private void RegisterSecondJumpHeightLog()
    {
        if (!playerJumpHeightLogActive || playerJumpHeightLogHasSecondJump)
            return;

        playerJumpHeightLogHasSecondJump = true;
        playerJumpHeightLogKind = PlayerJumpHeightKind.DoubleJump;
        playerJumpHeightLogSecondJumpY = transform.position.y;
        playerJumpHeightLogSecondPeakY = playerJumpHeightLogSecondJumpY;
        playerJumpHeightLogSecondJumpTime = Time.time -
            playerJumpHeightLogStartTime;
    }

    private void SamplePlayerJumpHeightLog()
    {
        if (!PlayerJumpHeightCollectionEnabled || !playerJumpHeightLogActive)
            return;

        float currentY = transform.position.y;
        if (currentY > playerJumpHeightLogPeakY)
        {
            playerJumpHeightLogPeakY = currentY;
            playerJumpHeightLogPeakTime = Time.time -
                playerJumpHeightLogStartTime;
        }

        if (playerJumpHeightLogHasSecondJump &&
            currentY > playerJumpHeightLogSecondPeakY)
        {
            playerJumpHeightLogSecondPeakY = currentY;
        }

        if (isLaunched || isAerialDiving || (playerState != null &&
            (playerState.IsStaggered() || playerState.IsHeavyStaggered() ||
             playerState.IsDashing())))
        {
            playerJumpHeightLogInterrupted = true;
        }
    }

    private void CompletePlayerJumpHeightLog(bool interrupted = false)
    {
        if (!PlayerJumpHeightCollectionEnabled || !playerJumpHeightLogActive)
            return;

        SamplePlayerJumpHeightLog();
        playerJumpHeightLogInterrupted |= interrupted;
        float totalAirTime = Mathf.Max(0f, Time.time -
            playerJumpHeightLogStartTime);
        float height = Mathf.Max(0f,
            playerJumpHeightLogPeakY - playerJumpHeightLogStartY);
        float secondJumpRise = playerJumpHeightLogHasSecondJump
            ? Mathf.Max(0f, playerJumpHeightLogSecondPeakY -
                playerJumpHeightLogSecondJumpY)
            : 0f;

        playerJumpHeightLogActive = false;
        VerticalJumpHeightCsv.WritePlayerJump(
            playerJumpHeightLogKind.ToString(),
            gameObject.name,
            height,
            playerJumpHeightLogHasSecondJump ? secondJumpRise : (float?)null,
            playerJumpHeightLogHasSecondJump
                ? playerJumpHeightLogSecondJumpTime : (float?)null,
            playerJumpHeightLogPeakTime,
            totalAirTime,
            playerJumpHeightLogInterrupted
        );
    }
}

public static class VerticalJumpHeightCsv
{
    private const bool CollectionEnabled = false;
    private const string FileName = "vertical_jump_heights.csv";
    // Estes campos vazios permanecem para manter o cabecalho do CSV existente.
    private const string Header =
        "timestamp_utc,source,type,target,context,context_target," +
        "time_since_context_s,height_m,second_jump_rise_m," +
        "time_to_second_jump_s,time_to_peak_s,airtime_s,interrupted\n";

    public static void WritePlayerJump(string type, string target, float height,
        float? secondJumpRise, float? timeToSecondJump, float timeToPeak,
        float airtime, bool interrupted)
    {
        AppendRow("Player", type, target, string.Empty, string.Empty,
            null, height, secondJumpRise, timeToSecondJump, timeToPeak,
            airtime, interrupted);
    }

    private static void AppendRow(string source, string type, string target,
        string context, string contextTarget, float? timeSinceContext,
        float height, float? secondJumpRise, float? timeToSecondJump,
        float timeToPeak, float airtime, bool interrupted)
    {
        if (!CollectionEnabled || !Debug.isDebugBuild)
            return;

        string path = Path.Combine(Application.persistentDataPath, FileName);
        try
        {
            bool needsHeader = !File.Exists(path) || new FileInfo(path).Length == 0;
            string row = string.Join(",",
                DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                Escape(source),
                Escape(type),
                Escape(target),
                Escape(context),
                Escape(contextTarget),
                OptionalNumber(timeSinceContext),
                Number(height),
                OptionalNumber(secondJumpRise),
                OptionalNumber(timeToSecondJump),
                Number(timeToPeak),
                Number(airtime),
                interrupted ? "true" : "false"
            ) + "\n";

            using StreamWriter writer = new(path, true, new UTF8Encoding(false));
            if (needsHeader)
                writer.Write(Header);
            writer.Write(row);

            if (needsHeader)
                Debug.Log("Registro de alturas de salto: " + path);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Nao foi possivel gravar o CSV de alturas de salto: " +
                exception.Message);
        }
    }

    private static string Number(float value) =>
        value.ToString("F3", CultureInfo.InvariantCulture);

    private static string OptionalNumber(float? value) =>
        value.HasValue ? Number(value.Value) : string.Empty;

    private static string Escape(string value)
    {
        if (string.IsNullOrEmpty(value) ||
            (!value.Contains(",") && !value.Contains("\"") &&
             !value.Contains("\n") && !value.Contains("\r")))
        {
            return value ?? string.Empty;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
