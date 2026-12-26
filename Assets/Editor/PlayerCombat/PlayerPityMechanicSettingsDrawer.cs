using UnityEditor;
using UnityEngine;

/// <summary>Mostra os campos de Pity Mechanic apenas quando o mecanismo esta ativado.</summary>
[CustomPropertyDrawer(typeof(PlayerPityMechanicSettings))]
public sealed class PlayerPityMechanicSettingsDrawer : PropertyDrawer
{
    private static readonly string[] detailFields =
    {
        "limitDamage", "maxDamagePercent", "preventLethalDamage",
        "minimumVitalOilPercent", "survivorVitalOilPercent", "cooldownSeconds",
    };

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = EditorGUIUtility.singleLineHeight;
        if (!property.isExpanded)
            return height;

        height += VerticalSpacing + EditorGUI.GetPropertyHeight(
            property.FindPropertyRelative("enabled"), true);
        if (!IsEnabled(property))
            return height;

        foreach (string name in detailFields)
        {
            SerializedProperty field = property.FindPropertyRelative(name);
            if (field != null)
                height += VerticalSpacing + EditorGUI.GetPropertyHeight(field, true);
        }
        return height;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        Rect line = new(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        property.isExpanded = EditorGUI.Foldout(line, property.isExpanded, label, true);
        if (!property.isExpanded)
            return;

        EditorGUI.indentLevel++;
        SerializedProperty enabled = property.FindPropertyRelative("enabled");
        line.y += line.height + VerticalSpacing;
        line.height = EditorGUI.GetPropertyHeight(enabled, true);
        EditorGUI.PropertyField(line, enabled, true);

        if (IsEnabled(property))
        {
            foreach (string name in detailFields)
            {
                SerializedProperty field = property.FindPropertyRelative(name);
                if (field == null)
                    continue;

                line.y += line.height + VerticalSpacing;
                line.height = EditorGUI.GetPropertyHeight(field, true);
                EditorGUI.PropertyField(line, field, true);
            }
        }
        EditorGUI.indentLevel--;
    }

    private static bool IsEnabled(SerializedProperty property)
    {
        SerializedProperty enabled = property.FindPropertyRelative("enabled");
        return enabled != null && enabled.boolValue;
    }

    private static float VerticalSpacing => EditorGUIUtility.standardVerticalSpacing;
}
