using DdaIT.Object.Character.Player;
using System;
using UnityEditor;
using UnityEngine;

namespace DdaIT.EditorTools
{
    internal sealed class ItemMotionTestWindow : EditorWindow
    {
        private static readonly string[] ItemNames = { "빈손", "물약", "고철", "검", "사과", "반지", "활" };
        private static readonly string[] PhaseNames = { "대기", "조준", "시위 당기기", "최대 당김 유지", "아이템 동작", "발사 후 회복", "시위 풀기" };
        private ItemMotionPreview _preview;
        private string _error;
        private float _yaw = 35f;
        private bool _aimButtonDown;

        [MenuItem("Dungeon Abyss/테스트/아이템 모션")]
        private static void Open() => GetWindow<ItemMotionTestWindow>("아이템 모션 테스트");

        private void OnEnable()
        {
            try { _preview = new ItemMotionPreview(); }
            catch (Exception e) { _error = e.Message; }
        }

        private void OnDisable()
        {
            _preview?.Dispose();
            _preview = null;
        }

        private void OnLostFocus()
        {
            _aimButtonDown = false;
            _preview?.Aim(false,EditorApplication.timeSinceStartup);
        }

        private void OnInspectorUpdate() => Repaint();

        private void OnGUI()
        {
            if (_preview == null)
            {
                EditorGUILayout.HelpBox(_error ?? "미리보기를 준비하고 있습니다.",MessageType.Info);
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            var state = _preview.Playback;
            var item = (HandItemKind)EditorGUILayout.Popup("손 아이템",(int)state.Item,ItemNames);
            if (item != state.Item) { _aimButtonDown = false; _preview.Equip(item,now); }
            _yaw = EditorGUILayout.Slider("카메라 각도",_yaw,-180,180);
            GUILayout.Label(item switch
            {
                HandItemKind.Apple or HandItemKind.Potion => "좌클릭으로 바로 사용합니다.",
                HandItemKind.Bow => "우클릭으로 끝까지 당긴 후 좌클릭으로 발사합니다. 우클릭을 떼면 활을 내립니다.",
                _ => "미리보기 안에서 우클릭으로 조준하고 좌클릭으로 사용합니다."
            });
            var rect = GUILayoutUtility.GetRect(100,160,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            var e = Event.current;
            if (e.rawType == EventType.MouseUp && e.button == 1 && _aimButtonDown)
            {
                _aimButtonDown = false;
                _preview.Aim(false,now);
                e.Use();
            }
            else if (rect.Contains(e.mousePosition) && e.type == EventType.MouseDown)
            {
                if (e.button == 1) { _aimButtonDown = true; _preview.Aim(true,now); e.Use(); }
                else if (e.button == 0) { _preview.Attack(now); e.Use(); }
            }
            if (e.type == EventType.ContextClick && rect.Contains(e.mousePosition)) e.Use();
            if (e.type == EventType.Repaint)
            {
                _preview.Draw(rect,now,_yaw);
                Repaint();
            }
            string status = PhaseNames[(int)state.Phase];
            if (item == HandItemKind.Bow) status += $"    당김 {state.DrawAmount(now):P0}    발사 {state.Shots}회";
            EditorGUILayout.LabelField(status);
        }
    }
}
