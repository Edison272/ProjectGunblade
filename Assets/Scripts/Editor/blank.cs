// #if UNITY_EDITOR
// using UnityEditor;
// using UnityEngine;

// /// <summary>
// /// Custom inspector for <see cref="StatusEffectSO"/> that makes the
// /// polymorphic <see cref="StatusComponent"/> array usable.
// /// Adds, removes, and reorders entries while Unity's managed-reference
// /// drawing handles concrete type selection and field editing.
// /// </summary>

// [CustomEditor(typeof(StatusEffectSO))]
// public class StatusEffectSOEditor : Editor
// {
//     private const string ComponentsPropertyName = "Components";

//     private SerializedProperty _components;

//     private void OnEnable()
//     {
//         _components = serializedObject.FindProperty(ComponentsPropertyName);
//     }

//     public override void OnInspectorGUI()
//     {
//         serializedObject.Update();

//         DrawPropertiesExcluding(serializedObject, ComponentsPropertyName);
//         EditorGUILayout.Space();
//         DrawComponentsSection();

//         serializedObject.ApplyModifiedProperties();
//     }

//     private void DrawComponentsSection()
//     {
//         EditorGUILayout.LabelField("Status Components", EditorStyles.boldLabel);

//         if (_components == null)
//         {
//             EditorGUILayout.HelpBox(
//                 $"Could not find the '{ComponentsPropertyName}' array on {nameof(StatusEffectSO)}.",
//                 MessageType.Error);
//             return;
//         }

//         int removeIndex = -1;
//         int moveFrom = -1;
//         int moveTo = -1;

//         for (int i = 0; i < _components.arraySize; i++)
//         {
//             SerializedProperty element = _components.GetArrayElementAtIndex(i);

//             using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
//             {
//                 using (new EditorGUILayout.HorizontalScope())
//                 {
//                     EditorGUILayout.LabelField($"Component {i}", EditorStyles.boldLabel);
//                     GUILayout.FlexibleSpace();

//                     using (new EditorGUI.DisabledScope(i == 0))
//                     {
//                         if (GUILayout.Button("Up", EditorStyles.miniButtonLeft, GUILayout.Width(40)))
//                         {
//                             moveFrom = i;
//                             moveTo = i - 1;
//                         }
//                     }

//                     using (new EditorGUI.DisabledScope(i == _components.arraySize - 1))
//                     {
//                         if (GUILayout.Button("Down", EditorStyles.miniButtonMid, GUILayout.Width(48)))
//                         {
//                             moveFrom = i;
//                             moveTo = i + 1;
//                         }
//                     }

//                     if (GUILayout.Button("Remove", EditorStyles.miniButtonRight, GUILayout.Width(64)))
//                     {
//                         removeIndex = i;
//                     }
//                 }

//                 if (element.managedReferenceValue == null &&
//                     !string.IsNullOrEmpty(element.managedReferenceFullTypename))
//                 {
//                     EditorGUILayout.HelpBox(
//                         $"Missing StatusComponent type: {element.managedReferenceFullTypename}",
//                         MessageType.Warning);
//                 }

//                 EditorGUILayout.PropertyField(element, true);
//             }
//         }

//         if (_components.arraySize == 0)
//         {
//             EditorGUILayout.HelpBox(
//                 "No status components. Add one, then choose a concrete [Serializable] StatusComponent type.",
//                 MessageType.Info);
//         }

//         if (GUILayout.Button("Add Status Component", GUILayout.Height(24)))
//         {
//             Undo.RegisterCompleteObjectUndo(serializedObject.targetObject, "Add Status Component");

//             _components.arraySize++;
//             _components.GetArrayElementAtIndex(_components.arraySize - 1).managedReferenceValue = null;
//         }
//         else if (removeIndex >= 0)
//         {
//             Undo.RegisterCompleteObjectUndo(serializedObject.targetObject, "Remove Status Component");

//             SerializedProperty element = _components.GetArrayElementAtIndex(removeIndex);

//             // Managed references must be cleared before their array slot can be deleted.
//             element.managedReferenceValue = null;
//             int sizeBeforeDelete = _components.arraySize;
//             _components.DeleteArrayElementAtIndex(removeIndex);

//             // Some Unity versions require a second delete after the reference is cleared.
//             if (_components.arraySize == sizeBeforeDelete)
//                 _components.DeleteArrayElementAtIndex(removeIndex);
//         }
//         else if (moveFrom >= 0)
//         {
//             Undo.RegisterCompleteObjectUndo(serializedObject.targetObject, "Reorder Status Component");
//             _components.MoveArrayElement(moveFrom, moveTo);
//         }
//     }
// }
// #endif