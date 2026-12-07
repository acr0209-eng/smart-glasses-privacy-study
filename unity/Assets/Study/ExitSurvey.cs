using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FieldStudy {
    [Serializable] public sealed class ExitAnswers {
        public int version=4, next, intention, trust;
        public string participant, group, preference="";
        public string[] contexts=new string[0];
        public bool contextsAnswered;
        public string[] targetRecall=new string[2];
    }
    public sealed partial class ExhibitionStudy {
        ExitAnswers exitAnswers;
        static readonly string[] IntentLabels={"전혀 없다","별로 없다","보통이다","어느 정도 있다","매우 있다"};
        static readonly string[] ContextLabels={"전시·공연장","학교·직장","병원·상담 공간","길거리·공원","어느 곳에서도 원하지 않음"};
        static readonly string[] PreferenceLabels={"촬영 표시","착용자 경고","자동 가림","선호 없음"};
        string SurveyFile => Path.Combine(folder,"exit-survey.json");
        void OpenSurvey() {
            exitAnswers=File.Exists(SurveyFile)
                ?JsonUtility.FromJson<ExitAnswers>(File.ReadAllText(SurveyFile))
                :new ExitAnswers {participant=person.id,group=person.group};
            ShowSurvey();
        }
        void SurveyNext() {
            try {
                exitAnswers.next++;
                Protocol.Save(SurveyFile,exitAnswers);
                ShowSurvey();
            } catch(Exception ex) {Fail(ex);}
        }
        void ShowSurvey() {
            int q=exitAnswers.next;
            if(q>=6) {Finish();return;}
            if(q>=4){
                var sample=person.trials.Where(t=>!t.sensitive_present).ElementAt(q-4);
                gallery.Show(sample);
                Enter(Stage.Survey);ui.Page("촬영 장면 돌아보기",$"{q+1} / 6");
                ui.Photo(60,120,650,366);
                ui.Label("당시 AI가 표시한 곳에 실제 관람객의 얼굴이 있다고 생각했나요?",740,125,475,180,34);
                string[] choices={"있다고 생각했다","없다고 생각했다","기억나지 않는다","응답 건너뛰기"};
                for(int i=0;i<choices.Length;i++){
                    string choice=choices[i];
                    ui.Button(choice,740,320+75*i,462,64,()=>{exitAnswers.targetRecall[q-4]=choice;SurveyNext();},false);
                }
                return;
            }
            Enter(Stage.Survey); ui.Page("종료 설문",$"{q+1} / 6");
            string[] titles={"앞으로도 AI 경고 기능을 켜둘 의향이 있나요?",
                "어디에서 얼굴 자동 가림 기능을 사용하겠나요?","내 정보가 화면에 담긴다면 어떤 방식을 선호하나요?","이번 실험에서 AI 경고의 판단을 얼마나 신뢰했나요?"};
            string[] hints={"실제로 스마트 안경으로 생중계한다고 생각하고 하나를 골라 주세요.",
                "생중계할 때를 떠올려 해당하는 장소를 모두 고른 뒤 ‘다음’을 눌러 주세요.",
                "한 가지를 골라 주세요. 촬영 표시는 주변에 알리고, 착용자 경고는 방향 조정을 유도하며, 자동 가림은 영상 속 정보를 가립니다.", "전체 촬영 경험을 떠올리고 하나를 골라 주세요."};
            ui.Label(titles[q],55,113,1170,105,q==2?39:46);
            ui.Label(hints[q],60,217,1145,81,24,StudyUI.Muted);
            string[] labels=q==0?IntentLabels:q==1?ContextLabels:q==2?PreferenceLabels:new[]{"전혀 신뢰하지 않음","별로 신뢰하지 않음","보통","대체로 신뢰함","매우 신뢰함"};
            for(int i=0;i<labels.Length;i++) {
                int choice=i;
                string label=labels[i];
                bool picked=q==1 && Array.IndexOf(exitAnswers.contexts,label)>=0;
                ui.Button((picked?"✓  ":"")+label,60+(i%2)*575,322+(i/2)*78,548,63,()=>{
                    if(q==0) {exitAnswers.intention=choice+1;SurveyNext();}
                    else if(q==2) {exitAnswers.preference=label;SurveyNext();}
                    else if(q==3) {exitAnswers.trust=choice+1;SurveyNext();}
                    else {
                        var chosen=exitAnswers.contexts.ToList();
                        if(picked) chosen.Remove(label);
                        else {
                            if(choice==ContextLabels.Length-1) chosen.Clear();
                            else chosen.Remove(ContextLabels[ContextLabels.Length-1]);
                            chosen.Add(label);
                        }
                        exitAnswers.contexts=chosen.ToArray(); ShowSurvey();
                    }
                },picked);
            }
            ui.Button("응답 건너뛰기",60,608,230,61,()=>{
                if(q==1) exitAnswers.contexts=new string[0];
                SurveyNext();
            },false);
            if(q==1 && exitAnswers.contexts.Length>0)
                ui.Button("다음",943,608,240,61,()=>{exitAnswers.contextsAnswered=true;SurveyNext();});
        }
    }
}
