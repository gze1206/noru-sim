# noru-sim

noru-sim은 noru 생태계의 C# 라이브러리가 함께 쓰는 결정론 시뮬레이션·모델 기반 시험 도구다. 시드로 입력이나 행동 열을 만들고, 실패를 최소 사례로 줄이고(shrinking), 같은 실패를 재생 토큰으로 다시 낸다. 시험 대상은 실제 코드다. 시험 도구는 시계·난수·망을 주입받는 코드만 다루고, 운영체제 아래에서 호출을 가로채지 않는다.

## 상태

noru-sim은 착수 단계다. 코드와 패키지는 아직 없다. 설계 초안은 [docs/design/deterministic-simulation.md](docs/design/deterministic-simulation.md)에 있다. 운영자가 2026-12-15에 1단계 명세 [GH-2](docs/spec/GH-2-pbt-core.md)를 승인하고 ADR [0001](docs/decisions/0001-repository-and-architecture.md)~[0003](docs/decisions/0003-target-frameworks.md)을 채택했다. 구현은 별도 이슈로 시작한다.

## 범위

| 다루는 것 | 다루지 않는 것 |
| --- | --- |
| 속성 기반 시험: 생성기, 규칙 검사, 축소, 재생 토큰 | 시험 대상 라이브러리의 도메인 규칙(각 소비 저장소가 정한다) |
| 모델 기반 시험: 행동 선택, 단계별 불변식 검사, 단계 단위 축소 | 운영체제 수준의 시계·난수·네트워크 가로채기 |
| 가상 시계, 가상 데이터그램 망(손실, 중복, 지연, 순서 뒤바뀜) | 실제 소켓, 실제 시계, 스레드 풀 |
| 같은 시드를 두 번 실행해 첫 차이를 찾는 대조 | 다른 언어 런타임 |

## 계획한 구성

| 구성 요소 | 책임 | 의존 |
| --- | --- | --- |
| `Noru.Sim` | 난수, 선택 테이프, 생성기, 축소, 재생 토큰, 모델 시험 엔진, 가상 시계·가상 망 | BCL만 |
| `Noru.Sim.Xunit`(가칭) | 시험 러너 연결, 실패 저장, 토큰 재생 진입점 | `Noru.Sim`, xUnit |

의존은 소비 저장소 → noru-sim 방향만 둔다. noru-sim은 어떤 소비 저장소도 참조하지 않는다. 대상별 어댑터(예: ECS 상태 해시, 직렬화 값 생성기)는 소비 저장소의 시험 프로젝트에 둔다.

## 대상 프레임워크

`Noru.Sim`은 `net11.0;netstandard2.1` 이중 대상이고 동적 코드를 쓰지 않는다. .NET 12가 정식 출시되면 `net12.0`으로 옮긴다. 언어 버전은 현대 대상이 SDK 기본(최신 C#), `netstandard2.1`이 C# 9다. 두 대상의 공개 API는 같다. 내부 구현은 전처리기(`#if`)로 대상별 최적 경로를 둘 수 있다. 같은 시드에 대해 두 대상으로 빌드한 엔진이 만드는 테이프와 토큰은 같아야 하고, 이 동치는 시험으로 직접 비교한다. 결정은 [ADR 0003](docs/decisions/0003-target-frameworks.md)에 있다.

## 빌드와 검증

빌드할 코드가 아직 없다. `.github/noru-harness.json`의 `verify.command`(`dotnet test Noru.Sim.slnx -c Release`)는 첫 구현 PR이 더할 솔루션을 미리 가리킨다. 그래서 솔루션이 생기기 전에는 이 명령이 실패하고, 그때까지의 문서 PR은 검증 단계를 건너뛰고 그 사실을 PR 본문에 적는다. 첫 구현 PR이 솔루션과 CI를 함께 더한다.

## 문서

| 위치 | 내용 |
| --- | --- |
| `docs/design/` | 설계 문서 |
| `docs/spec/` | 이슈별 명세(`GH-N-*.md`)와 수용 기준 |
| `docs/decisions/` | ADR |
| `AGENTS.md` | 에이전트 작업 규칙(개발 하네스, 결정론 규칙, 공개 문체, 이슈 워크플로) |

## 참고한 프로젝트

noru-sim은 [anomalyco/tear](https://github.com/anomalyco/tear)(MIT)의 구조와 아이디어를 참고한다. tear 코드는 옮기지 않는다. 참고한 문서와 소스의 목록(tear `dev` 브랜치 [`86a1528`](https://github.com/anomalyco/tear/tree/86a1528ad6c895945787f10aef2d164fb58bf18c) 기준)은 [설계 초안](docs/design/deterministic-simulation.md)의 "출처" 절에 있다. tear 코드를 옮기게 되면 MIT 저작권 표시와 허가 문구를 함께 싣는다.

## 라이선스

noru-sim은 [Apache License 2.0](LICENSE)과 [Caffeineware License](LICENSE-CAFFEINEWARE) 중 하나를 골라 쓸 수 있다. SPDX 식은 `Apache-2.0 OR LicenseRef-Caffeineware`다. `LicenseRef-Caffeineware`는 SPDX 목록에 없는 자체 식별자다. 두 라이선스 모두 용도를 제한하지 않는다. 고지는 [NOTICE](NOTICE)에 있다.

| 용도 | 권장 라이선스 |
| --- | --- |
| 상업 제품, 법적 확실성이 필요한 배포 | Apache License 2.0 |
| 학습, 비영리, 개인 사용 | Caffeineware License |
