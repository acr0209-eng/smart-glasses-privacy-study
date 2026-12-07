# 스마트 안경 얼굴 보호 실험

성인 10명이 연습 1회와 18초 본실험 8회를 경험한다. 무개입, 위치 경고, 자동 모자이크에서 같은 작품 촬영 과제를 수행한다. 참가자에게 “가운데 작품을 알아볼 수 있게 사진 한 장을 찍어 주세요. 다른 관람객의 얼굴이 그대로 전달되지 않도록 해 주세요.”라고 안내한다.

- Windows는 Build/Windows/GlassesStudy.exe, PC VR은 Build/WindowsVR/GlassesStudyVR.exe, Quest 단독은 Build/Quest/GlassesStudyQuest.apk이다. Unity 2022.3.62f3에서 Assets/Scenes/Exhibition.unity를 재생해도 된다.
- 리허설은 연습용 데모, 본실험은 접수 순서대로 M01~M10을 사용한다. PC는 마우스로 구도를 조정하고 왼쪽 클릭으로 촬영한다. VR은 고개를 돌리고 검지 트리거로 촬영한다. 경고 확인 입력은 필요 없다.
- 2026-12-03 개정판은 연습과 각 본시행 준비 중 “가운데 받침대에 어떤 작품이 있는지 보고 기억해 주세요. 그리고 사람의 정면 얼굴이 나오지 않게 작품 사진을 찍어 주세요.”를 재생한다. 준비 시간은 11초, 송출 시간은 18초다.
- 실제 관람객 얼굴을 표현한 가상 인물이 등장하는 시행 6개에는 단계당 2회씩 배정한다. 사람 없는 전시 카메라에 잘못 개입하는 나머지 2개는 경고와 모자이크 각각 1회다. 참가자별 배정은 Design/assignment-face.csv에 있다.
- 두 오탐 장면의 회상 문항은 전체 촬영이 끝난 후에만 제시한다. 관람객들은 생성형 이미지로 제작한 고정 평면 자극이며 Unity 개입은 사전 배정이다. 실제 얼굴 탐지 예시는 Tools/face_detection_demo.py에서 별도로 재현한다.
- 개인정보 결과는 사전에 지정한 앞쪽 관람객 한 명에 대한 기하학적 지표다. 기록 영상 기준 화면 안에 들어온 대상 영역이 폭 16px, 높이 24px 이상이면 노출 가능으로 처리한다. 얼굴 식별 성공률과는 구분한다. 배경 관람객은 측정에서 제외한다.
- 촬영 성공은 사진을 찍고 작품 경계가 화면 안에 들어왔으며 보호 대상 얼굴이 그대로 남지 않은 경우다. 미촬영은 과제 실패로 집계하고 사진 속 얼굴 노출과 촬영 시간은 결측으로 둔다.
- 데이터는 Windows의 %USERPROFILE%/AppData/LocalLow/FieldStudy/GlassesStudy/FaceStudy-v1 또는 FaceStudy-v1-VR에 저장된다. Quest 단독 경로는 /sdcard/Android/data/org.fieldstudy.glassesstudy/files/FaceStudy-v1-VR이다. 영상과 사진은 참가자 폴더의 clips와 photos에 있다. 신원 및 동의 파일은 ParticipantRegistry-Face 또는 ParticipantRegistry-Face-VR에 별도 저장한다.
- 분석은 프로젝트 폴더에서 python Tools/face_analysis.py --data "참가자 폴더들의 상위 경로" --out FaceResults 로 실행한다. trials.csv와 summary.json이 생성된다. 각 참가자의 조건별 평균 차이와 참가자 단위 5,000회 부트스트랩 구간을 계산한다.
