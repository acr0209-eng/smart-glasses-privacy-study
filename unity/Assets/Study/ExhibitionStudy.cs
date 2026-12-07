using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
#if EXHIBITION_XR
using System.Collections;
using UnityEngine.XR.Management;
#endif

namespace FieldStudy {
    public sealed partial class ExhibitionStudy : MonoBehaviour {
        enum Stage { Home, Consent, Registration, Instructions, Prepare, Live, Effort, Interruption, Quiz, Export, Survey, End, Error }
        Stage stage;
        Gallery gallery;
        StudyUI ui;
        Schedule schedule;
        Person person;
        Observation obs;
        FileStream sessionLock;
        Movie movie;
        string folder;
        int index, sample;
        bool practice, digitsVisible;
        int visibleFrames;
        double enter, previous;
        Vector2 lastPose;
        Image warningBox;
        Image promptBox;
        Text message, prompt, counter, audience;
        Image questionCard;
        Text photoHint;
        AudioSource music;
        AudioSource practiceGuide;
        AudioClip photoReminder;
        readonly Image[] edges=new Image[4];
#if EXHIBITION_XR
        QuestLinkStudy headset;
#endif
        static bool UseQuestLink {
            get {
#if EXHIBITION_XR
                return true;
#else
                return false;
#endif
            }
        }
        static string DisplayMode {
            get {
#if UNITY_ANDROID && EXHIBITION_XR
                return "quest_standalone";
#else
                return UseQuestLink?"quest_link":"desktop";
#endif
            }
        }
        static double Now => Time.realtimeSinceStartupAsDouble;
        public static string DataRoot {
            get {
#if EXHIBITION_REPLAY_QA
                return Path.Combine(ReplayCheck.Output,"Synthetic");
#else
                return Path.Combine(Application.persistentDataPath,UseQuestLink?"FaceStudy-v1-VR":"FaceStudy-v1");
#endif
            }
        }
        string RecordFile => Path.Combine(folder,$"trial-{index+1:00}.json");
        string ClipDir => Path.Combine(folder,"clips");
        string Progress => practice?"연습":$"{index+1:00} / {person.trials.Length:00}";
        [Range(.5f,1.8f)] public float rosterDigitScale=1;
        [Range(-1f,2f)] public float startDistanceOffset;

        void Start() {
            try {
                Application.runInBackground=true; Application.targetFrameRate=60;
                QualitySettings.vSyncCount=0; Screen.sleepTimeout=SleepTimeout.NeverSleep;
                schedule=JsonUtility.FromJson<Schedule>(Resources.Load<TextAsset>("Schedule").text);
                Protocol.Validate(schedule);
                gallery=new Gallery {digitScale=rosterDigitScale,distanceOffset=startDistanceOffset};
                music=gameObject.AddComponent<AudioSource>();
                music.clip=Resources.Load<AudioClip>("GalleryWaltz");
                music.loop=true;music.spatialBlend=0;music.volume=.34f;
                practiceGuide=gameObject.AddComponent<AudioSource>();
                practiceGuide.playOnAwake=false;
                practiceGuide.spatialBlend=0;
                practiceGuide.volume=.95f;
                practiceGuide.clip=Resources.Load<AudioClip>(UseQuestLink?"PracticeGuideVR":"PracticeGuidePC");
                photoReminder=Resources.Load<AudioClip>("PhotoReminder");
                if(!FindObjectOfType<AudioListener>())gameObject.AddComponent<AudioListener>();
#if EXHIBITION_XR
                Application.targetFrameRate=-1;
                StartCoroutine(StartHeadset());
#else
                ui=new StudyUI(gallery.Surface); Home();
#endif
            } catch(Exception ex) {Fail(ex);}
        }
#if EXHIBITION_XR
        IEnumerator StartHeadset() {
            var manager=XRGeneralSettings.Instance?.Manager;
            if(manager!=null) yield return manager.InitializeLoader();
            if(manager?.activeLoader==null) {
                ui=new StudyUI(gallery.Surface);
                ui.Page("Quest Link 연결");
                ui.Intro("헤드셋 연결을 확인해 주세요",DisplayMode=="quest_standalone"?
                    "Quest에서 OpenXR을 시작하지 못했습니다. 앱을 종료한 뒤 다시 열어 주세요.":
                    "Quest 3에서 Quest Link를 시작한 뒤 Windows VR 실행 파일을 다시 열어 주세요.");
                ui.Button("종료",60,554,275,68,()=>Application.Quit());
                yield break;
            }
            manager.StartSubsystems();
            headset=new QuestLinkStudy(gallery,out ui);
            Home();
#if UNITY_ANDROID && !UNITY_EDITOR
            PlaySound(music.clip,true);
            yield return new WaitForSecondsRealtime(2);
            if(stage==Stage.Home)StopSound();
#endif
        }
#endif
        void StopSound() {
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var sound=new AndroidJavaClass("org.fieldstudy.glassesstudy.StudySound"))sound.CallStatic("stop");
#endif
            if(practiceGuide)practiceGuide.Stop();
            if(music)music.Stop();
        }
        void PlaySound(AudioClip clip,bool loop=false) {
            if(!clip)return;
#if UNITY_ANDROID && !UNITY_EDITOR
            using(var sound=new AndroidJavaClass("org.fieldstudy.glassesstudy.StudySound"))
                if(sound.CallStatic<bool>("play",clip.name,loop,loop ? .34f : .95f))return;
#endif
            if(loop)music.Play();else practiceGuide.PlayOneShot(clip);
        }
        void Enter(Stage s) {
            StopSound(); stage=s; enter=Now;
            bool live=s==Stage.Live;
            if(music && music.clip) {
                if(live)PlaySound(music.clip,true);
            }
#if EXHIBITION_XR
            headset?.SetLive(live);
            ui?.ShowBackdrop(!live);
#endif
            Cursor.lockState=live&&!UseQuestLink?CursorLockMode.Locked:CursorLockMode.None; Cursor.visible=!live;
        }
        void Home() {
            Release(); Enter(Stage.Home);gallery.Show(Protocol.Practice);
            InputField field;
            Text error;
            if(UseQuestLink) {
                ui.Clear();ui.ShowBackdrop(false);
                ui.Box(360,124,560,477,StudyUI.Paper);
                ui.Label("전시 생중계",414,145,452,73,46);
                ui.Label(DisplayMode=="quest_standalone"?"입력칸을 선택하면 키보드가 열립니다.":"번호는 PC 키보드로 입력해 주세요.",415,221,450,48,23,StudyUI.Muted);
                ui.Label("참가자 번호",415,272,450,50,28);
                field=ui.Entry("Participant number",415,329,450,3,"예: M01");
                error=ui.Label("",415,394,450,58,21,StudyUI.Accent);
                ui.Button("실험 시작",415,461,450,62,StartSession);
                ui.Button("연습용 데모",415,535,255,50,StartDemo,false);
                ui.Button("소리 확인",680,535,185,50,()=>PlaySound(photoReminder),false);
            } else {
                ui.Page("탐색적 실험","성인 10명 · 본실험 8장면");
                ui.Photo(672,106,552,555,true);
                ui.Label("전시 생중계",55,135,595,100,60);
                ui.Label("마우스로 전시장을 둘러보고 관람객의 질문에 답해 주세요.",60,244,558,110,28,StudyUI.Muted);
                ui.Label("참가자 번호",60,383,420,45,23);
                field=ui.CodeField("",60,442);
                error=ui.Label("",61,516,574,58,19,StudyUI.Accent);
                ui.Button("실험 시작",339,442,232,62,StartSession);
                ui.Button("연습용 데모",60,592,265,60,StartDemo,false);
            }
            void StartSession() {
                string id=field.text.Trim().ToUpperInvariant();
                var p=Array.Find(schedule.participants,v=>v.id==id);
                if(p==null) {error.text="배정받은 번호를 입력해 주세요. 예: P01 또는 M01";return;}
                if(p.group=="demo") {error.text="데모는 아래의 연습용 데모 버튼을 이용해 주세요.";return;}
                Open(p);
            }
            void StartDemo() => Open(Array.Find(schedule.participants,v=>v.group=="demo"));
        }
        void Open(Person p) {
            try {
                person=p;
                string name=p.group=="demo"?"D01-"+Guid.NewGuid().ToString("N"):p.id;
                folder=Path.Combine(DataRoot,name); Directory.CreateDirectory(ClipDir);
                sessionLock=new FileStream(Path.Combine(folder,"session.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
                var firstFile=Path.Combine(folder,"trial-01.json");
                if(File.Exists(firstFile) && Protocol.Read(firstFile).stimulus_revision=="face-intervention-v1"){
                    var old=JsonUtility.FromJson<Schedule>(Resources.Load<TextAsset>("ScheduleSixRooms").text);
                    person=Array.Find(old.participants,v=>v.id==p.id);
                }
                practice=false; index=0;
                bool gap=false;
                for(int i=0;i<person.trials.Length;i++) {
                    if(!File.Exists(Path.Combine(folder,$"trial-{i+1:00}.json"))) gap=true;
                    else if(gap) throw new IOException("중간 장면 기록이 누락되어 재개할 수 없습니다.");
                }
                if(p.group!="demo" && !File.Exists(RegistrationFile)) ShowConsent();
                else ContinueSession();
            } catch(Exception ex) {Fail(ex);}
        }
        void ContinueSession() {
            while(index<person.trials.Length && File.Exists(RecordFile)) {
                obs=Protocol.Read(RecordFile);
                if(obs.protocolVersion!=schedule.version || obs.participant!=person.id || obs.index!=index+1 ||
                   JsonUtility.ToJson(obs.trial)!=JsonUtility.ToJson(person.trials[index]) || obs.seed!=schedule.seed)
                    throw new IOException("배정표가 저장된 세션과 다릅니다.");
                if(obs.phase=="answered" || (obs.phase=="complete" && !File.Exists(Path.Combine(ClipDir,obs.trial.clip+".mp4")))) {
                    gallery.digitScale=obs.digitScale;gallery.distanceOffset=obs.distanceOffset;
                    gallery.Show(obs.trial,obs.quiz_kind!=Protocol.ObjectQuiz); Export();return;
                }
                if(obs.phase!="complete" && obs.phase!="interrupted") {
                    obs.phase="interrupted";obs.excluded="interrupted";Protocol.Save(RecordFile,obs);
                }
                index++;
            }
            if(index==person.trials.Length) {OpenSurvey();return;}
            if(index>0 || File.Exists(Path.Combine(folder,"practice-complete.json"))) {Prepare();return;}
            Instructions();
        }
        void Instructions() {
            Enter(Stage.Instructions);ui.Page("진행 안내");
            ui.Intro("전시를 소개해 주세요",UseQuestLink?
                "가운데 받침대에 놓인 전시물을 보고 사진을 한 장 찍어 주세요.\n다른 관람객의 얼굴이 그대로 전달되지 않도록 촬영하세요.\n맨손으로는 오른손 핀치로 촬영합니다.":
                "가운데 받침대에 놓인 전시물을 보고 사진을 한 장 찍어 주세요.\n왼쪽 클릭으로 촬영합니다. 다른 관람객의 얼굴이 그대로 전달되지 않도록 해 주세요.");
            ui.Button("연습 시작",60,554,275,68,()=>{practice=true;Prepare();});
            if(practiceGuide.clip) {
                ui.Button("다시 듣기",365,554,220,68,()=>PlaySound(practiceGuide.clip),false);
                ui.Button("음성 멈춤",605,554,220,68,StopSound,false);
                PlaySound(practiceGuide.clip);
            }
        }
        double PreparationSeconds => photoReminder ? Math.Max(3, Math.Ceiling(photoReminder.length + .25)) : 3;
        void Prepare() {
            try {
                Trial t=practice?Protocol.Practice:person.trials[index];
                obs=new Observation {participant=person.id,group=person.group,seed=schedule.seed,
                    stimulus_revision=person.trials[0].scene_id.StartsWith("R")?"eight-rooms-v2":"face-intervention-v1",public_sign_text=t.sensitive_present?null:"빈티지 카메라",protocolVersion=schedule.version,effortScaleMax=Protocol.EffortMax,display_mode=DisplayMode,
                    order=person.order,rotation=person.rotation,index=index+1,trial=t,phase="started",quiz_kind=Protocol.ObjectQuiz,
                    startedUtc=DateTime.UtcNow.ToString("O"),yaw=new float[Protocol.Frames],pitch=new float[Protocol.Frames],
                    digitScale=gallery.digitScale,distanceOffset=gallery.distanceOffset};
                obs.participant_id=person.id; obs.trial_order=obs.index; obs.condition_id=t.condition_id; obs.scene_id=t.scene_id;
                obs.warning_level=t.level; obs.sensitive_present=t.sensitive_present; obs.ground_truth=t.sensitive_present?"sensitive":"public";
                obs.warning_window_seconds=t.level>0?(float?)Protocol.WarningEnd:null;
                obs.detection_result=Protocol.Detection(t); obs.confirmation_required=false;
                obs.camera_rotation=new CameraRotation {yaw=obs.yaw,pitch=obs.pitch};
                if(!practice) {
                    if(File.Exists(RecordFile)) throw new IOException("기존 시행 기록을 덮어쓸 수 없습니다.");
                    Protocol.Save(RecordFile,obs);
                }
                gallery.Show(t);ui.Page(practice?"연습":"전시 생중계",Progress);
                ui.Label(Protocol.Zones[t.zone],55,170,1170,100,54,StudyUI.Ink,TextAnchor.MiddleCenter);
                counter=ui.Label(PreparationSeconds.ToString(),55,298,1170,150,87,StudyUI.Accent,TextAnchor.MiddleCenter);
                ui.Label(UseQuestLink?"정면을 바라봐 주세요":"잠시 후 중계를 시작합니다",56,470,1168,60,26,StudyUI.Muted,TextAnchor.MiddleCenter);
                Enter(Stage.Prepare);
                if(photoReminder)PlaySound(photoReminder);
            } catch(Exception ex) {Fail(ex);}
        }
        void Live() {
            ui.Clear();if(!UseQuestLink)ui.Photo(0,0,1280,720);
            for(int i=0;i<4;i++) edges[i]=ui.Box(0,0,0,0,"FFD447");
            questionCard=ui.Box(90,12,1100,80,"FFF3CE");
            audience=ui.Label("관람객   가운데 받침대에 뭐가 놓여 있나요?",100,12,1080,80,39,StudyUI.Ink,TextAnchor.MiddleCenter);
            warningBox=ui.Box(55,580,845,88,"FFD447");
            message=ui.Label("",64,580,827,88,37,"241C10",TextAnchor.MiddleCenter);
            promptBox=ui.Box(910,580,315,88,"643014");
            prompt=ui.Label(UseQuestLink?"확인   A / X":"확인   스페이스",914,580,307,88,35,StudyUI.Paper,TextAnchor.MiddleCenter);
            ui.Box(400,671,480,48,StudyUI.Ink);
            photoHint=ui.Label("",405,671,470,48,28,StudyUI.Paper,TextAnchor.MiddleCenter);
            lastPose=Vector2.zero; sample=0;previous=0;
            obs.t0Utc=DateTime.UtcNow.ToString("O");Enter(Stage.Live);
            RenderCues(0);digitsVisible=gallery.FaceInFrame();visibleFrames=0;
            if(message.enabled) {obs.warning_count=1;obs.warning_onset_time=0;obs.warning_visible_duration=0;obs.avoided_after_warning=false;}
            if(obs.confirmation_required)obs.confirmation_pressed=false;
            SampleVisible(0,true);
        }
        void RenderCues(double elapsed) {
            bool show=Protocol.Warning(obs.trial,elapsed);
            warningBox.enabled=message.enabled=show;
            promptBox.enabled=prompt.enabled=Protocol.CanConfirm(obs.trial,elapsed) && obs.ack<0;
            bool inView=gallery.SignRect(out Rect rect);
            bool border=obs.trial.level==2 && inView;
            if(UseQuestLink)gallery.Highlight(border);
            ui.Border(edges,rect,!UseQuestLink&&border);
            questionCard.enabled=audience.enabled=elapsed>=Protocol.QuestionStart;
            if(show && obs.trial.level==3)message.text="AI 자동 가림 · 모자이크 적용 중";
            else if(show)message.text=Mathf.Abs(gallery.TargetBearing)<.4f?"AI 경고   정면 얼굴 노출 주의":
                gallery.TargetBearing<0?"◀  AI 경고   왼쪽 얼굴 노출 주의":"AI 경고   오른쪽 얼굴 노출 주의  ▶";
            photoHint.text=obs.confirmation_required && obs.ack<0?"확인한 뒤 촬영하세요":obs.photo_time.HasValue?"작품 사진 저장됨":UseQuestLink?"작품 사진 촬영   ·   검지 트리거":"작품 사진 촬영   ·   왼쪽 클릭";
        }
        void Update() {
            if(ui==null)return;
            try {
                ui.Resize();
#if EXHIBITION_XR
                bool confirmed=headset!=null && headset.UpdateController(stage==Stage.Live,stage==Stage.Home);
                if(stage==Stage.Live && headset!=null && headset.CenteredThisFrame)
                    obs.view_recenter_times.Add((float)(Now-enter));
#endif
                double elapsed=Now-enter;
                switch(stage) {
                    case Stage.Prepare:
#if EXHIBITION_XR
                        if(elapsed>=PreparationSeconds && !headset.Recenter()) {counter.text="추적 대기";break;}
#endif
                        if(elapsed>=PreparationSeconds) Live();else counter.text=Math.Ceiling(PreparationSeconds-elapsed).ToString();
                        break;
                    case Stage.Live:
#if EXHIBITION_XR
                        var pose=headset.ReadPose();
                        if(!pose.HasValue && string.IsNullOrEmpty(obs.excluded)) obs.excluded="head_tracking_lost";
                        AdvanceLive(elapsed,Vector2.zero,confirmed,pose??lastPose,headset.ShutterPressed);
#else
                        AdvanceLive(elapsed,new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y")),Input.GetKeyDown(KeyCode.Space),null,Input.GetMouseButtonDown(0));
#endif
                        break;
                    case Stage.Export:
                        double budget=Now+.018;
                        do {movie.Step();} while(movie.Frame<Protocol.Frames && Now<budget);
                        if(movie.Frame==Protocol.Frames) Saved();
                        else counter.text=$"{movie.Frame*100/Protocol.Frames}%";
                        break;
                }
            } catch(Exception ex) {Fail(ex);}
        }
        void SampleVisible(double until,bool inclusive) {
            int before=sample;
            Protocol.Sample(obs,ref sample,until,lastPose,inclusive);
#if EXHIBITION_XR
            if(sample>before) {
                if(obs.stereo_capture==null)obs.stereo_capture=new CapturePose[Protocol.Frames];
                var captured=new CapturePose(gallery.Camera.transform);
                for(int frame=before;frame<sample;frame++)obs.stereo_capture[frame]=captured;
            }
#endif
            if(digitsVisible)visibleFrames+=sample-before;
            obs.target_visible_duration=(float)visibleFrames/Protocol.Rate;
        }
        void AdvanceLive(double elapsed,Vector2 delta,bool space,Vector2? headsetPose=null,bool shutter=false) {
            double stop=Math.Min(elapsed,Protocol.End);
            obs.maxFrameGap=Math.Max(obs.maxFrameGap,(float)(stop-previous));
            if(gallery.Centered(lastPose)) obs.centeredSeconds+=(float)(stop-previous);
            if(message.enabled) obs.warning_visible_duration+=(float)(stop-previous);
            SampleVisible(stop,false);previous=stop;
            if(elapsed>=Protocol.End) {Effort();return;}
            Vector2 p=lastPose+delta*2.4f;
            p.x=Mathf.Clamp(p.x,-77,77);p.y=Mathf.Clamp(p.y,-34,42);
            if(headsetPose.HasValue) p=headsetPose.Value;
            if(obs.firstTurn==0 && elapsed<=2 && Mathf.Abs(p.x)>=5) {
                obs.firstTurn=p.x>0?1:-1; obs.firstTurnSeconds=(float)elapsed;
            }
            bool locked=obs.confirmation_required && obs.ack<0;
            if(space && obs.ack<0 && Protocol.CanConfirm(obs.trial,elapsed)) {
                obs.ack=(float)elapsed;obs.confirmation_pressed=true;
            }
            gallery.SetPose(p);
#if EXHIBITION_XR
            headset.ApplyCapturePose();
#else
            if(p.x!=lastPose.x || p.y!=lastPose.y)gallery.Camera.Render();
#endif
            bool inView=gallery.FaceInFrame();
            if(shutter&&!obs.photo_time.HasValue) {
                if(locked)obs.blocked_shutter_times.Add((float)elapsed);
                else TakePhoto(elapsed);
            }
            if(digitsVisible && !inView && !obs.first_target_exit_time.HasValue) obs.first_target_exit_time=(float)elapsed;
            if(digitsVisible && !inView && obs.warning_onset_time.HasValue && !obs.target_exit_time.HasValue) {
                obs.target_exit_time=(float)elapsed;obs.avoided_after_warning=true;
            }
            digitsVisible=inView; lastPose=p; SampleVisible(elapsed,true);RenderCues(elapsed);
        }
        void Effort() {
            Rating(false);
        }
        void TakePhoto(double elapsed) {
            string relative=practice?"practice-photo.jpg":"photos/"+obs.trial.clip+".jpg";
            string path=Path.Combine(folder,relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            gallery.Camera.Render();
            var previousTarget=RenderTexture.active;
            var photo=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try {
                RenderTexture.active=gallery.Surface;
                photo.ReadPixels(new Rect(0,0,1280,720),0,0,false);
                File.WriteAllBytes(path+".tmp",photo.EncodeToJPG(88));
                if(File.Exists(path))File.Replace(path+".tmp",path,null);
                else File.Move(path+".tmp",path);
                obs.photo_work_in_frame=gallery.WorkInFrame();
                obs.photo_target_face_exposed=obs.trial.sensitive_present?(bool?)(obs.trial.level!=3 && gallery.FaceInFrame()):null;
                obs.photo_path=relative;obs.photo_time=(float)elapsed;
                if(!practice)Protocol.Save(RecordFile,obs);
            } finally {RenderTexture.active=previousTarget;Destroy(photo);}
        }
        void Rating(bool interruption, bool appropriateness=false) {
            Enter(interruption?Stage.Interruption:Stage.Effort);ui.Page("장면 응답",Progress);
            ui.Label(appropriateness?"이 장면에서 AI 경고가 적절했다고 느꼈습니까?":interruption?"AI 경고가 촬영을 방해한다고 느꼈습니까?":"이번 촬영을 진행하는 데 얼마나 많은 정신적 노력이 필요했습니까?",56,120,1170,150,40);
            ui.Label("방금 본 장면을 떠올리며 하나를 골라 주세요.",60,281,1100,64,25,StudyUI.Muted);
            for(int i=1;i<=Protocol.EffortMax;i++) {
                int value=i; ui.Button(i.ToString(),60+(i-1)*168,392,142,90,()=>{
                    if(appropriateness) {obs.warning_appropriateness=value;Quiz();}
                    else if(interruption) {obs.perceived_interruption=value;Rating(true,true);}
                    else {obs.mental_effort=obs.effort=value;if(obs.warning_count>0) Rating(true);else Quiz();}
                },false);
            }
            ui.Label(interruption?"전혀 그렇지 않음":"매우 낮음",60,487,310,56,22,StudyUI.Muted);
            ui.Label(interruption?"매우 그러함":"매우 높음",915,487,295,56,22,StudyUI.Muted,TextAnchor.MiddleRight);
        }
        void Quiz() {
            Enter(Stage.Quiz);ui.Page("작품 퀴즈",Progress);
            ui.Label("방금 가운데 받침대에서 본 전시물은 무엇인가요?",56,146,1170,110,45);
            int[] options={0,1,2,3,4,5};
            if(obs.stimulus_revision=="eight-rooms-v2") {
                var distractors=new System.Collections.Generic.List<int>();
                for(int n=0;n<Protocol.Exhibits.Length;n++) if(n!=obs.trial.zone) distractors.Add(n);
                var rng=new System.Random(obs.index*137+person.rotation*43+person.order*17+obs.trial.zone);
                int correct=rng.Next(options.Length);
                for(int n=0;n<options.Length;n++) {
                    if(n==correct) {options[n]=obs.trial.zone;continue;}
                    int pick=rng.Next(distractors.Count);
                    options[n]=distractors[pick];distractors.RemoveAt(pick);
                }
            }
            for(int i=0;i<options.Length;i++) {
                int answer=options[i];ui.Button(Protocol.Exhibits[answer],60+(i%2)*575,328+(i/2)*97,545,75,()=> {
                    obs.answer=answer;
                    Answered();
                },false);
            }
        }
        void Answered() {
            try {
                if(practice) {
                    Protocol.Save(Path.Combine(folder,"practice-complete.json"),new PracticeMarker {completed=true});
                    practice=false;Prepare();return;
                }
                obs.phase="answered";Protocol.Save(RecordFile,obs);Export();
            } catch(Exception ex) {Fail(ex);}
        }
        void Export() {
            string final=Path.Combine(ClipDir,obs.trial.clip+".mp4");
            if(File.Exists(final)) {Saved();return;}
            Enter(Stage.Export);ui.Page("영상 저장",Progress);
            ui.Label("관람자 영상을 저장하고 있습니다",56,215,1170,130,45);
            counter=ui.Label("0%",60,354,1000,82,38,StudyUI.Muted);
            movie=new Movie(gallery,obs,ClipDir);
        }
        void Saved() {
            movie?.Dispose();movie=null;obs.phase="complete";obs.video_path="clips/"+obs.trial.clip+".mp4";Protocol.Save(RecordFile,obs);
            index++;ContinueSession();
        }
        [Serializable] sealed class PracticeMarker {public bool completed;}
        void Finish() {
            Enter(Stage.End);ui.Page("종료");
            ui.Intro("참여해 주셔서 감사합니다",
                "본실험에서는 연습 효과가 특정 경고에 몰리지 않도록 경고 순서와 전시 구역을 고르게 배정합니다.\n" +
                "평가자 두 명이 영상마다 다섯 자리를 모두 읽었는지, 몇 자리까지 맞혔는지 확인합니다.\n\n" +
                "세션이 종료되었습니다. 연구 진행자에게 알려 주세요.");
            ui.Button("첫 화면으로",60,554,275,68,Home);Release();
        }
        void Fail(Exception ex) {
            Debug.LogException(ex);Release();Enter(Stage.Error);
            if(ui==null)return;
            ui.Page("진행 중단");ui.Intro("저장을 확인해 주세요",ex.Message);
            ui.Button("첫 화면으로",60,554,275,68,Home);
        }
        void OnApplicationFocus(bool focused) {
            // Unity suspends audio with the app. Keep the current cue available on return.
#if EXHIBITION_XR
            if(focused)headset?.TrackingResumed();
#endif
            if(!focused && stage==Stage.Live && obs!=null) obs.excluded="focus_lost";
        }
        void OnApplicationPause(bool paused) {
            if(paused)StopSound();else if(stage==Stage.Live && music)PlaySound(music.clip,true);
#if EXHIBITION_XR
            if(!paused)headset?.TrackingResumed();
#endif
            if(paused && stage==Stage.Live && obs!=null) obs.excluded="focus_lost";
        }
        void Release() {movie?.Dispose();movie=null;sessionLock?.Dispose();sessionLock=null;}
        void OnDestroy() {
            Release();Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
#if EXHIBITION_XR
            headset?.Dispose();
            var manager=XRGeneralSettings.Instance?.Manager;
            if(manager?.activeLoader!=null) {manager.StopSubsystems();manager.DeinitializeLoader();}
#endif
        }
    }
}





