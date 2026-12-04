using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DdaIT.EditorTools
{
    internal sealed class ItemMotionPreview : IDisposable
    {
        private const string Explorer = "Assets/GameResource/External/Models/ExplorerPlayer/";
        private const string Swing = Explorer + "Animations/SwingAnything/AN_Explorer_";
        private const string Longbow = Explorer + "Animations/Longbow/AN_Explorer_Longbow_Standing";
        private const string Consumables = Explorer + "Animations/Consumables/AN_Explorer_";
        private const string Props = "Assets/GameResource/Prefab/InGame/HandItems/";
        private const string BOW_PREFAB = Explorer + "Equipment/WoodlandBow/ExplorerWoodenBow.prefab";
        private const string SWORD_PREFAB = Explorer + "Equipment/IronSword/ExplorerIronSword.prefab";
        private const string ARROW_PREFAB = Explorer + "Equipment/IronArrow/ExplorerIronArrow.prefab";
        private const float ARROW_FLIGHT_SECONDS = .4f;
        private readonly AnimationClip _idle = Load<AnimationClip>(Swing + "Idle.anim");
        private readonly AnimationClip _guard = Load<AnimationClip>(Swing + "AimIdle.anim");
        private readonly AnimationClip _slash = Load<AnimationClip>(Swing + "Attack.anim");
        private readonly AnimationClip _eat = Load<AnimationClip>(Consumables + "EatApple.anim");
        private readonly AnimationClip _drink = Load<AnimationClip>(Consumables + "DrinkPotion.anim");
        private readonly AnimationClip _bowIdle = Load<AnimationClip>(Longbow + "Idle01.anim");
        private readonly AnimationClip _draw = Load<AnimationClip>(Longbow + "DrawArrow.anim");
        private readonly AnimationClip _lower = Load<AnimationClip>("Assets/GameResource/Animation/Explorer_BowLower.anim");
        private readonly AnimationClip _hold = Load<AnimationClip>(Longbow + "AimIdle01.anim");
        private readonly AnimationClip _release = Load<AnimationClip>(Longbow + "AimRecoil.anim");
        private readonly PreviewRenderUtility _preview;
        private readonly GameObject _actor;
        private readonly Transform _arm, _elbow, _right, _head, _chest;
        private readonly Dictionary<PreviewItem, GameObject> _props = new();
        private readonly HandGrip _rightGrip, _leftGrip;
        private readonly Transform[] _bowSegments = Array.Empty<Transform>();
        private readonly Transform _bowModel, _arrowModel;
        private readonly SkinnedMeshRenderer _bowRenderer;
        private readonly int _drawShape;
        private readonly float _restDepth, _drawnDepth;
        private readonly float _swordGripOffset;
        private readonly Transform[] _bones;
        private readonly Pose[] _transitionPose;
        private double _blendStart = double.NegativeInfinity;
        private Vector3 _arrowOrigin, _arrowDirection;
        private double _shotTime = double.NegativeInfinity;
        internal ItemMotionPlayback Playback { get; }
        internal Vector3 RightHand => _right.position;
        private AnimationClip ActionClip => Playback.Item switch
        {
            PreviewItem.Sword => _slash,
            PreviewItem.Apple => _eat,
            PreviewItem.Potion => _drink,
            _ => null
        };

        // 손목 피벗과 실제 파지점은 다르므로 현재 포즈의 손가락 사이에서 기준을 구한다.
        private sealed class HandGrip
        {
            private readonly Transform _hand, _index, _little, _thumbTip, _middleMid, _indexTip;

            internal HandGrip(ItemMotionPreview rig, string side)
            {
                _hand = rig.Bone("Hand." + side);
                _index = rig.Bone("Index." + side);
                _little = rig.Bone("Little." + side);
                _thumbTip = rig.Bone("ThumbTip." + side);
                _middleMid = rig.Bone("MiddleMid." + side);
                _indexTip = rig.Bone("IndexTip." + side);
            }

            internal Vector3 Pinch => (_thumbTip.position + _indexTip.position) * .5f;
            internal Vector3 Center => Vector3.Lerp((_thumbTip.position + _middleMid.position) * .5f,
                (_index.position + _little.position) * .5f, .18f);
            internal Vector3 Up => (_index.position - _little.position).normalized;
            internal Quaternion Rotation => Quaternion.LookRotation(
                Vector3.ProjectOnPlane(_middleMid.position - _hand.position, Up), Up);
        }

        internal ItemMotionPreview()
        {
            _preview = new PreviewRenderUtility();
            try
            {
                _actor = _preview.InstantiatePrefabInScene(Load<GameObject>(Explorer + "ExplorerPlayer.fbx"));
                if (_actor.TryGetComponent<Animator>(out var animator)) animator.enabled = false;
                _arm = Bone("UpperArm.R");
                _elbow = Bone("Forearm.R");
                _right = Bone("Hand.R");
                _head = Bone("Head");
                _chest = Bone("Chest");
                _rightGrip = new HandGrip(this, "R");
                _leftGrip = new HandGrip(this, "L");
                _bones = _chest.root.GetComponentsInChildren<Transform>(true);
                _transitionPose = new Pose[_bones.Length];
                var bowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BOW_PREFAB);
                if (bowPrefab != null)
                {
                    var bow = _preview.InstantiatePrefabInScene(bowPrefab);
                    _props.Add(PreviewItem.Bow, bow);
                    _bowModel = bow.transform;
                    _bowRenderer = bow.GetComponentInChildren<SkinnedMeshRenderer>();
                    _drawShape = _bowRenderer.sharedMesh.GetBlendShapeIndex("Draw");
                    _restDepth = -_bowModel.Find("NockRest").localPosition.z;
                    _drawnDepth = -_bowModel.Find("NockDrawn").localPosition.z;
                }
                else
                    _bowSegments = CreatePlaceholderBow();
                var arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ARROW_PREFAB);
                if (arrowPrefab != null)
                    _arrowModel = _preview.InstantiatePrefabInScene(arrowPrefab).transform;
                AddProp(PreviewItem.Potion, Load<GameObject>(Props + "SmallPotion.prefab"));
                AddProp(PreviewItem.Apple, Load<GameObject>(Props + "Apple.prefab"));
                AddProp(PreviewItem.Scrap, Load<GameObject>(Props + "IronScrap.prefab"));
                AddProp(PreviewItem.Ring, Load<GameObject>(Props + "Ring.prefab"));
                var sword = AssetDatabase.LoadAssetAtPath<GameObject>(SWORD_PREFAB);
                if (sword == null)
                {
                    sword = Load<GameObject>("Assets/GameResource/Prefab/InGame/Weapon/TestSword.prefab");
                    _swordGripOffset = .27f;
                }
                AddProp(PreviewItem.Sword, sword);
                Playback = new ItemMotionPlayback(_draw.length, _release.length);
                _preview.cameraFieldOfView = 31f;
                _preview.camera.nearClipPlane = .01f;
                _preview.camera.farClipPlane = 100f;
                _preview.ambientColor = Color.gray;
                _preview.lights[0].intensity = 1.3f;
                _preview.lights[0].transform.rotation = Quaternion.Euler(35,-35,0);
                _preview.lights[1].intensity = .75f;
                Equip(PreviewItem.Sword, 0);
            }
            catch { _preview.Cleanup(); throw; }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("모션 테스트 에셋을 찾을 수 없습니다. " + path);

        private Transform Bone(string name)
        {
            foreach (var bone in _actor.GetComponentsInChildren<Transform>(true))
                if (bone.name == name) return bone;
            throw new InvalidOperationException("탐험가 리그에서 본을 찾을 수 없습니다. " + name);
        }

        private void AddProp(PreviewItem item, GameObject prefab)
        {
            var prop = _preview.InstantiatePrefabInScene(prefab);
            prop.transform.SetParent(_right, false);
            if (item == PreviewItem.Apple) prop.transform.localScale *= 1.25f;
            _props.Add(item,prop);
        }

        private Transform[] CreatePlaceholderBow()
        {
            var wood = Load<Material>(Props + "Cork.mat");
            var stringMaterial = Load<Material>(Props + "Iron.mat");
            var segments = new Transform[7];
            for (int i = 0; i < segments.Length; i++)
            {
                var segment = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _preview.AddSingleGO(segment);
                UnityEngine.Object.DestroyImmediate(segment.GetComponent<Collider>());
                segment.GetComponent<Renderer>().sharedMaterial = i < 5 ? wood : stringMaterial;
                segments[i] = segment.transform;
            }
            return segments;
        }

        internal void Equip(PreviewItem item, double now)
        {
            Playback.Equip(item,now);
            _shotTime = double.NegativeInfinity;
            _blendStart = double.NegativeInfinity;
            foreach (var segment in _bowSegments) segment.gameObject.SetActive(item == PreviewItem.Bow);
            foreach (var pair in _props) pair.Value.SetActive(pair.Key == item);
            if (_arrowModel != null) _arrowModel.gameObject.SetActive(false);
            Sample(now);
        }

        internal void Aim(bool held, double now)
        {
            if (Playback.Aiming == held) return;
            Sample(now);
            if (Playback.Item == PreviewItem.Bow)
                CapturePose(now);
            Playback.Aim(held, now);
        }

        private void CapturePose(double now)
        {
            _blendStart = now;
            for (int i = 0; i < _bones.Length; i++)
                _transitionPose[i] = new Pose(_bones[i].localPosition, _bones[i].localRotation);
        }

        internal void Attack(double now)
        {
            Sample(now);
            if (!Playback.Attack(now, ActionClip?.length ?? 0f) || Playback.Item != PreviewItem.Bow) return;
            _arrowOrigin = _arrowModel != null ? _arrowModel.position : _leftGrip.Center;
            _arrowDirection = _arrowModel != null ? _arrowModel.forward : (_leftGrip.Center - _rightGrip.Pinch).normalized;
            _shotTime = now;
        }

        internal AnimationClip Sample(double now)
        {
            var previous = Playback.Phase;
            Playback.Tick(now);
            if (Playback.Item == PreviewItem.Bow && previous != Playback.Phase)
                CapturePose(Playback.Started);
            var phase = Playback.Phase;
            var item = Playback.Item;
            AnimationClip clip = _idle;
            if (phase == MotionPhase.Acting)
                clip = ActionClip;
            else if (item == PreviewItem.Bow)
            {
                clip = phase switch {
                    MotionPhase.Drawing => _draw, MotionPhase.Holding => _hold,
                    MotionPhase.Releasing => _release, MotionPhase.Lowering => _lower, _ => _bowIdle
                };
            }
            else if (item == PreviewItem.Sword)
                clip = _guard;

            float age = (float)(now - Playback.Started);
            bool once = phase == MotionPhase.Drawing || phase == MotionPhase.Releasing || phase == MotionPhase.Acting || phase == MotionPhase.Lowering;
            clip.SampleAnimation(_actor, once ? Mathf.Clamp(age,0,clip.length) : Mathf.Repeat(age,clip.length));
            if (item == PreviewItem.Bow)
            {
                float blend = Mathf.SmoothStep(0, 1, (float)(now - _blendStart) / .10f);
                if (blend < 1f)
                    for (int i = 0; i < _bones.Length; i++)
                    {
                        var bone = _bones[i];
                        bone.localPosition = Vector3.Lerp(_transitionPose[i].position, bone.localPosition, blend);
                        bone.localRotation = Quaternion.Slerp(_transitionPose[i].rotation, bone.localRotation, blend);
                    }
                Vector3 nock = FitBow(now);
                if (_arrowModel != null) FitArrow(now, nock);
            }
            else if (item != PreviewItem.Empty)
            {
                if (phase != MotionPhase.Acting && item != PreviewItem.Sword) RestArm(item);
                var prop = _props[item].transform;
                prop.rotation = _rightGrip.Rotation;
                Vector3 grip = item == PreviewItem.Ring ? _rightGrip.Pinch : _rightGrip.Center;
                // 병목, 검 손잡이, 반지 테두리가 각각 파지점에 오도록 모델 원점을 보정한다.
                float offset = item switch {
                    PreviewItem.Potion => -.033f, PreviewItem.Sword => _swordGripOffset,
                    PreviewItem.Ring => -.037f, _ => 0f
                };
                prop.position = grip + prop.up * offset;
            }
            return clip;
        }

        private void RestArm(PreviewItem item)
        {
            // 소품을 들고 대기할 때만 오른팔 위치를 보정한다.
            float reach = Vector3.Distance(_arm.position,_elbow.position) + Vector3.Distance(_elbow.position,_right.position);
            var frame = _actor.transform;
            var rest = _chest.position + (frame.right*.34f + frame.forward*.48f - frame.up*.22f)*reach;
            if (item == PreviewItem.Scrap) rest -= frame.up * (.14f*reach);
            if (item == PreviewItem.Ring) rest += frame.up * (.12f*reach);
            Reach(rest);
        }

        private void Reach(Vector3 target)
        {
            // 두 관절을 반복 회전해 현재 클립의 팔꿈치 방향을 유지한다.
            for (int i=0;i<5;i++)
            {
                TurnTowards(_elbow,target);
                TurnTowards(_arm,target);
            }
        }

        private void TurnTowards(Transform joint, Vector3 target)
        {
            var delta = Quaternion.FromToRotation(_right.position-joint.position,target-joint.position);
            joint.rotation = delta*joint.rotation;
        }

        private Vector3 FitBow(double now)
        {
            Vector3 grip = _leftGrip.Center;
            float draw = Playback.DrawAmount(now);
            if (_bowModel != null)
            {
                // 모델 원점은 손잡이이고 당김 형상의 시위 중앙은 로컬 -Z 축을 따라 움직인다.
                Vector3 nockOffset = Vector3.Lerp(-_actor.transform.forward * _restDepth,
                    _rightGrip.Pinch - grip, draw);
                _bowModel.SetPositionAndRotation(grip, Quaternion.LookRotation(-nockOffset, _leftGrip.Up));
                float weight = Mathf.InverseLerp(_restDepth, _drawnDepth, nockOffset.magnitude);
                _bowRenderer.SetBlendShapeWeight(_drawShape, weight * 100f);
                return grip - _bowModel.forward * Mathf.Lerp(_restDepth, _drawnDepth, weight);
            }
            float height = Vector3.Distance(_actor.transform.position, _head.position);
            Vector3 up = _leftGrip.Up * height * .29f;
            Vector3 back = -_actor.transform.forward * height * .07f;
            Vector3 top = grip + up + back, bottom = grip - up + back;
            Vector3 nock = Vector3.Lerp((top + bottom) * .5f, _rightGrip.Pinch, draw);
            Segment(0, grip - up * .15f, grip + up * .15f, .031f);
            Segment(1, grip + up * .15f, grip + up * .58f, .024f);
            Segment(2, grip + up * .58f, top, .017f);
            Segment(3, grip - up * .15f, grip - up * .58f, .024f);
            Segment(4, grip - up * .58f, bottom, .017f);
            Segment(5, top, nock, .003f);
            Segment(6, nock, bottom, .003f);
            return nock;
        }

        private void FitArrow(double now, Vector3 nock)
        {
            float flight = (float)(now - _shotTime);
            bool flying = flight >= 0 && flight < ARROW_FLIGHT_SECONDS;
            bool nocked = Playback.Phase is MotionPhase.Drawing or MotionPhase.Holding or MotionPhase.Lowering;
            _arrowModel.gameObject.SetActive(flying || nocked);
            if (flying)
            {
                float height = Vector3.Distance(_actor.transform.position, _head.position);
                _arrowModel.position = _arrowOrigin + _arrowDirection * (height * 4f * flight);
            }
            else if (nocked)
            {
                Vector3 up = _bowModel != null ? _bowModel.up : _leftGrip.Up;
                Vector3 right = Vector3.Cross(up, _leftGrip.Center - nock).normalized;
                Vector3 guide = _leftGrip.Center + up * .045f + right * .022f;
                _arrowModel.SetPositionAndRotation(nock, Quaternion.LookRotation(guide - nock, up));
            }
        }

        private void Segment(int index, Vector3 start, Vector3 end, float width)
        {
            var part = _bowSegments[index];
            part.position = (start + end) * .5f;
            part.rotation = Quaternion.FromToRotation(Vector3.up, end - start);
            part.localScale = new Vector3(width, (end - start).magnitude * .5f, width);
        }

        internal void Draw(Rect rect, double now, float yaw)
        {
            Sample(now);
            var camera = _preview.camera;
            bool showingBow = Playback.Item == PreviewItem.Bow;
            var center = Vector3.Lerp(_actor.transform.position,_head.position,showingBow ? .66f : .62f);
            float height = Mathf.Max(.5f,Vector3.Distance(_actor.transform.position,_head.position));
            camera.transform.position = center + Quaternion.Euler(-5,yaw,0)*Vector3.forward*(height*(showingBow ? 2.85f : 2.6f));
            camera.transform.LookAt(center);
            _preview.BeginPreview(rect,GUIStyle.none);
            _preview.Render(true);
            GUI.DrawTexture(rect,_preview.EndPreview(),ScaleMode.StretchToFill);
            if (Playback.Item != PreviewItem.Bow || _arrowModel != null) return;

            Vector3 Point(Vector3 world)
            {
                var v = camera.WorldToViewportPoint(world);
                return new Vector3(rect.x+v.x*rect.width,rect.yMax-v.y*rect.height);
            }
            var saved = Handles.color;
            Handles.BeginGUI();
            Handles.color = Color.white;
            float flight = (float)(now-_shotTime);
            if (flight >= 0 && flight < ARROW_FLIGHT_SECONDS)
            {
                var tip = _arrowOrigin + _arrowDirection*(height*(.6f+4f*flight));
                Handles.DrawAAPolyLine(3,Point(tip-_arrowDirection*height*.4f),Point(tip));
            }
            Handles.color = saved;
            Handles.EndGUI();
        }

        public void Dispose() => _preview.Cleanup();
    }
}
