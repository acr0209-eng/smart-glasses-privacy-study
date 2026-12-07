using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FieldStudy {
    // All positions use a 1280 x 720 reference panel with a top-left origin.
    public sealed class StudyUI {
        public const string Ink="192F2C", Paper="F5F2E9", Muted="52645D", Accent="9E452B";
        readonly RectTransform panel;
        readonly Image background;
        public const float PanelDistance=.72f;
        public void ShowBackdrop(bool visible) => background.enabled=visible;
        readonly Font font;
        readonly CanvasScaler scale;
        public readonly RenderTexture Feed;
        public Canvas Canvas {get;}
        public StudyUI(RenderTexture feed,Camera headsetCamera=null) {
            Feed=feed;
            if(!headsetCamera) {
                var backing=new GameObject("Display background").AddComponent<Camera>();
                backing.cullingMask=0;backing.clearFlags=CameraClearFlags.SolidColor;backing.backgroundColor=Color.black;
            }
            font=Resources.Load<Font>("NotoSansKR-Regular");
            var go=new GameObject("Wearer display",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            Canvas=go.GetComponent<Canvas>();
            Canvas.renderMode=headsetCamera?RenderMode.WorldSpace:RenderMode.ScreenSpaceOverlay;
            if(headsetCamera) {
                Canvas.worldCamera=headsetCamera;
                go.layer=QuestLayer;
                var surface=(RectTransform)go.transform;
                surface.SetParent(headsetCamera.transform,false);
                surface.sizeDelta=new Vector2(1280,720);
                surface.localPosition=Vector3.forward*PanelDistance;
                float height=2*PanelDistance*Mathf.Tan(16f*Mathf.Deg2Rad);
                surface.localScale=Vector3.one*(height/720f);
            }
            scale=go.GetComponent<CanvasScaler>(); scale.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            if(headsetCamera) scale.dynamicPixelsPerUnit=2f;
            var bg=new GameObject("Letterbox",typeof(RectTransform),typeof(Image));
            bg.layer=go.layer;
            var frame=(RectTransform)bg.transform; frame.SetParent(go.transform,false);
            frame.anchorMin=Vector2.zero; frame.anchorMax=Vector2.one; frame.offsetMin=frame.offsetMax=Vector2.zero;
            background=bg.GetComponent<Image>();
            background.color=Color.black;
            background.raycastTarget=false;
            panel=(RectTransform)new GameObject("Study panel",typeof(RectTransform)).transform;
            panel.gameObject.layer=go.layer;
            panel.SetParent(frame,false); panel.sizeDelta=new Vector2(1280,720);
            new GameObject("Input",typeof(EventSystem),typeof(StandaloneInputModule));
            Resize();
        }
        public const int QuestLayer=29;
        public void Resize() {
            if(Canvas.renderMode==RenderMode.ScreenSpaceOverlay)
                scale.scaleFactor=Mathf.Max(.1f,Mathf.Min(Screen.width/1280f,Screen.height/720f));
        }
        public static Color ColorOf(string code) { ColorUtility.TryParseHtmlString("#"+code,out var c);return c; }
        static void Place(RectTransform r,float x,float y,float w,float h) {
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1); r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
        }
        RectTransform Node(string name,float x,float y,float w,float h,Transform parent=null) {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent?parent:panel,false);
            r.gameObject.layer=r.parent.gameObject.layer;
            Place(r,x,y,w,h);return r;
        }
        public void Clear() {
            for(int i=panel.childCount-1;i>=0;i--) {
                var o=panel.GetChild(i).gameObject; o.SetActive(false); UnityEngine.Object.Destroy(o);
            }
            EventSystem.current?.SetSelectedGameObject(null);
        }
        public Image Box(float x,float y,float w,float h,string color) {
            var im=Node("Panel",x,y,w,h).gameObject.AddComponent<Image>();
            im.color=ColorOf(color); im.raycastTarget=false;return im;
        }
        public Text Label(string value,float x,float y,float w,float h,int size,string color=Ink,
                          TextAnchor align=TextAnchor.MiddleLeft,Transform parent=null) {
            var t=Node("Text",x,y,w,h,parent).gameObject.AddComponent<Text>();
            t.font=font; bool vr=Canvas.renderMode==RenderMode.WorldSpace;
            t.fontSize=vr && size>=22 && size<=32 ? size+2 : size;
            if(vr && (size>=34 || parent && align==TextAnchor.MiddleCenter)) t.fontStyle=FontStyle.Bold; t.text=value; t.color=ColorOf(vr && color==Muted ? "394C45" : color); t.alignment=align;
            t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Truncate;
            t.supportRichText=false; t.raycastTarget=false; return t;
        }
        public void Button(string value,float x,float y,float w,float h,Action callback,bool primary=true) {
            var r=Node(value,x,y,w,h); var im=r.gameObject.AddComponent<Image>();
            im.color=ColorOf(primary?Ink:"DCDDD2"); var b=r.gameObject.AddComponent<Button>();
            b.targetGraphic=im; b.onClick.AddListener(()=>callback());
            var colors=b.colors; colors.highlightedColor=new Color(.88f,.88f,.83f); b.colors=colors;
            Label(value,0,0,w,h,23,primary?Paper:Ink,TextAnchor.MiddleCenter,r);
        }
        public InputField CodeField(string initial,float x,float y) {
            var field=Entry("Participant number",x,y,265,3);
            field.text=initial;return field;
        }
        public InputField Entry(string name,float x,float y,float width,int limit,string hint="") {
            var r=Node(name,x,y,width,62); var bg=r.gameObject.AddComponent<Image>();
            bg.color=ColorOf("E8E7DE"); var field=r.gameObject.AddComponent<InputField>();
            field.targetGraphic=bg; field.characterLimit=limit; field.lineType=InputField.LineType.SingleLine;
            field.textComponent=Label("",17,0,width-34,62,27,Ink,TextAnchor.MiddleLeft,r);
            if(hint.Length>0) field.placeholder=Label(hint,17,0,width-34,62,24,Muted,TextAnchor.MiddleLeft,r);
            return field;
        }
        public Toggle CheckBox(string label,float x,float y,float width) {
            var r=Node(label,x,y,width,46);
            var hitArea=r.gameObject.AddComponent<Image>();
            hitArea.color=ColorOf(Paper);
            var background=Node("Checkbox",2,9,27,27,r).gameObject.AddComponent<Image>();
            background.color=ColorOf("DCDDD2");
            background.raycastTarget=false;
            var mark=Node("Selected",8,15,15,15,r).gameObject.AddComponent<Image>();
            mark.color=ColorOf(Ink);
            mark.raycastTarget=false;
            Label(label,42,0,width-42,46,22,Ink,TextAnchor.MiddleLeft,r);
            var toggle=r.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic=background;
            toggle.graphic=mark;
            toggle.toggleTransition=Toggle.ToggleTransition.None;
            toggle.isOn=false;
            return toggle;
        }
        public void Photo(float x,float y,float w,float h,bool crop=false) {
            var im=Node("Clean camera view",x,y,w,h).gameObject.AddComponent<RawImage>();
            im.texture=Feed; im.raycastTarget=false;
            if(crop) {float fraction=(w/h)/(16f/9);im.uvRect=new Rect((1-fraction)/2,0,fraction,1);}
        }
        public void Page(string section,string progress="",int width=1280) {
            Clear(); Box(0,0,width,720,Paper); Box(55,82,width-110,2,"B7BEB2");
            Label("시선 연구실   /   "+section,56,19,width-360,51,22);
            Label(progress,width-380,19,324,51,21,Muted,TextAnchor.MiddleRight);
        }
        public void Intro(string title,string detail) {
            Label(title,56,132,1170,108,53);
            Label(detail,60,265,1160,200,28,Muted);
        }
        public void Border(Image[] edges,Rect v,bool visible) {
            foreach(var e in edges) e.enabled=visible;
            if(!visible) return;
            float x=v.xMin*1280,y=(1-v.yMax)*720,w=v.width*1280,h=v.height*720;
            Place(edges[0].rectTransform,x,y,w,5);Place(edges[1].rectTransform,x,y+h-5,w,5);
            Place(edges[2].rectTransform,x,y,5,h);Place(edges[3].rectTransform,x+w-5,y,5,h);
        }
    }
}

