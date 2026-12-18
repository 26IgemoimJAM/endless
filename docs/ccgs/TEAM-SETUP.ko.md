# Endless 팀 시작 안내

## 사용자님: GPT / Codex

현재처럼 Codex에서 Endless 폴더를 열고 다음과 같이 요청하면 됩니다.

```text
ccgs-start로 프로젝트 시작을 도와줘
ccgs-brainstorm으로 게임 아이디어를 정리해줘
ccgs-prototype으로 [게임 설명]을 만들어줘
ccgs-code-review로 현재 변경사항을 리뷰해줘
```

Codex 스킬 선택창에서는 `ccgs-start`를 선택하거나 `$ccgs-start`로 지정할 수 있습니다.
새 스킬은 다음 턴에서 확인하세요. 목록이 갱신되지 않으면 프로젝트를 다시 여세요.
이 대화에서도 이름을 말하면 저장소의 원본 스킬을 읽고 진행할 수 있습니다.

## 팀원: Gemini CLI

1. 공유된 변경사항을 받은 Endless 루트 폴더에서 Gemini CLI를 실행합니다.
2. `GEMINI.md`가 팀 지침을 불러오고 `.agents/skills/`가 공용 스킬 진입점을 제공합니다.
3. `/skills list`에서 `ccgs-start`를 확인합니다. 이미 실행 중이었다면 `/skills reload`로 갱신합니다.
4. `ccgs-start 스킬로 시작해줘`라고 요청합니다. 스킬 활성화 확인이 표시되면 내용을 확인하고 진행합니다.

스킬이 보이지 않으면 최신 CLI에서 확인하고, `GEMINI.md와 docs/ccgs/runtime.md를 읽고 .claude/skills/start/SKILL.md에 따라 진행해줘`라고 요청할 수 있습니다.

## 팀원: Claude Code

1. Endless **루트**에서 Claude Code를 엽니다. `src/` 같은 하위 폴더에서 시작하지 않습니다.
2. `/start` 또는 `/prototype [게임 설명]`을 사용합니다.
3. 원본 `.claude/settings.json`, 스킬, 역할 정의를 사용합니다. 프로젝트 신뢰 및 권한 확인은 각자 도구의 화면에서 처리합니다.

각자의 AI 도구 설치와 계정 로그인이 필요합니다. 다른 팀원의 로그인이나 구독은 이 저장소를 통해 공유되지 않습니다. 사용자님 PC에는 Claude Code나 Gemini CLI를 추가 설치하지 않았습니다.

## 일반 웹 채팅을 쓰는 경우

일반 ChatGPT/Gemini/Claude 웹 채팅은 이 폴더의 CLI 설정을 자동으로 읽거나 스크립트를 실행하지 않습니다. 파일 접근과 실행이 필요한 개발 작업에는 Codex·Gemini CLI·Claude Code를 사용하세요. 웹 채팅으로 기획만 논의할 때는 관련 기획 문서와 필요한 스킬 파일을 제공하고, 결과를 팀 저장소에 반영해야 합니다.

## 함께 작업하는 기준

- 공통 설정은 `project.yaml`, 기획은 `design/`, 기술 문서는 `docs/`, 일정은 `production/`에 둡니다.
- 게임 엔진과 게임 내용은 아직 정하지 않았습니다. 팀에서 정한 뒤 `ccgs-setup-engine` / `/setup-engine`으로 설정합니다.
- 개인 취향은 Git에서 제외된 `project.local.yaml`에 둡니다. API 키와 토큰을 공유 설정에 넣지 않습니다.
- 각자 브랜치에서 작업하고 같은 파일의 동시 수정을 피합니다. AI끼리 대화가 자동 동기화되는 구조가 아니므로 팀이 알아야 할 결론은 추적되는 문서에 적습니다.
- 설치 변경사항은 현재 로컬 작업 폴더에 있습니다. 커밋·푸시 후 팀원들이 해당 브랜치의 변경사항을 받아야 공유됩니다.

## 지원 범위와 확인 상태

| 항목 | 상태 |
| --- | --- |
| 원본 스킬 | 75개 + 이전 이름 호환용 3개, 합계 78개 |
| 역할 정의 | 원본 49개 보관 |
| Codex·Gemini 공용 스킬 | `ccgs-` 접두사 진입점 78개 |
| Claude Code 자동 훅 | 원본 설정 보관, Claude Code에서만 적용 |
| Codex·Gemini 검증 | 필요한 원본 검사 스크립트를 명시적으로 실행 |
| 모델 선택·서브에이전트 | 클라이언트 기능과 현재 권한에 따름; Claude 모델명이 타사 모델로 자동 변환되지 않음 |
| 실제 게임 빌드 | 아직 없음; 엔진·게임 기획 미설정 |

이 설치는 세 회사의 AI를 서로 연결하거나 동시에 호출하는 서버가 아닙니다. 동일한 파일과 워크플로를 각 개발 도구에서 사용하는 구성입니다. 49개 역할 파일을 보관했다는 것이 49개 에이전트를 실행했다는 뜻은 아닙니다. Claude Code·Gemini CLI의 로그인 후 실행은 이 PC에서 확인하지 않았습니다.

설치 시 공용 진입점 78개의 스킬 형식과 원본 참조 경로, 생성 결과 일치 검사를 통과했습니다. Git Bash에서 설정 해석과 프로젝트 상태 조회를 실행했고, `start`·`prototype` 원본 스킬의 구조 조회도 확인했습니다. 실제 게임 실행 검증은 게임을 만든 뒤 진행합니다.

## 유지보수

원본은 `.claude/`에 한 벌만 보관합니다. 원본 스킬 변경 후 공용 진입점을 갱신합니다.

```powershell
python tools/ccgs/sync_skills.py
python tools/ccgs/sync_skills.py --check
```

`--check`는 누락·변경·오래된 진입점을 검사하며 파일을 수정하지 않습니다. 오래된 진입점은 자동 삭제하지 않고 보고합니다. 원본 버전 정보는 `upstream.json`, 라이선스는 `LICENSE`, 원본 안내는 `README.upstream.md`, 업그레이드 참고는 `UPGRADING.upstream.md`에 있습니다. 원본 업그레이드 시 프로젝트 문서와 설정을 통째로 덮어쓰지 마세요.

공식 문서: [Codex 스킬](https://learn.chatgpt.com/docs/build-skills), [Gemini CLI 스킬](https://geminicli.com/docs/cli/skills/), [Gemini CLI 설치](https://geminicli.com/docs/get-started/installation/), [Claude Code 설치](https://code.claude.com/docs/en/setup).
