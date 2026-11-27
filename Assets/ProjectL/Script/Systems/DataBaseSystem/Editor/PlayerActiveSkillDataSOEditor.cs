#if UNITY_EDITOR
using ProjectL.Systems.DataBaseSystem.Data.InGame.Table.PlayerSkill.Item;
using UnityEditor;
using UnityEngine;

namespace ProjectL.Systems.DataBaseSystem.Editor
{
    [CustomEditor(typeof(PlayerActiveSkillDataSO)), CanEditMultipleObjects]
    internal sealed class PlayerActiveSkillDataSOEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                switch (property.propertyPath)
                {
                    case "baseDamagePercent":
                    case "firstUpgradeDamagePercent":
                    case "secondUpgradeDamagePercent":
                        DrawDamagePercent(property);
                        break;
                    default:
                        using (new EditorGUI.DisabledScope(property.propertyPath == "m_Script"))
                            EditorGUILayout.PropertyField(property, true);
                        break;
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawDamagePercent(SerializedProperty property)
        {
            const float unitWidth = 18f;
            const float unitSpacing = 4f;
            Rect fieldRect = EditorGUILayout.GetControlRect();
            Rect unitRect = new(fieldRect.xMax - unitWidth, fieldRect.y, unitWidth, fieldRect.height);
            fieldRect.xMax = unitRect.xMin - unitSpacing;

            // 기본 Min 드로어의 최소값 검사와 SO의 한국어 도움말을 함께 사용합니다.
            EditorGUI.PropertyField(fieldRect, property, false);
            EditorGUI.LabelField(unitRect, new GUIContent("%", property.tooltip));
        }
    }
}
#endif
