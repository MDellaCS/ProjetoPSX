using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Preserva a imagem do impacto enquanto a simulacao continua.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PanelRenderer))]
public sealed class CombatTimejumpVisuals : MonoBehaviour
{
    private sealed class Snapshot
    {
        public Transform root;
        public float endsAt;
        public readonly List<Renderer> hidden = new();
        public readonly List<GameObject> copies = new();
        public readonly List<Mesh> bakedMeshes = new();
    }

    private readonly List<Snapshot> snapshots = new();
    private PanelRenderer panel;
    private VisualElement root;
    private Image frame;
    private Texture2D capturedFrame;
    private Coroutine captureRoutine;
    private float globalEndsAt;
    private float pendingDuration;

    private void Awake()
    {
        panel = GetComponent<PanelRenderer>();
        panel.RegisterUIReloadCallback(OnReload);
    }

    private void OnReload(PanelRenderer _, VisualElement root, int version)
    {
        this.root = root;
        frame = root.Q<Image>("timejump-frame");
        if (frame != null && capturedFrame != null)
        {
            frame.image = capturedFrame;
            frame.scaleMode = ScaleMode.StretchToFill;
            frame.style.display = DisplayStyle.Flex;
        }
    }

    internal bool Initialize()
    {
        panel = GetComponent<PanelRenderer>();
        panel.visualTreeAsset = Resources.Load<VisualTreeAsset>("TimejumpHUD/TimejumpHUD");
        panel.panelSettings = Resources.Load<PanelSettings>("TimejumpHUD/PanelSettings");
        return panel.visualTreeAsset != null && panel.panelSettings != null;
    }

    internal void HoldGlobal(float duration)
    {
        if (duration <= 0f) return;
        if (capturedFrame != null)
        {
            globalEndsAt = Mathf.Max(globalEndsAt, Time.unscaledTime + duration);
            return;
        }
        pendingDuration = Mathf.Max(pendingDuration, duration);
        if (captureRoutine == null)
            captureRoutine = StartCoroutine(CaptureFrame());
    }

    private IEnumerator CaptureFrame()
    {
        yield return new WaitForEndOfFrame();
        capturedFrame = ScreenCapture.CaptureScreenshotAsTexture();
        if (frame == null && panel != null && panel.visualTreeAsset != null)
        {
            if (root != null)
            {
                frame = root.Q<Image>("timejump-frame");
                if (frame == null)
                {
                    panel.visualTreeAsset.CloneTree(root);
                    frame = root.Q<Image>("timejump-frame");
                }
            }
        }
        if (capturedFrame != null)
        {
            globalEndsAt = Time.unscaledTime + pendingDuration;
            if (frame != null)
            {
                frame.image = capturedFrame;
                frame.scaleMode = ScaleMode.StretchToFill;
                frame.style.display = DisplayStyle.Flex;
            }
        }
        else
            Debug.LogWarning("Timejump global: nao foi possivel capturar o frame.");
        pendingDuration = 0f;
        captureRoutine = null;
    }

    internal void HoldParticipant(Transform root, float duration)
    {
        if (root == null || duration <= 0f) return;
        foreach (Snapshot existing in snapshots)
        {
            if (existing.root == root)
            {
                existing.endsAt = Mathf.Max(existing.endsAt, Time.unscaledTime + duration);
                return;
            }
        }
        Snapshot snapshot = new() { root = root, endsAt = Time.unscaledTime + duration };
        foreach (Renderer source in root.GetComponentsInChildren<Renderer>())
        {
            if (source == null || !source.enabled || source.forceRenderingOff || !source.gameObject.activeInHierarchy)
                continue;
            if (source is SpriteRenderer sprite)
            {
                GameObject spriteCopy = CreateCopy(source);
                SpriteRenderer frozenSprite = spriteCopy.AddComponent<SpriteRenderer>();
                frozenSprite.sprite = sprite.sprite;
                frozenSprite.color = sprite.color;
                frozenSprite.flipX = sprite.flipX;
                frozenSprite.flipY = sprite.flipY;
                frozenSprite.drawMode = sprite.drawMode;
                frozenSprite.size = sprite.size;
                CopyRendererSettings(source, frozenSprite);
                snapshot.copies.Add(spriteCopy);
                snapshot.hidden.Add(source);
                source.forceRenderingOff = true;
                continue;
            }
            Mesh mesh = null;
            if (source is SkinnedMeshRenderer skinned)
            {
                mesh = new Mesh();
                skinned.BakeMesh(mesh);
                snapshot.bakedMeshes.Add(mesh);
            }
            else if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter))
                mesh = filter.sharedMesh;
            if (mesh == null) continue;
            GameObject copy = CreateCopy(source);
            copy.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer render = copy.AddComponent<MeshRenderer>();
            CopyRendererSettings(source, render);
            snapshot.copies.Add(copy);
            snapshot.hidden.Add(source);
            source.forceRenderingOff = true;
        }
        snapshots.Add(snapshot);
    }

    private static GameObject CreateCopy(Renderer source)
    {
        GameObject copy = new("Timejump visual");
        copy.layer = source.gameObject.layer;
        copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        copy.transform.localScale = source.transform.lossyScale;
        return copy;
    }

    private static void CopyRendererSettings(Renderer source, Renderer copy)
    {
        copy.sharedMaterials = source.sharedMaterials;
        copy.shadowCastingMode = source.shadowCastingMode;
        copy.receiveShadows = source.receiveShadows;
        copy.lightProbeUsage = source.lightProbeUsage;
        copy.reflectionProbeUsage = source.reflectionProbeUsage;
        copy.sortingLayerID = source.sortingLayerID;
        copy.sortingOrder = source.sortingOrder;
        MaterialPropertyBlock block = new();
        source.GetPropertyBlock(block);
        copy.SetPropertyBlock(block);
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        for (int i = snapshots.Count - 1; i >= 0; i--)
        {
            if (now < snapshots[i].endsAt) continue;
            Release(snapshots[i]);
            snapshots.RemoveAt(i);
        }
        if (capturedFrame != null && now >= globalEndsAt)
            ReleaseFrame();
    }

    private void Release(Snapshot snapshot)
    {
        foreach (Renderer source in snapshot.hidden)
            if (source != null) source.forceRenderingOff = false;
        foreach (GameObject copy in snapshot.copies)
        {
            if (copy == null) continue;
            copy.SetActive(false);
            Destroy(copy);
        }
        foreach (Mesh mesh in snapshot.bakedMeshes)
            if (mesh != null) Destroy(mesh);
    }

    private void ReleaseFrame()
    {
        if (frame != null)
        {
            frame.image = null;
            frame.style.display = DisplayStyle.None;
        }
        if (capturedFrame != null) Destroy(capturedFrame);
        capturedFrame = null;
        globalEndsAt = 0f;
    }

    private void OnDisable()
    {
        if (captureRoutine != null) StopCoroutine(captureRoutine);
        captureRoutine = null;
        pendingDuration = 0f;
        foreach (Snapshot snapshot in snapshots) Release(snapshot);
        snapshots.Clear();
        ReleaseFrame();
    }

    private void OnDestroy()
    {
        if (panel != null) panel.UnregisterUIReloadCallback(OnReload);
    }
}
