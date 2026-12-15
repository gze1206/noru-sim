# 결정론 시뮬레이션·모델 기반 시험 설계 초안

상태: 설계 초안. 명세와 ADR은 이 문서에서 나눠 따로 승인받는다. 운영자가 2026-12-15에 첫 명세 [GH-2](../spec/GH-2-pbt-core.md)를 승인하고 ADR [0001](../decisions/0001-repository-and-architecture.md)·[0002](../decisions/0002-determinism-preconditions.md)·[0003](../decisions/0003-target-frameworks.md)을 채택했다.

noru-sim은 anomalyco/tear(MIT)의 구조를 참고해 noru 생태계의 C# 라이브러리에 맞는 결정론 시뮬레이션·모델 기반 시험 도구를 만든다. tear를 의존성으로 가져오지 않는다. tear 코드는 옮기지 않고 아이디어와 구조만 참고하므로 고지 의무는 없다. 코드를 옮기게 되면 MIT 저작권 표시와 허가 문구를 함께 싣는다.

표기: **확인**은 출처를 직접 읽은 것, **추측**은 근거에서 끌어낸 판단, **확실하지 않음**은 확인하지 못한 것이다.

## 출처

- tear `dev` 브랜치 [`86a1528`](https://github.com/anomalyco/tear/tree/86a1528ad6c895945787f10aef2d164fb58bf18c)(2026-12-14). 읽은 파일: `README.md`, `PRINCIPLES.md`, `DETERMINISM.md`, `docs/architecture/overview.md`, `docs/architecture/replay-tokens-v2.md`, `skills/tear/SKILL.md`, `crates/tear-protocol/src/schedule.rs`, `crates/tear-mbt-core/src/tape.rs`, `crates/tear-mbt-core/src/shrink/stateful.rs`, `crates/tear-mbt-core/src/system/fabric.rs`, `hosts/kotlin/tear-host/src/main/kotlin/dev/tear/host/Clock.kt`, `hosts/kotlin/tear-host/src/main/kotlin/dev/tear/host/schedule/StepScheduler.kt`, 저장소 파일 트리.
- noru-ecs `main` [`e82cafa`](https://github.com/gze1206/noru-ecs/tree/e82cafa): `README.md`, `src/Noru.Ecs/World.cs`, `src/Noru.Ecs/CommandBuffer.cs`.

## 1. tear의 핵심 구조

### 1.1 세 시험 층 (확인: `PRINCIPLES.md` 1절)

| 층 | 내용 | noru-sim에 옮길 개념 |
| --- | --- | --- |
| 1. 모델 기반 시험 | 실제 앱을 열고 행동 열을 시드로 뽑아 실행한다. 매 단계 뒤 조용한 시점(quiet)에 불변식을 검사한다. 참조 상태는 선택이고, 앱의 그림자 구현을 만들지 않는다 | ECS 월드, 시뮬레이션, 네트워크 세션을 실제 코드로 돌리는 상태 시험 |
| 2. 속성 기반 시험(PBT) | 생성기, 규칙, 축소(shrinking). 순수 함수·파서·인코더용 | 직렬화 왕복·델타, 시간 모델 대수 |
| 3. 단위 시험 | 프로젝트 자체 러너. tear는 관여하지 않는다 | 각 저장소의 xUnit 그대로 |

### 1.2 시험 객체와 엔진 (확인: `overview.md` "The test object", "The engine")

- 시험 하나는 객체 하나다. 훅은 `hosts`(실제 앱을 열고 행동을 수행하고 관찰하는 단위), `state?`(선택 참조 상태), `choices(w)`(다음에 가능한 행동 목록, 읽기 전용), `act(w, action)`, `reply(w, sent, reply)`, `check(w)`(조용한 시점의 불변식, 읽기 전용)다.
- 선택지는 정확한 행동(`choice(action, weight)`)이거나 엔진이 테이프에서 뽑는 이름 붙은 생성기(`generated(name, gen)`)다. 빈 목록이면 시행이 통과로 끝난다.
- 엔진(`tear-mbt-core`)은 I/O가 없는 상태 기계다. 각 대기가 `Need` 하나(`Open`, `Choices`, `Act`, `Round`, `Advance`, `Turn`, `Settle`, `Check`, `Close` 등)이고, 호출자가 `Reply`로 답한다. 그래서 같은 엔진을 프로세스 호스트로도, 메모리 안 호스트로도 돌린다.
- 엔진 크레이트는 프로세스·소켓·파일·스레드·시계·환경·시스템 난수를 쓰지 않고 `wasm32-unknown-unknown`으로 빌드된다. 기계를 만지는 부분(`tear-run`, `tear-det`, `tear-pbt`)만 위에 얹는다. 의존은 한 방향이다.
- 시험 실패는 이름 붙은 신원(identity)을 가진다(`assert:{name}`, 값이 다르면 첫 차이의 JSON Pointer를 붙인다). 축소는 이 신원을 목표로 하고, 도중에 만난 다른 신원은 따로 보관한다(확인: `PRINCIPLES.md` 9, `overview.md`).

### 1.3 결정론 구현 (확인: `DETERMINISM.md`)

- 고리 4층: Ring 0 OS 샌드박스와 실행 환경(`TZ=UTC`, `LC_ALL=C`, 네임스페이스, ASLR 끔), Ring 1 프로세스 안 네이티브 심(`LD_PRELOAD`, macOS `DYLD_INSERT_LIBRARIES`, Windows Detours로 시계·엔트로피·파일 메타데이터·소켓·타이머를 가로채고 4 KiB 공유 페이지의 가상 시계 `T`와 시드 `S`를 읽는다), Ring 2 런타임 플래그(Node `--predictable`, `SWIFT_DETERMINISTIC_HASHING=1` 등), Ring 3 호스트 안 패치·제어.
- 원칙: "물리(시계·난수·반복성)는 아래에, 제어(스케줄 탐색·장애 주입·정지 판정)는 안에." 5개 관문(제어 필요 → Ring 3, 물리 → 가능한 낮은 층, 증명된 엔진 벽만 Ring 3 예외, 가상화 불가면 명시적 거부, 같은 OS·같은 엔진 결정론만 약속)으로 위치를 정한다.
- 시계 하나 원칙: 가상 시계를 둘 만들지 않는다. `advance(+1h)`가 모든 시간 API를 함께 움직여야 한다.
- 스케줄러(확인: `schedule.rs`, `StepScheduler.kt`): 실행 가능한 작업이 둘 이상인 지점만 선택 지점이다. 기본 순서는 id 오름차순이다. `pick 0`이 기본이고, `pick i>0`은 그 작업을 앞세우고 원래 차례를 뒤로 미룬다(우선순위 변경점이 단계 끝까지 유지된다). 전략은 `Random`(1/2 확률로 기본, 아니면 균등)과 `Pct`(깊이 d-1개의 변경점)다. 재생은 `ReplayDecision { at, pick, among?, nth? }`로 하고, 라벨(`among`)로 주소를 잡으면 코드가 바뀌어도 재생이 덜 깨진다. 난수는 SplitMix64를 모든 호스트가 비트 단위로 같게 구현한다.
- 가상 시계(확인: `Clock.kt`): 앱은 시스템 시계 대신 `nowNs`를 읽는다. 시계는 시험이 움직일 때만 움직인다. 같은 시각의 타이머는 등록 순서로 돈다. 다음 타이머 시각을 엔진에 알려 시간을 그 시각으로 건너뛴다.
- 네트워크 가로채기(확인: `overview.md` "Deterministic systems", `fabric.rs`): 여러 노드를 한 시스템으로 돌릴 때 tear가 유일한 네트워크·시계·스케줄러다. 스위치는 연결별 큐, 붙잡은 링크(`hold`), 끊기(`cut`), 준비 집합, 노드 타이머, 전역 시계를 가진다. 준비된 항목이 둘 이상이면 스위치 선택 지점이 된다. 선언 밖 통신은 `unhooked-traffic`, 시계 우회는 `unhooked-time`, 관찰 중 작업은 `settle-did-work`로 실패한다. `fabric.rs`에서 메시지 **중복** 주입은 찾지 못했다(추측: 연결 단위 FIFO라 TCP 의미만 모델링한다). 데이터그램 손실·중복·재정렬은 noru-sim이 직접 설계한다.

### 1.4 테이프, 축소, 재생 토큰 (확인: `tape.rs`, `shrink/stateful.rs`, `replay-tokens-v2.md`)

- 모든 선택은 테이프에서 뽑는다. 상태 시험은 단계마다 `StepFrame`(행동 선택, 인자 테이프, 스케줄 테이프, 스트림별 결정)을 기록한다. 단계별로 따로 기록하므로 한 단계를 줄여도 다음 단계가 밀리지 않는다.
- 헤더(`StatefulHeader`)는 종료 방식(`StopDead`·`HealAndDrain`), 장애 예산(`fault_budget`), 스웜 마스크(`swarm_mask`, 시행마다 행동 일부만 켜는 swarm testing)를 가진다.
- 축소는 6패스이고, 거친 것에서 고운 것 순서다(행동 → 스위치 순서 → 플랫폼·런타임 결정). 한 스트림만 남기는 탐침부터 한다.
- 토큰: `tpbt1_`(상태 시험), `tpbt2_`(속성 시험) = `base64url(payload || crc32c)`. `tpbt2_`는 시드와 테이프 사이에 신원 블록(이름, 파일, FNV-1a 128 해시)을 넣어 다른 속성에서 재생하면 거부한다. 재생 때 원자별 폭이 맞지 않으면 조용히 통과시키지 않고 실패한다.

### 1.5 기록·뷰어·내보내기·에이전트 스킬 (확인: `README.md`, `overview.md` "tear-cli", `SKILL.md`)

- `--record <DIR>`은 `manifest.json`(단계별 행동, 응답, 스냅샷, 상태, 이벤트, 실패)과 자체 완결 `index.html` 플레이어를 쓴다. `tear view --explore`는 시도한 경로 나무를 실시간으로 보인다.
- `--twice`는 모든 교환을 기록하고 앞선 실행과 비교해 첫 차이에서 멈춘다.
- `tear export`는 토큰을 행동을 재생하는 독립 회귀 시험으로 바꾼다.
- 호스트 프로토콜 v4는 JSON lines다. 한 번 정의한 규격을 Rust·TypeScript·Swift·Kotlin이 같은 바이트로 맞춘다(교차 언어 적합성 시험).
- 원칙 11·12: 반복성은 가정하지 않고 고정 시드 묶음의 재생률로 잰다. 모든 검사는 심은 버그(`--plant-bug`)로 실패하는 것을 보여야 한다.
- 에이전트 스킬은 "작게 시작하고, 버그를 심어 실패를 보이고, 토큰을 재생하고, 되돌린다"는 패스 단위 절차를 강제한다.

## 2. 대상과 필요성

| 대상 | 필요한 시험 | 순서 |
| --- | --- | --- |
| 직렬화 라이브러리의 왕복·델타 | 속성 시험: `Read(Write(v)) == v`, `Apply(base, Delta(base, new)) == new`, 같은 값 → 같은 바이트, 비정규 입력 거부, 라이브러리의 두 대상 빌드 출력 동치. 실패를 최소 값으로 줄이고 토큰으로 재생한다 | 1단계 첫 소비자(운영자 결정 2026-12-15) |
| 시간 모델(정수 틱) | 속성 시험: `Advance(a); Advance(b)` ≡ `Advance(a+b)`, 시간축 변환의 왕복·단조성, Seek·Advance 교환. 모델 시험: 재생·정지·Seek 행동 열 | 1~2단계 |
| ECS 월드 스냅샷·틱 결정론([noru-ecs](https://github.com/gze1206/noru-ecs)) | 모델 시험: 행동 = 생성·파괴·Set·Remove·버퍼 기록·Flush·틱. 불변식 = (a) 스냅샷 → 복원 → 스냅샷 바이트 같음, (b) "복원 뒤 N틱"과 "그대로 N틱"의 상태 해시 같음, (c) 안정 ID ↔ 구성 요소 대응 유지 | 2단계. noru-ecs의 스냅샷 API와 주입 가능한 월드 id가 선행한다 |
| 네트워크 복제 | 가상 데이터그램 망: 패킷마다 손실·중복·지연·재정렬을 시드로 정한다. 불변식 = 신뢰·순서 채널의 정확히 한 번·순서 전달, 같은 시드 두 번 실행의 바이트 열·전달 틱 일치, 클라이언트 복원 상태 해시 = 서버 스냅샷 해시. 장애 예산과 "손실을 멈춘 뒤 회복" 종료 방식은 tear의 `HealAndDrain` 개념과 맞다 | 3단계(운영자 결정 2026-12-15: 직렬화 다음) |
| UI 이벤트의 틱 배정([morph-ui](https://github.com/gze1206/morph-ui)) | 이벤트 → 틱 배정 순서의 모델 시험 | 나중에 판단 |

확인: noru-ecs README는 직렬화·스냅샷·스레드 안전성을 제공하지 않는다고 적는다. 스케줄러는 등록 순서로 실행하고 시스템 끝에서 Flush한다. `CommandBuffer`는 FIFO다. 쿼리는 슬롯 오름차순이다. `World.cs` 34행과 `CommandBuffer.cs` 12행은 `Guid.NewGuid()`로 id를 만든다.

## 3. 구성

### 3.1 둘 곳과 의존 방향

noru-sim은 별도 저장소다(운영자 결정 2026-12-15). 의존은 소비 저장소 → noru-sim만 허용한다. noru-sim 코어는 어떤 noru 패키지도 참조하지 않는다. 대상별 어댑터(ECS 상태 해시, 직렬화 값 생성기, 망 연결)는 각 소비 저장소의 시험 프로젝트에 둔다. 공개 저장소는 비공개 저장소에 의존하지 않는다. 그래서 공개 저장소의 시험도 noru-sim을 쓰려면 noru-sim이 공개여야 한다. 시험 도구가 손코딩 구역(예: 독자 신뢰 전송의 내부)에 닿을 때는 공개 API로만 닿는다(운영자 결정 2026-12-15). 결정은 [ADR 0001](../decisions/0001-repository-and-architecture.md) 후보에 있다.

### 3.2 C# 네이티브 대 외부 도구 호스트

| 안 | 장점 | 단점 |
| --- | --- | --- |
| C# 네이티브 엔진(채택 후보) | xUnit 안에서 돈다. 프로세스 경계가 없다. 엔진이 BCL만 쓰고 I/O가 없으면 브라우저 WASM·Unity 같은 `netstandard2.1` 호스트에서도 같은 코드가 돌 것으로 본다(추측: 실증하지 않았다. 1단계는 .NET 11 런타임만 확인한다) | 축소·토큰·스케줄러를 직접 구현하고 유지한다 |
| tear CLI + C# 호스트(프로토콜 v4 JSON lines) | 축소기·뷰어·탐색기를 거저 얻는다. Kotlin 호스트가 서드파티 의존 0으로 프로토콜을 구현한 전례가 있다(확인: tear `README.md` Kotlin 절) | 도구를 가져다 쓰지 않는다는 방향과 맞지 않는다. `tear` CLI(npm 배포는 Node.js 18+, TypeScript 모델 시험은 Bun, Rust 설치는 cargo)가 필요하다(확인: tear `README.md`). CLI가 호스트를 별도 프로세스로 띄우거나 호스트가 루프백 TCP로 접속하는 구조라(확인: `overview.md`), 브라우저 WASM이나 Unity 플레이어 안에서 시험을 끝까지 돌리기는 어렵다고 본다(추측: 시도하지 않았다). 프로토콜 v4가 바뀌면 따라가야 한다 |

테이프·토큰·기록 형식을 문서화된 바이트 규격으로 두면 나중에 외부 뷰어나 다른 언어 재생기를 붙일 수 있다(추측).

### 3.3 타깃별 `#if` 원칙과 C# 최신 기능

[ADR 0003](../decisions/0003-target-frameworks.md) 후보가 정한다.

- 대상: `net11.0`(.NET 12 정식 출시 뒤 `net12.0`) + `netstandard2.1`. 현대 대상은 최신 C#, `netstandard2.1`은 C# 9.
- 공개 API는 두 대상이 같다. 현대 대상에만 `static abstract` 인터페이스 멤버나 `required` 멤버를 공개하지 않는다. 그래서 생성기 계약을 `static abstract`로 공개하지 않는다. 공개 계약은 인스턴스 인터페이스로 두고, 현대 대상의 내부 경로에서만 최신 문법을 쓴다.
- `#if`는 성능 경로에만 쓴다. 예: 테이프 버퍼의 `CollectionsMarshal`·`ref` 필드. 엔진은 정수 연산만 쓰므로 두 대상 빌드의 테이프·토큰은 같아야 하며, 이를 시험한다(엔진의 프레임워크 간 동치). `netstandard2.1`은 실행 런타임이 아니므로, 시험은 `net11.0` 호스트가 두 빌드를 각각 로드해 .NET 11 런타임에서 비교한다. Mono·IL2CPP·WASM 런타임에서의 실행 확인은 범위 밖이다.
- `UInt128`은 `netstandard2.1`에 없다. 128비트 신원 해시는 `ulong` 두 개로 직접 구현한다. `System.Random`은 쓰지 않는다(4절).
- 행동 정의는 리플렉션 없이 소스 생성기로 만드는 안을 검토한다. 예: `[SimAction]` 메서드에서 행동 합 타입·디스패치를 생성한다. 동적 코드 금지와 AOT를 함께 만족한다. 1단계 범위 밖이다.
- 현대 대상에서 쓸 만한 문법: 컬렉션 식, `scoped`·`ref struct` 테이프 리더, 패턴 매칭으로 쓴 상태 기계(tear 원칙 15 "명시적 상태 기계"와 같다), 기본 생성자.

## 4. 결정론의 전제

[ADR 0002](../decisions/0002-determinism-preconditions.md) 후보가 정한다.

| 원천 | 통제 방법 | 근거·상태 |
| --- | --- | --- |
| 시계 | 시험 대상과 엔진은 시계를 읽지 않는다. 정수 틱으로 시간을 주입한다. 시험용 가상 시계 하나가 타이머를 `(만기, 등록 순번)` 순서로 돌린다. 시계를 둘 두지 않는다 | tear "시계 하나" 원칙 |
| 난수 | SplitMix64를 직접 구현한다. 하위 체계마다 스트림을 나눈다(행동, 스케줄, 망, 대상의 게임 시드) | `System.Random(seed)`가 .NET·Mono·IL2CPP에서 같은 수열을 낸다는 보장은 확인하지 못했다(확실하지 않음) |
| 스레드·비동기 | 엔진은 한 스레드다. 비동기 코드를 시험하면 결정적 `SynchronizationContext`·`TaskScheduler`로 이어 붙이고, 실행 가능한 작업이 둘 이상인 지점만 선택 지점으로 기록한다(tear 스케줄러 모델). 스레드 풀은 막는다 | 비동기 스케줄러가 필요한지는 3단계 착수 때 판단한다(운영자 기본값) |
| 할당·해시 순서 | `Dictionary`·`HashSet` 열거 순서를 출력에 쓰지 않는다. `string.GetHashCode` 기반 순서를 쓰지 않는다. 종료자·`WeakReference`·GC 시점에 기대지 않는다 | .NET Core의 문자열 해시 무작위화는 알려진 동작이다(추측: 이 조사에서 문서를 다시 읽지 않았다) |
| 식별자 | `Guid.NewGuid()`를 상태·해시·스냅샷에 넣지 않는다 | 확인: noru-ecs `World`·`CommandBuffer`가 `Guid.NewGuid()`를 쓴다. 주입 가능한 월드 id를 noru-ecs에 요구한다 |
| ECS 변경 순서 | 구조 변경은 `CommandBuffer` FIFO, 시스템 끝 Flush, 스케줄러 등록 순서를 따른다. 스냅샷은 구성 요소 값뿐 아니라 슬롯 세대, 빈 슬롯 재사용 순서, 대기 중 이벤트까지 담아야 "복원 뒤 이어 실행 = 그대로 실행"이 성립한다 | 확인: noru-ecs README. 빈 슬롯 재사용 순서가 스냅샷에 들어가야 한다는 것은 추측이다(소스를 읽지 않았다) |
| 실수 | 같은 타깃 비트 일치를 기준으로 한다. 교차 타깃 비트 일치는 가설이다. `float` 시간 누적 대신 정수 틱을 넘긴다. 상태 해시용 직렬화는 -0을 0으로 바꾸고 NaN은 진단으로 거부한다(2단계에서 시험) | 추측: FMA 축약, 초월 함수 구현 차이로 타깃 사이에 갈라질 수 있다 |
| 문화권·환경 | 수 표기는 `InvariantCulture`. 시간대·로캘에 기대지 않는다 | tear Ring 0의 `TZ=UTC`, `LC_ALL=C`와 같은 목적 |
| 망 | 프로토콜 코어는 sans-IO(받은 바이트 + 지금 시각 → 보낼 바이트 + 앱 메시지)라고 전제한다. 가상 망이 패킷마다 결정을 테이프에 기록한다. 선언하지 않은 통신과 실제 시계 사용은 시험 실패로 낸다(tear `unhooked-*` 개념) | 3단계 |

tear는 OS 아래(Ring 0~2)를 가로채 기존 앱을 바꾸지 않고 결정적으로 만든다. noru 생태계는 코드를 소유하므로 그럴 필요가 없다. 분석기로 비결정 API를 막고, 시간·난수·망을 주입으로 받는다. 그래서 tear의 네이티브 심(`tear-det`) 계층은 만들지 않는다.

## 5. 단계별 계획

| 단계 | 내용 | 첫 소비자 | 완료 신호 |
| --- | --- | --- | --- |
| 1 | PBT 코어: SplitMix64, 선택 테이프, 기본 생성기, 테이프 축소, 신원 있는 재생 토큰, 실패 저장, xUnit 연결([GH-2](../spec/GH-2-pbt-core.md)) | 직렬화 왕복·델타. 기존 `System.Random` 시드 퍼징을 1단계 뒤 속성 시험으로 옮긴다(운영자 결정 2026-12-15) | 심은 버그를 잡고 최소 값으로 줄이고 토큰으로 재생한다 |
| 2 | 모델 시험: `choices`·`act`·`check`, 단계 프레임 테이프, 단계별 축소, 스웜 마스크, 두 번 실행 대조와 첫 차이 진단 | ECS 스냅샷·복원, 시뮬레이션 재시작 | 복원 불변식이 심은 버그(세대 복원 누락)를 잡는다. 같은 대상에서 두 번 실행한 결과가 같다 |
| 3 | 가상 시계·가상 데이터그램 망·장애 예산·회복 종료 방식. 필요하면 결정적 작업 스케줄러(Random·PCT) | 네트워크 복제 | 손실 프로파일별 전달 완료 틱 p50·p99가 세는 값으로 나온다 |
| 4 | 기록(`manifest.json`)과 정적 HTML 뷰어, 토큰 → 회귀 시험 내보내기 | — | 1~3단계 뒤 판단(운영자 기본값) |
| 5 | 에이전트 스킬: 작게 시작, 버그 심기, 토큰 재생, 되돌리기 | — | 1~3단계 뒤 판단(운영자 기본값) |

### 위험

- **범위 팽창**: tear는 Rust 크레이트 10개 이상, 호스트 6종, 브라우저·Cloudflare 어댑터를 가진다(확인: 파일 트리). noru-sim은 C# 하나, 코드 소유, 한 스레드 엔진이라 1~3단계만으로 대부분의 가치를 얻는다고 본다(추측).
- **축소 품질**: 축소는 정해진 패스에 대한 국소 최소만 보장하고 전역 최소는 보장하지 않는다. 생성기가 테이프를 일관되게 소비해야 잘 된다. 생성기 설계를 잘못하면 축소가 약하다.
- **토큰 형식 고정**: 형식을 낸 뒤 바꾸면 저장한 토큰이 깨진다. `0.x` 동안은 버전 바이트를 두고 깨는 변경을 허용한다.
- **두 대상 동치**: `#if` 경로가 늘수록 동치 시험 비용이 는다.
- **교차 타깃 차이**: 타깃 사이 결과가 다르면 토큰은 같은 타깃에서만 재생을 보장한다.
- **noru-ecs 변경 요구**: 주입 가능한 id와 스냅샷 API는 noru-ecs의 공개 API 변경이다. noru-ecs의 upstream 절차를 따른다.

### 측정 계획

세는 값은 CI 실패로, 시간 값은 기준선 대비 경고로 다룬다.

| 지표 | 종류 | 방법 |
| --- | --- | --- |
| 재생률 | 세는 값 | 고정 시드 묶음(예: 1,000)을 두 번 돌려 결과가 바이트 같은 비율. 목표 100%. 같은 시드를 `net11.0`·`netstandard2.1`에서도 대조 |
| 심은 버그 검출 | 세는 값 | 버그마다 처음 실패한 시행 번호와 실패한 시드 비율 |
| 축소 비율 | 세는 값 | 축소 전후 단계 수·값 크기 |
| 엔진 할당 | 세는 값 | 시행당 엔진 자체 할당(`GC.GetAllocatedBytesForCurrentThread`) |
| 처리량 | 시간 값 | 대상별 초당 시행 수 |
| CI 시간 | 시간 값 | PR 묶음 고정 시드 수 × 시행 시간. 주기 검사는 새 시드 |

## 6. tear에서 가져올 것과 가져오지 않을 것

| 가져올 것 | tear 근거 | noru-sim 자리 |
| --- | --- | --- |
| 엔진은 I/O 없는 상태 기계, I/O는 위층 | `overview.md` 의존 그림 | `Noru.Sim` 코어 |
| 단계 프레임 테이프와 단계별 축소 | `tape.rs`, `shrink/stateful.rs` | 2단계 |
| 실패 신원과 신원 목표 축소, 다른 신원 보관 | `PRINCIPLES.md` 9 | 1·2단계 |
| 신원 해시가 든 재생 토큰, 폭 불일치 거부 | `replay-tokens-v2.md` | 1단계 |
| 라벨로 주소 잡는 스케줄 재생, Random·PCT | `schedule.rs` | 3단계 |
| 장애 예산·스웜 마스크·회복 종료 방식 | `tape.rs` `StatefulHeader` | 2·3단계 |
| 두 번 실행 대조와 첫 차이 | `overview.md` `--twice` | 2단계 |
| 모든 검사는 심은 버그로 실패를 보인다 | `PRINCIPLES.md` 12 | 모든 단계 |
| 읽기 전용 훅에서 작업하면 실패 | `settle-did-work` | 2단계 `check` |

| 가져오지 않을 것 | 이유 |
| --- | --- |
| Ring 0~2 네이티브 심(`LD_PRELOAD`, Detours) | 코드를 소유하므로 주입과 분석기로 충분하다 |
| 프로세스 호스트·JSON lines 프로토콜 | C# 한 언어, 한 프로세스. 필요해지면 기록 형식만 공유한다 |
| 브라우저·Cloudflare·MySQL 어댑터 | 범위 밖 |
| 연결 단위 FIFO만 있는 스위치 | 데이터그램 손실·중복·재정렬이 필요하다 |

## 7. 운영자 결정 (2026-12-15)

| # | 질문 | 결정 |
| --- | --- | --- |
| I-1 | 둘 곳 | 별도 공개 저장소 noru-sim |
| I-2 | 라이선스 | `Apache-2.0 OR LicenseRef-Caffeineware` |
| I-3 | 첫 소비자 | 직렬화 왕복·델타. 가상 망은 그다음 |
| I-4 | noru-ecs 요구 | 주입 가능한 월드 id와 스냅샷 API를 한 upstream 요구로 묶는다 |
| I-5 | 기존 시드 퍼징 | 1단계 뒤 속성 시험으로 옮긴다 |
| I-6 | 손코딩 구역 | 시험 도구는 공개 API로만 닿는다 |
| I-7 | 기록 뷰어·에이전트 스킬 | 1~3단계 뒤 판단 |
| I-8 | 결정적 비동기 스케줄러 | 3단계 착수 때 판단 |

## 확실하지 않은 것

- tear 스위치가 메시지 중복을 주입하는지: `fabric.rs`에서 찾지 못했다. tear의 사용자 문서(`web/book/`)는 읽지 않았다.
- `System.Random(seed)`가 .NET·Mono·IL2CPP에서 같은 수열을 내는지.
- noru-ecs 스냅샷이 "복원 뒤 이어 실행 = 그대로 실행"을 위해 담아야 할 정확한 상태 범위. 소스를 읽지 않았다.
- noru-ecs가 시험 프로젝트 전용 외부 의존을 받는지.
