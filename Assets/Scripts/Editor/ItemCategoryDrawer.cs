#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws <see cref="ItemCategory"/> as a multi-select flags field so a character
/// can allow several categories in a single inventory group.
/// </summary>
[CustomPropertyDrawer(typeof(ItemCategory))]
public class ItemCategoryDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        property.intValue = (int)(ItemCategory)EditorGUI.EnumFlagsField(
            position, label, (ItemCategory)property.intValue);
        EditorGUI.EndProperty();
    }
}
#endif
