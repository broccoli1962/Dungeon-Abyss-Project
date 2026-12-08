using System;
using Cysharp.Threading.Tasks;
using DdaIT.Object.Management;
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
        private int _request;
        private int _selected;
        private float _draw;
        private bool _nocked;

        internal Vector3 ArrowOrigin => _leftSocket.position;

        /// <summary>테이블에서 장착 외형을 정의한 아이템 ID를 반환한다.</summary>
        public int ResolveItemId(int itemId) =>
            TableManager.TryGetHeldItem(itemId, out _) ? itemId : 0;

        /// <summary>장착을 교체하고 현재 요청에 해당하는 모델만 표시한다.</summary>
        public void Show(int itemId)
        {
            if (_selected == itemId && itemId != 0) return;
            _selected = itemId;
            int request = ++_request;
            RemoveView();
            bool found = TableManager.TryGetHeldItem(itemId, out var definition);
            _combat.SetWeapon(null);
            if (found && definition.Action == HeldItemAction.Melee)
            {
                _meleeVolume.ConfigureLocalBox(definition.HitCenter, definition.HitHalfExtents);
                _combat.SetWeapon(_meleeVolume);
            }
            if (found && !string.IsNullOrWhiteSpace(definition.ModelKey))
                LoadViewAsync(definition.ModelKey, request).Forget();
        }

        private async UniTask LoadViewAsync(string modelKey, int request)
        {
            try
            {
                var prefab = await ResourceManager.LoadComponentAsync<HeldItemView>(modelKey);
                if (this == null || request != _request || prefab == null) return;
                Transform socket = prefab.LeftHand ? _leftSocket : _rightSocket;
                _view = Instantiate(prefab, socket, false);
                _view.AlignGrip(socket);
                _view.TryGetComponent(out _bow);
                UpdateBow();
            }
            catch (Exception error)
            {
                if (this != null && request == _request)
                    Debug.LogError($"[PlayerHandItems] 장착 모델 로드 실패 ({modelKey}): {error.Message}", this);
            }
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

        private void OnDestroy() => ++_request;
    }
}
