# AGENTS.md

## 개발 하네스

- 이 저장소는 noru-skills 개발 하네스를 따른다. 작업은 `dev-flow` 스킬로 시작한다(대상 판별 → 규모 → 단계). 설정 `.github/noru-harness.json`.
- 명세(`docs/spec/GH-N-*.md`)와 ADR(`docs/decisions/`)은 `spec-adr` 스킬의 템플릿과 상태 규칙을 따른다.
- 명세·ADR·설계 문서·이슈·PR 본문은 `doc-writing` 스킬(noru-skills)의 문서 작성 규칙과 자기완결 점검 목록을 따른다.

## 결정론 규칙

- 엔진 코드는 시계(`DateTime.Now`, `Stopwatch`, `Environment.TickCount` 등), `System.Random`, `Guid.NewGuid`, 스레드 풀, 해시 기반 컬렉션의 열거 순서에 기대지 않는다. 시간과 난수는 주입받는다.
- 재생 토큰과 저장 형식의 바이트를 바꾸는 변경은 ADR을 거친다.
- 모든 검사는 심은 버그로 실패하는 것을 시험으로 보인다.
- 외부 프로젝트(anomalyco/tear 등)의 코드는 옮기지 않는다. 아이디어를 참고하면 문서에 출처를 적는다.

## 공개 문체

- 공개 산출물(커밋, 이슈·PR, 문서, 주석)은 평서체(~한다)로 쓴다. 봇의 호칭이나 말투(하오체)를 쓰지 않고, 사람은 '운영자'처럼 중립어로 가리킨다.
- 공개 문서에 로컬 절대 경로와 개인 사용자명을 쓰지 않는다. 저장소 상대 경로나 공개 URL을 쓴다.
- 공개 문서에 비공개 저장소의 이름·경로·내부 사정을 쓰지 않는다.
- 확인하지 못한 사실은 **확실하지 않음**으로 표시한다. 성능 서술은 측정 기록이 없으면 가설로 적는다.

## 이슈 워크플로

- 일감은 GitHub 이슈 워크플로를 따른다: `gh-issue-flow` 스킬(noru-skills), 설정 `.github/noru-harness.json`.
