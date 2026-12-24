using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    /// <summary>당김 상태를 장착된 활의 시위와 화살에 표시한다.</summary>
    public sealed class BowHandView : MonoBehaviour
    {
        [SerializeField] private Transform _bow;
        [SerializeField] private SkinnedMeshRenderer _string;
        [SerializeField] private Transform _rest;
        [SerializeField] private Transform _drawn;
        [SerializeField] private Transform _arrow;

        private int _drawShape;

        private void Awake()
        {
            _drawShape = _string.sharedMesh.GetBlendShapeIndex("Draw");
        }

        internal void Apply(Transform grip, Vector3 facing, Vector3 pinch, float draw, bool nocked)
        {
            float rest = -_rest.localPosition.z;
            float full = -_drawn.localPosition.z;
            Vector3 offset = Vector3.Lerp(-facing * rest, pinch - grip.position, draw);
            _bow.SetPositionAndRotation(grip.position, Quaternion.LookRotation(-offset, grip.up));
            float weight = Mathf.InverseLerp(rest, full, offset.magnitude);
            _string.SetBlendShapeWeight(_drawShape, weight * 100f);
            _arrow.gameObject.SetActive(nocked);
            if (!nocked) return;
            Vector3 nock = Vector3.Lerp(_rest.position, _drawn.position, weight);
            Vector3 guide = grip.position + _bow.up * .045f + _bow.right * .022f;
            _arrow.SetPositionAndRotation(nock, Quaternion.LookRotation(guide - nock, _bow.up));
        }
    }
}
