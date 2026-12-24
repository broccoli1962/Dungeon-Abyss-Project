using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>확정된 장착 데이터의 손 모델 하나를 소유하고 무기 판정을 연결한다.</summary>
    public sealed class PlayerHandItems : MonoBehaviour
    {
        [SerializeField] private PlayerCombatController _combat;
        [SerializeField] private WeaponHitVolume _meleeVolume;
        [SerializeField] private Transform _rightSocket;
        [SerializeField] private Transform _leftSocket;
        [SerializeField] private Transform _thumbTip, _indexTip;
        private HeldItemView _view;
        private BowHandView _bow;
        private int _selected = -1;
        private float _draw;
        private bool _nocked;

        internal Vector3 ArrowOrigin => _leftSocket.position;
        internal Vector3 ThrowOrigin => _view != null ? _view.transform.position : _rightSocket.position;
        internal Quaternion ThrowRotation => _view != null ? _view.transform.rotation : _rightSocket.rotation;
        private bool _hidden;

        internal void SetReleased(bool hidden)
        {
            _hidden = hidden;
            if (_view != null && _view.gameObject.activeSelf == hidden)
                _view.gameObject.SetActive(!hidden);
        }

        /// <summary>준비된 프리팹을 지정 손 소켓에 붙이고 근접 볼륨을 연결한다.</summary>
        internal void Show(int itemId, HeldItemView prefab)
        {
            if (_selected == itemId && (_view != null || prefab == null)) return;
            _selected = itemId;
            RemoveView();
            _combat.SetWeapon(null);
            if (prefab == null) return;
            if (prefab.Action == HeldItemAction.Melee)
            {
                _meleeVolume.ConfigureLocalBox(prefab.HitCenter, prefab.HitHalfExtents);
                _combat.SetWeapon(_meleeVolume);
            }
            Transform socket = prefab.LeftHand ? _leftSocket : _rightSocket;
            _view = Instantiate(prefab, socket, false);
            _view.AlignGrip(socket);
            _view.gameObject.SetActive(!_hidden);
            _view.TryGetComponent(out _bow);
            UpdateBow();
        }

        internal void SetBowPose(float draw, bool nocked)
        {
            _draw = Mathf.Clamp01(draw);
            _nocked = nocked;
        }

        private void LateUpdate() => UpdateBow();

        private void UpdateBow()
        {
            if (_bow == null) return;
            Vector3 pinch = (_thumbTip.position + _indexTip.position) * .5f;
            _bow.Apply(_leftSocket, _combat.transform.forward, pinch, _draw, _nocked);
        }

        private void RemoveView()
        {
            _bow = null;
            _draw = 0;
            _nocked = false;
            if (_view == null) return;
            _view.gameObject.SetActive(false);
            Destroy(_view.gameObject);
            _view = null;
        }

    }
}
