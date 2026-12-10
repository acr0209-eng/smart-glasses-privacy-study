# Smart glasses, bystander privacy and wearer burden

스마트 안경의 생중계에서 **언제 착용자에게 알리고, 언제 송출 프레임의 얼굴을 가려야 할까?** 공개 시선 데이터 17명의 참가자 분리 평가와 Quest 3 전시 촬영 실험 10명·80시행을 연결한 수업 연구다.

## 발표의 핵심 결과

| 관람객 장면 | 무개입 | 위치 경고 | 자동 가림 |
|---|---:|---:|---:|
| 작품 전체와 얼굴 보호 동시 성공 / 배정 시행 | 3/20 | 4/20 | 16/20 |
| 지정 얼굴이 노출된 사진 / 촬영한 사진 | 14/19 | 12/17 | 0/19 |

자동 가림은 사전에 지정한 영역에 적용했다. 0/19는 실제 얼굴 탐지 성능 추정치와 구별한다. 무개입·위치 경고에서 방향 기록에 따른 얼굴 영역 가시 시간은 각각 평균 14.37초와 14.90초(총 18초)였다.

## 자료와 실행

- [MPIIPrivacEye V1](https://doi.org/10.18419/DARUS-3286), [특징·정답 ZIP](https://doi.org/10.18419/DARUS-3286/5). Andreas Bulling, DaRUS, CC BY-NC-SA 4.0. 공식 ZIP MD5는 f427059e2e768ea2e5ad4a43ab90d28f이다.
- [머신러닝 분석](analysis/run_mpii.py)은 개정 보고서의 방법으로 재구성했다. Python 환경에 NumPy, pandas, scikit-learn을 설치하고 아래 명령을 실행한다. 녹화별 30행마다 1개, 처음 52개 시선 특징, 17명 LOSO, 내부 참가자 그룹 4겹으로 임계값을 고른다. 보고 당시 사용한 scikit-learn 버전은 1.8.0이다. 구현·버전에 따른 수치 차이를 확인하려면 재실행 결과와 [보고 당시 집계](data/results/ml_policy.csv)를 구별한다.
- [Unity 프로젝트](unity) · Unity 2022.3.62f3에서 unity 폴더를 열고 Assets/Scenes/Exhibition.unity 실행. 실제 수집 당시 6개의 전시실에서 8회 진행한 배정표를 기본값으로 복원했다. [실행 안내](unity/README.md)와 [조건 배정](unity/Design/assignment-face.csv).
- [Quest 시행별 데이터 80행](data/quest/trials.csv) · [변수와 분모](data/quest/README.md) · [재현 스크립트](analysis/reproduce_quest.py). Python 3 표준 라이브러리로 아래 명령을 실행하면 조건별 결과, 카메라 행동, 반복 노출, 참가자 내 대응 비교, 상호작용 표를 다시 계산하고 [공개 집계표](data/results)와 대조한다.
- [얼굴 탐지 시연](unity/Tools/face_detection_demo.py)은 Pillow와 scikit-image를 사용한다. [원본 사진 설명](https://scikit-image.org/docs/stable/api/skimage.data.html#skimage.data.astronaut). unity/Build 디렉터리를 생성한 뒤 실행한다.
- [통합 구조도](docs/pipeline.svg). 시선과 얼굴 위치를 같은 장면에서 결합하는 구조는 제안 단계다.

```sh
python analysis/run_mpii.py Features_and_Ground_Truth.zip --out local-results
python analysis/policy_metrics.py
python analysis/reproduce_quest.py --out local-results/quest
```

Quest 공개 자료에는 참여자 10명이 공개에 동의한 가명 시행별 결과와 평정값이 들어 있다. 등록·동의 기록, 원본 사진·영상, 상세 머리 자세 경로와 개별 종료 설문은 비공개다. Unity 프로젝트 내 방문객 텍스처는 가상 전시 자극이다.

## 재실행 검증

공식 ZIP을 그대로 읽어 51개 녹화, 17명, 평가 구간 7,821개와 민감 구간 3,139개를 확인했다. 재구성한 코드의 외부 시험 랜덤 포리스트 AUC는 0.6513이다(기존 보고서 0.652). 균형 정책의 재실행 결과는 탐지율 58.2%, 오탐률 33.7%로 기존 보고서 68.4%·42.5%와 차이가 있다. 원래 내부 검증의 정확한 그룹 구성과 전체 학습 스크립트를 확보하지 못해 차이의 원인은 특정하지 않았다. 발표 수치의 산술 확인은 policy_metrics.py, 독립 재학습 결과는 ml_refit_models.csv와 ml_refit_policy.csv를 참조한다.
