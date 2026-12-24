using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
internal static class WorldDistanceGridEditor
{
    private const string SettingsPath = "World/WorldDistanceGridSettings";
    private static WorldDistanceGridSettings settings;

    static WorldDistanceGridEditor() => SceneView.duringSceneGui += DrawGrid;

    private static void DrawGrid(SceneView sceneView)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (settings == null) settings = Resources.Load<WorldDistanceGridSettings>(SettingsPath);
        if (settings == null) return;

        Vector3 center = new Vector3(0f, settings.Height, 0f);
        float extent = settings.Extent;
        DrawSpacing(center, extent, settings.FarSpacing, settings.FarColor);
        DrawSpacing(center, extent, settings.NearSpacing, settings.NearColor);
    }

    private static void DrawSpacing(Vector3 center, float extent, float spacing, Color color)
    {
        Handles.color = color;
        int count = Mathf.Min(Mathf.CeilToInt(extent / spacing), 500);
        for (int i = -count; i <= count; i++)
        {
            float offset = i * spacing;
            Handles.DrawLine(center + new Vector3(offset, 0f, -extent), center + new Vector3(offset, 0f, extent));
            Handles.DrawLine(center + new Vector3(-extent, 0f, offset), center + new Vector3(extent, 0f, offset));
        }
    }
}

