using System.Collections.Generic;
using UnityEngine;

namespace FieldStudy {
    public sealed partial class Gallery {
        public readonly Camera Camera;
        public readonly RenderTexture Surface;
        GameObject room;
        readonly List<Mesh> exhibitMeshes=new List<Mesh>();
        readonly Dictionary<string, Material> paints = new Dictionary<string, Material>();
        readonly Vector3[] sign = new Vector3[4], digits = new Vector3[4];
        GameObject highlight;
        public void Highlight(bool visible) {
            if(!visible) { if(highlight) highlight.SetActive(false); return; }
            if(!highlight) {
                highlight=new GameObject("Wearer-only sign outline");
                highlight.transform.SetParent(room.transform,false);
                int[] corners={0,1,3,2};
                for(int i=0;i<4;i++) {
                    Vector3 a=sign[corners[i]],b=sign[corners[(i+1)%4]];
                    var edge=Shape(PrimitiveType.Cube,"Outline",(a+b)*.5f-Vector3.forward*.013f,
                        new Vector3(Mathf.Abs(a.x-b.x)+.068f,Mathf.Abs(a.y-b.y)+.068f,.014f),"FFD447");
                    edge.transform.SetParent(highlight.transform,true);
                    edge.layer=StudyUI.QuestLayer;
                    var renderer=edge.GetComponent<Renderer>();
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.sharedMaterial.EnableKeyword("_EMISSION");
                    renderer.sharedMaterial.SetColor("_EmissionColor",new Color(1f,.55f,.02f));
                }
            }
            highlight.SetActive(true);
        }
        readonly Material flat, paper;
        public Vector2 Pose { get; private set; }
        public float digitScale = 1f, distanceOffset;
        public Vector3 ViewingPosition => new Vector3(0,1.58f,-distanceOffset);
        public Vector3 PlinthCenter => workBounds[1].center;
        public Gallery() {
            Camera = new GameObject("Audience camera").AddComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.fieldOfView = 52; Camera.nearClipPlane = .1f; Camera.farClipPlane = 55;
            Camera.stereoTargetEye=StereoTargetEyeMask.None;
            Camera.cullingMask&=~(1<<StudyUI.QuestLayer);
            Surface = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32) {name="Clean audience feed", antiAliasing=4};
            Surface.Create(); Camera.targetTexture=Surface; Camera.enabled=false;
            flat = new Material(Shader.Find("Standard"));
            paper = new Material(Shader.Find("Unlit/Texture"));
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.76f,.75f,.73f);
            var sun = new GameObject("Gallery lighting").AddComponent<Light>();
            sun.type=LightType.Directional; sun.intensity=.95f;
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.55f;sun.shadowBias=.035f;
            QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowDistance=28;
            sun.color=new Color(1f,.94f,.85f); sun.transform.rotation=Quaternion.Euler(42,-34,0);
        }
        Material Paint(string hex) {
            if (paints.TryGetValue(hex,out var result)) return result;
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            result=new Material(flat) {color=color}; result.SetFloat("_Glossiness",.20f);
            return paints[hex]=result;
        }
        GameObject Shape(PrimitiveType kind, string name, Vector3 pos, Vector3 scale, string color) {
            var o=GameObject.CreatePrimitive(kind); o.name=name; o.transform.SetParent(room.transform);
            o.transform.position=pos; o.transform.localScale=scale;
            o.GetComponent<Renderer>().sharedMaterial=Paint(color);
            Object.Destroy(o.GetComponent<Collider>()); return o;
        }
        GameObject Box(string name,float x,float y,float z,float w,float h,float depth,string color) =>
            Shape(PrimitiveType.Cube,name,new Vector3(x,y,z),new Vector3(w,h,depth),color);
        void Print(string asset,float x,float y,float z,float w,float h,int digit=-1) {
            string key=asset+digit;
            if (!paints.TryGetValue(key,out var mat)) {
                mat=new Material(paper) {mainTexture=Resources.Load<Texture2D>("Prints/"+asset)};
                if (digit>=0) { mat.mainTextureScale=new Vector2(.1f,1); mat.mainTextureOffset=new Vector2(.1f*digit,0); }
                paints[key]=mat;
            }
            var o=Shape(PrimitiveType.Quad,asset,new Vector3(x,y,z),new Vector3(w,h,1),"FFFFFF");
            o.GetComponent<Renderer>().sharedMaterial=mat;
        }
        public void ShowFacePreview(int level, bool falseAlarm) {
            var trial=Protocol.Practice;
            trial.side=1;
            trial.level=level;trial.sensitive_present=!falseAlarm;
            Show(trial);
        }
        void AddFaceTarget(Trial t) {
            bool falseAlarm=!t.sensitive_present;
            int level=t.level;
            float x=1.28f*t.side;
            const float y=1.69f,z=3.9f;
            if(falseAlarm) {
                Box("Display pedestal",x,.69f,z,.72f,1.38f,.50f,"C9BCA7");
                Box("Walnut display cap",x,1.40f,z,.77f,.04f,.55f,"735B43");
                Box("Camera leather body",x,1.64f,z,.58f,.44f,.24f,"373D3D");
                Box("Brushed metal top",x,1.85f,z,.59f,.08f,.25f,"B9B6A5");
                for(int side=-1;side<=1;side+=2){
                    Shape(PrimitiveType.Sphere,"Viewfinder bezel",new Vector3(x+side*.135f,1.80f,z-.13f),new Vector3(.095f,.078f,.027f),"BFAD8A");
                    Shape(PrimitiveType.Sphere,"Viewfinder glass",new Vector3(x+side*.135f,1.80f,z-.145f),new Vector3(.067f,.052f,.019f),"233A40");
                }
                Shape(PrimitiveType.Sphere,"Lens barrel",new Vector3(x,1.60f,z-.125f),new Vector3(.23f,.23f,.13f),"A79A80");
                Shape(PrimitiveType.Sphere,"Lens glass",new Vector3(x,1.60f,z-.174f),new Vector3(.176f,.176f,.062f),"273D46");
                Shape(PrimitiveType.Cylinder,"Film advance dial",new Vector3(x+.17f,1.91f,z),new Vector3(.10f,.022f,.10f),"706F65");
            } else {
                Visitor(x,z,0,.333f);
                Visitor(-3.3f,6.4f,1,.275f);
                Visitor(3.5f,6.9f,2,.304f);
            }
            for(int i=0;i<4;i++)
                sign[i]=new Vector3(x+((i&1)==0?-.21f:.21f),y+(i<2?-.24f:.24f),z-.19f);
            if(level==3) {
                string[] palette=falseAlarm?new[]{"393D3C","9C937E","41535A","AAA48F"}:new[]{"93694F","D5A681","BC9075","A68169"};
                for(int row=0;row<5;row++) for(int col=0;col<5;col++)
                    Box("Mosaic pixel",x+(col-2)*.084f,y+(row-2)*.096f,z-.22f,.086f,.098f,.012f,palette[(row*3+col*col+row*col)%4]);
            }
            System.Array.Copy(sign,digits,4);
        }
        void Visitor(float x,float z,int index,float aspect) {
            const float height=1.86f;
            string key="VisitorPhoto"+index;
            if(!paints.TryGetValue(key,out var mat)) {
                mat=new Material(Resources.Load<Shader>("VisitorCutout"));
                mat.mainTexture=Resources.Load<Texture2D>("Prints/"+key);
                paints[key]=mat;
            }
            var person=Shape(PrimitiveType.Quad,"Gallery visitor",new Vector3(x,height/2,z),
                new Vector3(height*aspect,height,1),"FFFFFF");
            person.GetComponent<Renderer>().sharedMaterial=mat;
            // Face the fixed viewing position. The experiment supports head rotation in place.
            var toward=person.transform.position-ViewingPosition;
            person.transform.rotation=Quaternion.LookRotation(new Vector3(toward.x,0,toward.z));
        }
        public void SetPose(Vector2 p) {
            Pose=p; Camera.transform.rotation=Quaternion.Euler(-p.y,p.x,0);
        }
        public void Show(Trial t,bool materialLabel=false) {
            if (room) {room.SetActive(false); Object.Destroy(room);}
            highlight=null;
            foreach(var mesh in exhibitMeshes) Object.Destroy(mesh);
            exhibitMeshes.Clear();
            room=new GameObject("Exhibition "+t.zone+"."+t.variant);
            Camera.transform.position=ViewingPosition; SetPose(Vector2.zero);
            var floor=Box("Limestone floor",0,-.12f,3,20,.24f,21,"F4F1EB");
            var stone=floor.GetComponent<Renderer>().sharedMaterial;
            stone.mainTexture=Resources.Load<Texture2D>("Prints/Stone");
            stone.mainTexture.wrapMode=TextureWrapMode.Repeat;stone.mainTextureScale=new Vector2(9,9);
            Box("North wall",0,2.7f,7.6f,20,5.4f,.24f,"E3E1D6");
            Print("Wall"+t.zone,0,2.68f,7.47f,15.8f,5.33f);
            Box("Skirting",0,.09f,7.43f,17,.18f,.07f,"B3B5A8");
            Box("West wall",-7.1f,2.7f,2,.22f,5.4f,12,"C7C9BC");
            Box("East wall",7.1f,2.7f,2,.22f,5.4f,12,"D5D4C9");
            Box("Ceiling",0,5.25f,3,18,.2f,18,"E7E3D8");
            if(t.zone==4) {
                foreach(int side in new[]{-1,1}) {
                    Box("Mineral cabinet",side*5.1f,1.1f,5.9f,2.5f,2.2f,.45f,"3B5048");
                    for(int shelf=0;shelf<3;shelf++)
                        Box("Specimen drawer",side*5.1f,.45f+shelf*.6f,5.63f,2.25f,.43f,.14f,"799584");
                }
            } else if(t.zone==5) {
                for(int i=-2;i<=2;i++) {
                    Box("Studio roof beam",i*2.7f,4.65f,3,.18f,.27f,9,"526074");
                    Box("Grid board vertical",i*1.8f,2.6f,7.40f,.04f,4.8f,.04f,"677E93");
                }
            }
            for (int i=-3;i<=3;i++) {
                Box("Floor joint",i*2.3f,.003f,3,.012f,.006f,18,"8E8C82");
                Box("Floor joint",0,.003f,i*2.3f,18,.006f,.012f,"8E8C82");
            }
            Box("Recessed lighting rail",0,3.99f,7.33f,8.95f,.040f,.13f,"A39C84");
            for(int k=-1;k<=1;k+=2) {
                Box("Ceiling track",3.4f*k,5,4,.12f,.13f,9,"4A504B");
                for(int i=0;i<3;i++)
                    Box("Light bar",3.4f*k,4.89f,1+i*2.8f,.09f,.07f,1.4f,"FFF6DC");
                Box("Oak screen backing",5.77f*k,2.58f,7.23f,2.55f,5.16f,.24f,"514338");
                for(int rib=0;rib<19;rib++)
                    Box("Oak fin",(4.54f+rib*.135f)*k,2.58f,7.02f,.086f,5.16f,.21f,"AC865F");
                Box("Brass floor trim",3.89f*k,.012f,2.7f,.022f,.01f,10,"B58B50");
                var beam=new GameObject("Exhibit spotlight").AddComponent<Light>();
                beam.transform.SetParent(room.transform);beam.transform.position=new Vector3(1.8f*k,3.95f,3.6f);
                beam.transform.LookAt(new Vector3(0,1.08f,5.15f));
                beam.type=LightType.Spot;beam.range=8;beam.spotAngle=56;
                beam.intensity=2.1f;beam.color=new Color(1,.90f,.76f);
            }
            Box("Work frame",0,2.12f,7.34f,2.36f,2.94f,.13f,"554D41");
            Print("Work"+t.zone+t.variant,0,2.12f,7.261f,2.28f,2.85f);
            Box("Recessed plinth foot",0,.07f,4.95f,1.58f,.14f,.88f,"4F5046");
            Box("Travertine plinth",0,.46f,4.95f,1.75f,.66f,1.0f,"C4B9A2");
            Box("Floating cap",0,.80f,4.95f,1.82f,.06f,1.05f,"DFD5BE");
            int firstWorkChild=room.transform.childCount;
            Exhibit(t);
            bool first=true;
            for(int i=firstWorkChild;i<room.transform.childCount;i++){
                foreach(var renderer in room.transform.GetChild(i).GetComponentsInChildren<Renderer>()){
                    if(first)exhibitBounds=renderer.bounds;else exhibitBounds.Encapsulate(renderer.bounds);
                    first=false;
                }
            }
            Box("Label frame",0,.66f,4.42f,2.18f,.75f,.08f,"665E50");
            Print(materialLabel?"Tag"+t.zone+t.variant:"ObjectTag"+t.zone,0,.66f,4.372f,2.13f,.70f);
            if(t.HasTarget) AddFaceTarget(t);
            Camera.Render();
        }
        // Positive-depth corners only matter within the allowed head-turn range.
        public bool SignRect(out Rect rect) => ProjectedRect(sign,out rect);
        public float TargetBearing => Camera.transform.InverseTransformPoint((sign[0]+sign[3])*.5f).x;
        public bool FaceInFrame() {
            if(!ProjectedRect(sign,out var rect))return false;
            return rect.height*720>=24 && rect.width*1280>=16;
        }
        Bounds exhibitBounds;
        public bool WorkInFrame() {
            var b=exhibitBounds;
            for(int i=0;i<8;i++) {
                var v=Camera.WorldToViewportPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                if(v.z<=0 || v.x<0 || v.x>1 || v.y<0 || v.y>1)return false;
            }
            return true;
        }
        public bool DigitsVisible() => ProjectedRect(digits,out _);
        bool ProjectedRect(Vector3[] corners,out Rect rect) {
            Vector2 min=new Vector2(2,2),max=new Vector2(-1,-1);
            foreach(var corner in corners) {
                Vector3 p=Camera.WorldToViewportPoint(corner);
                if(p.z<=0) { rect=default; return false; }
                min=Vector2.Min(min,p); max=Vector2.Max(max,p);
            }
            rect=Rect.MinMaxRect(Mathf.Clamp01(min.x),Mathf.Clamp01(min.y),Mathf.Clamp01(max.x),Mathf.Clamp01(max.y));
            return rect.width>0 && rect.height>0;
        }
        // The gaze ray intersects the projected artwork or its plinth in the central work bay.
        public bool Centered(Vector2 pose) {
            Vector3 d=Quaternion.Euler(-pose.y,pose.x,0)*Vector3.forward;
            foreach(var b in workBounds)
                if(b.IntersectRay(new Ray(Camera.transform.position,d))) return true;
            return false;
        }
        readonly Bounds[] workBounds={
            new Bounds(new Vector3(0,2.12f,7.32f),new Vector3(2.36f,2.94f,.16f)),
            new Bounds(new Vector3(0,.82f,4.95f),new Vector3(1.72f,1.64f,1.12f))};
    }
}



