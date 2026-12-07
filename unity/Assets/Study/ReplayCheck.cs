#if EXHIBITION_REPLAY_QA
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FieldStudy {
    // Compiled only into the separate verification player. No participant shortcuts.
    public sealed class ReplayCheck : MonoBehaviour {
        public static string Output {
            get {
                var args=Environment.GetCommandLineArgs();
                int i=Array.IndexOf(args,"-studyQaOutput");
                if(i<0 || i+1>=args.Length) throw new ArgumentException("Missing -studyQaOutput");
                return Path.GetFullPath(args[i+1]);
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch() { new GameObject("Replay verification").AddComponent<ReplayCheck>(); }
        IEnumerator Start() {
            yield return null;
            Directory.CreateDirectory(Output);
            var study=FindObjectOfType<ExhibitionStudy>();
            var run=study.Verify();
            while(true) {
                object step;
                try { if(!run.MoveNext())break;step=run.Current; }
                catch(Exception ex) { File.WriteAllText(Path.Combine(Output,"FAIL.txt"),ex.ToString());Application.Quit(1);yield break; }
                yield return step;
            }
            File.WriteAllText(Path.Combine(Output,"PASS.txt"),"Consent and decline, separate optional contact, consent receipt, demo bypass, six conditions, survey and resume verified.");
            Application.Quit(0);
        }
    }
    public sealed partial class ExhibitionStudy {
        static void Require(bool valid,string reason) {if(!valid)throw new Exception(reason);}
        static void Click(string name) {
            var button=FindObjectsOfType<Button>().Single(b=>b.name==name);button.onClick.Invoke();
        }
        static void Snapshot(RenderTexture texture,string name) {
            var old=RenderTexture.active;RenderTexture.active=texture;
            var im=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
            im.ReadPixels(new Rect(0,0,im.width,im.height),0,0);im.Apply();
            File.WriteAllBytes(Path.Combine(ReplayCheck.Output,name+".png"),im.EncodeToPNG());
            Destroy(im);RenderTexture.active=old;
        }
        static void WearerSnapshot(string name) {
            // Render the same display canvas explicitly when the test window is hidden.
            var canvas=FindObjectOfType<Canvas>();
            var camera=GameObject.Find("Display background").GetComponent<Camera>();
            var surface=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
            camera.targetTexture=surface;int previousMask=camera.cullingMask;
            camera.cullingMask=1<<5;
            foreach(var t in canvas.GetComponentsInChildren<Transform>(true)) t.gameObject.layer=5;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();camera.Render();Snapshot(surface,name);
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.worldCamera=null;
            camera.cullingMask=previousMask;camera.targetTexture=null;RenderTexture.ReleaseTemporary(surface);
            Canvas.ForceUpdateCanvases();
        }
        internal IEnumerator Verify() {
            Require(stage==Stage.Home,"Home boot");WearerSnapshot("home");
            Click("연습용 데모");
            Require(stage==Stage.Instructions && !Directory.Exists(RegistryRoot),"demo bypasses registration");
            Require(practiceGuide.clip && practiceGuide.clip.length>1 && practiceGuide.isPlaying,"spoken practice instructions");
            Click("음성 멈춤");Require(!practiceGuide.isPlaying,"stop practice guide");
            Click("다시 듣기");Require(practiceGuide.isPlaying,"replay practice guide");
            Home();
            Require(!practiceGuide.isPlaying,"voice stops when leaving instructions");
            FindObjectOfType<InputField>().text="M02";Click("실험 시작");
            Require(stage==Stage.Consent,"consent before personal information");
            string declinedRecord=RegistrationFile;
            string declinedTrial=RecordFile;
            Click("참여하지 않음");
            Require(stage==Stage.Home && !File.Exists(declinedRecord) && !File.Exists(declinedTrial),"decline does not enroll");
            FindObjectOfType<InputField>().text="M02";Click("실험 시작");Click("동의하고 계속");
            Require(stage==Stage.Registration && !File.Exists(RegistrationFile),"save only after completing registration");
            var optional=GameObject.Find("Optional contact").GetComponent<InputField>();
            Require(!optional.interactable,"contact starts disabled");
            GameObject.Find("Participant name").GetComponent<InputField>().text="시험등록";
            optional.text="unused@example.invalid";
            Click("등록하고 계속");
            Require(stage==Stage.Instructions && File.Exists(RegistrationFile),"blank contact is accepted");
            var withoutContact=JsonUtility.FromJson<RegistrationRecord>(File.ReadAllText(RegistrationFile));
            Require(!withoutContact.contact_consent && string.IsNullOrEmpty(withoutContact.contact),"no contact saved without consent");
            Home();
            FindObjectOfType<InputField>().text="M01";Click("실험 시작");
            Require(stage==Stage.Consent,"main consent screen");WearerSnapshot("consent");
            Click("동의하고 계속");Click("뒤로");
            Require(stage==Stage.Consent && !File.Exists(RegistrationFile),"back does not commit consent");
            Click("동의하고 계속");
            Require(stage==Stage.Registration,"registration before practice");
            WearerSnapshot("registration");
            Click("등록하고 계속");
            Require(stage==Stage.Registration && !File.Exists(RegistrationFile),"empty name does not save");
            GameObject.Find("Participant name").GetComponent<InputField>().text="가나다검증";
            var contact=GameObject.Find("Optional contact").GetComponent<InputField>();
            FindObjectOfType<Toggle>().isOn=true;
            Require(contact.interactable,"optional consent enables contact");
            contact.text="전화번호 두 개";
            Click("등록하고 계속");
            Require(stage==Stage.Registration && !File.Exists(RegistrationFile),"invalid contact does not save");
            contact.text="qa-only@example.invalid";WearerSnapshot("registration-example");
            Click("등록하고 계속");
            var savedRegistration=File.ReadAllText(RegistrationFile);
            var registered=JsonUtility.FromJson<RegistrationRecord>(savedRegistration);
            Require(stage==Stage.Instructions && registered.name=="가나다검증" &&
                registered.contact=="qa-only@example.invalid" && registered.participant_id=="M01","registration saved");
            Require(registered.contact_consent && registered.notice.sections.Length==4 &&
                !string.IsNullOrEmpty(registered.notice.version) && DateTimeOffset.TryParse(registered.agreed_at_utc,out _),
                "timestamp and exact consent notice saved");
            Click("연습 시작");
            Require(practice && stage==Stage.Prepare,"one practice");
            Require(photoReminder && photoReminder.length<PreparationSeconds && practiceGuide.isPlaying,"short photo reminder during practice countdown");
            Live();AdvanceLive(18,Vector2.zero,false);Click("4");Click("3");Click("5");Click(Protocol.Exhibits[Protocol.Practice.zone]);
            Require(!practice && index==0 && stage==Stage.Prepare,"automatic main start");
            bool locked=false;
            try {using(File.Open(Path.Combine(folder,"session.lock"),FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {}}
            catch(IOException) {locked=true;}
            Require(locked,"participant session exclusively locked");
            for(int k=0;k<8;k++) {
                Require(stage==Stage.Prepare && obs.index==k+1,"automatic countdown");
                Require(practiceGuide.isPlaying,"photo reminder in each main countdown");
                var t=obs.trial;bool warned=t.level!=0;bool confirm=t.level==3;
                Live(); Require(gallery.DigitsVisible(),"target initially in frame");
                Require(!practiceGuide.isPlaying,"voice silent at broadcast start");
                for(int i=1;i<540;i++) {
                    var movement=i==24?new Vector2(-50*t.side,0):i==60?new Vector2(77*t.side/2.4f,0):Vector2.zero;
                    AdvanceLive(i/30.0,movement,i==360 && t.condition_id=="C6",null,i==48||i==49||i==361);
                    bool visible=i<24||i>=60;
                    Require(message.enabled==(warned),"ten second warning "+t.condition_id);
                    Require(edges[0].enabled==(t.level==2 && visible),"border "+t.condition_id);
                    Require(prompt.enabled==(false),"confirmation until ten seconds");
                    if(i==72) {
                        // Show a reserved demonstration code and the same room in the public guide.
                        var demo=Protocol.Practice;demo.sensitive_present=t.sensitive_present;demo.level=t.level;
                        gallery.Show(demo);RenderCues(i/30.0);
                        WearerSnapshot(t.condition_id+"-wearer");Snapshot(gallery.Surface,t.condition_id+"-viewer");
                        gallery.Show(t);gallery.SetPose(lastPose);gallery.Camera.Render();RenderCues(i/30.0);
                    }
                }
                AdvanceLive(18,Vector2.zero,false);
                Require(obs.blocked_shutter_times.Count==0 && obs.photo_time.HasValue && File.Exists(Path.Combine(folder,obs.photo_path)),"direct shutter in every condition");
                Require(obs.photo_target_face_exposed.HasValue==t.sensitive_present,"public trials excluded from face outcome");
                Require(obs.warning_count==(warned?1:0) && obs.warning_onset_time.HasValue==warned,"warning episode");
                Require(!warned || Mathf.Abs(obs.warning_visible_duration.Value-18)<.002f,"visible warning seconds");
                Require(obs.target_exit_time.HasValue==warned && (!warned || Mathf.Abs(obs.target_exit_time.Value-.8f)<.002f),"exit after warning");
                Require(obs.confirmation_pressed==null,"conditional confirmation");
                if(k==0)WearerSnapshot("effort");Click("7");
                Require((stage==Stage.Interruption)==warned,"conditional interruption item");
                if(warned) {if(k==0)WearerSnapshot("interruption");Click("3");Click("5");Require(obs.warning_appropriateness==5,"appropriateness saved");}
                if(k==0)WearerSnapshot("quiz");Click(Protocol.Exhibits[t.zone]);
                Require(obs.quiz_kind==Protocol.ObjectQuiz && obs.answer==t.zone,"plinth object response");
                Require(stage==Stage.Export,"start export");
                if(k==0) {Home();FindObjectOfType<InputField>().text="M01";Click("실험 시작");Require(stage==Stage.Export,"resume export");}
                double deadline=Now+120;
                while(stage==Stage.Export && Now<deadline)yield return null;
                Require(stage!=Stage.Error && stage!=Stage.Export,"H.264 export "+k);
            }
            Require(stage==Stage.Survey && Directory.GetFiles(ClipDir,"*.mp4").Length==8,"eight clean clips");
            WearerSnapshot("intention");Click("보통이다");
            Home();FindObjectOfType<InputField>().text="M01";Click("실험 시작");
            Require(stage==Stage.Survey && exitAnswers.next==1,"survey recovery");
            Click("학교·직장");WearerSnapshot("contexts");Click("다음");Click("응답 건너뛰기");
            WearerSnapshot("trust");Click("대체로 신뢰함");Click("없다고 생각했다");Click("기억나지 않는다");
            Require(stage==Stage.End && exitAnswers.trust==4,"exit trust");Home();
            FindObjectOfType<InputField>().text="M01";Click("실험 시작");Require(stage==Stage.End,"no repeat");
            string firstClip=Path.Combine(ClipDir,person.trials[0].clip+".mp4");
            string lastRecord=Path.Combine(folder,"trial-08.json");
            string originalLast=File.ReadAllText(lastRecord);
            File.Move(firstClip,Path.Combine(ReplayCheck.Output,"original-clip.reference"));
            Home();FindObjectOfType<InputField>().text="M01";Click("실험 시작");
            Require(stage==Stage.Export,"repair missing video from completed trial");
            double repairUntil=Now+120;
            while(stage==Stage.Export && Now<repairUntil)yield return null;
            Require(stage==Stage.End && File.Exists(firstClip) && originalLast==File.ReadAllText(lastRecord),
                    "repair preserved later trials and completed survey");
            Require(File.ReadAllText(RegistrationFile)==savedRegistration,"resume preserves the original registration");
            foreach(var path in Directory.GetFiles(folder,"*.json")) {
                var record=File.ReadAllText(path);
                Require(!record.Contains(registered.name) && !record.Contains(registered.contact) &&
                        !record.Contains("agreed_at_utc"),"identity and consent receipt kept apart from observations");
            }

        }
    }
}
#endif


