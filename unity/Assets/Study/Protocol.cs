using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization.Json;
using UnityEngine;

namespace FieldStudy {
    [Serializable] public class Schedule { public int version, seed; public Person[] participants; }
    [Serializable] public class Person { public string id, group; public int order, rotation; public Trial[] trials; }
    [Serializable] public class Trial {
        public int block, zone, level, side, variant, material, exposureRound, layout;
        public string code, clip, condition_id, scene_id;
        public bool sensitive_present;
        public bool HasTarget => side != 0;
        public bool Risk => sensitive_present;
    }
    [Serializable] public class Observation {
        public List<float> view_recenter_times=new List<float>();
        public List<float> blocked_shutter_times=new List<float>();
        public string public_sign_text, stimulus_revision;
        public bool? photo_target_face_exposed, photo_work_in_frame;
        public string photo_path;
        public string quiz_kind;
        public float? warning_window_seconds;
        public float? photo_time;
        public CapturePose[] stereo_capture;
        public string participant, group, phase, startedUtc, excluded = "";
        public int index, seed, order, rotation, effort, protocolVersion, effortScaleMax, answer = -1;
        public Trial trial;
        public float[] yaw, pitch;
        public float? firstTurnSeconds;
        public float centeredSeconds, maxFrameGap, digitScale, distanceOffset;
        public string participant_id, condition_id, scene_id, ground_truth, detection_result, video_path, display_mode;
        public int trial_order, warning_level, warning_count;
        public bool sensitive_present, confirmation_required;
        public int? mental_effort, warning_appropriateness, perceived_interruption;
        public float? warning_onset_time, warning_visible_duration, target_visible_duration, target_exit_time, first_target_exit_time, confirmation_time;
        public bool? confirmation_pressed, avoided_after_warning;
        public CameraRotation camera_rotation;
        public float ack {
            get => confirmation_time ?? -1f;
            set {confirmation_time=value>=0 ? (float?)value : null;}
        }
        public int firstTurn;
        public bool postAck;
        public string t0Utc;
    }
    [Serializable] public class CameraRotation {
        public int hz=30;
        public float[] yaw, pitch;
    }
    [Serializable] public struct CapturePose {
        public float x,y,z,qx,qy,qz,qw;
        public CapturePose(Transform t) {
            var p=t.position;var q=t.rotation;
            x=p.x;y=p.y;z=p.z;qx=q.x;qy=q.y;qz=q.z;qw=q.w;
        }
        public void Apply(Transform t) => t.SetPositionAndRotation(new Vector3(x,y,z),new Quaternion(qx,qy,qz,qw));
    }
    public static class Protocol {
        static readonly DataContractJsonSerializer RecordSerializer=new DataContractJsonSerializer(typeof(Observation));
        public static void Validate(Schedule s) {
            if(s==null || s.version!=7 || s.participants==null || s.participants.Count(p=>p.group=="main")!=10)
                throw new InvalidDataException("6조건 배정표 버전을 확인해 주세요.");
            var ids=new HashSet<string>(); var codes=new HashSet<string>(); var clips=new HashSet<string>();
            foreach(var p in s.participants) {
                if(!ids.Add(p.id) || p.trials==null || p.trials.Length!=8 || new[]{2,2,2,1,1}.Where((count,k)=>p.trials.Count(t=>t.condition_id==new[]{"C1","C2","C3","C5","C6"}[k])!=count).Any())
                    throw new InvalidDataException("참가자 중복 또는 배정 누락: "+p.id);
                var conditions=new HashSet<string>();var scenes=new HashSet<string>();var works=new HashSet<int>();
                for(int i=0;i<8;i++) {
                    var t=p.trials[i];
                    int levelIndex=Array.IndexOf(new[]{0,2,3},t.level);
                    string expected="C"+((t.sensitive_present?1:4)+levelIndex);
                    if(levelIndex<0 || t.condition_id!=expected ||
                       t.block!=i+1 || string.IsNullOrEmpty(t.scene_id) || !scenes.Add(t.scene_id) ||
                       t.zone<0 || t.zone>7 || t.variant<0 || t.variant>2 || !works.Add(t.zone * 3 + t.variant) ||
                       t.material!=(t.zone+t.variant)%4 || Math.Abs(t.side)!=1 ||
                       t.code==null || t.code.Length!=5 || t.code.Any(c=>c<'0'||c>'9') || (t.sensitive_present && !codes.Add(t.code)) ||
                       !Guid.TryParseExact(t.clip,"N",out _) || !clips.Add(t.clip))
                        throw new InvalidDataException("잘못된 장면 배정: "+p.id+" / "+(i+1));
                }
            }
        }
        public static string Detection(Trial t) => t.sensitive_present ? (t.level==0?"FN":"TP") : (t.level==0?"TN":"FP");
        public const int Rate = 30, Frames = 540, EffortMax = 7;
        public const float WarningEnd = 18, QuestionStart = 2, End = 18;
        public static bool Warning(Trial t, double time) =>
            t.HasTarget && (t.level==2 || t.level==3) && time >= 0 && time < End;
        public static bool Border(Trial t, double time) => t.level >= 2 && Warning(t, time);
        public static bool CanConfirm(Trial t, double time) => false;
        public static readonly string[] Zones = {"조형전", "디자인전", "사진전", "공예전","자연사 전시실","건축 모형실","항해 전시실","천문 전시실"};
        public const string ObjectQuiz="plinth_object";
        public static readonly string[] Exhibits = {"매듭 모양 조각", "고리 두 개", "카메라", "도자기 두 점","수정 군집","아치 다리 모형","돛단배 모형","고리 행성 모형"};
        public static Trial Practice => new Trial { block=0, zone=0, variant=1, side=-1,
            level=3, sensitive_present=true, condition_id="practice", scene_id="training", material=1, code="54321", clip="practice" };
        public static void Save<T>(string path, T value) {
            string temp = path + ".new";
            if(value is Observation record) {
                using(var stream=File.Create(temp)) RecordSerializer.WriteObject(stream,record);
            } else File.WriteAllText(temp, JsonUtility.ToJson(value));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        public static Observation Read(string path) {
            using(var stream=File.OpenRead(path)) return (Observation)RecordSerializer.ReadObject(stream);
        }
        // Sample the last displayed pose at each 30 Hz tick; never interpolate across a stall.
        public static void Sample(Observation o, ref int next, double until, Vector2 pose, bool inclusive) {
            while (next < Frames && (inclusive ? (double)next/Rate <= until : (double)next/Rate < until)) {
                o.yaw[next] = pose.x; o.pitch[next] = pose.y; next++;
            }
        }
    }
}
