#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Desenha texto de debug reutilizavel nas superficies dos volumes.</summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
internal static class VolumeGizmoText
{
    private const string FontPath = "Assets/TextMesh Pro/Examples & Extras/Fonts/Roboto-Bold.ttf";
    private const string ShaderPath = "Assets/Shaders/CheckpointGizmoText.shader";
    private sealed class WordMesh { public Mesh mesh; public float aspect; }
    private static readonly Dictionary<string, WordMesh> words = new();
    private static Font font;
    private static Material material;
    private static double lastDraw, lastRepaint;
    private static bool repaintSubscribed;

    public static void DrawBox(Matrix4x4 world, Vector3 center, Vector3 size, string text, Color color)
    {
        if (!Begin(text, color, out WordMesh word)) return;
        material.SetFloat("_SphereRadius", 0f);
        DrawFaces(world, center, size, word);
    }

    public static void DrawSphere(Vector3 center, float radius, string text, Color color)
    {
        if (radius <= 0f || !Begin(text, color, out WordMesh word)) return;
        material.SetVector("_SphereCenter", center);
        material.SetFloat("_SphereRadius", radius + .002f);
        DrawFaces(Matrix4x4.identity, center, Vector3.one * (radius * 2f), word);
        material.SetFloat("_SphereRadius", 0f);
    }

    private static bool Begin(string text, Color color, out WordMesh word)
    {
        word = null;
        var settings = VolumeGizmoTextSettings.Instance;
        if (!settings.enabled || string.IsNullOrEmpty(text) ||
            (Event.current != null && Event.current.type != EventType.Repaint) ||
            !Prepare(text, out word)) return false;
        lastDraw = EditorApplication.timeSinceStartup;
        if (!repaintSubscribed)
        {
            EditorApplication.update += RepaintWhileVisible;
            repaintSubscribed = true;
        }
        material.mainTexture = font.material.mainTexture;
        Color linear = color.linear;
        float luminance = .2126f * linear.r + .7152f * linear.g + .0722f * linear.b;
        Color contrast = luminance > .179f ? Color.black : Color.white;
        contrast.a = Mathf.Clamp01(settings.opacity);
        material.color = contrast;
        material.SetFloat("_OutlineWidth", Mathf.Clamp(settings.outline, .5f, 4f));
        return true;
    }

    private static void DrawFaces(Matrix4x4 world, Vector3 center, Vector3 size, WordMesh word)
    {
        Vector3 h = size * .5f;
        float offset = (float)(lastDraw * Mathf.Max(0f, VolumeGizmoTextSettings.Instance.speed));
        DrawFace(world, center + new Vector3(0, 0, h.z + .002f), Quaternion.identity, size.x, size.y, offset, word);
        DrawFace(world, center + new Vector3(0, 0, -h.z - .002f), Quaternion.Euler(0, 180, 0), size.x, size.y, offset, word);
        DrawFace(world, center + new Vector3(h.x + .002f, 0, 0), Quaternion.Euler(0, 90, 0), size.z, size.y, offset, word);
        DrawFace(world, center + new Vector3(-h.x - .002f, 0, 0), Quaternion.Euler(0, -90, 0), size.z, size.y, offset, word);
        DrawFace(world, center + new Vector3(0, h.y + .002f, 0), Quaternion.Euler(-90, 0, 0), size.x, size.z, offset, word);
        DrawFace(world, center + new Vector3(0, -h.y - .002f, 0), Quaternion.Euler(90, 0, 0), size.x, size.z, offset, word);
    }

    private static void DrawFace(Matrix4x4 world, Vector3 center, Quaternion rotation,
        float width, float height, float offset, WordMesh word)
    {
        if (width <= 0f || height <= 0f) return;
        var settings = VolumeGizmoTextSettings.Instance;
        float tilt = Mathf.Clamp(settings.tilt, -45f, 45f);
        float angle = Mathf.Abs(tilt) * Mathf.Deg2Rad;
        float projectedHeight = Mathf.Sin(angle) + word.aspect * Mathf.Cos(angle);
        float projectedWidth = Mathf.Cos(angle) + word.aspect * Mathf.Sin(angle);
        float wordWidth = Mathf.Min(Mathf.Max(.05f, settings.wordWidth), width * .9f / projectedWidth,
            height * .9f / projectedHeight);
        float bw = wordWidth * projectedWidth;
        float bh = wordWidth * projectedHeight;
        float spacingX = bw * Mathf.Max(1f, settings.horizontalSpacing);
        float spacingY = bh * Mathf.Max(1f, settings.rowSpacing);
        int rows = Mathf.Min(24, Mathf.Max(1, Mathf.FloorToInt(height / spacingY)));
        Matrix4x4 recenter = Matrix4x4.Translate(new Vector3(-.5f, 0f, 0f));
        Vector3 scale = new(wordWidth, wordWidth * word.aspect, 1f);
        for (int row = 0; row < rows; row++)
        {
            material.SetFloat("_Filled", row % 2 == 0 ? 1f : 0f);
            if (!material.SetPass(0)) return;
            float y = (row - (rows - 1) * .5f) * spacingY;
            float start = -width * .5f + Mathf.Repeat(offset + (row % 2) * spacingX * .5f, spacingX);
            int count = 0;
            for (float x = start; x + bw <= width * .5f && count++ < 48; x += spacingX)
            {
                Vector3 position = center + rotation * new Vector3(x + bw * .5f, y, 0f);
                Matrix4x4 outside = Matrix4x4.TRS(position, rotation * Quaternion.Euler(0, 0, tilt), scale) * recenter;
                Matrix4x4 inside = Matrix4x4.TRS(position, rotation * Quaternion.Euler(0, 180, 0) * Quaternion.Euler(0, 0, tilt), scale) * recenter;
                Graphics.DrawMeshNow(word.mesh, world * outside);
                Graphics.DrawMeshNow(word.mesh, world * inside);
            }
        }
    }

    private static bool Prepare(string text, out WordMesh word)
    {
        word = null;
        if (font == null)
        {
            font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null) return false;
            Font.textureRebuilt += OnFontTextureRebuilt;
        }
        if (material == null)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) return false;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        if (words.TryGetValue(text, out word) && word.mesh != null) return true;
        const int fontSize = 64;
        font.RequestCharactersInTexture(text, fontSize, FontStyle.Normal);
        if (font.material == null) return false;
        CharacterInfo[] chars = new CharacterInfo[text.Length];
        float width = 0f, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < text.Length; i++)
        {
            if (!font.GetCharacterInfo(text[i], out chars[i], fontSize, FontStyle.Normal)) return false;
            width += chars[i].advance;
            minY = Mathf.Min(minY, chars[i].minY); maxY = Mathf.Max(maxY, chars[i].maxY);
        }
        if (width <= 0f || maxY <= minY) return false;
        float height = maxY - minY, cursor = 0f;
        Vector3[] vertices = new Vector3[text.Length * 4];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[text.Length * 6];
        for (int i = 0; i < chars.Length; i++)
        {
            CharacterInfo ch = chars[i]; int v = i * 4, t = i * 6;
            vertices[v] = new Vector3((cursor + ch.minX) / width, (ch.minY - minY) / height - .5f, 0);
            vertices[v+1] = new Vector3((cursor + ch.minX) / width, (ch.maxY - minY) / height - .5f, 0);
            vertices[v+2] = new Vector3((cursor + ch.maxX) / width, (ch.maxY - minY) / height - .5f, 0);
            vertices[v+3] = new Vector3((cursor + ch.maxX) / width, (ch.minY - minY) / height - .5f, 0);
            uv[v] = ch.uvBottomLeft; uv[v+1] = ch.uvTopLeft; uv[v+2] = ch.uvTopRight; uv[v+3] = ch.uvBottomRight;
            triangles[t] = v; triangles[t+1] = v+1; triangles[t+2] = v+2;
            triangles[t+3] = v; triangles[t+4] = v+2; triangles[t+5] = v+3;
            cursor += ch.advance;
        }
        Mesh mesh = new() { hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices; mesh.uv = uv; mesh.triangles = triangles;
        word = new WordMesh { mesh = mesh, aspect = height / width };
        words[text] = word;
        return true;
    }

    private static void OnFontTextureRebuilt(Font rebuilt)
    {
        if (rebuilt != font) return;
        foreach (WordMesh word in words.Values)
            if (word.mesh != null) Object.DestroyImmediate(word.mesh);
        words.Clear();
    }

    private static void RepaintWhileVisible()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now - lastDraw > .5)
        {
            EditorApplication.update -= RepaintWhileVisible;
            repaintSubscribed = false;
            return;
        }
        if (now - lastRepaint < .1) return;
        lastRepaint = now;
        SceneView.RepaintAll();
        if (Application.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
    }
}
#endif

