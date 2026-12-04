using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    public enum HandItemKind { Empty, Potion, Scrap, Sword, Apple, Ring, Bow }
    public enum MotionPhase { Idle, Aiming, Drawing, Holding, Acting, Releasing, Lowering }

    // 서버와 미리보기가 같은 시간 기준의 입력 전이를 사용한다.
    public sealed class ItemMotionPlayback
    {
        public HandItemKind Item { get; private set; }
        public MotionPhase Phase { get; private set; }
        public bool Aiming { get; private set; }
        public int Shots { get; private set; }
        public float ReleasedDraw { get; private set; }
        public double Started { get; private set; }
        private readonly float _drawSeconds;
        private readonly float _releaseSeconds;
        private float _actionSeconds;

        public ItemMotionPlayback(float drawSeconds, float releaseSeconds)
        {
            _drawSeconds = drawSeconds;
            _releaseSeconds = releaseSeconds;
        }

        public void Equip(HandItemKind item, double now)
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
            Tick(now);
            float drawn = DrawAmount(now);
            Aiming = held;
            if (Phase == MotionPhase.Acting || Phase == MotionPhase.Releasing) return;
            if (Item == HandItemKind.Bow && !held && drawn > 0f)
                Enter(MotionPhase.Lowering, now - (1.0 - drawn) * _drawSeconds);
            else if (Item == HandItemKind.Bow && held)
                Enter(MotionPhase.Drawing, now - drawn * _drawSeconds);
            else
                Enter(ReadyPhase(), now);
        }

        public bool Attack(double now, float actionSeconds)
        {
            Tick(now);
            if (Phase == MotionPhase.Acting || Phase == MotionPhase.Releasing) return false;
            if (!Aiming && Item != HandItemKind.Apple && Item != HandItemKind.Potion) return false;
            if (Item == HandItemKind.Bow)
            {
                if (Phase != MotionPhase.Holding) return false;
                ReleasedDraw = DrawAmount(now);
                Shots++;
                Enter(MotionPhase.Releasing, now);
                return true;
            }
            if (actionSeconds <= 0f) return false;
            _actionSeconds = actionSeconds;
            Enter(MotionPhase.Acting, now);
            return true;
        }

        public float DrawAmount(double now)
        {
            if (Phase == MotionPhase.Holding) return 1f;
            if (Phase == MotionPhase.Lowering)
                return Mathf.Clamp01(1f - (float)(now - Started) / _drawSeconds);
            return Phase == MotionPhase.Drawing ? Mathf.Clamp01((float)(now - Started) / _drawSeconds) : 0f;
        }

        public void Tick(double now)
        {
            double age = now - Started;
            if (Phase == MotionPhase.Lowering && age >= _drawSeconds)
                Enter(MotionPhase.Idle, Started + _drawSeconds);
            else if (Phase == MotionPhase.Drawing && age >= _drawSeconds)
                Enter(MotionPhase.Holding, Started + _drawSeconds);
            else if (Phase == MotionPhase.Releasing && age >= _releaseSeconds)
                Enter(ReadyPhase(), Started + _releaseSeconds);
            else if (Phase == MotionPhase.Acting && age >= _actionSeconds)
                Enter(ReadyPhase(), now);
        }

        private MotionPhase ReadyPhase()
        {
            if (!Aiming) return MotionPhase.Idle;
            return Item == HandItemKind.Bow ? MotionPhase.Drawing : MotionPhase.Aiming;
        }

        private void Enter(MotionPhase phase, double now)
        {
            Phase = phase;
            Started = now;
        }
    }
}
