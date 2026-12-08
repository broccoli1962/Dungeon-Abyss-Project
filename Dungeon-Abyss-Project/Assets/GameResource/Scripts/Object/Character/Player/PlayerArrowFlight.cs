using System;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    public sealed class PlayerArrowFlight : MonoBehaviour
    {
        private const float SPEED = 16f;
        private const float MAX_RANGE = 24f;
        private float _travelled;
        private Transform _owner;
        private Action<Collider> _onImpact;

        internal void Launch(Transform owner, Action<Collider> onImpact)
        {
            _owner = owner;
            _onImpact = onImpact;
        }

        private void FixedUpdate()
        {
            float step = Mathf.Min(SPEED * Time.fixedDeltaTime, MAX_RANGE - _travelled);
            var hits = Physics.RaycastAll(transform.position, transform.forward, step, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            RaycastHit nearest = default;
            float distance = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if ((_owner != null && hit.transform.IsChildOf(_owner)) || hit.distance >= distance) continue;
                nearest = hit;
                distance = hit.distance;
            }
            if (nearest.collider != null)
            {
                _onImpact?.Invoke(nearest.collider);
                Destroy(gameObject);
                return;
            }
            transform.position += transform.forward * step;
            _travelled += step;
            if (_travelled >= MAX_RANGE) Destroy(gameObject);
        }
    }
}
