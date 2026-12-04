using DdaIT.Object.Character.Player;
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
            foreach (HandItemKind item in Enum.GetValues(typeof(HandItemKind)))
                VerifyItem(preview, item);

            VerifyBow(preview);
            Debug.Log("[ItemMotionChecks] 아이템 7종과 활 당김·발사·취소·재조준 검증 통과");
        }

        private static void VerifyItem(ItemMotionPreview preview, HandItemKind item)
        {
            preview.Equip(item, 0);
            var state = preview.Playback;
            if (item != HandItemKind.Apple && item != HandItemKind.Potion) preview.Aim(true, 0);
            preview.Sample(.2);
            var initialHand = preview.RightHand;
            preview.Attack(.25);
            var sampled = preview.Sample(.65);

            switch (item)
            {
                case HandItemKind.Apple:
                case HandItemKind.Potion:
                    string expected = item == HandItemKind.Apple ? "AN_Explorer_EatApple" : "AN_Explorer_DrinkPotion";
                    Check(sampled.name == expected, item + " 전용 클립");
                    var earlyHand = preview.RightHand;
                    preview.Sample(.25 + sampled.length * .55);
                    Check(Vector3.Distance(earlyHand, preview.RightHand) > .01f, item + " 클립 내 손 이동");
                    preview.Attack(.25 + sampled.length * .75);
                    Check(state.Started == .25, item + " 재생 중 중복 입력");
                    Check(preview.Sample(.25 + sampled.length - .001) == sampled, item + " 끝까지 재생");
                    preview.Sample(.25 + sampled.length);
                    Check(state.Phase == MotionPhase.Idle, item + " 비조준 사용 후 대기 자세 복귀");
                    break;
                case HandItemKind.Sword:
                    Check(state.Phase == MotionPhase.Acting, item + " 사용 동작");
                    Check(Vector3.Distance(initialHand, preview.RightHand) > .01f, item + " 손 이동");
                    break;
                case HandItemKind.Bow:
                    Check(state.Phase == MotionPhase.Drawing && state.Shots == 0, "부분 당김 중 발사 방지");
                    break;
                default:
                    Check(state.Phase == MotionPhase.Aiming, item + " 조준 자세 유지");
                    break;
            }
        }

        private static void VerifyBow(ItemMotionPreview preview)
        {
            preview.Equip(HandItemKind.Bow, 0);
            var state = preview.Playback;
            preview.Attack(0);
            Check(state.Shots == 0, "조준 전 공격 입력");

            preview.Aim(true, 0);
            preview.Sample(.25);
            float partial = state.DrawAmount(.25);
            preview.Attack(.25);
            Check(partial > 0 && partial < 1 && state.Shots == 0, "부분 당김 발사 차단");
            var forwardHand = preview.RightHand;
            preview.Sample(.5);
            preview.Aim(false, .5);
            Check(state.Phase == MotionPhase.Lowering, "조준 해제 시 역재생 시작");
            var reverse = preview.Sample(.75);
            Check(reverse.name == "Explorer_BowLower" && Mathf.Abs(state.DrawAmount(.75) - partial) < .001f,
                "부분 당김 지점부터 같은 속도로 역재생");
            Check(Vector3.Distance(forwardHand, preview.RightHand) < .003f, "정방향과 역방향 손 궤적 일치");
            preview.Aim(true, .75);
            Check(Mathf.Abs(state.DrawAmount(.75) - partial) < .001f, "취소 중 재조준 연속성");
            preview.Sample(3);
            Check(state.Phase == MotionPhase.Holding && state.Shots == 0, "최대 당김에서 대기");
            preview.Aim(false, 3);
            preview.Attack(3.1);
            preview.Sample(5);
            Check(state.Phase == MotionPhase.Idle && state.Shots == 0, "완전히 내린 후 대기");

            preview.Aim(true, 6);
            preview.Attack(8);
            preview.Attack(8.01);
            Check(state.Shots == 1 && state.ReleasedDraw == 1, "최대 당김 단발");
            preview.Sample(9);
            preview.Attack(9);
            Check(state.Phase == MotionPhase.Drawing && state.Shots == 1, "재당김 중 발사 차단");
            preview.Attack(12);
            Check(state.Shots == 2, "다시 완전히 당긴 뒤 발사");
            preview.Aim(false, 12.1);
            preview.Sample(15);
            Check(state.Phase == MotionPhase.Idle, "발사 후 조준 해제");
            preview.Aim(true, 16);
            preview.Equip(HandItemKind.Sword, 16.2);
            Check(!state.Aiming && state.Phase == MotionPhase.Idle, "아이템 교체 시 취소");
        }

        private static void Check(bool condition, string scenario)
        {
            if (!condition) throw new InvalidOperationException("[ItemMotionChecks] 검증 실패 · " + scenario);
        }
    }
}
