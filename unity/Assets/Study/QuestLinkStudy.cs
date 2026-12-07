#if EXHIBITION_XR
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SpatialTracking;
using UnityEngine.UI;
using UnityEngine.XR;
using XRController = UnityEngine.InputSystem.XR.XRController;

namespace FieldStudy {
    sealed class QuestLinkStudy {
        readonly Camera camera;
        readonly Transform rig;
        readonly Gallery gallery;
        readonly RectTransform screen;
        readonly Image rightReticle,leftReticle;
        bool rightHeld, leftHeld, rightNear, leftNear, live, placed;
        bool confirmHeld;
        const float EntryDistance=.50f;
        bool centerHeld;
        float facingAwaySince=-1;
        public bool CenteredThisFrame {get;private set;}
        public bool ShutterPressed {get;private set;}
        Quaternion reference;

        public QuestLinkStudy(Gallery gallery,out StudyUI ui) {
            this.gallery=gallery;
            rig=new GameObject("Exhibition tracking origin").transform;
            camera=new GameObject("Stereo exhibition camera").AddComponent<Camera>();
            camera.transform.SetParent(rig,false);
            camera.stereoTargetEye=StereoTargetEyeMask.Both;
            camera.nearClipPlane=.035f;
            camera.farClipPlane=55;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;
            var tracking=camera.gameObject.AddComponent<TrackedPoseDriver>();
            tracking.UseRelativeTransform=false;
            tracking.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice,TrackedPoseDriver.TrackedPose.Center);
            ui=new StudyUI(gallery.Surface,camera);
            screen=(RectTransform)ui.Canvas.transform;
            rightReticle=MakeReticle();
            leftReticle=MakeReticle();
        }

        Image MakeReticle() {
            var marker=new GameObject("Selection pointer",typeof(RectTransform),typeof(Image));
            marker.layer=StudyUI.QuestLayer;
            marker.transform.SetParent(screen,false);
            var reticle=marker.GetComponent<Image>();
            reticle.color=StudyUI.ColorOf("EAB743");
            reticle.raycastTarget=false;
            reticle.rectTransform.sizeDelta=new Vector2(18,18);
            reticle.enabled=false;
            return reticle;
        }

        static bool TryHead(out Vector3 position,out Quaternion rotation) {
            position=Vector3.zero;rotation=Quaternion.identity;
            var head=InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            return head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked) && tracked &&
                head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition,out position) &&
                head.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation,out rotation);
        }

        public bool Recenter() {
            if(!TryHead(out var position,out var head))return false;
            var forward=Vector3.ProjectOnPlane(head*Vector3.forward,Vector3.up);
            if(forward.sqrMagnitude<.03f)return false;
            reference=Quaternion.LookRotation(forward,Vector3.up);
            var alignment=Quaternion.Inverse(reference);
            rig.SetPositionAndRotation(gallery.ViewingPosition-alignment*position,alignment);
            Camera.onPreRender-=VerifyExhibitDirection;
            Camera.onPreRender+=VerifyExhibitDirection;
            placed=false;
            facingAwaySince=-1;
            return true;
        }

        public void TrackingResumed() {
            if(!live) {initialized=false;placed=false;facingAwaySince=-1;}
        }

        void VerifyExhibitDirection(Camera rendering) {
            if(rendering!=camera || !camera.stereoEnabled)return;
            var left=camera.WorldToViewportPoint(gallery.PlinthCenter,Camera.MonoOrStereoscopicEye.Left);
            var right=camera.WorldToViewportPoint(gallery.PlinthCenter,Camera.MonoOrStereoscopicEye.Right);
            Debug.Log($"Exhibition VR: plinth after alignment, left={left:F2} right={right:F2}");
            var field=screen.GetComponentInChildren<InputField>();
            if(field && field.name=="Participant number") {
                var rect=(RectTransform)field.transform;
                var center=rect.TransformPoint(rect.rect.center);
                Debug.Log($"Exhibition VR: entry distance={Vector3.Distance(center,camera.transform.position):F2}m, angle={Vector3.Angle(center-camera.transform.position,camera.transform.forward):F1}deg");
            }
            Camera.onPreRender-=VerifyExhibitDirection;
        }
        public void Dispose() {Camera.onPreRender-=VerifyExhibitDirection;}

        public Vector2? ReadPose() {
            if(!TryHead(out _,out var head)) return null;
            var direction=(Quaternion.Inverse(reference)*head)*Vector3.forward;
            return new Vector2(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,
                Mathf.Asin(Mathf.Clamp(direction.y,-1,1))*Mathf.Rad2Deg);
        }

        public void ApplyCapturePose() {
            if(TryHead(out var position,out var rotation))
                gallery.Camera.transform.SetPositionAndRotation(rig.TransformPoint(position),rig.rotation*rotation);
        }

        public void SetLive(bool value) {
            live=value;
            if(live) {
                screen.SetParent(camera.transform,false);
                screen.localPosition=Vector3.forward*StudyUI.PanelDistance;
                screen.localRotation=Quaternion.identity;
            } else {
                screen.SetParent(null,true);
                placed=false;
                gallery.Highlight(false);
            }
        }

        struct Pointer {
            public bool hit,pressed;
            public Vector2 local;
        }
        static XRController TrackedController(UnityEngine.InputSystem.Utilities.InternedString hand) {
            foreach(var device in InputSystem.devices) {
                if(!(device is XRController controller) || !controller.isTracked.isPressed)continue;
                foreach(var usage in controller.usages)if(usage==hand)return controller;
            }
            return null;
        }

        static void ShowPointer(Image marker,Pointer pointer,bool visible) {
            marker.enabled=visible&&pointer.hit;
            if(marker.enabled)marker.rectTransform.localPosition=new Vector3(pointer.local.x,pointer.local.y,-1);
        }

        Pointer ReadPointer(XRController device,ref bool held,ref bool near) {
            var result=new Pointer();
            if(device==null || !device.isTracked.isPressed) {held=near=false;return result;}
            var aim=device.TryGetChildControl<QuaternionControl>("pointerRotation");
            var origin=device.TryGetChildControl<Vector3Control>("pointerPosition");
            var trigger=device.TryGetChildControl<AxisControl>("trigger");
            var pinch=device.TryGetChildControl<AxisControl>("pinchValue");
            bool down=(trigger?.ReadValue()??0)>.55f || (pinch?.ReadValue()??0)>.75f ||
                (device.TryGetChildControl<ButtonControl>("triggerPressed")?.isPressed??false);
            result.pressed=down&&!held;
            held=down;
            if(live) {near=false;return result;}
            var rotation=aim!=null?aim.ReadValue():device.deviceRotation.ReadValue();
            var ray=new Ray(rig.TransformPoint(origin!=null?origin.ReadValue():device.devicePosition.ReadValue()),
                rig.rotation*rotation*Vector3.forward);
            var plane=new Plane(-screen.forward,screen.position);
            var finger=device.TryGetChildControl<Vector3Control>("pokePosition");
            var contact=finger!=null?rig.TransformPoint(finger.ReadValue()):ray.origin;
            float gap=plane.GetDistanceToPoint(contact);
            var closePoint=screen.InverseTransformPoint(contact);
            bool touching=gap<.035f && gap>-.035f && screen.rect.Contains(closePoint);
            if(touching) {
                result.hit=true;result.local=closePoint;result.pressed|=!near;
            } else if(plane.Raycast(ray,out float distance)) {
                result.local=screen.InverseTransformPoint(ray.GetPoint(distance));
                result.hit=screen.rect.Contains(result.local);
            }
            near=touching;
            return result;
        }

        public bool UpdateController(bool duringBroadcast,bool onHome) {
            var rightDevice=TrackedController(UnityEngine.InputSystem.CommonUsages.RightHand);
            var leftDevice=TrackedController(UnityEngine.InputSystem.CommonUsages.LeftHand);
            bool center=(rightDevice?.TryGetChildControl<ButtonControl>("thumbstickClicked")?.isPressed??false) ||
                (leftDevice?.TryGetChildControl<ButtonControl>("thumbstickClicked")?.isPressed??false);
            CenteredThisFrame=center&&!centerHeld&&Recenter();
            centerHeld=center;
            if(!live && !TryHead(out _,out _))TrackingResumed();
            if(onHome && initialized && TryHead(out _,out var head)) {
                // Startup tracking can be valid while the headset is resting on a desk.
                var forward=rig.rotation*head*Vector3.forward;
                if(forward.z<-.25f) {
                    if(facingAwaySince<0)facingAwaySince=Time.unscaledTime;
                    else if(Time.unscaledTime-facingAwaySince>.7f)Recenter();
                } else facingAwaySince=-1;
            }
            if(!live && (onHome||!placed) && TryHead(out var position,out var rotation)) {
                if(!initialized) {
                    if(!Recenter())return false;
                    initialized=true;
                    Debug.Log("Exhibition VR: tracked stereo menu ready");
                }
                var eye=rig.TransformPoint(position);
                var forward=rig.rotation*rotation*Vector3.forward;
                var offset=screen.position-eye;
                if(!placed || (onHome && (offset.magnitude>.68f || offset.magnitude<.27f ||
                    Vector3.Dot(offset.normalized,forward)<.65f))) {
                    var facing=onHome?rig.rotation*rotation:Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,Vector3.up).normalized);
                    screen.SetPositionAndRotation(eye+facing*Vector3.forward*(onHome?EntryDistance:StudyUI.PanelDistance),facing);
                    placed=true;
                }
            }
            var right=ReadPointer(rightDevice,ref rightHeld,ref rightNear);
            var left=ReadPointer(leftDevice,ref leftHeld,ref leftNear);
            bool confirmDown=(rightDevice?.TryGetChildControl<ButtonControl>("primaryButton")?.isPressed??false) ||
                (leftDevice?.TryGetChildControl<ButtonControl>("primaryButton")?.isPressed??false);
            bool pressed=confirmDown&&!confirmHeld;
            confirmHeld=confirmDown;
            bool leftPinch=leftDevice?.TryGetChildControl<AxisControl>("pinchValue")!=null;
            ShutterPressed=duringBroadcast&&(right.pressed||(!leftPinch&&left.pressed));
            ShowPointer(rightReticle,right,!duringBroadcast);
            ShowPointer(leftReticle,left,!duringBroadcast);
            if(duringBroadcast)return pressed||(leftPinch&&left.pressed);
            var pointer=right.hit&&right.pressed?right:left;
            if(!pointer.hit||!pointer.pressed)return false;
            var world=screen.TransformPoint(pointer.local);
            foreach(var control in Selectable.allSelectablesArray) {
                var rect=(RectTransform)control.transform;
                if(!rect.IsChildOf(screen) || !control.IsInteractable() || !rect.rect.Contains(rect.InverseTransformPoint(world)))continue;
                var data=new PointerEventData(EventSystem.current) {button=PointerEventData.InputButton.Left,
                    position=camera.WorldToScreenPoint(world)};
                EventSystem.current.SetSelectedGameObject(control.gameObject,data);
                ExecuteEvents.Execute(control.gameObject,data,ExecuteEvents.pointerClickHandler);
                Debug.Log("Exhibition VR: menu selection dispatched");
                break;
            }
            return false;
        }
        bool initialized;
    }
}
#endif
