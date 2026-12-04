using System;
using System.Collections.Generic;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    public sealed class PlayerHandItems : MonoBehaviour
    {
        public const int BowId = 9901;
        [Serializable]
        private struct Entry
        {
            public int ItemId;
            public GameObject Model;
            public WeaponHitVolume Weapon;
            public HandItemKind Kind;
            public AnimationClip UseClip;
        }

        [Serializable]
        private struct BowClips
        {
            public AnimationClip Idle, Draw, AimHold, Lower, Release;
            public AnimationClip AimForward, AimBackward, StrafeLeft, StrafeRight;
        }

        [SerializeField] private Entry[] _items;
        [SerializeField] private BowClips _bowClips;
        [SerializeField] private PlayerCombatController _combat;
        [SerializeField] private Animator _animator;
        [SerializeField] private GameObject _arrowPrefab;
        [SerializeField] private Transform _bow, _nockedArrow;
        private HandGrip _right, _left;
        private Transform _model, _arm, _elbow, _hand, _chest;
        private SkinnedMeshRenderer _bowSkin;
        private int _drawShape, _layer;
        private float _restDepth, _fullDepth;
        private int _visibleId;
        private MotionPhase _phase;
        private double _started;
        private string _playing;
        private readonly List<KeyValuePair<AnimationClip, AnimationClip>> _itemOverrides = new();
        private Entry _equipped;
        private AnimatorOverrideController _overrides;
        private bool _allowRestPose;

        internal double ServerTime { get; set; }
        internal float DrawSeconds => _bowClips.Draw.length;
        internal float ReleaseSeconds => _bowClips.Release.length;
        internal Vector3 ArrowOrigin => _left.Center;
        internal float UseSeconds(int id) => id == _visibleId && _equipped.UseClip != null
            ? _equipped.UseClip.length : 0;

        private AnimationClip ClipFor(string state)
        {
            if (state == "ItemUse") return _equipped.UseClip;
            if (_equipped.Kind != HandItemKind.Bow) return null;
            return state switch
            {
                "ItemHold" => _bowClips.Idle,
                "BowDraw" => _bowClips.Draw,
                "BowAimHold" => _bowClips.AimHold,
                "BowLower" => _bowClips.Lower,
                "BowRelease" => _bowClips.Release,
                "AN_Explorer_AimIdle" => _bowClips.AimHold,
                "AN_Explorer_AimForward" => _bowClips.AimForward,
                "AN_Explorer_AimBackward" => _bowClips.AimBackward,
                "AN_Explorer_StrafeLeft" => _bowClips.StrafeLeft,
                "AN_Explorer_StrafeRight" => _bowClips.StrafeRight,
                _ => null
            };
        }

        internal HandItemKind Kind(int id)
        {
            foreach (var item in _items)
                if (item.ItemId == id) return item.Kind;
            return HandItemKind.Empty;
        }
        private void Awake()
        {
            _overrides = new AnimatorOverrideController(_animator.runtimeAnimatorController);
            _animator.runtimeAnimatorController = _overrides;
            _overrides.GetOverrides(_itemOverrides);
            _itemOverrides.RemoveAll(pair => pair.Key.name is not
                ("ItemHold" or "ItemUse" or "BowDraw" or "BowAimHold" or "BowLower" or "BowRelease"
                or "AN_Explorer_AimIdle" or "AN_Explorer_AimForward" or "AN_Explorer_AimBackward"
                or "AN_Explorer_StrafeLeft" or "AN_Explorer_StrafeRight"));
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in _animator.GetComponentsInChildren<Transform>(true))
                bones.TryAdd(bone.name, bone);
            _left = new HandGrip(name => bones[name], "L");
            _right = new HandGrip(name => bones[name], "R");
            _arm = bones["UpperArm.R"];
            _elbow = bones["Forearm.R"];
            _hand = bones["Hand.R"];
            _chest = bones["Chest"];
            _bowSkin = _bow.GetComponentInChildren<SkinnedMeshRenderer>(true);
            _drawShape = _bowSkin.sharedMesh.GetBlendShapeIndex("Draw");
            _restDepth = -_bow.Find("NockRest").localPosition.z;
            _fullDepth = -_bow.Find("NockDrawn").localPosition.z;
            _layer = _animator.GetLayerIndex("HandItem");
        }

        /// <summary>장착할 수 있는 아이템 ID 또는 빈손을 반환한다.</summary>
        public int ResolveItemId(int itemId)
        {
            foreach (var item in _items)
                if (item.ItemId == itemId && item.Model != null) return itemId;
            return 0;
        }

        /// <summary>현재 아이템의 모델 하나와 해당 무기 판정을 연결한다.</summary>
        public void Show(int itemId)
        {
            _visibleId = itemId;
            _model = null;
            _equipped = default;
            foreach (var item in _items)
            {
                bool selected = item.ItemId == itemId;
                item.Model.SetActive(selected);
                if (selected)
                {
                    _equipped = item;
                    _model = item.Model.transform;
                }
            }
            _nockedArrow.gameObject.SetActive(false);
            _combat.SetWeapon(_equipped.Weapon);
            for (int i = 0; i < _itemOverrides.Count; i++)
            {
                var key = _itemOverrides[i].Key;
                _itemOverrides[i] = new(key, ClipFor(key.name));
            }
            _overrides.ApplyOverrides(_itemOverrides);
            _playing = null;
        }

        internal void SetMotion(int id, MotionPhase phase, double started, double now, bool alive)
        {
            if (id != _visibleId) Show(id);
            _phase = phase;
            ServerTime = now;
            _allowRestPose = alive;
            string state = phase switch
            {
                MotionPhase.Acting => "ItemUse",
                MotionPhase.Drawing => "BowDraw",
                MotionPhase.Holding => "BowAimHold",
                MotionPhase.Lowering => "BowLower",
                MotionPhase.Releasing => "BowRelease",
                _ => "ItemHold"
            };
            var clip = alive ? ClipFor(state) : null;
            if (clip != null && (_playing != state || _started != started))
            {
                float time = Mathf.Max(0, (float)(now - started));
                float offset = state is "ItemHold" or "BowAimHold"
                    ? Mathf.Repeat(time, clip.length) : Mathf.Min(time, clip.length);
                _animator.CrossFadeInFixedTime("HandItem." + state, .08f, _layer, offset);
            }
            _animator.SetLayerWeight(_layer, clip != null ? 1 : 0);
            _playing = clip != null ? state : null;
            _started = started;
        }

        private void LateUpdate()
        {
            if (_model == null) return;
            if (_visibleId == BowId)
            {
                var grip = _left.Center;
                float age = (float)(ServerTime - _started);
                float amount = _phase switch
                {
                    MotionPhase.Drawing => Mathf.Clamp01(age / DrawSeconds),
                    MotionPhase.Lowering => Mathf.Clamp01(1 - age / DrawSeconds),
                    MotionPhase.Holding => 1, _ => 0
                };
                Vector3 offset = Vector3.Lerp(-_animator.transform.forward * _restDepth, _right.Pinch - grip, amount);
                _bow.SetPositionAndRotation(grip, Quaternion.LookRotation(-offset, _left.Up));
                float shape = Mathf.InverseLerp(_restDepth, _fullDepth, offset.magnitude);
                _bowSkin.SetBlendShapeWeight(_drawShape, shape * 100);
                bool nocked = _playing != null && _phase is MotionPhase.Drawing or MotionPhase.Holding or MotionPhase.Lowering;
                _nockedArrow.gameObject.SetActive(nocked);
                if (nocked)
                {
                    var nock = grip - _bow.forward * Mathf.Lerp(_restDepth, _fullDepth, shape);
                    var guide = grip + _bow.up * .045f + _bow.right * .022f;
                    _nockedArrow.SetPositionAndRotation(nock, Quaternion.LookRotation(guide - nock, _bow.up));
                }
                return;
            }

            if (_allowRestPose && _playing == null && _visibleId != 1003 && _phase != MotionPhase.Acting)
            {
                float reach = Vector3.Distance(_arm.position,_elbow.position) + Vector3.Distance(_elbow.position,_hand.position);
                var frame = _animator.transform;
                float drop = _visibleId == 1002 ? .36f : _visibleId == 1005 ? .1f : .22f;
                var target = _chest.position + (frame.right*.34f + frame.forward*.48f - frame.up*drop)*reach;
                for (int i = 0; i < 5; i++)
                {
                    _elbow.rotation = Quaternion.FromToRotation(_hand.position-_elbow.position,target-_elbow.position)*_elbow.rotation;
                    _arm.rotation = Quaternion.FromToRotation(_hand.position-_arm.position,target-_arm.position)*_arm.rotation;
                }
            }
            var center = _visibleId == 1005 ? _right.Pinch : _right.Center;
            float shift = _visibleId == 1001 ? -.033f : _visibleId == 1005 ? -.037f : 0;
            _model.SetPositionAndRotation(center + _right.Up * shift, _right.Rotation);
        }

        private void OnDestroy()
        {
            if (_overrides != null) Destroy(_overrides);
        }

        internal void LaunchArrow(Vector3 position, Vector3 direction, Action<Collider> onImpact)
        {
            var arrow = Instantiate(_arrowPrefab, position, Quaternion.LookRotation(direction));
            arrow.AddComponent<PlayerArrowFlight>().Launch(_animator.transform, onImpact);
        }
    }
}
