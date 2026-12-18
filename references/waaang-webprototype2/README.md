# waaang-webprototype2 테트리스 참고 코드

요청한 브랜치를 읽고 블록 구간을 별도로 발췌했다. **현재 게임에는 연결하거나 교체하지 않았다.**

- 원본: https://github.com/26IgemoimJAM/endless/tree/waaang-webprototype2
- 확인한 커밋: `6bd18c78f931e7df44f9750fc4b1c9d9a3276d8e`
- 발췌: [tetris-extracted.js](tetris-extracted.js)
- 원본 전체: [original/game.js](original/game.js), [실행 HTML](original/index.html), 원본 README와 GSAP 배포본을 함께 보관했다.

## 이 브랜치의 블록 규칙

일반적인 자유 배치 테트리스와 달리, **고정된 9개 조각을 타이밍에 맞춰 떨어뜨리는 미니게임**이다. 4열 × 10행 보드 위에서 블록이 자동으로 좌우 이동한다. 목표 점선 근처에 오면 블록이 목표 위치에 붙고, 그때 클릭하거나 Space/Enter를 누르면 배치된다. 잘못된 타이밍에 떨어뜨리면 게임 오버가 된다.

9개를 쌓으면 `finish()`가 다음 미니게임으로 연결한다. 2단계 블록 구간 자체에는 제한 시간이 없으며, 반복 라운드에서는 전체 템포에 따라 블록 이동과 낙하 연출이 빨라진다. 원본은 검정 배경, 밝은 초록 블록, 민트색 목표 점선, 낙하 잔상과 파편 효과를 사용한다.

## 발췌 범위와 공통 의존성

`tetris-extracted.js`의 각 본문은 원문 그대로이며, 블록 데이터(`pieces`), 그리기(`tile`, `board`), 낙하와 성공·실패 판정(`drop`), 이동·정렬 갱신(`update`)을 담는다. `update`에는 다른 스테이지와 공유하는 음악·제한 시간 처리도 원문 그대로 포함되어 있다.

발췌본은 **단독 실행 파일이 아니다**. 원본 `game.js`의 다음 코드가 필요하다.

- 공통 Canvas, 좌표 변환, 색상과 도형 함수: `c`, `unit`, `scale`, `green`, `mint`, `clamp`, `rect`.
- 공통 상태: `mode`, `stage`, `placed`, `block`, `fall`, `aligned`, `phase`, `fx`, `time`, `elapsed`, `limit`, `rate`.
- 진입·전환: `begin(2)`, `state`, `finish`, `nextStage`, `diveInto`, `fail`.
- 효과와 애니메이션: `gsap`, `note`, `burst`, `music`.
- 원본 입력 이벤트의 `mode === 'drop'` 분기에서 `drop()` 호출. 원본 `draw()`의 `stage === 2` 분기에서 `board()` 호출.
- 배경 로딩바의 회전·확대는 공통 `track()`과 `diveInto()`에서 처리한다.

원본을 따로 실행하려면 `original/index.html`을 연다. 원본의 순서는 밧줄 당기기 → 블록 쌓기 → 전구 퍼즐이며, 현재 수정 중인 게임과는 독립적이다.

## 확인

원본 4개 파일은 해당 커밋과 바이트 단위로 일치한다. 발췌한 3개 코드 구간은 원문과 동일하며 JavaScript 구문 검사를 통과했다. 가져오기 전후 기존 편집용·upstream 게임 파일의 SHA-256이 동일한 것을 확인했다. 원본 게임의 실제 플레이 검증이나 현재 게임으로의 적용은 수행하지 않았다.
