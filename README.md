# Crazy-Cooperative-Game
4~6인 멀티게임 (도둑단 협동게임) — 게임 초안

## 실행
Unity 6000.3.2f1로 프로젝트를 열고 `Assets/Scenes/SampleScene`에서 Play.
은행 맵은 `SampleScene`에 놓여 있습니다. 추격전 도시와 화면은 실행할 때 코드가 만듭니다.

## 은행 맵 고치기
`Assets/Resources/BankMap.prefab`을 더블클릭하거나 씬의 `BankMap`을 펼쳐 벽·가구를 옮깁니다.
돈·금괴·손님·플레이어 위치는 `...Spawns` 아래의 빈 오브젝트를 옮기거나 복제·삭제합니다. (색 동그라미로 표시)
씬에 `BankMap`이 있으면 게임은 씬의 것을 쓰므로, 씬에서 고친 내용은 `Overrides > Apply All`로 프리팹에도 반영해 두세요.

## UI 꾸미기
UI는 `SampleScene`의 `HeistUI`(프리팹: `Assets/Resources/UI/HeistUI.prefab`) Canvas입니다.
화면별 패널(`Menu_Lobby`, `Menu_Morning`, ..., `BankHUD`, `ChaseHUD`)을 켜서 편집합니다. 실행하면 코드가 알맞은 패널만 켭니다.

- 이미지·위치·크기·글꼴은 자유롭게 바꿔도 됩니다.
- 새로 만든 오브젝트를 쓰려면 패널의 Inspector 칸에 끌어다 놓습니다. 글자 칸은 `Text`, TextMeshPro 둘 다 됩니다.
- 빈 칸은 그 항목만 표시하지 않습니다.
- 메뉴 버튼은 3칸이고 글자는 코드가 넣습니다. `selectedMarks`는 패드로 고른 버튼에 켜지는 표시입니다.
- `...Template` 오브젝트(이름표, 조준점, 지도 점)는 실행 중 복제되는 원본입니다.
- 씬에서 고친 내용은 `HeistUI`의 `Overrides > Apply All`로 프리팹에도 반영해 두세요.
- TextMeshPro에서 한글을 쓰려면 한글 글꼴로 Font Asset을 따로 만들어야 합니다.

## 흐름
로비(4~6명) → 아침 선택 → 은행(2분, 탑뷰) → 역할 배정 → 추격전(4분할) → 결과
쉬는 날에는 무기 수리 / 자동차 수리 / 정보 수집 중 하나를 고릅니다. 7일 뒤 목표 금액을 확인합니다.

## 조작 (한 PC 로컬 협동)

| | 이동 | A | B | C |
| --- | --- | --- | --- | --- |
| 게임패드 n번 = Pn | 왼스틱 / 십자 | A | X | Y |
| P1 키보드 | WASD | E | Q | R |
| P2 키보드 | 방향키 | Enter | 오른 Shift | / |
| P3 키보드 | IJKL | O | U | P |
| P4 키보드 | 숫자패드 8456 | 7 | 9 | 0 |

`Tab`: WASD 세트가 조종하는 캐릭터 전환 (혼자 테스트용)

| 상황 | A | B | C |
| --- | --- | --- | --- |
| 은행 | 줍기 / 협박(길게) / 금고 열기(길게) | 기절시키기 | - |
| 운전 | - | - | - |
| 지도 | 위치 표시 | 확대 | 형광펜(안전한 길) |
| 공격 | 발사 | 방어 | 연막탄 / 탄약 상자 |
| 수리 | 초록 구간에서 누르기 | - | 수리 키트 |

## 코드 (`Assets/Scripts/Heist`)
- `Config.cs` 밸런스 수치, 아이템·손님 표
- `Game.cs` 일주일 흐름, 메뉴
- `BankStage.cs` 은행 스테이지
- `BankMap.cs` 은행 맵 프리팹이 들고 있는 위치 정보
- `ChaseStage.cs`, `ChaseRoles.cs` 추격전과 역할별 조작
- `HeistUI.cs`, `MenuScreen.cs`, `BankHud.cs`, `ChaseHud.cs` Canvas 연결
- `PlayerInputs.cs` 입력 (온라인 멀티를 붙일 때 바꿀 곳)

## 기획서에 없어 임시로 정한 것
- 주간 목표 150,000원, 1인당 보석금 10,000원
- 은행에서 "경찰에게 걸림" = 2분이 끝날 때 차 구역 밖에 있음
- 아이템 4종(수리 키트, 탄약 상자, 연막탄, 형광펜)과 손님 4종
- 의뢰 시스템은 "작성 예정"이라 구현하지 않음
