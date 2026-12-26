using UnityEditor;
using UnityEngine;

/// <summary>Cria o prefab generico de encontro: raiz com area de ativacao, barreiras e uma onda.</summary>
public static class EnemyEncounterPrefabCreator
{
    private const string AssetPath = "Assets/Prefabs/World/EnemyEncounterGeneric.prefab";

    [MenuItem("Tools/Encontros/Criar Prefab Generico")]
    private static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(AssetPath) != null &&
            !EditorUtility.DisplayDialog("Prefab existente",
                "EnemyEncounterGeneric.prefab ja existe. Substituir?", "Substituir", "Cancelar"))
            return;

        GameObject root = new("EnemyEncounter");
        BoxCollider area = root.AddComponent<BoxCollider>();
        area.isTrigger = true;
        area.size = new Vector3(4f, 3f, 4f);
        root.AddComponent<EnemyEncounter>();
        root.AddComponent<EncounterCompletionFeedback>();

        CreateChild(root.transform, "Barriers");

        CreateChild(root.transform, "Wave 1").AddComponent<EnemyEncounterWave>();

        PrefabUtility.SaveAsPrefabAsset(root, AssetPath);
        Object.DestroyImmediate(root);

        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetPath);
        EditorGUIUtility.PingObject(asset);
        Selection.activeObject = asset;
        Debug.Log("Prefab generico criado em " + AssetPath);
    }

    private static GameObject CreateChild(Transform parent, string name)
    {
        GameObject child = new(name);
        child.transform.SetParent(parent, false);
        return child;
    }
}
