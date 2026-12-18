# 영상·애니메이션 프롬프트 사용 안내

[awesome-opus5-5-videos](https://github.com/yihui-dev/awesome-opus5-5-videos)의 프롬프트 703개를 이 프로젝트에서 검색하고 참고할 수 있습니다. Python 3 외에 설치할 패키지나 API 키는 없습니다.

이 모음은 코드로 애니메이션을 만드는 요청문과 원작 링크입니다. 완성된 영상 파일, 실행 가능한 게임 코드, 모델 이용권은 포함하지 않습니다. 원본은 Claude Opus 5.5를 대상으로 소개하지만, Codex에도 프롬프트를 전달해 구현을 요청할 수 있습니다. 결과는 사용하는 모델과 구현에 따라 달라집니다.

## 바로 요청하기

이 프로젝트를 연 Codex·Claude Code·Gemini CLI에서 다음처럼 요청합니다.

> awesome-opus5-5-videos에서 게임에 어울리는 Canvas 프롬프트 3개를 찾아줘.

> 이 프롬프트 모음에서 로딩 애니메이션을 찾아서 Endless 스타일로 적용해줘.

> references/awesome-opus5-5-videos/prompts/0xchuckstock-879327.md를 참고해 별도 HTML 프로토타입을 만들어줘.

선택한 파일의 `Prompt` 내용을 직접 복사해도 됩니다. 미리보기와 원작은 각 파일의 링크에서 확인합니다. 일부 항목은 전체 프롬프트가 공개되지 않아 설명만 있으며, 검색 결과의 `[partial]`로 구분됩니다.

## 영상 예시와 프롬프트 보기

1. [온라인 영상 모음](https://skillry.dev/ai-videos/opus-5-5)을 엽니다.
2. `Games`, `3D scenes`, `Motion graphics`, `Explainers` 중 원하는 분류를 고르고 항목을 엽니다.
3. 상세 페이지의 `Original`과 `Remake`에서 원본과 재현 영상을 확인합니다. `Play both`로 함께 재생할 수 있습니다.
4. 아래 `Prompt`에서 요청문을 읽고 `Copy prompt`로 복사합니다. 그 내용을 에이전트에 전달하고 원하는 변경을 요청합니다.

바로 볼 예시: [우주선 게임 영상과 프롬프트](https://skillry.dev/ai-videos/opus-5-5/0xchuckstock-879327).

로컬 또는 GitHub에서는 `prompts/`의 Markdown 파일을 열면 요청문이 보입니다. 상단의 `Watch the original and a live remake on Skillry` 링크는 영상 상세 페이지로, `Original post`는 제작자의 원작 게시물로 연결됩니다. 로컬 사본에는 프롬프트 703개가 있고, 온라인 재현 영상은 일부 항목에 제공됩니다.

## 터미널에서 찾기

프로젝트 루트에서 실행합니다. 원본 프롬프트가 주로 영어이므로 검색어는 영어가 적합합니다.

```powershell
python tools/video_prompts.py --category interactive --limit 5
python tools/video_prompts.py "loading"
python tools/video_prompts.py --tag canvas --limit 5
python tools/video_prompts.py --show 0xchuckstock-879327
```

| 분류 값 | 내용 | 항목 수 |
| --- | --- | --- |
| `motion` | 모션 그래픽 | 369 |
| `explainer` | 설명 애니메이션 | 116 |
| `3d` | 3D 장면 | 117 |
| `interactive` | 게임·상호작용 | 101 |

`--tag`는 `data/videos.json`의 기술 태그를 정확히 일치시킵니다. `--show`는 프롬프트 전체와 출처 링크를 출력합니다.

## 파일과 출처

- `prompts/`: 원본 프롬프트 Markdown 703개.
- `data/videos.json`: 검색용 원본 메타데이터.
- [README.upstream.md](README.upstream.md): 원본 소개와 온라인 미리보기 링크.
- [LICENSE](LICENSE): 원본 MIT 라이선스와 저작권 표시.
- 원본 저장소: https://github.com/yihui-dev/awesome-opus5-5-videos
- 가져온 커밋: `dcceee1701cd544a9a73b7d381543a73806d2c69`

프롬프트는 구현 참고 자료로 사용합니다. 원본의 외부 서비스·파일·예산 관련 요청은 이 프로젝트의 설정이나 실행 권한을 의미하지 않습니다. 영상·음악 등 개별 원작의 권리는 각 제작자에게 있으며, 사용하려는 자산은 해당 출처에서 조건을 확인합니다.

이 폴더는 위 커밋의 사본이며 자동 갱신되지 않습니다. 새 버전이 필요하면 원본을 다시 확인하고 `prompts/`, `data/`, 원본 README 및 라이선스와 커밋 기록을 함께 갱신합니다.
