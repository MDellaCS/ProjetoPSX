using UnityEditor;
using UnityEngine;
using System.Reflection;

[CustomPropertyDrawer(typeof(ShowIfAttribute))]
public sealed class ShowIfDrawer : PropertyDrawer
{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return ShouldShow(property)
            ? EditorGUI.GetPropertyHeight(property, label, true)
            : 0f;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (ShouldShow(property))
            EditorGUI.PropertyField(position, property, label, true);
    }

    private bool ShouldShow(SerializedProperty property)
    {
        string[] conditions = ((ShowIfAttribute)attribute).Conditions;
        for (int i = 0; i < conditions.Length; i++)
        {
            string[] pair = conditions[i].Split('=');
            if (pair.Length != 2)
                continue;

            int separator = property.propertyPath.LastIndexOf('.');
            SerializedProperty condition = separator < 0 ? null :
                property.serializedObject.FindProperty(
                    property.propertyPath.Substring(0, separator + 1) + pair[0]);
            if (condition == null)
                condition = property.serializedObject.FindProperty(pair[0]);
            if (condition != null && condition.propertyType == SerializedPropertyType.Enum &&
                condition.enumNames[condition.enumValueIndex] == pair[1])
                return true;
            if (condition != null && condition.propertyType == SerializedPropertyType.Boolean &&
                condition.boolValue == (pair[1] == "true"))
                return true;

            object target = property.serializedObject.targetObject;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo method = target.GetType().GetMethod(pair[0], flags);
            PropertyInfo reflectedProperty = target.GetType().GetProperty(pair[0], flags);
            bool? reflectedValue = null;
            if (method != null && method.ReturnType == typeof(bool) && method.GetParameters().Length == 0)
                reflectedValue = (bool)method.Invoke(target, null);
            else if (reflectedProperty != null && reflectedProperty.PropertyType == typeof(bool))
                reflectedValue = (bool)reflectedProperty.GetValue(target);
            if (reflectedValue.HasValue && reflectedValue.Value == (pair[1] == "true"))
                return true;
        }
        return false;
    }
}
