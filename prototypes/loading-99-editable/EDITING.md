# 로컬 코드 수정 안내

`99_singularity_loading (3).html`을 편집기로 열어 수정하세요. HTML, CSS, 주요 JavaScript가 이 파일에 들어 있습니다. 터널은 `tunnel-config.js`, 테트리스는 `tetris-config.js`, 러너는 `runner-config.js`, 배관은 `plumbing-config.js`에서 조절합니다. 설정 파일과 `plumbing.js`는 HTML과 같은 폴더에 두세요.

## 실행

`99_singularity_loading (3).html`을 더블클릭하거나, 저장소 루트의 `play-editable.cmd`를 더블클릭하세요. 별도 설치나 빌드 없이 브라우저에서 실행됩니다. 웹 폰트는 인터넷 연결을 사용합니다.

수정한 내용을 저장한 뒤 브라우저를 새로고침하면 변경사항을 확인할 수 있습니다. `(1).html`, `(2).html`도 함께 가져왔으므로 이전 버전을 열거나 편집할 수 있습니다.

## 가져온 원본

- 저장소: https://github.com/26IgemoimJAM/endless
- 브랜치: `ㅇㅅㅇ`
- 커밋: `5549d9afd9babbfabe682af466fab69084bf55be` (`프로토타입3`)
- 브랜치의 HTML 3개와 README.md를 원본 그대로 가져온 뒤, `(3).html`의 테트리스 구간을 아래와 같이 수정했습니다. `(1).html`, `(2).html`은 가져온 내용 그대로입니다.

## 3단계 자동 전진 에러 터널

- 전진 키 없이 기본 속도 640으로 자동 진행합니다. 기본 코스는 약 15초이며, 에너지 구슬을 얻었을 때만 잠깐 685까지 올라갑니다. 충돌해도 잠시 감속한 뒤 자동으로 속도를 회복합니다.
- ←/→ 또는 A/D를 누르면 원형 터널을 계속 회전합니다. 기존 약 ±90도 제한과 각도 되돌림을 제거했습니다.
- 화면을 좌우로 드래그한 상태로 누르고 있으면 그 방향으로 계속 회전합니다. 손을 떼면 부드럽게 회전이 멈추며, 이미 돈 각도는 유지됩니다. Space 점프도 사용할 수 있습니다.
- 장애물은 노랑 경고줄 장벽 대신 어두운 데이터 패널, 붉은 글리치 테두리, 깨진 픽셀과 `ERR_404`/`CRC_FAIL` 등의 오류 코드로 표현합니다. 기존 녹색 터널·출구·1인칭 손은 유지합니다.
- 코스에 오류 장애물 10개를 고정 배치합니다. 다른 레벨의 장애물 상태를 건드리던 터널 내 참조를 제거했습니다.
- `tunnel-config.js`의 `cruiseSpeed`, `turnSpeed`, `dragDistance`, `errors`로 속도·회전·장애물을 조절합니다. DEV → 3번 또는 `#tunnel` 주소로 바로 진입합니다.

검증 화면: `production/qa/evidence/tunnel-auto-errors/`. 기획: `design/gdd/stage-03-error-tunnel.md`.

## 블록 투척 게이지

- 5단계는 `waaang-webprototype2` 브랜치의 블록 구간을 사용합니다. 원본 커밋은 `6bd18c78f931e7df44f9750fc4b1c9d9a3276d8e`이며, 읽어 온 코드는 `references/waaang-webprototype2/`에 보존했습니다.
- 고정된 9개 조각, 자동 좌우 이동 공식, 점선에 붙는 정렬 판정은 원본을 유지합니다. 클릭·Space·Enter로 던집니다. 화살표로 블록을 이동하거나 회전하는 방식은 사용하지 않습니다.
- 위에서 떨어지던 블록을 원본 흰 실루엣·초록 바이저·스카프를 가진 졸라맨이 머리 위에 들었다가 던지는 연출로 변경했습니다. 손에서 출발해 포물선과 잔상을 그리며 점선 위치에 착지합니다.
- 초록 블록 자체가 세로 게이지입니다. 원본의 입구 여백 한 줄을 화면에서 제외한 4열 × 9행을 9개 블록으로 완전히 채웁니다. 오른쪽 물 통과 물 유입 조건은 제거했습니다.
- 마지막 블록이 착지하면 완성된 게이지를 잠깐 보여주고, 블록 틈이 합쳐지면서 같은 바가 세로에서 가로로 회전해 길게 이어집니다. 이후 기존 6단계로 진입합니다. 기존 시소 등 다른 단계는 유지합니다.
- 빗나가면 빨간 블록으로 표시됩니다. 클릭·Space·Enter로 이 단계부터 다시 시도합니다. 게임 전체의 다른 구간을 다시 플레이할 필요는 없습니다.
- `tetris-config.js`의 `aimTolerance`는 판정 폭, `aimRate`/`aimBaseSpeed`/`aimStepSpeed`는 자동 이동 속도, `throwSeconds`/`throwArcHeight`는 투척 연출, `transitionSeconds`는 가로 회전 전환 시간입니다. `clearSeconds`는 마지막 착지를 보여주는 짧은 시간입니다.
- `tetris-config.js`를 HTML과 같은 폴더에 두세요. 게임 화면의 DEV → 5번으로 바로 확인할 수 있습니다.

검증: `node --test prototypes/loading-99-editable/tests/tetris.test.cjs`. 최신 실제 브라우저 검증과 화면은 `production/qa/evidence/tetris-block-gauge/`에 있습니다. 이전 도르래·물 통 화면은 각각 당시 evidence 폴더에 보존되어 있습니다.

## 6단계 러너 수정

- **↓ 또는 S를 누르는 동안 계속 숙이고**, 놓으면 일어납니다. 기존 0.5초 자동 종료를 제거했습니다. 점프 중에는 착지한 뒤 숙이고, 창 포커스를 잃으면 누름 상태를 해제합니다.
- 전진 키 없이 **자동으로 달립니다**. 기본 속도 760에서 코스 후반 830까지 완만하게 올라가며, 조작은 차선 변경·점프·숙이기에 집중합니다.
- 장애물은 기존 12개에서 늘린 **12개 구간, 총 18개**입니다. 처음 시작할 때 한 번 배치하며, 충돌해도 추가 생성하지 않습니다. 구간 간격은 760이고 매 구간에 적어도 한 차선은 비워 둡니다.
- 장애물 위치는 코스상의 고정 거리와 플레이어 이동 거리로 계산합니다. 충돌로 뒤로 밀려도 모든 장애물의 상대 간격이 유지됩니다. 충돌하거나 지나간 장애물은 다시 등장하지 않습니다.
- 전진 키를 놓아도 자동 주행을 계속합니다. 숙이기 유지, 점프·차선 이동·충돌 반동과 기존 그래픽은 유지합니다.
- 장애물을 바꾸려면 `waves`의 `lane`(-1/0/1)과 `kind`(`low`: 점프, `high`: 숙이기, `pillar`: 차선 변경)를 수정하세요. 구간 간격은 `waveSpacing`, 코스 길이는 `courseLength`입니다.

검증: `node --test prototypes/loading-99-editable/tests/runner.test.cjs prototypes/loading-99-editable/tests/tetris.test.cjs`. 최신 러너 검증과 화면은 `production/qa/evidence/runner-auto-18/`에 있으며, 이전 수동 주행 수정 기록은 `runner-hold-finite/`에 보존되어 있습니다. DEV → 6번 또는 주소의 `#runner`로 바로 확인할 수 있습니다.

## 7단계 배관 작업장

- 검정·초록 팔레트와 기존 졸라맨을 유지하고, 회로 퍼즐을 속이 빈 배관·연결부·밸브 손잡이로 바꿨습니다. 초록색 로딩 바가 물처럼 배관 안을 따라 흐릅니다.
- WASD/방향키로 캐릭터를 이동합니다. 가까운 밸브에서 E·Space·Enter로 돌립니다. 배관을 클릭하면 캐릭터가 그 밸브까지 실제로 걸어가서 손잡이를 돌립니다. 멀리서 바로 회전하지 않습니다.
- 물은 입구부터 양쪽 포트가 맞물린 관을 하나씩 채웁니다. 연결이 끊기면 하류의 물이 빠지고, 관이 연결되기만 한 상태에서는 완료되지 않습니다.
- 고정된 5×3 배치에서 잘못된 밸브 4개를 한 번씩 돌리면 목적지까지 연결됩니다. 목적지에 물이 실제로 도달하고 출구 게이지가 100%가 되면 8단계로 자동 연결합니다. 추가 견인 조작은 없습니다.
- `plumbing-config.js`에서 배치·수리 위치·보행 속도·물 유입 속도를 조절합니다. `plumbing.js`는 이동·연결·물 흐름을 계산하며 HTML은 화면과 입력을 담당합니다. 두 파일을 HTML과 같은 폴더에 두세요.
- DEV → 7번 또는 HTML 주소 뒤에 `#pipes`를 붙이면 바로 진입할 수 있습니다. 기획은 `design/gdd/stage-07-plumbing-workshop.md`, 실행 화면은 `production/qa/evidence/plumbing-workshop/`에 있습니다.

전체 로직 확인: `node --test prototypes/loading-99-editable/tests/plumbing.test.cjs prototypes/loading-99-editable/tests/runner.test.cjs prototypes/loading-99-editable/tests/tetris.test.cjs`.

이 폴더는 현재 작업 공간 안의 편집 가능한 복사본입니다. 원격 브랜치를 직접 체크아웃한 폴더는 아니며, 변경사항은 현재 작업 공간에서 관리합니다. 기존 `prototypes/loading-99-upstream`은 별도 작업본입니다.
