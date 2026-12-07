using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FieldStudy {
    public sealed partial class ExhibitionStudy {
        [Serializable] sealed class RegistrationRecord {
            public string participant_id, name, contact;
            public string agreed_at_utc;
            public bool contact_consent;
            public ConsentNotice notice;
        }

        [Serializable] sealed class ConsentNotice {
            public string version, duration, coordinator, phone, exclusion_deadline, retention_deadline;
            public ConsentSection[] sections;
            public string participation_choice, contact_choice;
        }

        [Serializable] sealed class ConsentSection {
            public string title, body;
        }

        static string RegistryRoot => Path.Combine(Path.GetDirectoryName(DataRoot),UseQuestLink?"ParticipantRegistry-Face-VR":"ParticipantRegistry-Face");
        string RegistrationFile => Path.Combine(RegistryRoot,person.id+".json");

        void ShowConsent() {
            var noticeAsset=Resources.Load<TextAsset>("ParticipantConsent");
            if(noticeAsset==null) throw new InvalidDataException("참여 안내문 파일을 확인해 주세요.");
            var notice=JsonUtility.FromJson<ConsentNotice>(noticeAsset.text);
            if(notice==null || notice.sections==null || notice.sections.Length!=4 || string.IsNullOrEmpty(notice.version))
                throw new InvalidDataException("참여 안내문 내용과 버전을 확인해 주세요.");
            if(UseQuestLink) {
                notice.version+="-VR";
                notice.sections[0].body="Quest 3에서 머리를 움직여 전시장을 둘러보는 수업 과제입니다. 앉아서 연습 1회와 18초 장면 8회를 진행합니다. 종료 설문은 건너뛸 수 있습니다.";
                notice.sections[2].body="눈이 피로하거나 어지러우면 즉시 진행자에게 알려 주세요. 언제든 쉬거나 중단할 수 있고 불이익은 없습니다. 자료 제외는 아래 기한까지 참가자 번호와 함께 요청할 수 있습니다.";
            }
            ConsentPage(notice);
        }

        void ConsentPage(ConsentNotice notice) {
            Enter(Stage.Consent);
            ui.Page("수업 과제",person.id);
            ui.Label("참여 안내 및 동의",60,91,1158,73,42);
            ui.Label($"전체 {notice.duration}   ·   담당자 {notice.coordinator}   {notice.phone}",60,165,1158,42,22,StudyUI.Muted);
            for(int i=0;i<notice.sections.Length;i++) {
                float x=60+(i%2)*595, y=215+(i/2)*168;
                ui.Label(notice.sections[i].title,x,y,563,37,25);
                ui.Label(notice.sections[i].body,x,y+40,563,125,19,StudyUI.Muted,TextAnchor.UpperLeft);
            }
            ui.Label($"자료 제외 요청  {notice.exclusion_deadline}까지   ·   자료 보관  {notice.retention_deadline}까지",
                60,531,1158,40,21);
            ui.Label(notice.participation_choice,60,575,1158,36,21);
            ui.Button("참여하지 않음",60,628,243,59,Home,false);
            ui.Button("동의하고 계속",974,628,244,59,()=> {
                if(stage==Stage.Consent) Register(notice);
            });
        }

        void Register(ConsentNotice notice) {
            Enter(Stage.Registration);
            ui.Page("참가자 등록",person.id);
            ui.Label("이름과 연락처",59,108,1140,74,47);
            ui.Label("동의를 완료하려면 이름을 입력하고 ‘등록하고 계속’을 눌러 주세요.",
                60,187,1150,61,24,StudyUI.Muted);
            ui.Label("이름 (필수)",60,266,563,40,24);
            ui.Label("연락처 (선택)",655,266,563,40,24);
            var nameField=ui.Entry("Participant name",60,315,563,60,"이름 입력");
            var contactConsent=ui.CheckBox(notice.contact_choice,655,307,563);
            var contactField=ui.Entry("Optional contact",655,371,563,120,"이메일 또는 전화번호 하나");
            contactField.interactable=false;
            ui.Label("이름은 참가자 번호와 연결해 참여 기록을 확인하는 데 씁니다.",
                60,390,563,83,21,StudyUI.Muted);
            ui.Label("연락처는 실험 관련 연락과 자료 제외 요청에 쓰입니다. 비워 두어도 참여할 수 있습니다.",
                655,446,563,72,21,StudyUI.Muted);
            var error=ui.Label("",60,533,1158,48,23,StudyUI.Accent);
            contactConsent.onValueChanged.AddListener(consented=>{
                contactField.interactable=consented;
                if(!consented) contactField.text="";
                error.text="";
            });
            nameField.onValueChanged.AddListener(_=>error.text="");
            contactField.onValueChanged.AddListener(_=>error.text="");
            ui.Button("뒤로",60,599,244,62,()=>ConsentPage(notice),false);
            ui.Button("등록하고 계속",974,599,244,62,()=>{
                if(stage!=Stage.Registration) return;
                var name=nameField.text.Trim();
                var contact=contactConsent.isOn?contactField.text.Trim():"";
                if(name.Length==0 || !name.Any(char.IsLetter) || name.Any(char.IsControl)) {
                    error.text="이름을 입력해 주세요.";return;
                }
                if(contact.Length>0 && !ValidContact(contact)) {
                    error.text="이메일 또는 전화번호 하나를 입력하거나, 연락처를 비워 두세요.";return;
                }
                try {
                    Directory.CreateDirectory(RegistryRoot);
                    if(File.Exists(RegistrationFile)) throw new IOException("이미 등록된 참가자 번호입니다.");
                    Protocol.Save(RegistrationFile,new RegistrationRecord {
                        participant_id=person.id,name=name,contact=contact,
                        agreed_at_utc=DateTime.UtcNow.ToString("O"),
                        contact_consent=contactConsent.isOn,notice=notice
                    });
                    ContinueSession();
                } catch(Exception ex) {Fail(ex);}
            });
        }

        static bool ValidContact(string value) {
            if(value.Any(char.IsControl)) return false;
            if(Regex.IsMatch(value,@"^[^\s@,;]+@[^\s@,;.]+(?:\.[^\s@,;.]+)+$")) return true;
            return Regex.IsMatch(value,@"^\+?[0-9() -]+$") && value.Count(char.IsDigit)>=7
                && value.Count(char.IsDigit)<=15;
        }
    }
}
