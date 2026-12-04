using System;
using UnityEditor;
using UnityEngine;

namespace DdaIT.EditorTools
{
    internal static class ItemMotionChecks
    {
        /// <summary>별도 미리보기 씬에서 아이템별 자세와 활 입력 전이를 검사한다.</summary>
        [MenuItem("Dungeon Abyss/테스트/아이템 모션 검증")]
        public static void Run()
        {
            using var preview = new ItemMotionPreview();
            foreach (PreviewItem item in Enum.GetValues(typeof(PreviewItem)))
                VerifyItem(preview, item);

            VerifyBow(preview);
            Debug.Log("[ItemMotionChecks] 아이템 7종과 활 당김·발사·취소·재조준 검증 통과");
        }

        private static void VerifyItem(ItemMotionPreview preview, PreviewItem item)
        {
            preview.Equip(item, 0);
            var state = preview.Playback;
            state.Aim(true, 0);
            preview.Sample(.2);
            var initialHand = preview.RightHand;
            preview.Attack(.25);
            preview.Sample(.65);

            switch (item)
            {
                case PreviewItem.Sword:
                case PreviewItem.Apple:
                case PreviewItem.Potion:
                    Check(state.Phase == MotionPhase.Acting, item + " 사용 동작");
                    Check(Vector3.Distance(initialHand, preview.RightHand) > .01f, item + " 손 이동");
                    break;
                case PreviewItem.Bow:
                    Check(state.Phase == MotionPhase.Releasing && state.Shots == 1, "활 반동");
                    break;
                default:
                    Check(state.Phase == MotionPhase.Aiming, item + " 조준 자세 유지");
                    break;
            }
        }

        private static void VerifyBow(ItemMotionPreview preview)
        {
            preview.Equip(PreviewItem.Bow, 0);
            var state = preview.Playback;
            preview.Attack(0);
            Check(state.Shots == 0, "조준 전 공격 입력");

            state.Aim(true, 0);
            preview.Sample(.1);
            var drawPose = preview.RightHand;
            Check(state.DrawAmount(.1) > 0, "부분 당김");
            preview.Sample(20);
            Check(state.Phase == MotionPhase.Holding && state.Shots == 0, "최대 당김에서 대기");
            Check(Vector3.Distance(drawPose, preview.RightHand) > .01f, "당기기와 유지의 손 위치");
            state.Aim(false, 20);
            Check(state.Phase == MotionPhase.Idle && state.Shots == 0, "조준 해제 시 취소");

            state.Aim(true, 21);
            preview.Attack(21.1);
            preview.Attack(21.11);
            Check(state.Shots == 1 && state.ReleasedDraw > 0 && state.ReleasedDraw < 1, "부분 당김 단발");
            preview.Sample(40);
            preview.Sample(60);
            Check(state.Phase == MotionPhase.Holding && state.Shots == 1, "자동 재조준");
            preview.Attack(60);
            Check(state.Shots == 2 && state.ReleasedDraw == 1, "최대 당김 단발");
            state.Aim(false, 60.1);
            preview.Sample(80);
            Check(state.Phase == MotionPhase.Idle, "발사 후 조준 해제");
            state.Aim(true, 81);
            preview.Equip(PreviewItem.Sword, 81.2);
            Check(!state.Aiming && state.Phase == MotionPhase.Idle, "아이템 교체 시 취소");
        }

        private static void Check(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException("[ItemMotionChecks] 검증 실패 · " + scenario);
        }
    }
}
