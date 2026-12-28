# PIPE-001 시나리오

이 문서는 스펙의 동작을 테스트할 수 있는 예로 적습니다. 처음 보는 개발자도 읽을 수 있게 씁니다(`docs/dev/writing-guide.md` 5.2절).

- 시나리오마다 첫 줄 태그에 ID 하나, 검증 수준 하나, 언어를 적습니다. 수준은 `@unit`(코드 한 덩어리), `@feature`(실제 Core와 어댑터를 조립하고 외부 경계만 가짜로 바꿈), `@integration`(외부 시스템 하나와 연동), `@manual`(사람이 테스트 DC에서 시험)입니다. 언어는 모두 `@csharp`입니다. 이 스펙은 네이티브 코드를 바꾸지 않습니다.
- `@unit`·`@feature`는 unit 등급이라 빌드 단계에서 돕니다. WAL 파일은 임시 폴더에 씁니다(BR-74). `@integration`은 `tools/run-integration-tests.ps1`이 돌립니다(BR-75). `@manual`은 `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다(BR-76).
- 각 시나리오 위의 `# 위치:` 주석은 테스트를 둘 곳입니다. Infrastructure 시험도 지금처럼 `Purplex.Agent.Core.Tests`에 둡니다(`AGENTS.md` Tests 표).
- When은 하나만 쓰고, Then에는 확인할 수 있는 결과만 씁니다.
- 시간은 가짜 시계의 밀리초로 적습니다. "0ms"는 시나리오가 시작한 시각입니다.
- "가짜 전송 창구"는 이벤트마다 테스트가 정한 결과(보냄, 다시 보낼 수 있음, 보낼 수 없음, 예외)를 돌려주고, 받은 이벤트와 message_id를 차례로 기록합니다.
- 별도 말이 없으면 에이전트 ID는 `DC01`, `agent_ip`는 `10.0.70.5`, 설정은 기본값(`FasterLogMaxRecordBytes` 500, `FasterLogCommitBatchSize` 256, `FasterLogCommitIntervalMs` 20, `FasterLogConsumerRetryMs` 1000, `FasterLogFailurePendingThreshold` 10000, `MaxDiskUsagePercent` 90)이고, 가짜 드라이브는 전체 100GB·남은 용량 50GB입니다.

| 수준·언어 | 등급 | 수 | 시나리오 |
| --- | --- | --- | --- |
| `@unit @csharp` | unit | 72 | S-01~S-14, S-16~S-30, S-32~S-42, S-44, S-46~S-51, S-53~S-60, S-62~S-66, S-72~S-83 |
| `@feature @csharp` | unit | 4 | S-15, S-31, S-43, S-45 |
| `@integration @csharp` | integration | 2 | S-52, S-61 |
| `@manual @csharp` | 등급 밖 | 5 | S-67~S-71 |
| 합계 | | 83 | |

## 1. message_id를 한 번 정하고 보관하기

이 절은 message_id가 메모리 큐에 넣을 때 정해지고, agent_ip가 바뀌거나 WAL에서 다시 보내도 같은지 확인합니다. 근거는 BR-1~BR-4입니다.

```gherkin
Feature: 같은 이벤트는 몇 번을 보내도 같은 message_id를 가진다

  # 위치: Purplex.Agent.Core.Tests(Events/EventProducerTests.cs, Collector/CollectorMessageBuilderTests.cs)
  @PIPE-001/S-01 @unit @csharp
  Scenario: 메모리 큐에 넣을 때 정한 message_id를 agent_ip가 바뀐 뒤에도 쓴다
    Given LDAP 검색 이벤트 하나를 처리 단계가 메모리 큐에 넣었다
    When agent_ip를 10.0.70.5로 한 번, 10.0.70.6으로 한 번 바꿔 그 이벤트의 Collector 메시지를 두 번 만든다
    Then 두 메시지의 message_id는 같고 큐에 넣은 이벤트에 붙은 값과 같다
    And 그 값은 소문자 36글자 UUID 버전 4 형식이다
    And 두 메시지의 agent_ip는 각각 10.0.70.5와 10.0.70.6이다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalResendTests.cs)
  @PIPE-001/S-02 @unit @csharp
  Scenario: WAL에서 다시 보낼 때 보관한 message_id와 그때의 agent_ip를 쓴다
    Given message_id가 3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90인 LDAP 이벤트가 WAL에 있고, 지금 agent_ip는 10.0.70.6이다
    When 보내기 작업이 WAL 이벤트 하나를 보낸다
    Then 가짜 전송 창구가 받은 이벤트의 message_id는 3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90이다
    And 만든 메시지의 agent_ip는 10.0.70.6이다
```

## 2. WAL 문서 형식

이 절은 WAL 문서의 바이트가 4.2절과 예시 파일대로인지, 읽을 수 없는 문서를 어떻게 다루는지 확인합니다. 근거는 BR-16, BR-22, 4.2절, 4.9절입니다.

```gherkin
Feature: 보관한 이벤트는 다음 실행과 다음 버전이 같은 값으로 읽는다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalDocumentTests.cs), contracts/event-wal/
  @PIPE-001/S-04 @unit @csharp
  Scenario Outline: 예시 이벤트를 WAL 문서로 쓰면 예시 파일과 바이트가 같다
    Given <입력> 줄을 읽어 정규화한 이벤트, message_id 3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90, 에이전트 ID DC01, 4.9절 표의 상태·보강 값
    When WAL 문서로 쓴다
    Then 바이트는 contracts/event-wal/<예시> 와 같다
    Examples:
      | 입력                                       | 예시                          |
      | contracts/ldap-event/search-blocked.jsonl  | ldap-search-blocked.wal.json  |
      | contracts/ldap-event/add-allowed.jsonl     | ldap-add-allowed-ad.wal.json  |
      | contracts/ldap-event/protection-added.jsonl | ldap-protection-added.wal.json |
      | contracts/rpc-event/call-blocked-tcp.jsonl | rpc-call-blocked-tcp.wal.json |
      | contracts/rpc-event/dll-counters.jsonl     | rpc-dll-counters.wal.json     |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalDocumentTests.cs), contracts/event-wal/
  @PIPE-001/S-05 @unit @csharp
  Scenario Outline: 예시 WAL 문서를 읽으면 원래 이벤트와 같은 값이 된다
    Given contracts/event-wal/<예시>
    When WAL 문서를 읽는다
    Then 채널, message_id, 에이전트 ID, 이벤트 번호, 판정, entry의 모든 칸, 상태, 보강 값이 S-04의 입력 이벤트와 같다
    And 모르는 키 "extra":1을 문서 끝에 더해 읽어도 결과가 같다
    Examples:
      | 예시                           |
      | ldap-search-blocked.wal.json   |
      | ldap-add-allowed-ad.wal.json   |
      | ldap-protection-added.wal.json |
      | rpc-call-blocked-tcp.wal.json  |
      | rpc-dll-counters.wal.json      |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalReaderTests.cs)
  @PIPE-001/S-06 @unit @csharp
  Scenario Outline: 읽을 수 없는 문서는 그 이벤트만 잃고 다음 이벤트를 읽는다
    Given LDAP WAL 세그먼트에 레코드가 맞는 문서 <문서>와 정상 문서 하나가 차례로 있다
    When 다시 보내는 쪽이 두 이벤트를 읽는다
    Then 첫 이벤트는 잃은 수 1이 되고 경고 L507의 원인은 "<원인>"이다
    And 둘째 이벤트는 정상으로 읽힌다
    Examples:
      | 문서                                   | 원인               |
      | JSON이 아닌 글자 {"v":1,               | 문서 형식 오류     |
      | v가 2인 문서                           | 모르는 문서 버전 2 |
      | channel이 rpc인 문서                   | 다른 채널의 문서   |
      | messageId 키가 없는 문서               | 문서 형식 오류     |
      | entry 안에 Operation이 없는 문서       | 문서 형식 오류     |
```

## 3. 레코드 나누기, 합치기, 깨진 부분

이 절은 문서를 500바이트 레코드로 나누고 합치는 규칙, 깨진 바이트를 건너뛰는 규칙, 세그먼트 머리말과 진행 위치 파일의 바이트를 확인합니다. 근거는 BR-17~BR-24, BR-33, 4.3·4.4절입니다.

```gherkin
Feature: WAL 파일이 깨져도 읽을 수 있는 데부터 계속 읽는다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalRecordTests.cs), contracts/event-wal/
  @PIPE-001/S-07 @unit @csharp
  Scenario: 예시 문서를 세그먼트 1에 쓰면 예시 hex와 같다
    Given contracts/event-wal/ldap-search-blocked.wal.json 문서, 세그먼트 번호 1, 이벤트 일련번호 1, FasterLogMaxRecordBytes 500
    When 세그먼트 머리말과 그 문서의 레코드를 만든다
    Then 바이트는 contracts/event-wal/ldap-search-blocked.segment.hex와 같다
    And 레코드마다 길이는 500바이트 이하이고, 같은 바이트를 다시 읽어 합치면 처음 문서와 같다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalRecordTests.cs)
  @PIPE-001/S-08 @unit @csharp
  Scenario Outline: 문서 크기에 따라 레코드 수와 조각 길이가 정해진다
    Given <크기>바이트 문서와 FasterLogMaxRecordBytes <상한>
    When 레코드로 나눈다
    Then 레코드는 <수>개이고 조각 길이는 차례로 <조각>이다
    And CRC-32 함수에 ASCII "123456789"를 넣으면 0xCBF43926이다
    Examples:
      | 크기 | 상한 | 수 | 조각          |
      | 1    | 500  | 1  | 1             |
      | 476  | 500  | 1  | 476           |
      | 477  | 500  | 2  | 476, 1        |
      | 1200 | 500  | 3  | 476, 476, 248 |
      | 300  | 128  | 3  | 104, 104, 92  |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalRecordTests.cs)
  @PIPE-001/S-09 @unit @csharp
  Scenario: 레코드 상한을 줄여도 예전 레코드를 읽는다
    Given FasterLogMaxRecordBytes 500으로 쓴 1,200바이트 문서의 레코드 셋
    When FasterLogMaxRecordBytes 128 설정으로 읽는다
    Then 처음 문서와 같은 문서 하나를 되살리고 깨진 부분 경고는 없다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalRecordTests.cs)
  @PIPE-001/S-10 @unit @csharp
  Scenario: 조각 수가 65535를 넘는 문서는 쓰지 않고 잃는다
    Given FasterLogMaxRecordBytes 128과 6,815,641바이트 문서를 가진 이벤트 하나
    When 쓰기 작업이 그 이벤트를 쓴다
    Then 파일에 그 이벤트의 레코드가 없다
    And 잃은 수는 1이고 L501의 원인은 "이벤트가 너무 큼"이다
    And 6,815,640바이트 문서는 레코드 65,535개로 쓴다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalReaderTests.cs)
  @PIPE-001/S-11 @unit @csharp
  Scenario Outline: 깨진 레코드를 건너뛰고 다음 레코드부터 읽는다
    Given 한 레코드짜리 이벤트 A, B, C를 차례로 쓴 세그먼트에서 B 레코드의 <깨뜨린 곳>
    When 다시 보내는 쪽이 세그먼트를 처음부터 읽는다
    Then A와 C를 되살린다
    And 경고 L506이 한 줄 남고 위치는 B 레코드의 시작이다
    And 잃은 수는 1(B, L507 "조각이 모자람" 없이 BR-21의 깨짐으로 셈)이다
    Examples:
      | 깨뜨린 곳                     |
      | CRC-32 바이트 하나를 바꿈      |
      | 표시 PXRC의 첫 바이트를 바꿈   |
      | 조각 길이를 0으로 바꿈         |
      | 조각 번호를 조각 수와 같게 바꿈 |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalReaderTests.cs)
  @PIPE-001/S-12 @unit @csharp
  Scenario: 조각 하나가 빠지면 그 이벤트만 잃는다
    Given 조각 셋으로 나뉜 이벤트 A의 둘째 레코드를 지우고, 뒤에 한 레코드짜리 이벤트 B가 있는 세그먼트
    When 다시 보내는 쪽이 세그먼트를 읽는다
    Then A는 잃은 수 1이고 경고 L507의 원인은 "조각이 모자람"이다
    And B는 정상으로 읽힌다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalReaderTests.cs)
  @PIPE-001/S-13 @unit @csharp
  Scenario Outline: 세그먼트 머리말이 다르면 정해진 대로 다룬다
    Given 정상 레코드 둘이 든 세그먼트 파일의 머리말에서 <바꾼 것>
    When 다시 보내는 쪽이 그 폴더를 읽는다
    Then <결과>
    Examples:
      | 바꾼 것                 | 결과                                                                                         |
      | 표시를 XXXX로 바꿈       | L506이 남고 16바이트 뒤부터 레코드 둘을 읽는다                                                |
      | 형식 버전을 2로 바꿈     | 레코드를 읽지 않고, 파일은 그대로 있으며, L507 원인 "모르는 세그먼트 버전 2"가 남고, 못 보낸 수에 넣지 않는다 |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalPositionTests.cs), contracts/event-wal/
  @PIPE-001/S-14 @unit @csharp
  Scenario Outline: 진행 위치 파일을 쓰고 읽는다
    Given 세그먼트 1·2가 있는 LDAP WAL 폴더와 <진행 위치 파일>
    When 다시 보내는 쪽이 시작 위치를 정한다
    Then 시작 위치는 <시작>이고 L509는 <L509>다
    And 세그먼트 1, 위치 16을 진행 위치 파일로 쓰면 바이트는 contracts/event-wal/read-position.hex와 같다
    Examples:
      | 진행 위치 파일                    | 시작              | L509                            |
      | read-position.hex 그대로          | 세그먼트 1, 위치 16 | 없음                            |
      | 없음                              | 세그먼트 1, 위치 16 | 없음                            |
      | CRC-32를 바꿈                     | 세그먼트 1, 위치 16 | 원인 "파일이 깨짐"               |
      | 세그먼트 7을 가리킴                | 세그먼트 1, 위치 16 | 원인 "세그먼트 7 없음"           |
      | 세그먼트 1의 길이보다 큰 위치      | 세그먼트 1, 위치 16 | 원인 "위치가 파일 길이를 넘음"   |
```

## 4. 실패분만 WAL에 쓰기

이 절은 Collector가 정상이면 디스크를 쓰지 않고, 보내지 못한 이벤트만 묶어서 쓰며, 쓰기 실패와 대기열 가득 참을 잃음으로 세는지 확인합니다. 근거는 BR-6~BR-15입니다.

```gherkin
Feature: 보내지 못한 이벤트만 디스크에 남긴다

  # 위치: Purplex.Agent.Service.Tests(Features/EventDurabilityFeature.cs)
  @PIPE-001/S-15 @feature @csharp
  Scenario: Collector가 정상이면 WAL 폴더도 만들지 않는다
    # Given
    Given 서비스 모드, ProtectionMode Both, 가짜 전송 창구는 늘 보냄, QueueDirectory와 RpcQueueDirectory는 임시 폴더 아래의 없는 경로
    # When
    When LDAP 이벤트 500개와 RPC 이벤트 500개가 파이프로 들어와 모두 보내진 뒤 서비스를 멈춘다
    # Then
    Then 두 WAL 폴더는 만들어지지 않았다
    And 포털 상태의 failedCountHour는 0이다

  # 위치: Purplex.Agent.Core.Tests(Events/EventConsumerTests.cs)
  @PIPE-001/S-16 @unit @csharp
  Scenario: 다시 보낼 수 있는 이벤트는 WAL에 들어가고 실패로 세지 않는다
    Given 메모리 큐에 LDAP 이벤트 둘, 가짜 전송 창구가 차례로 다시 보낼 수 있음, 다시 보낼 수 있음을 돌려준다, LDAP WAL 폴더는 없다
    When 보내기 작업이 두 이벤트를 처리하고 20ms가 지난다
    Then LDAP WAL 폴더가 생기고 정보 L504가 한 번 남는다
    And 세그먼트 1에 두 이벤트가 들어 있고 못 보낸 수는 2다
    And 보내기 작업의 실패 수는 0이다

  # 위치: Purplex.Agent.Core.Tests(Events/EventConsumerTests.cs)
  @PIPE-001/S-17 @unit @csharp
  Scenario: 보낼 수 없는 이벤트는 WAL에 쓰지 않고 잃는다
    Given 메모리 큐에 LDAP 이벤트 하나, 가짜 전송 창구가 보낼 수 없음("메시지가 상한 4194304바이트를 넘음 (4194400바이트)")을 돌려준다
    When 보내기 작업이 이벤트를 처리하고 20ms가 지난다
    Then 쓰기 대기열과 WAL에 그 이벤트가 없다
    And 잃은 수는 1이다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalWriterTests.cs)
  @PIPE-001/S-18 @unit @csharp
  Scenario Outline: 묶음 쓰기는 3번까지 시도한다
    Given 쓰기 대기열에 LDAP 이벤트 10개, 가짜 파일 쓰기가 처음 <실패>번 IOException("디스크 오류")을 던지고 그다음은 성공한다
    When 쓰기 작업이 0ms에 묶음을 쓰기 시작한다
    Then 시도 시각은 <시각>이다
    And 결과는 <결과>다
    Examples:
      | 실패 | 시각               | 결과                                                                    |
      | 0    | 20ms               | 10개를 썼고 잃은 수 0                                                     |
      | 2    | 20ms, 120ms, 220ms | 10개를 썼고 잃은 수 0, 파일 길이는 실패한 시도 전 길이로 되돌린 뒤 이어 씀     |
      | 3    | 20ms, 120ms, 220ms | 잃은 수 10, L501 "WAL에 쓰지 못해 이벤트를 잃었습니다: LDAP 10개 (IOException: 디스크 오류)" |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalWriterTests.cs)
  @PIPE-001/S-19 @unit @csharp
  Scenario: 쓰기 대기열이 가득 차면 잃고 경고는 60초에 한 줄이다
    Given FasterLogProducerCapacity 2이고 쓰기 작업이 멈춰 있는 LDAP 쓰기 대기열
    When 0ms에 이벤트 5개, 30000ms에 1개, 61000ms에 1개를 넣는다
    Then 대기열에는 2개가 있고 잃은 수는 5다
    And L512는 0ms에 "LDAP 3개", 61000ms에 "LDAP 2개"로 두 줄 남는다

  # 위치: Purplex.Agent.Core.Tests(Events/EventConsumerTests.cs)
  @PIPE-001/S-20 @unit @csharp
  Scenario: 보내기 작업은 WAL 쓰기를 기다리지 않는다
    Given 가짜 파일 쓰기가 내려 쓰기에서 5000ms 동안 멈추고, 메모리 큐에 이벤트 A·B, 가짜 전송 창구는 A에 다시 보낼 수 있음, B에 보냄
    When 보내기 작업이 0ms에 A와 B를 처리한다
    Then B는 0ms에 가짜 전송 창구에 넘어갔다
    And A는 5000ms 뒤 내려 쓰기가 끝나야 WAL의 못 보낸 수에 들어간다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalWriterTests.cs)
  @PIPE-001/S-21 @unit @csharp
  Scenario Outline: 묶음은 256개가 모이거나 20ms가 지나면 쓴다
    Given 빈 LDAP 쓰기 대기열
    When <넣기>
    Then 묶음 쓰기는 <쓰기>에 일어난다
    Examples:
      | 넣기                               | 쓰기                                  |
      | 0ms에 1개, 5ms에 1개를 넣는다       | 20ms에 2개 한 번                       |
      | 0ms에 300개를 넣는다               | 0ms에 256개, 이어서 20ms 안에 44개      |
      | 0ms에 256개를 넣는다               | 0ms에 256개 한 번                      |

  # 위치: Purplex.Agent.Core.Tests(Events/EventConsumerTests.cs)
  @PIPE-001/S-22 @unit @csharp
  Scenario: 멈추는 중 취소된 전송의 이벤트도 WAL에 들어간다
    Given 가짜 전송 창구가 취소 토큰이 취소될 때까지 응답하지 않고, 메모리 큐에 LDAP 이벤트 하나가 있다
    When 보내기 작업이 그 이벤트를 보내는 중에 서비스 멈춤 토큰을 취소한다
    Then 그 이벤트는 LDAP 쓰기 대기열에 들어갔다
    And 잃은 수와 실패 수는 0이다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalChannelTests.cs)
  @PIPE-001/S-23 @unit @csharp
  Scenario: LDAP과 RPC 이벤트는 각자의 폴더에 들어간다
    Given QueueDirectory가 <tmp>\ldap-queue, RpcQueueDirectory가 <tmp>\rpc-queue, 가짜 전송 창구는 늘 다시 보낼 수 있음
    When 메모리 큐의 LDAP 이벤트 2개와 RPC 이벤트 3개를 보내기 작업이 처리하고 20ms가 지난다
    Then ldap-queue의 세그먼트에는 channel이 ldap인 문서 2개만, rpc-queue의 세그먼트에는 channel이 rpc인 문서 3개만 있다

  # 위치: Purplex.Agent.Core.Tests(Infrastructure/Wal/WalFolderTests.cs)
  @PIPE-001/S-24 @unit @csharp
  Scenario: 새로 만든 WAL 폴더는 SYSTEM과 Administrators만 쓸 수 있다
    Given 임시 폴더 아래 없는 경로 <tmp>\ldap-queue
    When 쓰기 작업이 첫 이벤트를 쓴다
    Then 그 폴더의 권한 목록은 SYSTEM과 Administrators의 모든 권한 둘뿐이고 상위 권한을 물려받지 않는다
    And 미리 다른 권한으로 만들어 둔 폴더에 쓰면 그 폴더의 권한은 바뀌지 않는다
```

## 5. 다시 보내기

이 절은 보내기 작업이 메모리 큐와 WAL을 번갈아 보내고, 성공한 것만 지우며, 재시작 때 이어 보내는지 확인합니다. 이전 실행의 WAL을 확인하지 못했거나 확인하는 중에는 진행 위치 파일과 이전 세그먼트를 건드리지 않는지, 실행 중 읽기 실패를 잃음 없이 다시 시도하는지도 봅니다. 근거는 BR-24~BR-34, BR-78~BR-80입니다.

```gherkin
Feature: Collector가 돌아오면 보관한 이벤트를 다시 보낸다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalResendTests.cs)
  @PIPE-001/S-25 @unit @csharp
  Scenario: 메모리 큐와 WAL을 번갈아 보낸다
    Given 메모리 큐에 새 이벤트 N1·N2·N3, LDAP WAL에 L1·L2, RPC WAL에 R1·R2, 가짜 전송 창구는 늘 보냄
    When 보내기 작업이 보낼 것이 없을 때까지 돈다
    Then 가짜 전송 창구가 받은 차례는 N1, L1, N2, R1, N3, L2, R2다
    And 두 WAL의 못 보낸 수는 0이다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalResendTests.cs)
  @PIPE-001/S-26 @unit @csharp
  Scenario: 다시 보내기에 실패하면 진행 위치를 그대로 두고 1000ms 쉰 뒤 같은 이벤트부터 보낸다
    Given LDAP WAL에 L1·L2, 메모리 큐는 비어 있고, 가짜 전송 창구는 0ms의 L1에 다시 보낼 수 있음, 그 뒤는 보냄
    When 0ms부터 1000ms까지 가짜 시계를 옮기며 보내기 작업을 돌린다
    Then 0ms에 L1을 시도하고, 999ms까지는 WAL 이벤트를 시도하지 않는다
    And 1000ms에 L1, 이어서 L2를 보낸다
    And L1이 실패한 뒤 WAL에 새로 쓴 이벤트는 없고, 진행 위치는 L2의 마지막 레코드 뒤다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalResendTests.cs)
  @PIPE-001/S-27 @unit @csharp
  Scenario Outline: 다시 보내기의 결과에 따라 진행 위치와 잃은 수가 바뀐다
    Given LDAP WAL에 L1·L2, 가짜 전송 창구는 L1에 <결과>, L2에 보냄
    When 보내기 작업이 WAL 이벤트를 차례로 보낸다
    Then 잃은 수는 <잃음>이고 L2를 0ms에 보낸다
    Examples:
      | 결과                                                   | 잃음 |
      | 보냄                                                   | 0    |
      | 보낼 수 없음("메시지가 상한 4194304바이트를 넘음 (5000000바이트)") | 1    |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalCleanupTests.cs)
  @PIPE-001/S-28 @unit @csharp
  Scenario: 모두 보내면 세그먼트와 진행 위치 파일을 지우고 폴더는 남긴다
    Given LDAP WAL 세그먼트 1·2에 이벤트 3개, 쓰기 대기열은 비어 있고, 가짜 전송 창구는 늘 보냄
    When 보내기 작업이 세 이벤트를 다시 보낸다
    Then LDAP WAL 폴더에 파일이 하나도 없고 폴더는 있다
    And 정보 L508 "WAL의 이벤트를 모두 보냈습니다: LDAP"이 한 번 남는다
    And 그 뒤 다시 보낼 수 있음 결과가 오면 segment-00000001.wal부터 새로 쓴다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalCleanupTests.cs)
  @PIPE-001/S-29 @unit @csharp
  Scenario: 다 보낸 세그먼트만 지운다
    Given LDAP WAL 세그먼트 1에 이벤트 2개, 세그먼트 2에 이벤트 2개, 쓰기 작업은 세그먼트 3에 쓰는 중이다
    When 세그먼트 1의 두 이벤트와 세그먼트 2의 첫 이벤트를 보낸다
    Then segment-00000001.wal은 없고 segment-00000002.wal과 segment-00000003.wal은 있다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalPositionTests.cs)
  @PIPE-001/S-30 @unit @csharp
  Scenario Outline: 재시작하면 저장한 진행 위치 다음부터 보낸다
    Given LDAP WAL에 E1~E5, E1·E2를 보냈고 <저장 상태>에서 에이전트가 꺼졌다
    When 같은 폴더로 다시 시작해 보내기 작업이 WAL을 다 보낸다
    Then 가짜 전송 창구가 받은 이벤트는 <받은 것>이고 message_id는 처음 쓸 때의 값이다
    Examples:
      | 저장 상태                                    | 받은 것          |
      | E2를 보낸 뒤 1000ms가 지나 진행 위치를 저장함 | E3, E4, E5       |
      | E2를 보낸 뒤 500ms, 진행 위치를 저장하기 전   | E1, E2, E3, E4, E5 |

  # 위치: Purplex.Agent.Service.Tests(Features/EventDurabilityFeature.cs)
  @PIPE-001/S-31 @feature @csharp
  Scenario: 이전 실행이 남긴 WAL을 시작 직후 열고 시작은 기다리지 않는다
    # Given
    Given 서비스 모드, ProtectionMode Ldap, LDAP WAL 폴더에 이전 실행이 남긴 이벤트 3개, 가짜 전송 창구는 늘 보냄, 세그먼트 읽기는 2000ms 걸리게 한 가짜
    # When
    When 서비스를 시작하고 0ms에 새 LDAP 이벤트 하나가 파이프로 들어온다
    # Then
    Then 서비스 시작은 세그먼트 읽기를 기다리지 않고 끝나고, 새 이벤트는 2000ms 전에 보내진다
    And 2000ms 뒤 정보 L505 "이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 3개"가 남고 세 이벤트가 보내진다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalReaderTests.cs)
  @PIPE-001/S-32 @unit @csharp
  Scenario: 이전 실행이 쓰다 끊긴 끝 이벤트만 잃는다
    Given 이전 실행의 LDAP WAL 세그먼트 1에 완전한 이벤트 E1과, 조각 셋 중 둘만 쓰인 E2가 끝에 있다
    When 다시 시작해 다시 보내는 쪽이 세그먼트를 읽고, 이어서 새 이벤트 E3를 WAL에 쓴다
    Then E1을 읽고, E2는 잃은 수 1과 L507 원인 "쓰는 중에 멈춘 이벤트"로 센다
    And E3는 segment-00000002.wal에 쓰이고 segment-00000001.wal의 길이는 바뀌지 않는다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalReaderTests.cs)
  @PIPE-001/S-33 @unit @csharp
  Scenario: 다시 보내는 쪽은 쓰는 중인 묶음을 읽지 않는다
    Given 쓰기 작업이 조각 셋짜리 이벤트 E의 첫 레코드를 파일에 썼고 내려 쓰기를 아직 마치지 않았다
    When 다시 보내는 쪽이 그 세그먼트를 읽는다
    Then 읽은 이벤트는 없고 잃은 수와 L506·L507은 0이다
    And 쓰기 작업이 내려 쓰기를 마친 뒤 다시 읽으면 E를 되살린다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalStartupTests.cs)
  @PIPE-001/S-34 @unit @csharp
  Scenario Outline: 시작 때 두 채널의 WAL을 확인한다
    Given <상황>
    When 시작 확인 작업이 돈다
    Then <결과>
    Examples:
      | 상황                                                                 | 결과                                                                                  |
      | ProtectionMode Ldap, rpc-queue에 이전 실행의 RPC 이벤트 3개          | RPC 이벤트 3개를 다시 보내고 L505 "RPC 못 보낸 이벤트 3개"가 남는다                         |
      | ldap-queue의 세그먼트를 열면 가짜 파일 열기가 UnauthorizedAccessException을 던짐 | 경고 L518 "이전 실행이 남긴 WAL을 열지 못했습니다: LDAP <tmp>\ldap-queue (UnauthorizedAccessException)"이 남고 파일은 그대로이며 보낸 것은 없다 |
      | 두 폴더가 없음                                                       | 로그가 없고 폴더를 만들지 않는다                                                          |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalPositionTests.cs)
  @PIPE-001/S-72 @unit @csharp
  Scenario: 이전 실행의 WAL을 열지 못한 실행은 진행 위치 파일을 바꾸지 않아 다음 시작이 이전 이벤트를 보낸다
    Given 이전 실행이 LDAP WAL segment-00000001.wal에 못 보낸 이벤트 P1·P2·P3을 남겼고, read-position.bin은 세그먼트 1, 위치 16을 가리킨다
    And 이번 실행의 시작 확인에서 가짜 파일 열기가 segment-00000001.wal에 UnauthorizedAccessException을 던져 경고 L518이 남았다
    And 가짜 전송 창구가 늘 다시 보낼 수 있음을 돌려줘, 새 이벤트 N1·N2가 segment-00000002.wal에 쓰였다
    When 2000ms가 지난 뒤 서비스를 멈춰 진행 위치를 저장하는 단계(BR-44 5단계)까지 마친다
    Then read-position.bin의 바이트는 이번 실행을 시작하기 전과 같고 segment-00000001.wal은 그대로 있다
    And 그 뒤 파일 열기가 정상인 가짜와 늘 보냄을 돌려주는 가짜 전송 창구로 같은 폴더에서 다시 시작하면 L505 "이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 5개"가 남는다
    And 다시 시작한 실행은 P1·P2·P3·N1·N2를 처음 정한 message_id로 보내고 잃은 수는 0이다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalPositionTests.cs)
  @PIPE-001/S-73 @unit @csharp
  Scenario Outline: 시작 확인이 도는 동안에는 저장 시점이 오거나 서비스가 멈춰도 진행 위치 파일을 쓰지 않는다
    Given 이전 실행이 LDAP WAL segment-00000001.wal에 P1·P2·P3을 남겼고, read-position.bin은 세그먼트 1, 위치 16을 가리키며, 가짜 세그먼트 읽기는 시작 확인에 3000ms가 걸린다
    And 가짜 전송 창구는 <전송 결과>
    When 가짜 시계를 0ms에서 1500ms까지 옮기고 1500ms에 서비스를 멈춘다
    Then <N1 상태>
    And 1000ms 저장 시점이 지나고 서비스가 멈춘 뒤에도 read-position.bin은 한 번도 쓰이지 않아 바이트가 처음과 같다
    And 멈춤은 시작 확인이 끝나기를 기다리지 않고 끝나며 segment-00000001.wal은 그대로 있다
    And 그 뒤 읽기 지연이 없는 가짜와 늘 보냄을 돌려주는 가짜 전송 창구로 같은 폴더에서 다시 시작하면 L505 "이전 실행이 남긴 WAL을 열었습니다: LDAP 못 보낸 이벤트 <못 보낸 수>개"가 남고 <보내는 이벤트> 보내며 잃은 수는 0이다
    Examples:
      | 전송 결과 | N1 상태 | 못 보낸 수 | 보내는 이벤트 |
      | 0ms에 메모리 큐의 새 이벤트 N1에 다시 보낼 수 있음을, 그 뒤 WAL에서 다시 보내는 N1에는 보냄을 돌려준다 | N1은 segment-00000002.wal에 쓰였다가 다시 보내졌다 | 3 | P1·P2·P3을 |
      | Collector가 꺼져 있어 0ms부터 1500ms까지 N1에 늘 다시 보낼 수 있음을 돌려준다 | N1은 segment-00000002.wal에 쓰였고 1500ms까지 보내지 못해 이번 실행의 못 보낸 수는 1이다 | 4 | P1·P2·P3·N1을 처음 정한 message_id로 |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalPositionCheckRequestTests.cs)
  @PIPE-001/S-81 @unit @csharp
  Scenario: 시작 확인을 요청한다고 표시만 한 WAL은 진행 위치 파일을 쓰지도 지우지도 않는다
    Given 이전 실행이 LDAP WAL segment-00000001.wal에 P1을 남겼고 read-position.bin은 세그먼트 1, 위치 16을 가리킨다
    And 에이전트가 시작 확인 요청 표시만 하고 시작 확인 자체는 돌리지 않았다
    When 이번 실행 이벤트 N1을 WAL에 쓰고 다시 보낸 뒤, 1000ms 저장 시점을 지나고 서비스를 멈춘다
    Then read-position.bin은 한 번도 쓰이지 않아 바이트가 처음과 같고 지워지지도 않는다
    And segment-00000001.wal은 그대로 있다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalCleanupTests.cs)
  @PIPE-001/S-74 @unit @csharp
  Scenario: 시작 확인이 실패한 채널은 이번 실행의 이벤트를 모두 보내도 이번 실행이 만든 세그먼트만 지운다
    Given 이전 실행이 남긴 segment-00000001.wal(P1·P2)과 read-position.bin을 시작 확인이 열지 못해 L518이 남았고, 이번 실행의 N1·N2가 다시 보낼 수 있음으로 segment-00000002.wal에 쓰였으며, 쓰기 대기열은 비어 있다
    When 가짜 전송 창구를 늘 보냄으로 바꿔 보내기 작업이 N1·N2를 다시 보낸다
    Then segment-00000002.wal은 지워진다
    And segment-00000001.wal과 read-position.bin은 바이트까지 그대로 있다
    And 정보 L508은 남지 않는다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalResendTests.cs)
  @PIPE-001/S-75 @unit @csharp
  Scenario Outline: 실행 중 세그먼트를 읽지 못하면 잃음으로 세지 않고 1000ms 뒤 같은 위치부터 다시 읽는다
    Given LDAP WAL의 <세그먼트>에 못 보낸 이벤트 E1·E2가 있고, 가짜 파일 읽기는 0ms의 읽기에 IOException을 던지고 그 뒤는 정상이며, 메모리 큐에 새 이벤트 M1이 있고, 가짜 전송 창구는 늘 보냄
    When 0ms부터 1000ms까지 가짜 시계를 옮기며 보내기 작업을 돌린다
    Then 0ms에 경고 L520 "WAL을 읽지 못해 잠시 뒤 다시 읽습니다: LDAP <파일 이름> (IOException)"이 한 번 남고 L518은 남지 않는다
    And 0ms~999ms 동안 잃은 수는 0이고, 진행 위치와 못 보낸 수 2는 그대로이며, <파일 이름>은 지워지지 않는다
    And M1은 0ms에 보내진다
    And 1000ms에 같은 위치부터 다시 읽어 E1, E2를 차례로 보낸다
    Examples:
      | 세그먼트                                      | 파일 이름            |
      | 이번 실행이 쓴 segment-00000002.wal            | segment-00000002.wal |
      | 시작 확인에서 연 이전 실행의 segment-00000001.wal | segment-00000001.wal |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalResendTests.cs)
  @PIPE-001/S-79 @unit @csharp
  Scenario: 잃음으로 센 이벤트는 바로 뒤 읽기가 실패해 다시 읽어도 한 번만 센다
    Given 이번 실행이 쓴 LDAP WAL segment-00000001.wal에 이벤트 A와 B가 있고, A의 둘째 레코드 CRC가 깨져 있으며, 가짜 파일 읽기는 A를 잃음으로 센 바로 뒤의 읽기에만 IOException을 던지고, 가짜 전송 창구는 늘 보냄
    When 0ms부터 1000ms까지 가짜 시계를 옮기며 보내기 작업을 돌린다
    Then 0ms에 L507이 한 번, L520이 한 번 남고 잃은 수는 1, 못 보낸 수는 1이다
    And 1000ms에 다시 읽어 B를 보낸 뒤에도 잃은 수는 1이고 L507은 모두 한 줄뿐이다
```

## 6. 상태 사유와 숫자

이 절은 못 보낸 수에 따른 상태 사유, 자리 순서, 포털 숫자를 확인합니다. 근거는 BR-35~BR-40입니다.

```gherkin
Feature: 보관한 이벤트가 너무 많으면 포털 상태가 fail이 된다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalStatusTests.cs)
  @PIPE-001/S-35 @unit @csharp
  Scenario Outline: 못 보낸 수가 기준을 넘으면 사유를 켜고, 이하가 되면 끈다
    Given FasterLogFailurePendingThreshold 10000
    When LDAP WAL의 못 보낸 수가 <LDAP>, RPC WAL이 <RPC>가 된다
    Then 상태 사유는 <사유>다
    Examples:
      | LDAP  | RPC  | 사유                                                  |
      | 10000 | 0    | 없음                                                  |
      | 10001 | 0    | agent-fail: unconsumed WAL records 10001 exceed 10000 |
      | 6000  | 4001 | agent-fail: unconsumed WAL records 10001 exceed 10000 |
      | 6000  | 4000 | 없음                                                  |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalStatusTests.cs)
  @PIPE-001/S-36 @unit @csharp
  Scenario: 사유가 켜진 동안 숫자는 60초에 한 번까지만 바뀐다
    Given 0ms에 못 보낸 수 10001로 사유가 켜졌다
    When 못 보낸 수가 1000ms에 10500, 30000ms에 11000, 60000ms에 12000, 61000ms에 9000이 된다
    Then 사유 글자는 59999ms까지 "agent-fail: unconsumed WAL records 10001 exceed 10000"이다
    And 60000ms에 "agent-fail: unconsumed WAL records 12000 exceed 10000"이 된다
    And 61000ms에 사유가 꺼진다

  # 위치: Purplex.Agent.Core.Tests(Applying/StatusReasonsTests.cs)
  @PIPE-001/S-37 @unit @csharp
  Scenario: WAL 사유는 포털 연결 사유 다음, RPC 주입 상태 사유 앞에 붙는다
    Given 상태 사유 "RPC injection status unknown: 조사 실패", WAL 사유, "Collector disconnected: WebSocket", "Collector disconnected after 3 consecutive attempts: LDAP gRPC - 연결 시간 초과 (5000ms)"를 이 차례로 켰다
    When 상태 사유를 이어 붙인다
    Then 순서는 LDAP gRPC 사유, "Collector disconnected: WebSocket", WAL 사유, "RPC injection status unknown: 조사 실패"다

  # 위치: Purplex.Agent.Service.Tests(Portal/PortalTotalsTests.cs)
  @PIPE-001/S-38 @unit @csharp
  Scenario: pendingQueueCount는 메모리 큐와 쓰기 대기열과 WAL의 합이다
    Given 메모리 큐 5개, LDAP 쓰기 대기열 2개, RPC 쓰기 대기열 1개, LDAP WAL 못 보낸 수 100, RPC WAL 못 보낸 수 7
    When heartbeat 숫자를 만든다
    Then pendingQueueCount는 115다

  # 위치: Purplex.Agent.Service.Tests(Portal/PortalTotalsTests.cs)
  @PIPE-001/S-39 @unit @csharp
  Scenario: failedCountHour에는 잃은 이벤트만 더한다
    Given 다시 보낼 수 있음으로 WAL에 들어간 이벤트 50개, 보낼 수 없음 1개, 쓰기 대기열 가득 참 2개, 쓰기 3번 실패 3개, WAL에서 읽을 수 없음 4개, 멈출 때 옮기지 못함 5개
    When heartbeat 숫자를 만든다
    Then failedCountHour는 15다
```

## 7. 디스크 보호

이 절은 디스크 사용률 상한에서 WAL 쓰기를 막고, Critical 로그를 한 번만 남기며, 내려가면 다시 쓰는지 확인합니다. 근거는 BR-41~BR-43입니다.

```gherkin
Feature: WAL이 디스크를 가득 채우지 않는다

  # 위치: Purplex.Agent.Core.Tests(Wal/DiskGuardTests.cs)
  @PIPE-001/S-40 @unit @csharp
  Scenario Outline: 쓰고 난 뒤의 사용률이 상한 이상이면 막는다
    Given 드라이브 전체 <전체>, 남은 용량 <남음>, MaxDiskUsagePercent <상한>
    When <묶음> 바이트 묶음을 쓸 수 있는지 판단한다
    Then 결과는 <결과>다
    Examples:
      | 전체          | 남음         | 상한 | 묶음        | 결과 |
      | 100000000000  | 11000000000  | 90   | 500000000   | 씀   |
      | 100000000000  | 11000000000  | 90   | 1000000000  | 막음 |
      | 100000000000  | 9000000000   | 90   | 1000000     | 막음 |
      | 100000000000  | 1000         | 100  | 999         | 씀   |
      | 100000000000  | 1000         | 100  | 1000        | 막음 |

  # 위치: Purplex.Agent.Core.Tests(Wal/WalWriterTests.cs)
  @PIPE-001/S-41 @unit @csharp
  Scenario: 디스크 상한이면 쓰지 않고 붙잡아 두었다가 내려가면 쓴다
    Given 가짜 드라이브가 사용률 96%를 돌려주고, LDAP 쓰기 대기열에 이벤트 A 10개가 들어온 뒤 B 10개가 들어온다
    When 1초 뒤의 다시 확인도 막힌 다음 가짜 드라이브를 사용률 50%로 바꾼다
    Then 첫 묶음은 20ms, 120ms, 220ms에 드라이브를 확인하고, 파일을 만들지도 이벤트를 잃지도 않는다
    And 심각 L502 "디스크 사용률이 상한에 이르러 WAL에 쓰지 못합니다: LDAP <tmp>\ldap-queue (사용률 96.0%, 상한 90%)"는 한 번만 남는다
    And 사용률이 내려가면 A와 B 20개를 들어온 차례로 쓰고 정보 L503 "WAL 쓰기를 다시 시작합니다: LDAP <tmp>\ldap-queue"가 남는다

  # 위치: Purplex.Agent.Core.Tests(Wal/WalWriterTests.cs)
  @PIPE-001/S-42 @unit @csharp
  Scenario: 드라이브 용량을 읽지 못하면 확인을 건너뛰고 쓴다
    Given 가짜 드라이브 읽기가 IOException을 던지고, LDAP 쓰기 대기열에 이벤트 3개
    When 쓰기 작업이 묶음을 쓴다
    Then 3개를 WAL에 썼고 잃은 수는 0이다

  # 위치: Purplex.Agent.Core.Tests(Events/EventOverflowTests.cs)
  @PIPE-001/S-82 @unit @csharp
  Scenario: 메모리 큐가 차면 새 이벤트를 그 채널의 WAL에 보관한다
    Given 크기가 2인 메모리 큐에 LDAP 이벤트 L1과 RPC 이벤트 R1이 있고, 크기가 2인 RPC 쓰기 대기열이 비어 있다
    When L2, R2, R3, R4가 차례로 들어온다
    Then 메모리 큐에는 L1, R1이 그대로 남는다
    And LDAP 쓰기 대기열에는 1개, RPC 쓰기 대기열에는 2개가 있고 R4만 잃는다

  # 위치: Purplex.Agent.Core.Tests(Events/EventOverflowTests.cs)
  @PIPE-001/S-83 @unit @csharp
  Scenario: 디스크 상한에서 Collector가 끊겨도 먼저 받은 이벤트를 지킨다
    Given 드라이브 사용률 96%, 크기가 2인 RPC 쓰기 대기열, 메모리 큐에 R1~R5, "다시 보낼 수 있음"만 돌려주는 전송 창구
    When 보내기 작업이 돌다가 전송 창구가 다시 "보냄"을 돌려준다
    Then R1과 R2는 쓰기 대기열에 있고, R3, R4, R5는 메모리 큐에 순서대로 남았다가 차례로 나간다
    And 잃은 수는 0이다
```

## 8. 서비스를 멈출 때

이 절은 멈출 때 메모리 큐의 이벤트를 WAL로 옮기고, 시간 상한과 순서를 지키며, 잃은 수를 어디서 왔는지에 따라 나눠 남기는지 확인합니다. 근거는 BR-44~BR-47입니다.

```gherkin
Feature: 서비스를 다시 시작해도 메모리 큐의 이벤트가 이어서 나간다

  # 위치: Purplex.Agent.Service.Tests(Features/EventDurabilityFeature.cs)
  @PIPE-001/S-43 @feature @csharp
  Scenario: 멈출 때 메모리 큐의 이벤트를 WAL로 옮기고 다시 시작하면 보낸다
    # Given
    Given 서비스 모드, ProtectionMode Both, 보내기 작업이 멈춰 있어 메모리 큐에 LDAP 이벤트 2개와 RPC 이벤트 1개가 남아 있다
    # When
    When 서비스를 멈췄다가 가짜 전송 창구를 늘 보냄으로 두고 같은 폴더로 다시 시작한다
    # Then
    Then 멈출 때 정보 L511 "멈추며 메모리 큐의 이벤트를 WAL에 옮겼습니다: 3개"가 남았다
    And 다시 시작한 뒤 가짜 전송 창구는 세 이벤트를 멈추기 전에 정한 message_id로 받는다
    And 포털 상태의 failedCountHour는 0이다

  # 위치: Purplex.Agent.Core.Tests(Wal/ShutdownSpillTests.cs)
  @PIPE-001/S-44 @unit @csharp
  Scenario: 멈출 때 5000ms 안에 쓰지 못한 이벤트는 잃는다
    Given 메모리 큐에 LDAP 이벤트 1000개, 가짜 파일 쓰기는 묶음 하나(256개)에 2000ms가 걸린다
    When 0ms에 멈출 때의 옮기기를 시작한다
    Then 5000ms에 옮기기가 끝나고 WAL에는 512개가 있다
    And 경고 L510 "멈추는 동안 메모리 큐의 이벤트를 모두 WAL에 옮기지 못했습니다: 옮김 512개, 잃음 488개"가 남는다
    And 잃은 수는 488이다

  # 위치: Purplex.Agent.Service.Tests(Features/EventDurabilityFeature.cs)
  @PIPE-001/S-45 @feature @csharp
  Scenario: 멈춤은 정해진 순서로 하고 WAL 옮기기와 스트림 닫기를 함께 한다
    # Given
    Given 서비스 모드, 포털 연결됨, Collector 스트림이 열려 있고 닫기에 응답하지 않으며, 메모리 큐에 이벤트 3개, 각 단계의 시작·끝 시각을 기록하는 가짜들
    # When
    When 0ms에 서비스를 멈춘다
    # Then
    Then 포털 종료 heartbeat, 보호 경로 멈춤, 목록 묻기 멈춤, 보내기 작업 멈춤이 이 차례로 끝난다
    And WAL 옮기기와 스트림 닫기는 같은 시각에 시작하고, 스트림 닫기는 시작 뒤 5000ms에 끝난다
    And 보낸 이벤트 기록 쓰기와 진행 위치 저장은 두 일이 모두 끝난 뒤에 한다

  # 위치: Purplex.Agent.Core.Tests(Wal/ShutdownSpillTests.cs)
  @PIPE-001/S-76 @unit @csharp
  Scenario Outline: 멈추기 전부터 쓰기 대기열에 있던 이벤트의 잃음은 L510이 아니라 L501로 남긴다
    Given LDAP 쓰기 대기열에 멈추기 전부터 다시 보낼 수 있음으로 들어온 이벤트 300개가 있고, 가짜 파일 쓰기는 5000ms가 넘도록 응답하지 않으며, 메모리 큐에는 LDAP 이벤트 <메모리 큐>개가 있다
    When 0ms에 멈출 때의 옮기기를 시작한다
    Then 5000ms에 옮기기가 끝나고 L510·L511은 <L510·L511>
    And 5000ms에 경고 L501 "WAL에 쓰지 못해 이벤트를 잃었습니다: LDAP 300개 (멈출 때 시간 상한 5000ms)"가 한 줄 남는다
    And 잃은 수는 <잃음>이다
    Examples:
      | 메모리 큐 | L510·L511                                                                          | 잃음 |
      | 0         | 남지 않는다                                                                        | 300  |
      | 10        | L510 "멈추는 동안 메모리 큐의 이벤트를 모두 WAL에 옮기지 못했습니다: 옮김 0개, 잃음 10개"만 남는다 | 310  |
```

## 9. AD 정보 보강

이 절은 LDAP 삭제·수정 이벤트에만 정해진 값을 붙이고, 실패해도 이벤트를 통과시키며, 시간 상한·기억·쉬기를 지키는지 확인합니다. 근거는 BR-48~BR-56입니다.

```gherkin
Feature: 운영자는 지워지거나 바뀐 AD 객체가 무엇인지 이벤트에서 본다

  # 위치: Purplex.Agent.Core.Tests(Enrichment/DirectoryEnrichmentTests.cs)
  @PIPE-001/S-46 @unit @csharp
  Scenario Outline: 작업마다 정해진 값만 조회해 붙인다
    Given 가짜 AD 조회가 Dn "OU=Sales,DC=corp,DC=example"에 objectClass [top, organizationalUnit]와 하위 3개를 돌려준다
    When 처리 단계가 Operation <작업>, 판정 <판정>인 <종류> 이벤트를 처리한다
    Then 붙은 보강 값은 <보강>이고 가짜 AD 조회가 받은 요청은 <요청>이다
    Examples:
      | 작업        | 판정  | 종류          | 보강                                                | 요청               |
      | delete      | block | LDAP 일반     | objectType organizationalUnit, childCount 3         | 종류와 하위 개수     |
      | delete      | allow | LDAP 일반     | objectType organizationalUnit, childCount 3         | 종류와 하위 개수     |
      | modify      | allow | LDAP 일반     | objectType organizationalUnit, childCount 없음      | 종류만             |
      | add         | block | LDAP 일반     | objectType organizationalUnit, childCount 없음      | 종류만             |
      | modifydn    | allow | LDAP 일반     | objectType organizationalUnit, childCount 없음      | 종류만             |
      | search      | allow | LDAP 일반     | 없음                                                | 없음               |
      | compare     | allow | LDAP 일반     | 없음                                                | 없음               |
      | extended    | allow | LDAP 일반     | 없음                                                | 없음               |
      | config_updated | allow | LDAP 관리  | 없음                                                | 없음               |
      | call        | block | RPC 일반      | 없음                                                | 없음               |

  # 위치: Purplex.Agent.Core.Tests(Enrichment/DirectoryEnrichmentTests.cs)
  @PIPE-001/S-47 @unit @csharp
  Scenario Outline: 조회하지 않거나 객체가 없으면 보강 없이 통과하고 쉬지 않는다
    Given <조건>
    When 처리 단계가 delete 이벤트 둘을 0ms와 10ms에 처리한다
    Then 두 이벤트 모두 보강 값 없이 메모리 큐에 들어간다
    And 가짜 AD 조회가 받은 요청은 <요청>이고 L513은 없다
    Examples:
      | 조건                                           | 요청                            |
      | Dn이 ""인 이벤트                                | 없음                            |
      | 가짜 AD 조회가 noSuchObject를 돌려주고 Dn이 서로 다름 | 두 번                           |

  # 위치: Purplex.Agent.Core.Tests(Enrichment/DirectoryEnrichmentTests.cs)
  @PIPE-001/S-48 @unit @csharp
  Scenario Outline: 조회가 실패하면 통과시키고 30초 동안 조회하지 않는다
    Given 가짜 AD 조회가 0ms 요청에 <실패>, 그 뒤에는 정상 값을 돌려준다
    When 처리 단계가 Dn이 서로 다른 modify 이벤트를 0ms, 10000ms, 30000ms에 처리한다
    Then 0ms 이벤트는 보강 없이 큐에 들어가고 경고 L513 "AD 정보를 조회하지 못해 30초 동안 보강을 건너뜁니다: <원인>"이 한 번 남는다
    And 10000ms 이벤트는 조회 없이 보강 없이 들어간다
    And 30000ms 이벤트는 조회해 보강되고 정보 L514 "AD 정보 조회가 다시 됩니다"가 남는다
    Examples:
      | 실패                                   | 원인                            |
      | 1000ms 동안 응답하지 않음               | 시간 초과 (1000ms)               |
      | LdapException(insufficientAccessRights) | LDAP insufficientAccessRights   |
      | InvalidOperationException              | InvalidOperationException       |

  # 위치: Purplex.Agent.Core.Tests(Enrichment/DirectoryEnrichmentTests.cs)
  @PIPE-001/S-49 @unit @csharp
  Scenario: 조회 결과는 DN마다 60초 동안 10000개까지 기억한다
    Given 가짜 AD 조회는 요청마다 objectType user를 돌려준다
    When 0ms에 Dn "CN=A,DC=corp,DC=example"의 modify, 30000ms에 같은 Dn을 소문자 "cn=a,dc=corp,dc=example"로 한 modify, 60000ms에 같은 Dn의 modify를 처리한다
    Then 가짜 AD 조회가 받은 요청은 0ms와 60000ms 두 번이다
    And 서로 다른 Dn 10001개를 차례로 조회한 뒤 첫 Dn을 다시 처리하면 다시 조회한다

  # 위치: Purplex.Agent.Core.Tests(Enrichment/DirectoryEnrichmentTests.cs)
  @PIPE-001/S-50 @unit @csharp
  Scenario Outline: 하위 개수는 1000까지 센다
    Given 가짜 AD 조회의 한 단계 아래 검색 결과가 <실제>개다
    When 처리 단계가 그 Dn의 delete 이벤트를 처리한다
    Then childCount는 <값>이다
    Examples:
      | 실제 | 값   |
      | 0    | 0    |
      | 999  | 999  |
      | 1000 | 1000 |
      | 5000 | 1000 |

  # 위치: Purplex.Agent.Core.Tests(Events/RecentEventLineTests.cs, Collector/CollectorMessageBuilderTests.cs)
  @PIPE-001/S-51 @unit @csharp
  Scenario: 보강 값은 최근 이벤트 파일 줄 끝에 붙고 Collector 메시지는 그대로다
    Given delete 이벤트(matchedRuleName "OU 삭제 차단")에 objectType organizationalUnit, childCount 3이 붙었다
    When 최근 이벤트 파일 줄과 Collector 메시지와 WAL 문서를 만든다
    Then 줄은 …,"matchedRuleName":"OU 삭제 차단","objectType":"organizationalUnit","childCount":3}로 끝난다
    And 보강 값이 없는 같은 이벤트의 줄은 지금 줄과 바이트가 같다
    And Collector 메시지의 필드 번호별 값은 보강 값이 없을 때와 같다
    And WAL 문서의 ad는 {"objectType":"organizationalUnit","childCount":3}이다

  # 위치: Purplex.Agent.Integration.Tests(Directory/), activeDirectory.host·activeDirectory.containerDn·activeDirectory.missingDn이 있을 때만
  @PIPE-001/S-52 @integration @csharp
  Scenario: 실제 AD에서 객체 종류와 하위 개수를 조회한다
    Given activeDirectory.host의 DC와 하위 객체가 있는 activeDirectory.containerDn, 없는 activeDirectory.missingDn
    When containerDn의 종류와 하위 개수, missingDn의 종류를 조회한다
    Then containerDn의 종류는 organizationalUnit이고 하위 개수는 1 이상이다
    And missingDn의 결과는 "객체 없음"이고 실패가 아니다
    And 조회 하나는 1000ms 안에 끝난다

  # 위치: Purplex.Agent.Core.Tests(Enrichment/DirectoryEnrichmentTests.cs)
  @PIPE-001/S-78 @unit @csharp
  Scenario Outline: 1000ms 상한이 지나 멈춘 조회는 어떤 예외로 끝나도 원인을 시간 초과로 적는다
    Given 가짜 AD 조회가 0ms 요청을 붙잡고 있다가, 1000ms에 에이전트가 조회를 멈추면 <예외>를 던지며 끝난다
    When 처리 단계가 0ms에 modify 이벤트 하나를 처리한다
    Then 그 이벤트는 보강 값 없이 메모리 큐에 들어간다
    And 경고 L513 "AD 정보를 조회하지 못해 30초 동안 보강을 건너뜁니다: 시간 초과 (1000ms)"가 한 번 남는다
    Examples:
      | 예외                                         |
      | OperationCanceledException                   |
      | LdapException                                |
      | DirectoryOperationException(timeLimitExceeded) |
```

## 10. Windows 이벤트 로그

이 절은 `WriteToEventLog`가 켜졌을 때 무엇을 어떤 종류와 ID로 쓰는지, 쓰기가 처리를 막지 않는지, 실패를 어떻게 다루는지, 원본 확인 전에 생긴 항목을 어떻게 다루는지 확인합니다. 근거는 BR-57~BR-69, BR-81입니다.

```gherkin
Feature: 운영자는 이벤트 뷰어에서 에이전트 경고와 LDAP 차단을 본다

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-53 @unit @csharp
  Scenario: WriteToEventLog가 false면 원본을 확인하지도 쓰지도 않는다
    Given WriteToEventLog false, 가짜 Windows 이벤트 로그
    When 서비스를 시작하고 경고 로그 하나와 LDAP 차단 이벤트 하나가 생긴다
    Then 가짜 Windows 이벤트 로그는 원본 확인, 원본 등록, 쓰기 요청을 하나도 받지 않았다

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-54 @unit @csharp
  Scenario Outline: 주 로그의 수준에 따라 항목 종류와 ID가 정해진다
    Given WriteToEventLog true, LogLevel <LogLevel>, 가짜 Windows 이벤트 로그
    When 에이전트가 <수준> 로그 "시험 문구"를 남긴다
    Then 가짜 Windows 이벤트 로그가 받은 항목은 <항목>이다
    Examples:
      | LogLevel    | 수준 | 항목                                               |
      | Information | 정보 | 없음                                               |
      | Information | 경고 | 원본 PurplexAgent, Warning, ID 1001, 본문 "시험 문구" |
      | Information | 오류 | 원본 PurplexAgent, Error, ID 1002, 본문 "시험 문구"   |
      | Information | 심각 | 원본 PurplexAgent, Error, ID 1003, 본문 "시험 문구"   |
      | Error       | 경고 | 없음                                               |

  # 위치: Purplex.Agent.Core.Tests(WindowsLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-80 @unit @csharp
  Scenario: 실행 중 로그 수준을 바꾸면 그 뒤의 경고부터 새 수준을 따른다
    Given WriteToEventLog true, 로그 수준 제어의 지금 값이 Error, 가짜 Windows 이벤트 로그
    When 에이전트가 경고 "앞 문구"를 남기고, 로그 수준을 Warning으로 낮춘 뒤 경고 "뒤 문구"를 남긴다
    Then 가짜 Windows 이벤트 로그가 받은 항목은 Warning, ID 1001, 본문 "뒤 문구" 하나뿐이다

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-55 @unit @csharp
  Scenario Outline: LDAP 일반 이벤트 중 차단만 쓴다
    Given WriteToEventLog true, 가짜 Windows 이벤트 로그
    When 처리 단계가 <이벤트>를 처리한다
    Then 가짜 Windows 이벤트 로그가 받은 항목은 <항목>이다
    Examples:
      | 이벤트                                         | 항목                                                                      |
      | contracts/ldap-event/search-blocked.jsonl       | Warning, ID 2001, 본문은 같은 이벤트의 최근 이벤트 파일 줄과 같음             |
      | contracts/ldap-event/add-allowed.jsonl          | 없음                                                                      |
      | contracts/ldap-event/config-updated.jsonl       | 없음                                                                      |
      | contracts/rpc-event/call-blocked-tcp.jsonl      | 없음                                                                      |

  # 위치: Purplex.Agent.Core.Tests(Events/EventProducerTests.cs)
  @PIPE-001/S-56 @unit @csharp
  Scenario: LDAP 일반 이벤트는 큐, Windows 이벤트 로그, 최근 이벤트 파일 순서로 나간다
    Given WriteToEventLog true, 메모리 큐·Windows 이벤트 로그 대기열·최근 이벤트 파일에 넣는 차례를 기록하는 가짜들
    When 처리 단계가 search-blocked 이벤트 하나를 처리한다
    Then 기록된 차례는 메모리 큐, Windows 이벤트 로그 대기열, 최근 이벤트 파일이다

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-57 @unit @csharp
  Scenario: 쓰기가 실패하거나 밀려도 처리를 막지 않고 되풀이 경고를 만들지 않는다
    Given WriteToEventLog true, 가짜 Windows 이벤트 로그 쓰기가 늘 Win32Exception을 던지고, 배경 쓰기는 멈춰 있다
    When 0ms에 경고 로그 1030개를 남기고, 배경 쓰기를 풀어 대기열을 비우고, 61000ms에 경고 로그 하나를 더 남긴다
    Then 로그를 남기는 호출은 쓰기를 기다리지 않고 끝난다
    And 대기열에 든 항목은 1024개이고 L517 "Windows 이벤트 로그에 쓸 항목이 많아 6개를 버렸습니다"가 남는다
    And L516 "Windows 이벤트 로그에 쓰지 못했습니다: Win32Exception"은 원인이 같아 한 번만 남는다
    And 가짜 Windows 이벤트 로그가 받은 쓰기 요청에 L516과 L517 글자는 없다

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-58 @unit @csharp
  Scenario Outline: 원본이 없을 때의 등록
    Given WriteToEventLog true, 가짜 Windows 이벤트 로그에 원본 PurplexAgent가 없고 등록 요청이 <등록 결과>
    When 서비스를 시작하고 경고 로그 하나를 남긴다
    Then <결과>
    Examples:
      | 등록 결과                       | 결과                                                                                                      |
      | 성공한다                        | 원본을 한 번 등록하고 경고 항목 하나를 쓴다                                                                   |
      | SecurityException을 던진다      | L515 "Windows 이벤트 로그 원본 PurplexAgent를 등록하지 못해 이번 실행에서는 Windows 이벤트 로그에 쓰지 않습니다: SecurityException"이 남고 쓰기 요청은 없다 |

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-59 @unit @csharp
  Scenario Outline: 본문이 31000자를 넘으면 자른다
    Given WriteToEventLog true
    When 길이 <길이>자의 경고 로그를 남긴다
    Then 항목 본문은 <본문>이다
    Examples:
      | 길이  | 본문                                          |
      | 31000 | 31000자 그대로                                |
      | 31001 | 앞 31000자 뒤에 "…(잘림)"을 붙인 31005자       |

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-60 @unit @csharp
  Scenario: LDAP 차단 이벤트는 1초에 100개까지만 쓴다
    Given WriteToEventLog true, 배경 쓰기는 늘 성공
    When 0ms~999ms에 LDAP 차단 이벤트 150개, 1000ms에 1개를 처리한다
    Then Windows 이벤트 로그에는 0ms~999ms의 처음 100개와 1000ms의 1개가 쓰인다
    And 메모리 큐와 최근 이벤트 파일에는 151개가 모두 들어간다
    And L517에 버린 수 50이 들어간다

  # 위치: Purplex.Agent.Integration.Tests(EventLog/), eventLog.source가 있을 때만
  @PIPE-001/S-61 @integration @csharp
  Scenario: 실제 Application 로그에 항목을 쓴다
    Given 관리자가 미리 등록한 시험용 원본 eventLog.source
    When 그 원본으로 Warning ID 1001 항목과 Warning ID 2001 항목을 하나씩 쓴다
    Then Application 로그에서 그 원본의 최근 항목 둘을 읽으면 종류, ID, 본문이 쓴 값과 같다

  # 위치: Purplex.Agent.Core.Tests(EventLog/WindowsEventLogOutputTests.cs)
  @PIPE-001/S-77 @unit @csharp
  Scenario Outline: 원본 확인이 끝나기 전에 생긴 항목은 대기열에 두었다가 확인 뒤 쓴다
    Given WriteToEventLog true, 가짜 Windows 이벤트 로그에 원본 PurplexAgent가 없고, 원본 확인과 등록이 끝나기까지 500ms가 걸리며 등록 요청이 <등록 결과>
    When 0ms에 원본 확인을 시작하고, 100ms에 경고 로그 "시작 경고"를, 200ms에 search-blocked LDAP 차단 이벤트 하나를 남긴 뒤 가짜 시계를 1000ms까지 옮긴다
    Then <결과>
    And L517은 남지 않는다
    Examples:
      | 등록 결과                  | 결과                                                                                                   |
      | 성공한다                   | 500ms 전에는 쓰기 요청이 없고, 500ms 뒤 Warning ID 1001 "시작 경고", Warning ID 2001 항목이 이 차례로 쓰인다 |
      | SecurityException을 던진다 | L515가 남고 쓰기 요청은 하나도 없으며 대기열은 비어 있다                                                    |
```

## 11. 설정 키와 로그 수준

이 절은 새 설정 키의 기본값·허용 범위·오류 문구와, 심각 수준 로그가 주 로그 파일에 남는 모양을 확인합니다. 근거는 BR-69~BR-73, 4.7절입니다.

```gherkin
Feature: 운영자는 WAL과 Windows 이벤트 로그를 설정 파일로 조절한다

  # 위치: Purplex.Agent.Core.Tests(Settings/AgentSettingsFactoryTests.cs)
  @PIPE-001/S-62 @unit @csharp
  Scenario: 새 키가 없으면 기본값을 쓴다
    Given ProgramData가 C:\ProgramData\PurpleXAgent이고 새 키가 하나도 없는 설정
    When 설정을 읽는다
    Then QueueDirectory는 C:\ProgramData\PurpleXAgent\ldap-queue, RpcQueueDirectory는 C:\ProgramData\PurpleXAgent\rpc-queue다
    And MaxDiskUsagePercent 90, FasterLogProducerCapacity 32768, FasterLogCommitBatchSize 256, FasterLogCommitIntervalMs 20, FasterLogMaxRecordBytes 500, FasterLogFailurePendingThreshold 10000, FasterLogSegmentSizeMB 1024, FasterLogConsumerRetryMs 1000, WriteToEventLog false다

  # 위치: Purplex.Agent.Core.Tests(Settings/AgentSettingsFactoryTests.cs)
  @PIPE-001/S-63 @unit @csharp
  Scenario Outline: 허용 밖의 값은 설정 오류다
    Given 설정 Agent:<키> = "<값>"
    When 설정을 읽는다
    Then 오류는 "설정 오류: Agent:<키> 값 '<값>'이(가) 올바르지 않습니다 (허용: <허용>)"다
    Examples:
      | 키                               | 값        | 허용                                  |
      | MaxDiskUsagePercent              | 0         | 1~100 정수                            |
      | MaxDiskUsagePercent              | 101       | 1~100 정수                            |
      | FasterLogProducerCapacity        | 1048577   | 1~1048576 정수                        |
      | FasterLogCommitBatchSize         | 0         | 1~65536 정수                          |
      | FasterLogCommitIntervalMs        | 10001     | 1~10000 정수                          |
      | FasterLogMaxRecordBytes          | 127       | 128~65535 정수                        |
      | FasterLogMaxRecordBytes          | 65536     | 128~65535 정수                        |
      | FasterLogFailurePendingThreshold | 0         | 1~100000000 정수                      |
      | FasterLogSegmentSizeMB           | 4097      | 1~4096 정수                           |
      | FasterLogConsumerRetryMs         | 99        | 100~600000 정수                       |
      | WriteToEventLog                  | yes       | true, false                           |
      | QueueDirectory                   | queue     | 빈 값이 아닌 절대 경로                  |

  # 위치: Purplex.Agent.Core.Tests(Settings/UnknownKeyFinderTests.cs)
  @PIPE-001/S-64 @unit @csharp
  Scenario: FASTER 전용 키는 모르는 키로 경고한다
    Given 설정에 Agent:FasterLogPageSizeMB = 1과 Agent:FasterLogMemorySizeMB = 64가 있다
    When 설정을 읽는다
    Then 설정 오류는 없고 두 키 모두 모르는 키 경고가 남는다

  # 위치: Purplex.Agent.Core.Tests(Settings/AgentSettingsFactoryTests.cs)
  @PIPE-001/S-65 @unit @csharp
  Scenario Outline: 두 WAL 폴더는 같은 폴더일 수 없다
    Given QueueDirectory "C:\Data\queue", RpcQueueDirectory "<RPC 폴더>"
    When 설정을 읽는다
    Then 결과는 <결과>다
    Examples:
      | RPC 폴더          | 결과                                                                                                        |
      | C:\Data\rpc-queue | 오류 없음                                                                                                   |
      | C:\DATA\Queue\    | "설정 오류: Agent:RpcQueueDirectory 값 'C:\DATA\Queue\'이(가) 올바르지 않습니다 (허용: QueueDirectory와 다른 절대 경로)" |

  # 위치: Purplex.Agent.Service.Tests(Logging/AgentLogOpenerTests.cs)
  @PIPE-001/S-66 @unit @csharp
  Scenario: 심각 수준 로그는 주 로그 파일에 [FTL]로 남는다
    Given 임시 폴더의 주 로그 파일, LogLevel Information
    When 에이전트가 심각 수준으로 "시험 심각 문구"를 남긴다
    Then 오늘 날짜 로그 파일의 마지막 줄에 "[FTL] 시험 심각 문구"가 있다
```

## 12. 실제 서버 시험 (manual)

이 절은 테스트 DC와 실제 Collector로 사람이 확인하는 일입니다. `docs/e2e-test-scenario.md`에 같은 ID의 행을 둡니다. 근거는 BR-76입니다.

```gherkin
Feature: 테스트 DC의 에이전트는 Collector가 멈춰도 이벤트를 잃지 않는다

  @PIPE-001/S-67 @manual @csharp
  Scenario: Collector가 10분 동안 모두 멈춰도 이벤트를 잃지 않는다
    Given 테스트 DC, 실행 중인 Collector 노드 둘, 초당 LDAP 검색 50개를 만드는 스크립트
    When Collector 노드를 모두 10분 동안 멈췄다가 다시 살린다
    Then 멈춘 동안 ldap-queue에 세그먼트가 생기고, 못 보낸 수가 10000을 넘으면 포털 상태가 fail이며 사유는 "agent-fail: unconsumed WAL records … exceed 10000"이다
    And 노드가 돌아오면 사람이 손대지 않아도 사유가 꺼지고 ldap-queue의 파일이 사라진다
    And 스크립트가 만든 검색 수와 Collector가 저장한 이벤트 수(message_id 기준 중복 제외)가 같고 포털 failedCountHour는 늘지 않았다

  @PIPE-001/S-68 @manual @csharp
  Scenario: Collector가 멈춘 동안 서비스를 다시 시작해도 이어서 보낸다
    Given 테스트 DC, Collector 노드를 모두 멈춰 ldap-queue에 이벤트가 쌓인 상태
    When 서비스를 다시 시작한 뒤 Collector를 살린다
    Then 로그에 L511과 L505가 남고, 다시 시작 전후의 이벤트가 모두 Collector에 도착한다

  @PIPE-001/S-69 @manual @csharp
  Scenario: WAL 드라이브가 상한에 이르면 이벤트를 잃되 디스크를 채우지 않는다
    Given 테스트 DC, QueueDirectory를 1GB 가상 디스크 위의 폴더로 바꾸고 그 디스크를 89%까지 채움, Collector는 모두 멈춤
    When LDAP 검색을 계속 일으킨다
    Then 가상 디스크 사용률은 90%를 넘지 않고, 주 로그에 [FTL] L502가 한 번, Windows 이벤트 로그(WriteToEventLog true)에 ID 1003 항목이 하나 남는다
    And 채운 파일을 지우면 L503이 남고 다시 WAL에 쓴다

  @PIPE-001/S-70 @manual @csharp
  Scenario: 원본을 등록하고 이벤트 뷰어에서 경고와 LDAP 차단을 본다
    Given 테스트 DC, 원본 PurplexAgent가 등록되어 있지 않음, WriteToEventLog true, LDAP 차단 규칙 하나
    When 서비스를 시작하고 차단되는 검색과 허용되는 검색을 일으키고, Collector를 멈춰 L403 경고를 일으킨다
    Then 레지스트리에 원본 PurplexAgent가 생기고 Application 로그에 ID 2001 Warning(차단 검색)과 ID 1001 Warning(L403)이 있다
    And 허용 검색과 정보 로그는 Application 로그에 없다

  @PIPE-001/S-71 @manual @csharp
  Scenario: 실제 OU 삭제에 객체 종류와 하위 개수가 붙는다
    Given 테스트 DC, 하위 객체 3개가 있는 OU, 그 OU의 삭제를 막는 LDAP 규칙
    When 다른 컴퓨터에서 그 OU를 하위 트리째 지우려 한다
    Then recent-events.jsonl의 그 delete 줄 끝에 "objectType":"organizationalUnit","childCount":3이 있다
    And 같은 시각에 DC 컴퓨터 계정의 루프백 검색 이벤트가 기록되고, 그 검색 줄에는 objectType이 없다
```
