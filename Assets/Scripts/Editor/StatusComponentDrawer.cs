using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a <see cref="StatusComponent"/> managed reference as a type dropdown plus
/// the fields of the selected concrete component. Mirrors AttackObjectDrawer.
/// </summary>
[CustomPropertyDrawer(typeof(StatusComponent), true)]
public class StatusComponentDrawer : PropertyDrawer
{
    private static float Line => EditorGUIUtility.singleLineHeight;

    public override float GetPropertyHeight(SerializedProperty prop, GUIContent label)
    {
        float height = Line;
        if (prop.propertyType != SerializedPropertyType.ManagedReference ||
            prop.managedReferenceValue == null ||
            !prop.isExpanded)
            return height;

        var it = prop.Copy();
        var end = prop.GetEndProperty();
        it.NextVisible(true);
        do { height += EditorGUI.GetPropertyHeight(it, true) + 2; }
        while (it.NextVisible(false) && !SerializedProperty.EqualContents(it, end));
        return height;
    }

    public override void OnGUI(Rect r, SerializedProperty prop, GUIContent label)
    {
        var line = new Rect(r.x, r.y, r.width, Line);
        bool isNull = prop.managedReferenceValue == null;

        string typeName = isNull
            ? (string.IsNullOrEmpty(prop.managedReferenceFullTypename)
                ? "None (StatusComponent)"
                : $"Missing: {prop.managedReferenceFullTypename}")
            : prop.managedReferenceValue.GetType().Name;

        var labelRect = new Rect(line.x, line.y, EditorGUIUtility.labelWidth, Line);
        var btnRect = new Rect(line.x + EditorGUIUtility.labelWidth, line.y,
                               line.width - EditorGUIUtility.labelWidth, Line);

        if (!isNull) prop.isExpanded = EditorGUI.Foldout(labelRect, prop.isExpanded, label, true);
        else EditorGUI.LabelField(labelRect, label);

        if (EditorGUI.DropdownButton(btnRect, new GUIContent(typeName), FocusType.Keyboard))
        {
            var menu = new GenericMenu();

            menu.AddItem(new GUIContent("None"), isNull, () =>
            {
                Undo.RegisterCompleteObjectUndo(prop.serializedObject.targetObject, "Clear Status Component");
                prop.managedReferenceValue = null;
                prop.serializedObject.ApplyModifiedProperties();
            });

            foreach (var t in TypeCache.GetTypesDerivedFrom<StatusComponent>().Where(t => !t.IsAbstract))
            {
                var type = t;
                menu.AddItem(new GUIContent(type.Name), !isNull && prop.managedReferenceValue.GetType() == type, () =>
                {
                    Undo.RegisterCompleteObjectUndo(prop.serializedObject.targetObject, "Set Status Component Type");
                    prop.managedReferenceValue = Activator.CreateInstance(type);
                    prop.isExpanded = true;
                    prop.serializedObject.ApplyModifiedProperties();
                });
            }

            menu.DropDown(btnRect);
        }

        if (isNull || !prop.isExpanded) return;

        EditorGUI.indentLevel++;
        float y = r.y + Line + 2;
        var child = prop.Copy();
        var childEnd = prop.GetEndProperty();
        child.NextVisible(true);
        do
        {
            float h = EditorGUI.GetPropertyHeight(child, true);
            EditorGUI.PropertyField(new Rect(r.x, y, r.width, h), child, true);
            y += h + 2;
        } while (child.NextVisible(false) && !SerializedProperty.EqualContents(child, childEnd));
        EditorGUI.indentLevel--;
    }
}
