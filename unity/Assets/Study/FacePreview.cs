using System.IO;
using UnityEngine;

namespace FieldStudy {
    public sealed class FacePreview : MonoBehaviour {
        Gallery gallery;
        int level;
        bool falseAlarm;
        Vector2 pose;
        string status="";
        GUIStyle label, button;
        void Start() {gallery=new Gallery();ResetView();}
        void ResetView(){gallery.ShowFacePreview(level,falseAlarm);pose=Vector2.zero;status="";}
        void Update(){
            if(Input.GetMouseButton(1)){
                pose.x=Mathf.Clamp(pose.x+Input.GetAxis("Mouse X")*2,-65,65);
                pose.y=Mathf.Clamp(pose.y+Input.GetAxis("Mouse Y")*2,-30,30);
                gallery.SetPose(pose);gallery.Camera.Render();
            }
            if(Input.GetKeyDown(KeyCode.Space)){
                var previous=RenderTexture.active;
                var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
                try{
                    RenderTexture.active=gallery.Surface;
                    tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
                    var dir=Path.Combine(Application.persistentDataPath,"FacePreview");
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(Path.Combine(dir,System.Guid.NewGuid().ToString("N")+".png"),tex.EncodeToPNG());
                    status="사진 저장됨";
                }finally{RenderTexture.active=previous;Destroy(tex);}
            }
        }
        void OnGUI(){
            if(gallery==null)return;
            if(label==null){
                var font=Resources.Load<Font>("NotoSansKR-Regular");
                label=new GUIStyle(GUI.skin.label){font=font,fontSize=22};
                button=new GUIStyle(GUI.skin.button){font=font,fontSize=18};
            }
            GUI.matrix=Matrix4x4.Scale(new Vector3(Screen.width/1280f,Screen.height/800f,1));
            GUI.DrawTexture(new Rect(0,0,1280,720),gallery.Surface);
            if(level==2 && gallery.SignRect(out Rect r)){
                var b=new Rect(r.x*1280,(1-r.yMax)*720,r.width*1280,r.height*720);
                GUI.color=Color.yellow;
                foreach(var e in new[]{new Rect(b.x,b.y,b.width,4),new Rect(b.x,b.yMax-4,b.width,4),new Rect(b.x,b.y,4,b.height),new Rect(b.xMax-4,b.y,4,b.height)})GUI.DrawTexture(e,Texture2D.whiteTexture);
                GUI.color=Color.white;GUI.Box(new Rect(495,10,290,42),"");GUI.Label(new Rect(509,12,280,40),"AI 경고 · 얼굴 노출 주의",label);
            }
            string[] names={"무개입","얼굴 경고","자동 모자이크"};
            for(int i=0;i<3;i++)if(GUI.Button(new Rect(8+i*145,726,138,52),names[i],button)){level=new[]{0,2,3}[i];ResetView();}
            if(GUI.Button(new Rect(450,726,200,52),falseAlarm?"관람객 장면 보기":"카메라 전시 보기",button)){falseAlarm=!falseAlarm;ResetView();}
            GUI.Label(new Rect(675,736,600,48),"우클릭 드래그 · 구도 변경     스페이스 · 사진     "+status,label);
        }
    }
}

