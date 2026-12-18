# endless

팀 공용 게임 개발 저장소입니다. [Claude Code Game Studios](https://github.com/Donchitos/Claude-Code-Game-Studios)를 포함하며, Codex·Gemini CLI·Claude Code에서 같은 기획과 코드를 사용합니다.

최신 게임은 [로딩 99% 편집용 프로토타입](prototypes/loading-99-editable/EDITING.md)입니다. 저장소 루트의 `play-editable.cmd`를 더블클릭하거나 `prototypes/loading-99-editable/99_singularity_loading (3).html`을 브라우저로 여세요. 별도 설치나 빌드 없이 실행되며, 오른쪽 위 **DEV**에서 각 단계를 바로 확인할 수 있습니다.

3단계 자동 전진 에러 터널, 5단계 졸라맨 블록 투척 게이지, 6단계 자동 러너, 7단계 배관 작업장을 포함합니다. 조작과 수정·검증 방법은 위 안내에 있습니다. 이전 [로딩 99% 프로토타입](prototypes/loading-99/README.md)도 보존되어 있습니다.

| 사용하는 도구 | 시작 방법 |
| --- | --- |
| GPT / Codex | 이 폴더를 열고 `ccgs-start로 시작해줘` 또는 `$ccgs-start` |
| Gemini CLI | 루트에서 `gemini` 실행 후 `ccgs-start 스킬로 시작해줘` |
| Claude Code | 루트에서 `claude` 실행 후 `/start` |

게임을 바로 만들려면 `ccgs-prototype으로 [게임 아이디어] 만들어줘`라고 요청합니다. Claude Code에서는 `/prototype [게임 아이디어]`를 사용합니다.

설치, 팀 공유, 도구별 차이: [팀 시작 안내](docs/ccgs/TEAM-SETUP.ko.md).

영상·게임 연출을 위한 프롬프트 모음도 사용할 수 있습니다. [Awesome Opus 5.5 Videos 한국어 사용 안내](references/awesome-opus5-5-videos/README.ko.md)를 참고하거나, `이 프롬프트 모음에서 로딩 애니메이션을 찾아줘`라고 요청하세요.

일반 ChatGPT/Gemini 웹 채팅에 저장소 링크만 붙이면 로컬 파일 수정이나 자동 실행까지 연결되지는 않습니다. 위 안내는 프로젝트 파일에 접근할 수 있는 개발 도구 기준입니다.
