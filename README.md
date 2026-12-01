<div align="center">

# SEOMROE: Flash of Thunder

### 섬뢰 (閃雷)

**번개처럼 베고 납도하는 순간 낙뢰가 떨어지는, 콤보·발도·궁극기 중심의 Unity 3D 근접 액션**

<img src="Docs/Images/ult_heavens.gif" width="820" alt="궁극기 천뢰일섬"/>

![Unity](https://img.shields.io/badge/Unity-6000.2.8f1-000000?logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
![URP](https://img.shields.io/badge/URP-17.2-4A90E2)
![Input System](https://img.shields.io/badge/Input_System-New-555555)
![Platform](https://img.shields.io/badge/Platform-Windows-0078D6?logo=windows&logoColor=white)
![DOTween](https://img.shields.io/badge/DOTween-Tween-8A2BE2)

</div>

<br/>

## 📌 프로젝트 개요

| 항목 | 내용 |
|---|---|
| **장르** | 3D 근접 액션 (구역 돌파 + 보스전) |
| **엔진** | Unity 6000.2.8f1 (C#, URP) |
| **개발 기간** | 2026.10.23 ~ 2026.11.30 (약 5주) |
| **개발 인원** | 1인 개발 (기획 · 프로그래밍 · 연출) |
| **플랫폼** | PC (Windows) |
| **문서** | 게임 기획서 (v13) · 기술개발서 별도 제작 |

약·강 공격을 섞는 **분기 콤보**를 기본으로, 자원 **뇌기**를 써서 적 사이를 번개처럼 가르는 **섬뢰일도(Q)**, 적의 공격을 받아치는 **저스트 회피 · 패링 · 역뢰**, 일정 시간 몸에 번개를 두르는 **뇌신 강림(R)**, 따로 모으는 게이지로 쓰는 **궁극기 3종(V)** 을 엮은 근접 전투입니다. 모든 행동이 결국 **발도 → 납도하는 순간의 일괄 낙뢰** 한 장면으로 모이도록 자원 · 방어 · 성장을 설계했습니다. 타격 순간의 손맛(히트스톱 · 카메라 · 이펙트)은 *검은신화: 오공*을 레퍼런스로 삼았습니다.

타이틀 → 수련장(튜토리얼) → 마을 → 본편 3구역 → 던전 → 보스 → 결과 · 엔딩 크레딧 → 새벽 마을 → 시련의 터까지 한 판이 이어지고, 마을에서 이어하기로 저장됩니다.

<br/>

## 🎮 조작법

| 입력 | 동작 |
|---|---|
| `W` `A` `S` `D` | 이동 |
| `마우스` | 카메라 |
| `마우스 좌클릭` | 약공격 (□) |
| `마우스 우클릭` | 강공격 (△) · 공격 모션 중 적 공격 직전이면 **역뢰**(받아치기) · 서 있을 때면 **패링** |
| `마우스 우클릭` 홀드 | **뇌기 집중** — 제자리에서 버티며 뇌기를 모음 (전투 중에만, 맞으면 끊김) |
| `Shift` | 회피 (적 공격 직전이면 **저스트 회피**) |
| `Space` | 점프 |
| `Q` 탭 | 섬뢰일도 — 가까운 적 한 명에게 돌진해 베기 (뇌기 1칸) |
| `Q` 홀드 | 발도 자세 — 적만 멈춘 채 조준해 표식 → 떼면 표식한 적 사이를 연쇄로 베기 (뇌기 2칸) |
| `R` | 뇌신 강림 — 뇌기 2칸, 일정 시간 공속 상승 + 휘두를 때마다 검기 · 번개 튐 (강림 중 다시 `R` = 뇌신참, 스킬트리) |
| `F` | 처형 (체간이 무너진 적) |
| `V` 탭 / 홀드 | 궁극기 — 누르고 있는 동안 1 → 2 → 3칸 기술 선택, 떼면 발동 |
| `마우스 휠 클릭` / `Tab` | 락온 |
| `E` | 화톳불(체력 회복 · 스킬트리) · 포탈 · 뇌문 |
| `ESC` | 설정 · 일시정지 |

<br/>

## 🔄 게임 흐름

```mermaid
flowchart LR
    A[Title<br/>LOAD · NEW GAME · TRAINING] -->|NEW GAME| B[수련장<br/>단계별 튜토리얼]
    A -->|LOAD GAME| V[산문 아랫마을<br/>거점 · 저장]
    B --> V
    V -->|산문 포탈| C[산문 → 숲길 → 폐사찰<br/>구역 돌파]
    C --> D[던전 · 뇌운 협곡<br/>갈래 3곳 → 수문장]
    D --> E[흑뢰의 제단<br/>보스]
    E --> F[결과 화면<br/>랭크 · 기록]
    F --> G[엔딩 크레딧]
    G --> V2[새벽 마을<br/>토벌 후]
    V2 -->|산문 포탈| T2[시련의 터<br/>무한 웨이브]
    V -->|서쪽 포탈| T[연습장<br/>전 기술 해금 · 보스 1:1]
    A -->|TRAINING| T
```

- 로딩은 비동기 로딩 씬을 거치며, 다음 장소 이름 · 팁 · 진행도를 보여 줍니다.
- 구역마다 웨이브를 모두 처치하면 결계가 열리고, 나침반 · 화면 밖 화살표 · 빛기둥이 다음 목표를 안내합니다.
- 스킬 해금 · 포인트 · 레벨 · 뇌기 · 궁극기 게이지 · 진행 표시는 씬을 넘어 이어지고(`RunState`), 마을 진입과 화톳불 휴식 때 자동 저장됩니다(`SaveGame`).
- 보스를 처음 쓰러뜨리면 엔딩 크레딧 뒤 마을이 밤에서 새벽으로 바뀌고, 같은 산문 포탈의 목적지가 시련의 터로 바뀝니다 (씬 추가 없이 진행 표시 하나로 분기).

<br/>

## ⚙️ 핵심 시스템

### 01. 분기 콤보 · `PlayerCombat` / `AttackData`

- 약공격(□) · 강공격(△) 입력에 따라 다음 공격이 갈라지는 **콤보 트리**
- 콤보 연결을 코드가 아니라 `AttackData`(ScriptableObject)끼리의 참조로 구성 → **에셋 연결만으로 새 콤보 추가**
- 입력 버퍼 · 판정 구간 · 다음 타 전환 시점을 0~1 정규화 시간으로 데이터에 기입 → 공격 속도가 바뀌어도 판정이 같이 늘고 줄어듦, 판정이 끝나면 이동 입력으로 즉시 캔슬
- 공격 무게(약 · 강)에 따라 히트스톱 · 카메라 흔들림 · 피격 이펙트 · 출혈 차등 (`HitFeedback` · `BloodFx`)
- 락온 중에는 모든 공격 · 검기가 락온 대상 쪽으로

| 입력 | 콤보 |
|---|---|
| □□□□ | 기본 4연격 |
| □□□△ | 3연격 → 강한 마무리 |
| □□△△ | 2연격 → 강공격 2연타 |
| □△△ | 1타 → 강공격 분기 |
| △△△ | 강공격 3연격 |

<br/>

### 02. 섬뢰일도 (Q) · `PlayerSkill` / `SkillData`

<table>
<tr>
<td><img src="Docs/Images/draw_stance.gif" width="400" alt="발도 자세"/><br/><sub>Q 홀드 · 발도 자세 — 조준 → 표식 → 연쇄 베기</sub></td>
<td><img src="Docs/Images/dodge_draw.gif" width="400" alt="회피 발도"/><br/><sub>저스트 회피 직후 Q · 자동 표식 발도</sub></td>
</tr>
<tr>
<td><img src="Docs/Images/enchant_draw.gif" width="400" alt="각성 발도"/><br/><sub>강림 중 Q · 표식 수 제한 없는 발도 시간</sub></td>
<td><img src="Docs/Images/chain_strike.gif" width="400" alt="연격"/><br/><sub>스킬트리 연격 · 착지 직후 Q로 이어 돌진</sub></td>
</tr>
</table>

첫 포트폴리오에서 만든 "조준형 일섬"을 **발도 자세**로 재해석한 시그니처 스킬입니다. 같은 Q 키를 상황에 따라 네 가지로 갈라 씁니다.

| 발동 | 비용 | 동작 |
|---|---|---|
| **탭** | 뇌기 1칸 | 가까운 적 한 명에게 0.1초 만에 돌진해 베기, 연격 해금 시 착지 직후 Q로 최대 4연 |
| **홀드 (발도 자세)** | 뇌기 2칸 | 적만 정지 → 화면 중앙 조준점을 올려 두면 표식(기본 3명, 표식 확장 6명) → 떼면 연쇄 돌진 → 납도하는 순간 일괄 낙뢰 |
| **저스트 회피 직후** | 뇌기 1칸 | 조준 없이 가까운 적 최대 3명 자동 표식 → 곧바로 발도 |
| **강림 중 (각성 발도)** | 강림 시간 일부 | 강림 시간을 떼어 그동안 발도 자세를 비용 없이 연달아 사용, 표식 수 제한 없음 |

- 돌진 순서는 표식 순서가 아니라 **지그재그**(지난번과 반대쪽 · 크게 꺾이는 적) → 화면이 좌우로 크게 움직임
- 돌진 경로의 적 옆을 지나는 순간 **정지 컷**(점찍기) + 카메라 당김 + 공중에 남는 칼자국 · 경로 잔광
- 피해는 지나갈 때 예약만 해 두고 **칼이 칼집에 들어가는 순간 한꺼번에 처리** → 납도 · 낙뢰 · 히트스톱이 한 박자에 겹침, 4명 이상이면 화면이 갈라지는 **화면 베기**
- 밸런스 값 52개를 `SkillData` 한 에셋으로 모아 인스펙터에서 튜닝, 발도 자세 흑백 연출은 설정에서 켜고 끔

<br/>

### 03. 방어와 반격 · `PlayerDodge` / `PlayerParry` / `PlayerKanpa` / `PlayerExecution`

<img src="Docs/Images/counter_smash.gif" width="480" alt="역뢰 후 뇌락"/>

- 적 공격은 `IAttackThreat`로 "곧 들어올 공격"을 미리 알려 회피 · 패링 · 역뢰 판정에 사용 (보스 검기 같은 투사체도 같은 인터페이스)
- **저스트 회피**: 누른 순간 곧 맞을 공격을 기억했다가 그 판정이 실제로 무적 시간 안에 시작될 때만 인정 → 예고 단계에서 미리 구른 건 제외. 적만 느려지고 잔상, 뇌기 획득 → 직후 Q는 회피 발도
- **패링**(서 있을 때 우클릭, 무료) · **역뢰**(공격 모션 중 우클릭으로 받아치기) → 스킬트리 해금 시 역뢰 직후 우클릭으로 **뇌락**(뛰어올라 내려찍기 + 낙뢰)
- 보스 검기는 패링하면 **보스 쪽으로 되받아침**
- 체간이 무너진 적은 `F`로 **처형** — 플레이어 · 적 짝 모션 3종, 뇌기를 크게 채움

<br/>

### 04. 뇌기 & 뇌신 강림 (R) · `PlayerThunder` / `PlayerEnchant` / `EnchantWave`

- 자원을 **뇌기** 하나로 통일 (기본 4칸, 수련으로 최대 7칸)
  - 획득: 적중 · 역뢰 · 저스트 회피 · 처형 · 뇌기 집중(우클릭 홀드) / 사용: Q · 강림
- **뇌신 강림**: 뇌기 2칸으로 일정 시간 공격 속도 상승, 휘두를 때마다 날아가는 검기, 적중 시 주변 적에게 번개가 튐, 아머 무시
- 스킬트리 검술 줄로 강림을 단계별로 키움: **뇌신 지속**(시간 +3초) → **뇌신참**(강림 중 R: 번개를 모아 거대한 금빛 검기를 날리고 강림 종료, 강림 중 많이 맞힐수록 강해짐) → **연쇄 뇌격**(번개 튀는 적 2 → 4명)

<br/>

### 05. 궁극기 3종 (V) · `PlayerUltimate` (partial) / `UltimateFx` / `UltimateHud`

<table>
<tr>
<td><img src="Docs/Images/ult_storm.gif" width="270" alt="뇌운낙뢰진"/></td>
<td><img src="Docs/Images/ult_heavens.gif" width="270" alt="천뢰일섬"/></td>
<td><img src="Docs/Images/ult_descent.gif" width="270" alt="뇌신강림"/></td>
</tr>
<tr>
<td align="center"><sub><b>1칸 · 뇌운낙뢰진</b> (기본)<br/>칼을 꽂으면 하늘이 어두워지고 낙뢰가 빗발침</sub></td>
<td align="center"><sub><b>2칸 · 천뢰일섬</b> (해금)<br/>멈춘 흑백 세상에서 단 한 번 베고, 납도하는 순간 화면이 갈라짐</sub></td>
<td align="center"><sub><b>3칸 · 뇌신강림</b> (해금)<br/>칼끝 낙뢰 5연타 → 주변 적을 깜빡이며 베고 → 느린 납도 → 일제 낙뢰</sub></td>
</tr>
</table>

- 패링 · 역뢰 · 저스트 회피 · 처형으로 차는 **별도 게이지(3칸)** — 방어를 잘할수록 보상
- `V` 탭 = 1칸, 누르고 있으면 0.45초마다 해금한 단계까지 2 → 3칸 기술로 넘어가고 떼면 발동 (쓴 칸만 소모). HUD 슬롯이 고른 단계 아이콘 · 보석 3개로 표시
- 보스 상대 세기는 천뢰일섬 > 뇌신강림 > 뇌운낙뢰진 (단일 대상 · 다수 대상 역할 분리)
- 연출 동안 무적 · 입력 잠금(`PlayerHealth.ActionLocked`), HUD를 숨기고 연출 UI · 보스 체력만 남김(`MenuOverlay`)
- **화면 베기**: 프레임 끝에서 `ReadPixels`로 현재 화면을 찍어 마스크 두 조각에 입히고, 칼이 칼집에 들어가는 순간(`SheatheProgress`) 선을 따라 어긋나게 함 → 발도 자세 4명 이상 연쇄에도 같은 효과를 작게 재사용
- 소리 완급: 베기 직전 정적을 만든 뒤 베는 순간 칼 소리 + 천둥

<br/>

### 06. 입체 낙뢰 · `ThunderBolt3D`

- 처음엔 라인 기반 번개 에셋을 썼지만 3D 카메라에서 **납작하고 굵게** 보이는 문제
- 중간점 변위로 지그재그 경로를 만들고, 그 경로를 따라 **6각 관(tube) 메시**를 직접 생성 — 흰 HDR 심 + 옅은 빛 껍질 + 곁가지
- 0.26초 동안 3번 모양을 바꿔 깜빡임, 바닥 점광, **카메라 가까이면 껍질을 끄고 흐리게**(화면이 하얗게 덮이는 문제 방지), 오브젝트 풀 재사용
- 배색 3종: 플레이어 푸른빛 · 뇌신참 금빛 · 보스 흑뢰 검붉은빛. 강림 · 일섬 · 처형 · 뇌락 · 궁극기 · 보스 낙뢰를 모두 이 하나로 통일

<br/>

### 07. 적 AI & 보스 흑뢰 · `EnemySwordsman` (partial 14개)

- 한 클래스를 partial 파일로 나눠 종류(`EnemyData`)별 행동을 조합: 검병 · 정예 · 방패병(`.Guard`) · 돌격병(`.Charge`) · 수련 상대(`.Training`) · 보스(`.Boss` · `.BossAI` · `.BossPhase` · `.BossSkills`)
- `.Tokens`: 동시에 공격하는 적 수를 구역별로 제한(2~3명)하고 나머지는 주위를 맴돎
- `.Tactics`: 플레이어 공격을 보고 회피 후 반격 · 다른 적을 칠 때 끼어들기 · 거리가 벌어지면 달려들기
- **패링 예고**: 패링 가능한 연타는 첫 타에만 칼날에 푸른 별빛 + "칭" → 리듬을 읽게 함. 정예 · 보스 · 수련 상대
- 일반 적 머리 위 체력바, 사망 시 맞은 방향으로 밀려남 · 잿빛, 구역 마지막 적은 짧은 슬로
- 보스 **흑뢰**: 붉은 포탈 등장 컷씬 → 1페이즈(연타 · 잡기 · 도약 · 검기 · 위험 공격) → 쓰러졌다가 **다시 일어나는 2페이즈**(뇌광 연참 · 뇌운 낙뢰 · 팔방 땅 검기) → 처치 슬로 · 보상
  - AI: 일섬 간파(즉사 공격을 튕겨냄), 패링 적응(패링이 반복되면 위험 공격), 체간 회복 가속
  - 밸런스: 평소 받는 피해 0.35배 · 체간 붕괴(그로기) 때 1.5배 → "버티다 몰아치기", 체력은 플레이어 공격력^0.8로 레벨 보정
  - 범위 예고는 Shader Graph 육각 무늬 원, 2페이즈는 하늘 · 안개 · 조명이 붉고 어둡게
- 공통 시간 `CombatTime`으로 **적만 느리게/정지** (저스트 회피 · 발도 자세 · 궁극기)

<br/>

### 08. 맵 · 구역 · 던전 · `ZoneArena` / `ZoneGenerator` / `DungeonDirector`

- `ZoneGenerator`(에디터): `ZoneTheme`(ScriptableObject, 83개 값)로 지형 높이 · 굽은 길 · 골짜기 · 벽 · 도리이 문 · 연못 · 지형 풀 · 나무 · 바위 · 소품 · 하늘 · 안개를 생성 → 테마만 바꿔 카툰 맵을 **실사 숲**(NatureManufacture)으로 다시 깔고, 낮 · 노을 · 밤 분위기와 구역 전용 후처리 볼륨을 입힘
- 직접 만든 소품 · 셰이더: 도리이 · 정자 · 민가 · 석등 · 화톳불 · 보스 제단, 거울 반사 물 셰이더(`SEOMROE/Water` + `PlanarWaterReflection`), 포탈 셰이더
- `ZoneArena`: 웨이브 · 결계 · 재도전(보스 구역 빠른 재시작) · 난이도 배율 · 구역 분위기 전환
- **던전 · 뇌운 협곡**: 허브 + 서 · 동 · 북 갈래(북쪽은 한 번에 몰려나옴), 갈래마다 스킬 포인트, 셋 다 깨면 수문장 → 출구. 갈래 사이는 **뇌문**(순간이동), 비 · 천둥 날씨
- 목표 안내: HUD Navigation 나침반 · 화면 밖 화살표 + 빛기둥 + 오른쪽 위 목록. 전투 중인 방에선 다른 목표를 숨김

<br/>

### 09. 성장 · 저장 · `Shrine` / `SkillTree` / `SkillTreeMenu` / `SaveGame`

- 화톳불(`E`)에서 체력 회복 + 스킬트리, 레벨업마다 포인트 1, 던전 갈래 · 보스 첫 토벌 보상 포인트
- 탭 3개 · 노드마다 아이콘
  - **기술**: 연격 Ⅰ~Ⅲ · 표식 확장 · 각성 발도 · 뇌기 집중 · 뇌신 지속 · 뇌신참 · 연쇄 뇌격 · 뇌락 · 회피 발도 → 노드마다 **미리보기 영상**
  - **수련**: 체력 단련 Ⅰ~Ⅲ · 뇌기 확장 Ⅰ~Ⅲ → "현재 → 해금 후" 수치
  - **궁극기**: 뇌운낙뢰진(기본) → 천뢰일섬 → 뇌신강림
- 노드는 선행 조건 그래프(`SkillTreeData`), `SkillId`는 저장 번호를 지키려고 enum 뒤에만 추가, 예전 에셋에 없는 새 노드는 자동 병합. 스킬 초기화 버튼
- `RunState`를 JSON으로 PlayerPrefs에 저장 → 타이틀 **LOAD GAME**으로 마을부터 이어하기

<br/>

### 10. 게임 흐름 UI · 사운드 · `TitleScreen` / `SettingsMenu` / `ResultScreen` / `BgmDirector`

- **타이틀**: 코드로 만든 3D 무대(폭풍 구름 · 비 · 번개 · 검객) + 빗소리 · 화면 번개에 맞춘 천둥, 번개와 함께 로고가 베이듯 드러남
- **비동기 로딩**: 로딩 씬으로 이전 씬을 내리고 `UnloadUnusedAssets` → 다음 씬을 `allowSceneActivation=false`로 받으며 진행도 · 장소 이름 · 팁 표시
- **설정(ESC)**: 화면 · 조작 · 그래픽 · 소리(전체 · 음악 · 효과음) · 발도 흑백 · 개발자(시연용 무적 · 레벨업 · 게이지 채우기), 타이틀과 게임에서 같은 컴포넌트 재사용
- **결과 화면**: 일시정지를 뺀 실제 플레이 시간 · 처치 · 처형 · 패링 · 피격 · 재도전으로 100점 랭크(S/A/B/C), 신기록 표시 → **엔딩 크레딧**(텍스트 파일 한 줄 규칙으로 작성)
- **BGM**: `BgmDirector`가 씬 · 상황별 곡을 크로스페이드(마을 · 수련장 · 산문 · 보스 · 엔딩), 플레이어 사망 · 연출 소리 동안 배경음을 줄임(Duck)
- UI 스타일 통일(Cinzel 머리글 · 붓질 · 금빛 마름모), 칼끝 모양 커서, 모든 메뉴 UI는 실행 중에 코드(`UIKit`)로 생성 → 씬 · 프리팹 연결 없이 동작

<br/>

### 11. 수련장 (튜토리얼) · 연습장 · `TutorialDirector` / `TrainingMode` / `BossDuel`

- 한 구역 안에서 단계마다 필요한 상대(허수아비 · 수련 상대)만 켜고 끄는 **순차 학습** — 기본기 → 방어 → 섬뢰일도 → 강림 → 성장 → 궁극기
- 위치가 아니라 **플레이어 이벤트**(공격 · 회피 · 패링 · 해금 등)로 단계 완료 판정, 단계 완료음 · 어려운 단계는 건너뛰기
- 연습장: 전 기술 해금 · 뇌기 · 궁극기 무한 · 자동 회복, `F5`로 **보스 흑뢰 1:1**, `F6`으로 2페이즈 직전부터

<br/>

## 🏗️ 설계 포인트 : 판정은 맞는 쪽이, 연결은 이벤트로

```mermaid
flowchart LR
    W[WeaponHitbox<br/>칼 궤적 sweep 검사] -->|DamageInfo| D{IDamageable<br/>피격자}
    D -->|Hit| H[HitFeedback<br/>히트스톱 · 흔들림 · 경직]
    D -->|Countered| P[역뢰 · 패링 성공<br/>공격자 경직]
    D -->|Blocked| B[방패 막음]
    D -->|Ignored| X[무시 · 무적]
    H --> E((DamageEvents))
    E --> U[데미지 숫자 · 체력바 · 기록]
```

- 공격자는 `DamageInfo`(struct)만 넘기고, **피격자가 자기 상태로 결과(Hit / Countered / Blocked / Ignored)를 결정** → 콤보 · 스킬 · 허수아비 · 마을 짚 허수아비 · 보스가 서로의 구체 타입을 모름
- "곧 때릴 공격"은 `IAttackThreat`로 → 방어 쪽은 적 · 보스 검기를 같은 방식으로 판정
- 플레이어 기능은 컴포넌트를 쪼개고(`PlayerCombat` · `PlayerSkill` · `PlayerDodge` · `PlayerEnchant` · `PlayerUltimate` …) **이벤트로만 연결** — 사운드(`PlayerSfx`) · 이펙트(`PlayerVfx`) · HUD · 튜토리얼 · 결과 기록이 이벤트를 구독
- 큰 클래스는 기능별 **partial 파일**로 분리(`PlayerSkill.Stance` · `PlayerUltimate.Descent` · `EnemySwordsman.Boss` …), 인스펙터 값과 공개 API는 유지
- 셋업이 필요한 기능은 **`Tools/Setup/…` · `Tools/Map/…` 에디터 메뉴**로 만들어, 메뉴 실행만으로 프리팹 · 애니메이터 · 씬 · 맵 구성을 재현

<br/>

## 🛠️ 트러블슈팅

| 문제 상황 | 원인 | 해결 방법 |
|---|---|---|
| 빠른 콤보에서 칼이 적을 지나가도 피해가 안 들어감 | 프레임마다 칼 위치 한 곳만 검사 → 빠른 휘두르기가 몸을 건너뜀(터널링) | `WeaponHitbox`가 이전 → 이번 프레임 칼 포즈를 0.2m 간격으로 보간해 여러 번 검사 |
| 보스 구역에서 죽으면 부활하지 않음 | 등장 전 숨은 보스를 '타겟 불가 = 쓰러짐'으로 봐서 구역이 즉시 클리어 → 사망 처리가 '전투 중'이 아니라 무시 | '노릴 수 있음(`CanBeTargeted`)'과 '살아 있음(`IsAlive`)'을 분리, 구역 판정은 `IsAlive`만 |
| ESC로 마을에 가면 캐릭터가 안 움직임 | 전환이 시간을 1로 돌린 뒤, 아직 열린 설정 메뉴가 씬이 내려가기 전 몇 프레임 동안 다시 0으로 멈춤 | 전환 중엔 메뉴가 시간을 건드리지 않음 + 새 씬 첫 프레임 뒤 일시정지 · 시간 정지를 한 번 더 해제 |
| 다른 창을 보면 로딩이 100%에서 멈춤 | 창이 포커스를 잃으면 게임 루프가 멈춰 비동기 로드 활성화가 진행 안 됨 | 전환 중에만 `runInBackground`를 켜고 끝나면 원래 값으로 |
| 보스 등장 컷씬이 가끔 빠짐 | 재도전 판정용 '컷씬 본 기록'(정적 집합)이 게임을 끌 때까지 남음 | `sceneLoaded`마다 기록을 비움 → 재도전 생략은 같은 씬 안에서만 |
| 볼륨을 0으로 내려도 배경음이 거의 그대로 | 값은 맞았지만 줄어드는 속도가 목표 볼륨에 비례 → 0에 가까울수록 느려져 약 112초 | 속도 기준을 max(목표, 현재)로, 슬라이더 변경 이벤트를 받으면 즉시 적용 |
| 결과 화면 뒤 마을에서 못 움직임 | 결과 UI가 씬을 넘어 유지되는 기록 오브젝트에 붙어 있어 시간을 계속 0으로 | 씬이 바뀌는 순간 결과 UI 삭제 · 시간 · 일시정지 복구 |
| 낙뢰가 납작하고 카메라 근처에서 화면을 하얗게 덮음 | 라인 기반 번개가 3D 시점에서 두께감이 없음 | 메시 기반 `ThunderBolt3D` 직접 구현 + 근거리 감쇠 |
| 숲 맵 하늘에 하얀 빛 덩어리 | 팩 전용 셰이더 재질을 기본 상자 메시에 써서 NaN 픽셀 → 블룸이 번짐 | 직접 만든 메시엔 팩 질감으로 만든 URP Lit 사본 사용 |
| 구역 이음매 비탈에 틈 | 길 · 골짜기 깎기에 구역마다 다른 노이즈를 써서 경계 높이가 달라짐 | 깎기 후 이음매를 노이즈 없는 같은 규칙으로 마지막에 맞춤 |
| 나침반 · 화살표 거리가 1234m로 고정 | HUD Navigation 글자는 TextMeshPro인데 `TMP_PRESENT` 심볼이 없어 글자 어댑터가 null | 에디터 로드 시 심볼 자동 추가(`ScriptingDefines`) |
| 각성 발도 7번째 표식에서 연쇄가 멈춤 | 연쇄 상한(`maxChain` 6)이 표식 수와 별개로 걸림 | 표식 연쇄는 `max(상한, 표식 수)`로 계산 |
| 궁극기 중에 회피가 나감 | 이동만 잠그고 회피 · 패링 입력은 열려 있었음 | `PlayerHealth.ActionLocked`를 경직 판정에 포함 → 모든 행동 스크립트가 한 번에 막힘 |

<br/>

## 🧭 설계 원칙

| 원칙 | 내용 |
|---|---|
| **데이터 주도** | 콤보 · 스킬 · 적 · 구역 테마 · 스킬트리를 ScriptableObject로 분리해 코드 수정 없이 튜닝 (300여 개 값) |
| **재현 가능한 셋업** | 프리팹 · 애니메이터 · 씬 · 맵은 에디터 메뉴로 생성, 처음 만들 때만 수치를 넣어 이후 튜닝 값 보존 |
| **이벤트 연결** | 전투 로직은 연출 · 사운드 · UI를 모르고, 연출 쪽이 이벤트를 구독 |
| **진행 표시로 분기** | 마을 분위기 · 포탈 목적지 · 안내를 씬 추가 대신 진행 표시(flag) + 경로 목록으로 |
| **도착한 곳에서 다시 맞추기** | 씬 전환 · 정적 기록은 수명을 정하고, 시간 · 일시정지 같은 전역 상태는 도착한 씬에서 다시 확인 |

<br/>

## 📁 폴더 구조

```
Assets/
├── 1.Scene/        Title · Loading · Tutorial · Village · InGame · Dungeon · Training
├── 3.Script/
│   ├── Player/     PlayerCombat · PlayerSkill(partial) · PlayerEnchant · PlayerUltimate(partial) · 방어 · 연출 · 사운드
│   ├── Combat/     AttackData · SkillData · DamageInfo · CombatTime · WeaponHitbox · ThunderBolt3D · SkillTree
│   ├── Enemy/      EnemySwordsman(partial: Boss · BossAI · BossPhase · BossSkills · Tactics · Tokens …) · EnemyData
│   ├── Map/        ZoneArena · ZoneTheme · Shrine · VillagePortal · VillageDawn · PlanarWaterReflection
│   ├── Game/       RunState · SaveGame · RunRecord · SceneTransition · DungeonDirector · TrainingMode · BossDuel
│   ├── UI/         GameHUD · Title · Loading · Settings · SkillTree · Result · EndingCredits · UltimateHud · UIKit
│   ├── Audio/      AudioOptions · BgmDirector
│   ├── Tutorial/   TutorialDirector · TutorialGuide
│   ├── Settings/   GameSettings · GamePause · RecordingMode
│   └── Editor/     Tools/Setup · Tools/Map 메뉴 · ZoneGenerator · 정리 도구
├── 11.Data/        Attack · Enemy · Skill · Zone · Navigation (ScriptableObject)
├── 12.Video/       스킬트리 미리보기 영상
├── Resources/      BGM · 효과음 · 아이콘 · 이펙트 재질 · 크레딧
└── ThirdParty/     외부 에셋 (private 서브모듈, 레포 미포함)
```

<br/>

## 📦 사용 에셋

- [DOTween](http://dotween.demigiant.com/) (Demigiant) — UI 및 연출 트윈
- Sword Animations Pack (Studio9CG) — 플레이어 · 적 애니메이션
- Samurai Character (MoonCat) — 플레이어 · 적 모델
- Forest Environment - Dynamic Nature (NatureManufacture) — 지형 · 나무 · 바위 · 소품
- Procedural Lightning (Digital Ruby) — 잔 번개 연출
- Master Stylized Projectile — 타격 · 검기 이펙트
- HUD Navigation System (Sickscore Games) — 나침반 · 화면 밖 목표 표시
- 글꼴: Pretendard · Cinzel · Song Myung (OFL)
- 사운드 · 음악: Pixabay (freesound_gamestudio · dragon-studio · cyberwave-orchestra · creatorshome · kanematsutei · dany_photo · freesound_community / 음악 uvell · kaazoom · vadim_makes_sound · luminewave)

유료 에셋은 라이선스상 재배포할 수 없어 레포에 포함하지 않습니다 (private 서브모듈 `Assets/ThirdParty`).

<br/>

---

<div align="center">

본 프로젝트는 학습 및 포트폴리오 목적의 비상업적 개인 프로젝트입니다.

**김종찬** · [GitHub](https://github.com/Chan1605)

</div>
