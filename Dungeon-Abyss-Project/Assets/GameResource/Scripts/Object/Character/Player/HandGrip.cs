using System;
using UnityEngine;

namespace DdaIT.Object.Character.Player
{
    public sealed class HandGrip
    {
        private readonly Transform _hand, _index, _little, _thumbTip, _middleMid, _indexTip;

        public HandGrip(Func<string, Transform> bone, string side)
        {
            _hand = bone("Hand." + side);
            _index = bone("Index." + side);
            _little = bone("Little." + side);
            _thumbTip = bone("ThumbTip." + side);
            _middleMid = bone("MiddleMid." + side);
            _indexTip = bone("IndexTip." + side);
        }

        public Vector3 Pinch => (_thumbTip.position + _indexTip.position) * .5f;
        public Vector3 Center => Vector3.Lerp((_thumbTip.position + _middleMid.position) * .5f,
            (_index.position + _little.position) * .5f, .18f);
        public Vector3 Up => (_index.position - _little.position).normalized;
        public Quaternion Rotation => Quaternion.LookRotation(
            Vector3.ProjectOnPlane(_middleMid.position - _hand.position, Up), Up);
    }
}
