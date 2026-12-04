using UnityEngine;

namespace DdaIT.EditorTools
{
    internal enum PreviewItem { Empty, Potion, Scrap, Sword, Apple, Ring, Bow }
    internal enum MotionPhase { Idle, Aiming, Drawing, Holding, Acting, Releasing }

    // 에디터 시간을 전달받아 같은 입력 시퀀스를 배치 테스트에서도 재생한다.
    internal sealed class ItemMotionPlayback
    {
        public PreviewItem Item { get; private set; }
        public MotionPhase Phase { get; private set; }
        public bool Aiming { get; private set; }
        public int Shots { get; private set; }
        public float ReleasedDraw { get; private set; }
        public double Started { get; private set; }
        private readonly float _drawSeconds;
        private readonly float _releaseSeconds;
        private readonly float _swingSeconds;
        public const float UseSeconds = 1.1f;

        public ItemMotionPlayback(float drawSeconds, float releaseSeconds, float swingSeconds)
        {
            _drawSeconds = drawSeconds;
            _releaseSeconds = releaseSeconds;
            _swingSeconds = swingSeconds;
        }

        public void Equip(PreviewItem item, double now)
        {
            Item = item;
            Aiming = false;
            Shots = 0;
            ReleasedDraw = 0;
            Enter(MotionPhase.Idle, now);
        }

        public void Aim(bool held, double now)
        {
            if (Aiming == held) return;
            Aiming = held;
            if (Phase == MotionPhase.Acting || Phase == MotionPhase.Releasing) return;
            Enter(ReadyPhase(), now);
        }

        public bool Attack(double now)
        {
            Tick(now);
            if (!Aiming || Phase == MotionPhase.Acting || Phase == MotionPhase.Releasing) return false;
            if (Item == PreviewItem.Bow)
            {
                ReleasedDraw = DrawAmount(now);
                Shots++;
                Enter(MotionPhase.Releasing, now);
                return true;
            }
            if (Item != PreviewItem.Sword && Item != PreviewItem.Apple && Item != PreviewItem.Potion) return false;
            Enter(MotionPhase.Acting, now);
            return true;
        }

        public float DrawAmount(double now)
        {
            if (Phase == MotionPhase.Holding) return 1f;
            return Phase == MotionPhase.Drawing ? Mathf.Clamp01((float)(now - Started) / _drawSeconds) : 0f;
        }

        public void Tick(double now)
        {
            double age = now - Started;
            if (Phase == MotionPhase.Drawing && age >= _drawSeconds)
                Enter(MotionPhase.Holding, Started + _drawSeconds);
            else if (Phase == MotionPhase.Releasing && age >= _releaseSeconds)
                Enter(ReadyPhase(), Started + _releaseSeconds);
            else if (Phase == MotionPhase.Acting && age >= (Item == PreviewItem.Sword ? _swingSeconds : UseSeconds))
                Enter(ReadyPhase(), now);
        }

        private MotionPhase ReadyPhase()
        {
            if (!Aiming) return MotionPhase.Idle;
            return Item == PreviewItem.Bow ? MotionPhase.Drawing : MotionPhase.Aiming;
        }

        private void Enter(MotionPhase phase, double now)
        {
            Phase = phase;
            Started = now;
        }
    }
}
