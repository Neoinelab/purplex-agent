# PORTAL-003 포털 로그 제어와 Collector 목록 (Phase 5)

상태: implemented

**쉽게 말하면**: 운영자는 DC에 들어가지 않고 포털 화면에서 에이전트의 로그를 다루고 싶어 합니다. 이 스펙은 포털이 보내는 로그 메시지 다섯 가지를 에이전트가 처리하는 방법을 정합니다. 다섯 가지는 로그 수준 바꾸기, 최근 로그 보기와 실시간 로그 받기, 실시간 로그 멈추기, 로그 파일 목록 보기, 로그 파일 내려받기입니다. 큰 파일은 1.5MB 조각으로 잘라 Base64 글자로 보냅니다. 이 스펙은 포털 REST로 Collector(이벤트를 받는 서버) 목록을 묻는 일도 정합니다. 목록을 받아서 실제로 Collector에 연결하는 일은 Phase 6이 합니다. 연결, 봉투, 인증, TLS는 PORTAL-001이 정한 것을 그대로 씁니다.

- 배경: PRD 16장 Phase 5 행을 세 스펙으로 나눈 셋째입니다. 기획 입력은 `artifacts/phase5/00-input.md`이고, 사용자가 2026-11-19에 정한 결정(PRD D-46)과 clean-room 예외(7.1절)를 따릅니다.
- 선행 스펙: PORTAL-001(연결, 봉투, 메시지 나누기 표의 자리 BR-35, 하나씩 보내기 BR-38, 하나씩 처리 BR-40, 글자 다듬기 BR-41, TLS BR-13·BR-14·BR-16, 디스크 사용률 계산 BR-48, 로그 L1~L21), AGT-001(설정 오류 문구, 로그 파일 이름과 줄 형식 BR-31~BR-33, 4.5절), HAR-002(테스트 등급). PORTAL-002(REST 호출을 처음 만드는 스펙, PORTAL-001 BR-16)가 먼저 구현됩니다.
- 관련 기준 문서: PRD 5.4절 FR-PORTAL-11·13·14, 5.8절 FR-LOG-01·02·05, 5.9절 설정 표(`LogLevel`, `LogPath`, `LogDiskThresholdPercent`, `EnableLogStreaming`, `ClusterDiscoveryIntervalSec`), 5.11절 "서비스 시작" 행(Collector 목록 받기의 자리), D-45, D-46, NFR-04; `docs/operations.md` 설정 표.

## 1. 목표 / 범위 밖

### 목표

1. `log_level_change`로 실행 중에 로그 수준을 바꾸는 방법과, 디스크가 거의 찼을 때 DEBUG 전환을 막는 기준을 정합니다.
2. `log_runtime`이 돌려줄 최근 줄과, 그 뒤에 `log_runtime_appended`로 새 줄을 보내는 방법을 정합니다.
3. 실시간 로그 전송이 언제 멈추는지 정합니다. `log_runtime_stop`, 새 `log_runtime`, 연결 끊김, 서비스 멈춤이 그 경우입니다.
4. `log_file_list`가 보여 줄 파일과 그 형식을 정합니다.
5. `log_file_download`가 받는 파일 이름의 검사 규칙과 조각 나누기 규칙을 정합니다.
6. 포털 REST로 Collector 목록을 묻는 요청, 응답을 읽는 규칙, 경고를 정합니다.
7. 위 메시지의 글자를 `contracts/portal-ws/`와 `contracts/portal-rest/` 예시 파일로 고정하고, 개발 PC에서 시험하는 방법을 정합니다.

### 범위 밖

| 항목 | 맡는 곳 | 이 스펙이 넘기는 것 |
| --- | --- | --- |
| 연결, 재연결, 봉투, 인증 헤더, TLS 판단, 메시지 나누기, 모르는 메시지 처리 | PORTAL-001 | 없음. 그대로 씀 |
| 받은 Collector 목록으로 gRPC 주소를 만들고 연결하기, 목록 다시 묻기(`ClusterDiscoveryIntervalSec`), Collector gRPC로 목록 묻기 | Phase 6(COLL-001) | 실행 중인 노드 목록(BR-62) |
| 로그 보관과 압축, 디스크가 찼을 때 로그 지우기(FR-LOG-02, `LogRetentionDays`, `LogCompressAfterDays`) | Phase 7 | 압축 파일(`.gz`)도 목록과 내려받기에 넣는 규칙(BR-32) |
| `EnableLogStreaming` 키 | 더하지 않음(Q1) | 없음 |
| 포털 쪽 구현과 화면 | 포털 팀 | 예시 파일(4.2절·4.3절) |
| 네이티브 코드와 DLL 로그(`ldap-hook.log`) | 바뀌지 않음 | 없음. DLL 로그는 목록과 내려받기에 나오지 않음 |
| functional 등급 테스트 | 뒤로 미룸 | HAR-002 |

## 2. 용어

이 스펙에서 처음 나오는 말입니다. 포털 통신 용어(봉투, messageType, 메모리 모의 포털 등)는 PORTAL-001 2절에 있습니다.

- **로그 수준**: 어떤 중요도 이상의 줄만 로그 파일에 남길지 정하는 값입니다. 에이전트 설정에서는 `Debug`, `Information`, `Warning`, `Error`이고, 포털은 같은 수준을 `DEBUG`, `INFO`, `WARN`, `ERROR`로 부릅니다.
- **로그 폴더**: `LogPath` 설정이 가리키는 파일이 있는 폴더입니다. 기본값은 `C:\ProgramData\PurpleXAgent\logs`입니다.
- **로그 파일 이름 틀**: `LogPath`의 파일 이름을 마지막 점 앞(앞부분)과 마지막 점부터(확장자)로 나눈 것입니다. 기본 `agent-.log`이면 앞부분은 `agent-`, 확장자는 `.log`입니다. 에이전트는 날마다 `agent-20261119.log`처럼 앞부분과 확장자 사이에 날짜를 넣은 파일을 씁니다(AGT-001 BR-31).
- **실시간 로그 전송**: 에이전트가 2초마다 로그 파일에 새로 쓰인 줄을 찾아 포털로 보내는 일입니다. 리눅스 `tail -f` 명령과 비슷합니다.
- **조각**: 큰 파일을 여러 메시지로 나눠 보낼 때 한 메시지에 담는 부분입니다. 한 조각은 원래 바이트로 1,572,864바이트(1.5MB, 1536×1024) 이하입니다.
- **Base64**: 바이트를 영문자, 숫자, `+`, `/`, `=`만으로 적는 방법입니다. JSON 글자에는 바이트를 그대로 넣을 수 없어서 씁니다. 3바이트가 4글자가 되므로 1.5MB 조각은 2,097,152글자가 됩니다.
- **Collector 노드**: 에이전트가 이벤트를 보내는 Collector 서버 한 대입니다. 포털은 노드마다 `id`, `ip`, `grpcPort`, `status`를 알려 줍니다.
- **REST 호출**: WebSocket과 별도로 보내는 일반 HTTP 요청입니다. 요청 하나에 응답 하나가 옵니다.

## 3. 동작 규칙

### 3.1 다섯 메시지에 함께 쓰는 규칙

이 절은 로그 메시지 다섯 가지가 함께 지키는 약속입니다. 봉투와 보내기 규칙은 PORTAL-001을 따르고, 여기서는 그 위에 더하는 것만 적습니다.

- BR-1: 에이전트는 `log_level_change`, `log_runtime`, `log_runtime_stop`, `log_file_list`, `log_file_download`를 받으면 PORTAL-001 BR-35의 자리에 붙은 처리로 처리합니다. 처리가 붙으면 이 다섯 메시지에 L17(아직 처리하지 않는 메시지 경고)이 더 남지 않습니다.
- BR-2: 에이전트는 다섯 메시지에 모두 응답합니다. 응답의 messageType은 요청과 같습니다(PORTAL-001 BR-31). 응답 payload의 첫 키는 늘 `header`이고, 값은 `{"success":<true 또는 false>,"message":"<글자>"}`입니다(FR-PORTAL-11).
  - 원본 제품은 `log_runtime_stop`과 `level`이 없는 `log_level_change`에 응답하지 않았습니다. 이 스펙은 PRD대로 모두 응답합니다.
- BR-3: `log_runtime_appended`는 에이전트가 포털로만 보내는 메시지입니다. 이 메시지는 응답이 아니므로 `header`가 없습니다. 포털이 이 이름의 메시지를 보내면 에이전트는 모르는 메시지로 다룹니다(PORTAL-001 BR-34·BR-36, 경고 L8).
- BR-4: 에이전트는 요청의 내용(PORTAL-001 BR-30의 data)에서 필드를 읽습니다. 내용이 JSON 객체가 아니면 모든 필드가 없는 것으로 봅니다. 필드 이름은 대소문자까지 그대로 비교합니다.
  - 예: `{"messageType":"log_level_change","data":{"level":"DEBUG"}}`와 `{"messageType":"log_level_change","level":"DEBUG"}`는 둘 다 수준 `DEBUG`를 요청합니다. `{"messageType":"log_level_change","data":"DEBUG"}`는 `level` 필드가 없는 요청입니다.
- BR-5: 응답에 값이 null인 필드를 넣지 않습니다(PORTAL-001 BR-27). 원본이 null을 보낸 자리에는 빈 배열 `[]`을 보냅니다.
- BR-6: 에이전트가 포털에서 받은 글자(수준 이름, 파일 이름, 노드 `id`)를 로그나 응답의 `message`에 넣을 때는 PORTAL-001 BR-41과 같이 다듬습니다. 제어 문자는 `\uXXXX`로 바꾸고, 256 코드 단위를 넘으면 잘라 `…`를 붙입니다.
- BR-7: 응답 `message`의 글자는 4.5절 표(R1~R10)가 정합니다. `<예외 형식>`은 예외 타입의 이름이고 `<예외 메시지>`는 예외의 메시지입니다.

### 3.2 로그 수준 바꾸기 (`log_level_change`)

운영자가 문제를 조사할 때 서비스를 다시 시작하지 않고 DEBUG 로그를 켜려고 쓰는 메시지입니다. DEBUG 로그는 양이 많아서 디스크가 거의 찼으면 막습니다.

- BR-8: 에이전트는 요청의 `level` 글자를 아래 표로 읽습니다. 대소문자는 가리지 않습니다(Q5).

  | 받은 글자 | 바꿀 수준 |
  | --- | --- |
  | `ERROR` | `Error` |
  | `WARN`, `WARNING` | `Warning` |
  | `INFO`, `INFORMATION` | `Information` |
  | `DEBUG` | `Debug` |

- BR-9: 에이전트는 수준을 포털 글자로 적을 때 `Debug`는 `DEBUG`, `Information`은 `INFO`, `Warning`은 `WARN`, `Error`는 `ERROR`로 적습니다.
- BR-10: 바꾸기에 성공하면 에이전트는 아래 payload로 응답합니다. 키 순서는 `header`, `previous`, `current`입니다.
  - `header`: `{"success":true,"message":""}`
  - `previous`: 바꾸기 전 수준의 포털 글자
  - `current`: 바꾼 뒤 수준의 포털 글자

  지금 수준과 같은 수준을 요청해도 성공이고, 이때 `previous`와 `current`는 같습니다.
- BR-11: 바꾸기를 거부하면 에이전트는 수준을 그대로 두고, `header.success`가 `false`이고 `previous`와 `current`가 모두 지금 수준인 payload로 응답합니다. 거부하는 경우와 `message`는 아래와 같습니다.

  | 경우 | `message` |
  | --- | --- |
  | `level` 필드가 없거나, 글자가 아니거나, 빈 글자 | R2 |
  | BR-8 표에 없는 글자(예: `TRACE`) | R1 |
  | DEBUG를 요청했는데 로그 드라이브 사용률이 기준 이상(BR-13) | R3 |

  거부하면 에이전트는 경고 L302를 남깁니다.
- BR-12: 새 수준은 응답을 보내기 전에 적용됩니다. 그래서 응답 뒤에 쓰이는 줄부터 새 수준을 따릅니다. 적용 범위는 AGT-001 BR-33과 같습니다.
  - 에이전트 범주는 새 수준 이상만 씁니다.
  - 프레임워크 범주(`Microsoft`, `System`으로 시작하는 범주)는 새 수준과 `Warning` 중 높은 쪽 이상만 씁니다.
  - 예: `DEBUG`로 바꾸면 에이전트의 `DBG` 줄은 쓰이고, 프레임워크의 `INF` 줄은 여전히 쓰이지 않습니다. `ERROR`로 바꾸면 프레임워크의 `WRN` 줄도 쓰이지 않습니다.
- BR-13: 에이전트는 `DEBUG`를 요청받으면 먼저 로그 폴더가 있는 드라이브의 사용률을 구합니다. 사용률은 (전체 − 남은 공간) ÷ 전체 × 100의 소수점 아래를 버린 정수입니다. 이 정수가 `LogDiskThresholdPercent`(기본 95) 이상이면 거부합니다(원본과 같음).
  - 드라이브 사용률은 PORTAL-001 BR-48의 `diskUsage`와 같은 계산 하나를 씁니다. 바라보는 폴더만 로그 폴더로 바꿉니다.
  - 예(기준 95): 사용률이 94.99%이면 정수 94라서 허용합니다. 95.0%이면 95라서 거부하고, `message`는 `디스크 사용률 95% >= 95%. DEBUG 전환이 차단되었습니다.`입니다.
  - `DEBUG`가 아닌 수준은 사용률을 보지 않습니다. 디스크가 찼을 때 로그를 줄이는 요청은 막지 않습니다.
- BR-14: 드라이브 사용률을 구하지 못하면 에이전트는 DEBUG 전환을 허용하고 경고 L303을 남깁니다(원본과 같음, Q3).
- BR-15: 수준을 바꾸면 에이전트는 정보 L301을 남깁니다. 이 줄은 바꾸기 전 수준과 바꾼 뒤 수준 중 하나라도 `Information` 이하이면 파일에 남습니다. 둘 다 `Warning` 이상이면 남지 않습니다.
  - 예: `INFO`에서 `ERROR`로 바꾸면 L301이 남습니다. `ERROR`에서 `WARN`으로 바꾸면 남지 않습니다.
- BR-16: 바꾼 수준은 메모리에만 있습니다. 서비스를 다시 시작하면 수준은 설정 `LogLevel`의 값으로 돌아갑니다(Q4).
- BR-17: 에이전트는 설정 키 `LogDiskThresholdPercent`를 읽습니다. 기본값은 `95`이고 허용은 `1~100`입니다. 허용 밖이면 PORTAL-001 BR-1과 같은 문구 `설정 오류: Agent:LogDiskThresholdPercent 값 '<값>'이(가) 올바르지 않습니다 (허용: 1~100)`를 남기고 시작하지 않습니다(종료 코드 1, Q2). Phase 7의 로그 정리도 이 키를 씁니다(FR-LOG-02).

### 3.3 최근 로그와 실시간 로그 (`log_runtime`, `log_runtime_appended`)

포털의 로그 보기 화면은 먼저 최근 줄을 받고, 그 뒤로 새로 쓰이는 줄을 계속 받습니다.

- BR-18: 에이전트는 요청의 `lines`로 돌려줄 줄 수를 정합니다(Q6).
  - `lines`가 없으면 200줄입니다(원본과 같음).
  - `lines`가 1 이상 5000 이하의 정수이면 그 수입니다.
  - 그 밖이면(글자, 소수, 0, 5001 등) R4로 실패 응답하고 실시간 전송을 시작하지 않습니다. 지금 돌던 실시간 전송은 그대로 둡니다.
- BR-19: 에이전트는 로그 폴더의 `.log` 로그 파일(BR-32) 가운데 이름이 가장 큰 파일을 "최근 파일"로 고릅니다. 이름은 대소문자를 가리지 않고 글자 순서로 비교합니다. 파일 이름에 날짜가 들어 있으므로 가장 최근 날짜의 파일이 뽑힙니다.
  - 예: `agent-20261118.log`, `agent-20261119.log`, `agent-20261120.log.gz`가 있으면 최근 파일은 `agent-20261119.log`입니다. 압축 파일은 고르지 않습니다.
- BR-20: 에이전트는 최근 파일의 끝에서 빈 줄이 아닌 줄을 최대 `lines`개 읽어, 파일에 있던 순서대로 응답합니다.
  - 응답 payload는 `{"header":{"success":true,"message":""},"lines":[<줄>, …]}`입니다.
  - 줄 끝의 `\r`은 지웁니다. 파일은 UTF-8로 읽고, UTF-8이 아닌 바이트는 U+FFFD로 바꿉니다.
  - 에이전트는 파일 전체를 메모리에 올리지 않고 끝에서부터 읽습니다. 다른 프로그램이 쓰는 중이어도 읽습니다.
- BR-21: 로그 파일이 하나도 없으면 에이전트는 `{"header":{"success":true,"message":"No log files found"},"lines":[]}`로 응답하고(R5, 원본과 같음) 실시간 전송을 시작하지 않습니다. 로그 폴더가 없을 때도 같습니다.
- BR-22: 파일을 읽다 오류가 나면 에이전트는 `success`가 `false`, `message`가 R10, `lines`가 `[]`인 응답을 보내고 경고 L308을 남깁니다. 실시간 전송은 시작하지 않습니다.
- BR-23: 성공 응답을 보낸 뒤 에이전트는 실시간 전송을 시작하고 정보 L305를 남깁니다. 시작 위치는 응답에 담은 마지막 줄 바로 뒤입니다. 그래서 응답에 담은 줄은 `log_runtime_appended`로 다시 오지 않습니다.
- BR-24: 실시간 전송은 2초마다 한 번 새 줄을 찾습니다(원본과 같음). 시간은 주입받은 시계로 셉니다.
  - 새 줄은 지난번 위치 뒤에 쓰인 **줄바꿈으로 끝난 줄**입니다. 줄바꿈이 아직 없는 마지막 글자는 다음 차례로 미룹니다. 줄이 반쯤 쓰인 순간에 읽어도 줄이 둘로 쪼개지지 않게 하려는 것입니다.
  - 빈 줄은 보내지 않고, 줄 끝의 `\r`은 지웁니다.
  - 새 줄이 있으면 `{"lines":[<줄>, …]}` payload로 `log_runtime_appended`를 한 번 보냅니다. 새 줄이 없으면 보내지 않습니다.
  - 한 차례에 새 줄이 100줄을 넘으면 가장 최근 100줄만 보냅니다(원본과 같음, Q7). 메시지 하나가 너무 커지지 않게 하려는 것입니다.
- BR-25: 최근 파일의 이름이 바뀌면(날짜가 바뀌어 새 파일이 생김) 에이전트는 이전 파일에 남은 줄을 먼저 읽고, 새 파일은 처음부터 읽습니다. 이전 파일에 줄바꿈 없이 남은 글자가 있으면 한 줄로 봅니다. 그 파일에는 더 쓰이지 않기 때문입니다. 두 파일의 줄은 한 차례로 모아 BR-24의 100줄 규칙을 따릅니다.
- BR-26: 파일 크기가 지난번 위치보다 작아지면 에이전트는 그 파일을 처음부터 다시 읽습니다.
- BR-27: 새 줄을 찾다가 오류가 나면 에이전트는 디버그 L307을 남기고 그 차례를 건너뜁니다. 실시간 전송은 계속됩니다.
- BR-28: 실시간 전송은 `log_runtime_appended`를 보낼 때마다 로그를 남기지 않습니다. 보낸 일을 로그에 적으면 그 줄이 다시 새 줄이 되어 끝없이 보내기 때문입니다. 로그를 남기는 때는 시작(L305), 멈춤(L306), 읽기 오류(L307)뿐입니다.
- BR-29: 실시간 전송은 언제나 하나만 돕니다. 아래 경우에 멈추고, 멈출 때 정보 L306을 남깁니다.

  | 경우 | L306의 원인 | 이어서 하는 일 |
  | --- | --- | --- |
  | `log_runtime_stop`을 받음 | `log_runtime_stop` | BR-30의 응답 |
  | 새 `log_runtime`이 성공함 | `새 log_runtime 요청` | 새 응답을 보낸 뒤 새 실시간 전송을 시작 |
  | 포털 연결이 끊김(PORTAL-001 BR-19) | `포털 연결 끊김` | 없음 |
  | 서비스가 멈추기 시작함(PORTAL-001 BR-56 1단계) | `서비스 멈춤` | 없음 |

  - 새 `log_runtime`이 실패하면(BR-18, BR-21, BR-22) 지금의 실시간 전송은 그대로 둡니다.
  - 멈춘 뒤에는 `log_runtime_appended`를 하나도 더 보내지 않습니다.
  - 다시 연결해도 실시간 전송을 저절로 다시 시작하지 않습니다. 포털이 `log_runtime`을 다시 보내야 합니다. 이것이 PORTAL-001 범위 밖 표의 "서비스 재연결 때 실시간 로그 전송을 멈추는 일"입니다.
- BR-30: `log_runtime_stop`을 받으면 에이전트는 실시간 전송을 멈추고 `{"header":{"success":true,"message":""}}`로 응답합니다. 돌던 실시간 전송이 없어도 같은 응답입니다.

### 3.4 로그 파일 목록 (`log_file_list`)

- BR-31: 에이전트는 로그 폴더 바로 아래의 로그 파일(BR-32)을 아래 payload로 응답합니다. 하위 폴더는 보지 않습니다.
  - `{"header":{"success":true,"message":""},"files":[{"fileName":"<이름>","fileDate":"<시각>","fileSize":<바이트>}, …]}`
  - `fileName`은 경로 없는 파일 이름입니다.
  - `fileDate`는 파일을 마지막으로 고친 시각을 UTC로 바꾸고 초 아래를 버린 `yyyy-MM-ddTHH:mm:ssZ`입니다.
  - `fileSize`는 바이트 수(정수)입니다.
  - 순서는 마지막으로 고친 시각이 늦은 파일이 먼저입니다(원본과 같음). 시각이 같으면 이름을 글자 순서의 거꾸로 둡니다.
  - 로그 파일이 없으면 `files`는 `[]`이고 `success`는 `true`입니다.
- BR-32: "로그 파일"은 로그 폴더 바로 아래에 있고, 이름이 아래 세 조건을 모두 만족하는 파일입니다. 비교는 대소문자를 가리지 않습니다.
  1. 로그 파일 이름 틀의 앞부분으로 시작합니다.
  2. 로그 파일 이름 틀의 확장자로 끝나거나(`.log` 파일), 확장자 뒤에 `.gz`가 붙은 글자로 끝납니다(압축 파일, Phase 7이 만듦).
  3. 앞부분과 끝 사이에 한 글자 이상이 있습니다.

  | `LogPath` 파일 이름 | 로그 파일인 이름 | 로그 파일이 아닌 이름 |
  | --- | --- | --- |
  | `agent-.log`(기본) | `agent-20261119.log`, `AGENT-20261119.LOG`, `agent-20261117.log.gz`, `agent-20261119_001.log` | `agent-.log`, `agent-1.logx`, `agent-1.log.zip`, `notes.txt`, `ldap-hook.log` |
  | `purplex-.txt` | `purplex-20261119.txt`, `purplex-20261119.txt.gz` | `agent-20261119.log` |

  - Windows 파일 찾기 패턴(`agent-*.log`)은 `agent-1.logx`도 찾으므로, 에이전트는 이름을 위 조건으로 다시 확인합니다.
- BR-33: 로그 폴더가 없으면 에이전트는 `success`가 `false`, `message`가 R6(`Log directory not found`), `files`가 `[]`인 응답을 보냅니다(원본과 같음).
- BR-34: 목록을 만들다 오류가 나면 에이전트는 `success`가 `false`, `message`가 R10, `files`가 `[]`인 응답을 보내고 경고 L308을 남깁니다. 목록을 보내면 정보 L309를 남깁니다.

### 3.5 로그 파일 내려받기 (`log_file_download`)

포털은 파일 이름을 보내고, 에이전트는 그 파일을 조각으로 나눠 보냅니다. 파일 이름은 포털에서 온 글자이므로, 에이전트는 로그 폴더 밖의 파일을 읽지 않도록 이름을 엄격히 검사합니다.

- BR-35: 에이전트는 요청의 `fileName` 필드만 읽습니다. 원본이 받던 소문자 `filename`은 받지 않습니다(Q10).
- BR-36: 에이전트는 `fileName`을 아래 순서로 검사합니다. 처음 걸린 줄에서 멈추고, 그 줄의 R 문구로 실패 응답합니다(BR-41).

  | 순서 | 거부하는 경우 | 응답 `message` |
  | --- | --- | --- |
  | 1 | 필드가 없음, 글자가 아님, 빈 글자 | R7 `fileName is required` |
  | 2 | 경로 구분 문자(`\`, `/`), 드라이브·스트림 구분 문자(`:`), 제어 문자가 있음. 또는 `.`이나 `..` 그 자체. 또는 255글자를 넘음 | R8 `Invalid path: <fileName>` |
  | 3 | 로그 파일 이름(BR-32)이 아님 | R8 `Invalid path: <fileName>` |
  | 4 | 로그 폴더와 이름을 합친 전체 경로의 부모 폴더가 로그 폴더와 같지 않음 | R8 `Invalid path: <fileName>` |
  | 5 | 그 파일이 없음 | R9 `File not found: <fileName>` |

  - 1~4는 파일 시스템을 건드리지 않는 순수 검사입니다. 4는 2·3을 통과한 이름에서 일어나지 않아야 하지만, 이름 처리에 빈틈이 있어도 폴더 밖을 읽지 않게 하려고 한 번 더 확인합니다.
  - 원본은 전체 경로가 로그 폴더 글자로 "시작하는지"만 봤습니다. 그래서 `C:\ProgramData\…\logs2\x.log`처럼 이름이 로그 폴더로 시작하는 옆 폴더를 막지 못했습니다. 이 스펙은 부모 폴더가 같은지 봅니다.
  - 예: `../appsettings.json`, `..\..\Windows\win.ini`, `C:\Windows\win.ini`, `sub\agent-20261119.log`, `agent-20261119.log:secret`은 2에서 거부합니다. `appsettings.json`은 3에서 거부합니다.
- BR-37: 에이전트는 요청을 받은 순간 파일을 한 번 열어 보낼 바이트를 모두 읽고, 그 바이트만 조각으로 보냅니다. 보내는 동안 파일에 줄이 더 쓰여도 그 줄은 보내지 않습니다. 다른 프로그램이 쓰는 중인 파일도 읽습니다.
- BR-38: 보낼 바이트의 상한은 10,485,760바이트(10MB)입니다(원본과 같음, Q9).
  - `.log` 파일이 상한보다 크면 파일의 마지막 10,485,760바이트만 보냅니다. 최근 로그가 더 중요하기 때문입니다. 응답 `message`는 `""` 그대로입니다.
  - 압축 파일(`.gz`)이 상한보다 크면 보내지 않고 R11로 실패 응답합니다. 압축 파일의 끝부분만으로는 풀 수 없기 때문입니다.
- BR-39: 에이전트는 보낼 바이트를 앞에서부터 1,572,864바이트씩 잘라 조각을 만듭니다.
  - 조각 수 `totalChunks`는 바이트 수를 1,572,864로 나눠 올림한 값이고, 바이트가 0개이면 1입니다.
  - 마지막 조각만 1,572,864바이트보다 작을 수 있습니다.
  - 각 조각의 바이트를 Base64(줄바꿈 없음, 끝 `=` 채움 있음)로 적은 글자가 `chunkData`입니다. 빈 파일의 조각 하나는 `chunkData`가 `""`입니다.

  | 보낼 바이트 | `totalChunks` | 마지막 조각의 바이트 |
  | --- | --- | --- |
  | 0 | 1 | 0 |
  | 1 | 1 | 1 |
  | 1,572,864 | 1 | 1,572,864 |
  | 1,572,865 | 2 | 1 |
  | 3,145,728 | 2 | 1,572,864 |
  | 10,485,760 | 7 | 1,048,576 |

- BR-40: 에이전트는 조각마다 `log_file_download` 메시지를 하나씩, `chunkIndex` 0부터 1씩 늘려 차례대로 보냅니다. payload의 키 순서는 `header`, `chunkIndex`, `totalChunks`, `chunkData`이고, `header`는 `{"success":true,"message":""}`입니다.
  - `chunkIndex`는 0부터 시작하는 조각 번호이고, `totalChunks`는 모든 조각 메시지에서 같은 값입니다. 포털은 `chunkIndex`가 `totalChunks - 1`인 조각을 받으면 끝난 것으로 알 수 있습니다.
  - 포털은 모든 조각의 `chunkData`를 Base64로 풀어 `chunkIndex` 순서로 이어 붙이면 보낼 바이트(BR-37·BR-38)를 그대로 얻습니다.
  - 조각 사이에 heartbeat나 `log_runtime_appended`가 끼어 나갈 수 있습니다(PORTAL-001 BR-38은 메시지 단위로만 하나씩 보냄). 그래도 조각끼리의 순서는 바뀌지 않습니다.
  - 조각을 다 보낼 때까지 다음 포털 메시지는 처리하지 않습니다(PORTAL-001 BR-40).
- BR-41: 실패 응답은 `{"header":{"success":false,"message":"<R 문구>"},"chunkIndex":0,"totalChunks":0}` 하나입니다. `chunkData`는 넣지 않습니다(원본과 같음). 실패하면 에이전트는 경고 L310을 남깁니다. 파일을 읽다 오류가 나면 `message`는 R10이고 L308을 남깁니다.
- BR-42: 조각을 보내기 시작하면 에이전트는 정보 L311을 남깁니다. 다 보내면 따로 로그를 남기지 않습니다.
- BR-43: 조각을 보내는 중에 연결이 끊기거나 서비스가 멈추기 시작하면 에이전트는 남은 조각을 보내지 않고 경고 L312를 남깁니다. 다시 연결한 뒤에도 남은 조각을 이어 보내지 않습니다. 포털이 다시 요청해야 합니다.

### 3.6 Collector 목록 (`GET /api/cluster/collectors/running`)

Phase 6에서 에이전트는 이벤트를 Collector 서버로 보냅니다. 서버 주소를 설치 때 적지 않아도 되도록, 에이전트는 포털에 "지금 실행 중인 Collector가 어디 있는지" 묻습니다. 이 스펙은 묻고 읽는 부분까지만 만듭니다.

- BR-44: 에이전트는 Collector 목록을 아래 REST 요청으로 묻습니다(FR-PORTAL-13).
  - 방법: `GET`
  - 주소: 기준 주소(PORTAL-001 BR-16, `ServerPortalUrl`에서 끝의 `/`를 지운 글자) 뒤에 `/api/cluster/collectors/running`
  - 헤더: 토큰이 있으면 `Authorization: Bearer <토큰>`(PORTAL-001 BR-9), 그리고 `Accept: application/json`

  | `ServerPortalUrl` | 요청 주소 |
  | --- | --- |
  | `https://mgmt-server:443` | `https://mgmt-server:443/api/cluster/collectors/running` |
  | `http://10.0.0.9:18080/` | `http://10.0.0.9:18080/api/cluster/collectors/running` |
  | `https://portal.example/purplex` | `https://portal.example/purplex/api/cluster/collectors/running` |

- BR-45: 이 요청은 포털 TLS 규칙을 따릅니다. 주소가 `https://`이면 PORTAL-001 BR-13(인증서 검증 세 갈래)과 BR-14(CA 파일을 시도마다 읽음)를 쓰고, `http://`이면 검증하지 않습니다. 설정은 `PortalTls`, `PortalInsecureSkipVerify`, `TlsCaCertPath`입니다. Collector용 gRPC TLS 설정(Phase 6의 `GrpcTls` 등)은 쓰지 않습니다.
  - 원본은 이 요청에 Collector용 `GrpcTls` 설정을 썼습니다. PRD는 포털 설정을 쓰라고 정했습니다(FR-PORTAL-13).
- BR-46: 요청 하나는 5,000ms 안에 응답 본문까지 받아야 합니다(원본과 같음). 응답 본문은 1,048,576바이트(1MB)를 넘으면 읽기를 멈추고 실패로 다룹니다(Q13).
- BR-47: 아래 경우는 요청 실패입니다. 에이전트는 경고 L314를 남깁니다. `<원인>`은 아래와 같습니다.

  | 경우 | 원인 글자 |
  | --- | --- |
  | 응답 코드가 200~299가 아님 | `HTTP <코드>`. 401이면 `HTTP 401 (포털 토큰을 확인하세요)` |
  | 5,000ms를 넘김 | `시간 초과 (5000ms)` |
  | CA 파일을 읽지 못함 | PORTAL-001 BR-14의 글자 |
  | 본문이 1MB를 넘음 | `응답이 상한 1048576바이트를 넘음` |
  | 본문이 JSON이 아니거나, JSON이지만 배열이 아님 | `응답이 JSON 배열이 아님` |
  | 그 밖의 오류 | `<예외 형식>: <예외 메시지>` |

- BR-48: 응답 본문은 노드 객체의 JSON 배열입니다. 에이전트는 배열의 노드를 앞에서부터 하나씩 아래 순서로 봅니다. 필드 이름은 대소문자까지 그대로 비교합니다(Q12).
  1. 노드가 JSON 객체가 아니면 건너뛰고 경고 L317(원인 `객체가 아님`)을 남깁니다.
  2. `status`가 없거나, null이거나, 글자가 아니면 건너뛰고 경고 L316을 남깁니다(FR-PORTAL-13의 "상태 값이 빠져 있으면").
  3. `status`가 `RUNNING`이 아니면(대소문자 무관) 조용히 건너뜁니다. 예: `STOPPED`, `STARTING`.
  4. `ip`가 없거나, 글자가 아니거나, 공백만 있으면 건너뛰고 경고 L317(원인 `ip 없음`)을 남깁니다.
  5. `grpcPort`가 1~65535의 정수가 아니면 건너뛰고 경고 L317(원인 `grpcPort가 1~65535 정수가 아님`)을 남깁니다.
  6. 위를 모두 통과하면 실행 중인 노드입니다. 에이전트는 `id`(글자가 아니거나 없으면 `""`), `ip`(앞뒤 공백을 지운 글자), `grpcPort`를 남깁니다.

  노드의 다른 필드는 보지 않습니다. 포털이 필드를 더해도 안전합니다(FR-PORTAL-14).
- BR-49: 실행 중인 노드가 하나도 없으면(빈 배열 포함) 에이전트는 경고 L315를 남깁니다. 하나 이상이면 정보 L313을 남깁니다.
  - 예: `[{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":"RUNNING"},{"id":"c2","ip":"10.0.80.12","grpcPort":3030}]`이면 `c2`에서 L316을 남기고, 실행 중인 노드는 `c1` 하나입니다. L313은 `Collector 목록을 받았습니다: 실행 중 1개 (10.0.80.11:3030)`입니다.
- BR-50: 경고 L316과 L317은 한 번 묻는 동안 노드마다 하나씩 남깁니다. 노드가 아무리 많아도 한 번 묻는 동안 L316과 L317을 합쳐 20줄까지만 남기고, 넘는 수는 L315나 L313 줄 끝의 `(건너뛴 노드 <n>개)`로만 알립니다.
- BR-51: Collector 목록 묻기는 서비스 모드에서만 합니다(PORTAL-001 BR-60). 시작 순서는 PORTAL-001 BR-62의 3단계(포털 연결을 배경에서 시작) 바로 뒤입니다. 에이전트는 그때 배경에서 한 번 묻고, 서비스 시작은 그 결과를 기다리지 않습니다(Q11).
  - 이 요청은 WebSocket 연결이나 `register`를 기다리지 않습니다. REST와 WebSocket은 서로 다른 연결이라, WebSocket이 실패해도 목록은 받을 수 있게 하려는 것입니다.
  - 실패해도 Phase 5에서는 다시 묻지 않았습니다. 주기적으로 다시 묻기(`ClusterDiscoveryIntervalSec`, 기본 10초)는 COLL-001 BR-35가 정합니다. 시작 때의 이 한 번은 그대로 두고, 그 뒤 앞의 묻기가 끝난 때부터 주기마다 다시 묻습니다. 묻기 한 번의 로그(L313~L317 포함)가 바로 앞 묻기와 글자까지 같으면 남기지 않습니다(COLL-001 BR-39). 시작 때의 첫 묻기는 늘 로그를 남깁니다.
- BR-52: 목록 묻기가 실패하거나 실행 중인 노드가 없어도 LDAP·RPC 보호, 포털 연결, 서비스 상태에는 아무 영향이 없습니다. 상태 사유도 켜지 않습니다. Collector 연결 사유는 Phase 6의 몫입니다.
- BR-53: 서비스가 멈추기 시작하면 진행 중인 목록 요청을 취소합니다. 취소는 로그를 남기지 않습니다.
- BR-62: 에이전트는 가장 최근에 받은 실행 중인 노드 목록(BR-48 6단계의 순서 그대로)을 메모리에 둡니다. 실패하면 목록은 비어 있습니다. 이 목록을 설정 파일에 쓰지 않습니다(설정 키 `ServerGrpcUrls`는 두지 않음, COLL-001 BR-76). Collector 전송은 이 목록과 따로 "찾은 목록"(마지막으로 성공한 목록)을 두고 그 목록으로 gRPC 주소를 만듭니다. 포털 묻기가 실패해도 찾은 목록은 비우지 않습니다(COLL-001 BR-36~BR-38).

### 3.7 비밀과 시험

- BR-54: 포털 토큰 값은 이 스펙이 더하는 어떤 출력에도 들어가지 않습니다. 로그(L301~L317), 응답 `message`, `log_runtime`·`log_runtime_appended`의 줄, 내려받는 파일, REST 실패 원인이 모두 해당합니다(PORTAL-001 BR-10, FR-LOG-05). 토큰은 로그 파일에 처음부터 쓰이지 않으므로, 로그 파일을 보내는 기능으로도 새지 않습니다.
- BR-55: unit 등급(`@unit`, `@feature`) 시험은 실제 네트워크를 쓰지 않습니다. PORTAL-001 BR-64의 가짜에 더해 아래를 씁니다.
  - 임시 폴더: 로그 폴더를 임시 폴더로 두고 실제 파일을 씁니다. 임시 파일은 외부 시스템이 아닙니다(HAR-002).
  - 메모리 REST 모의 포털: HTTP 요청을 네트워크로 보내지 않고 메모리에서 받아, 테스트가 정한 응답 코드·본문·지연을 돌려줍니다. 받은 주소와 헤더를 기록합니다.
  - 가짜 드라이브 사용률 원천: 사용률 또는 실패를 테스트가 정합니다.
- BR-56: 루프백 모의 포털(`127.0.0.1`의 실제 HTTP·WebSocket 서버) 시험은 integration 등급이고 `portal.mockLoopback`이 `true`일 때만 돕니다. 실제 포털 시험은 `portal.url`이 있을 때만 돕니다(PORTAL-001 BR-65·BR-66, 4.6절의 값을 그대로 씀). 실제 포털과 테스트 DC로 하는 확인은 `@manual`입니다.
- BR-57: 에이전트가 보내는 로그 메시지와 포털이 보내는 요청의 글자는 `contracts/portal-ws/`의 예시 파일과 바이트까지 같아야 합니다(4.2절). Collector 응답 예시는 `contracts/portal-rest/`에 둡니다(4.3절). 포털 쪽 코드가 이 저장소에 없으므로 시나리오 태그는 `@unit @csharp`입니다(PORTAL-001 BR-69와 같은 방식).

## 4. 경계 계약

### 4.1 계약 목록

| 계약 | 쓰는 쪽 | 읽는 쪽 | 변경 |
| --- | --- | --- | --- |
| 로그 메시지 다섯 가지의 응답과 `log_runtime_appended` | 에이전트 Core(`purplex-agent/src/Purplex.Agent.Core/`, 새 코드). 보내기는 PORTAL-001의 WebSocket 어댑터(`purplex-agent/src/Purplex.Agent.Communication/`) | 포털(저장소 밖). 예시 `contracts/portal-ws/`를 `Purplex.Agent.Core.Tests`가 읽음 | 새로 생김. 4.2절 |
| 로그 메시지 다섯 가지의 요청 | 포털 | 에이전트 Core의 요청 읽기 | 새로 생김. BR-4, BR-8, BR-18, BR-35 |
| Collector 목록 REST 응답 | 포털 | 에이전트 Core의 응답 읽기, Communication의 REST 어댑터 | 새로 생김. 4.3절 |
| 설정 키 `LogDiskThresholdPercent` | 운영자·설치 프로그램(`appsettings.override.json`) | 에이전트 Core 설정 읽기(`purplex-agent/src/Purplex.Agent.Core/Settings/`) | 새로 생김. BR-17 |
| 로그 파일 이름 틀과 폴더 | 에이전트 Service의 로그 쓰기(`purplex-agent/src/Purplex.Agent.Service/Logging/`, AGT-001 4.5절) | 이 스펙의 목록·최근 파일·내려받기(Infrastructure 새 코드) | 바뀌지 않음. 읽는 쪽이 새로 생김 |
| 로그 L301~L317, 응답 문구 R1~R11 | 에이전트 | 운영자, 포털 화면 | 새로 생김. 4.4절, 4.5절 |

- 공유 메모리, 이벤트 파이프 NDJSON, `purplex-rules.dll` C 함수, `injection` 출력은 바뀌지 않습니다.
- PORTAL-001의 `message-types.tsv`와 `legacy-types.txt`는 바뀌지 않습니다.

### 4.2 `contracts/portal-ws/`에 더할 예시 파일

형식과 비교 방법은 PORTAL-001 4.2절과 같습니다. 파일 하나에 메시지 하나, UTF-8(BOM 없음), 줄 끝 LF, 끝에 줄바꿈 하나입니다. 봉투 값은 `agentId` `DC01`, `agentIp` `10.0.70.5`입니다. 한글과 `+`, `<`, `>` 같은 글자는 PORTAL-001 BR-27대로 `\uXXXX`로 적힙니다.

| 파일 | 내용 |
| --- | --- |
| `log-level-change.portal.json` | `{"messageType":"log_level_change","data":{"level":"DEBUG"}}` |
| `log-level-change.agent.json` | `{"messageType":"log_level_change","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":""},"previous":"INFO","current":"DEBUG"}}` |
| `log-level-change-disk.agent.json` | 위와 같고 `header`가 `{"success":false,"message":"디스크 사용률 96% >= 95%. DEBUG 전환이 차단되었습니다."}`, `current`가 `INFO` |
| `log-runtime.portal.json` | `{"messageType":"log_runtime","data":{"lines":2}}` |
| `log-runtime.agent.json` | `{"messageType":"log_runtime","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":""},"lines":["2026-11-19 10:00:00.123 +09:00 [INF] line-1","2026-11-19 10:00:01.456 +09:00 [WRN] line-2"]}}` |
| `log-runtime-empty.agent.json` | `{"messageType":"log_runtime","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":"No log files found"},"lines":[]}}` |
| `log-runtime-appended.agent.json` | `{"messageType":"log_runtime_appended","agentId":"DC01","agentIp":"10.0.70.5","payload":{"lines":["2026-11-19 10:00:02.789 +09:00 [INF] line-3"]}}` |
| `log-runtime-stop.portal.json` | `{"messageType":"log_runtime_stop"}` |
| `log-runtime-stop.agent.json` | `{"messageType":"log_runtime_stop","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":""}}}` |
| `log-file-list.portal.json` | `{"messageType":"log_file_list"}` |
| `log-file-list.agent.json` | `{"messageType":"log_file_list","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":""},"files":[{"fileName":"agent-20261119.log","fileDate":"2026-11-19T01:02:03Z","fileSize":2048},{"fileName":"agent-20261112.log.gz","fileDate":"2026-11-12T15:00:00Z","fileSize":512}]}}` |
| `log-file-download.portal.json` | `{"messageType":"log_file_download","data":{"fileName":"agent-20261119.log"}}` |
| `log-file-download-chunk.agent.json` | `{"messageType":"log_file_download","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":true,"message":""},"chunkIndex":0,"totalChunks":1,"chunkData":"bGluZS0xCg=="}}` (`chunkData`는 바이트 `line-1\n`) |
| `log-file-download-error.agent.json` | `{"messageType":"log_file_download","agentId":"DC01","agentIp":"10.0.70.5","payload":{"header":{"success":false,"message":"Invalid path: ../appsettings.json"},"chunkIndex":0,"totalChunks":0}}` |

- `.agent.json`은 에이전트가 쓰는 쪽의 기대값이고, `.portal.json`은 에이전트가 읽는 쪽의 입력입니다.
- `log-runtime.agent.json`의 줄은 AGT-001 4.5절의 줄 형식을 따른 시험용 값입니다.
- 이 파일을 바꾸는 것은 포털과의 계약 변경입니다(PORTAL-001 4.2절 마지막 항목).

### 4.3 `contracts/portal-rest/` Collector 응답 예시

Collector 목록 REST 응답의 예시를 둡니다. 이 폴더는 PORTAL-002의 규칙 미리 받기 응답 예시와 함께 씁니다(Q14).

| 파일 | 내용 | 읽은 결과 |
| --- | --- | --- |
| `collectors-running.portal.json` | `[{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":"RUNNING"},{"id":"c2","ip":"10.0.80.12","grpcPort":3030,"status":"RUNNING"}]` | 실행 중 2개, 경고 없음 |
| `collectors-mixed.portal.json` | `[{"id":"c1","ip":"10.0.80.11","grpcPort":3030,"status":"RUNNING"},{"id":"c2","ip":"10.0.80.12","grpcPort":3030},{"id":"c3","ip":"10.0.80.13","grpcPort":3030,"status":"STOPPED"}]` | 실행 중 1개(`c1`), L316 하나(`c2`) |
| `collectors-none.portal.json` | `[]` | 실행 중 0개, L315 |

### 4.4 로그 문구 (글자 그대로)

번호는 PORTAL-001(L1~L21)과 PORTAL-002의 번호와 겹치지 않게 L301부터 씁니다. `<수준>`은 BR-9의 포털 글자이고, `<fileName>`, `<level>`, `<id>`는 BR-6으로 다듬은 글자입니다.

| ID | 수준 | 문구 |
| --- | --- | --- |
| L301 | 정보 | `로그 수준을 바꿨습니다: <이전 수준> -> <새 수준>` |
| L302 | 경고 | `로그 수준 변경 요청을 거부했습니다: <응답 message>` |
| L303 | 경고 | `로그 드라이브 사용률을 구하지 못해 DEBUG 전환을 허용합니다: <예외 형식>` |
| L305 | 정보 | `실시간 로그 전송을 시작합니다: <파일 이름> (최근 <n>줄 보냄)` |
| L306 | 정보 | `실시간 로그 전송을 멈췄습니다: <원인>` |
| L307 | 디버그 | `실시간 로그를 읽지 못했습니다: <예외 형식>: <예외 메시지>` |
| L308 | 경고 | `로그 파일을 읽지 못했습니다 (<messageType>): <예외 형식>: <예외 메시지>` |
| L309 | 정보 | `로그 파일 목록을 보냈습니다: <n>개` |
| L310 | 경고 | `로그 파일 내려받기 요청을 거부했습니다: <응답 message>` |
| L311 | 정보 | `로그 파일을 보냅니다: <fileName> (<보낼 바이트>바이트, 조각 <totalChunks>개)` |
| L312 | 경고 | `로그 파일 보내기를 멈췄습니다: <fileName> (조각 <보낸 수>/<totalChunks>개 보냄, <원인>)` |
| L313 | 정보 | `Collector 목록을 받았습니다: 실행 중 <k>개 (<ip>:<grpcPort>, …)` |
| L314 | 경고 | `포털에서 Collector 목록을 받지 못했습니다: <원인>` |
| L315 | 경고 | `실행 중(RUNNING)인 Collector가 없습니다 (받은 노드 <n>개)` |
| L316 | 경고 | `상태 값이 없는 Collector 노드를 건너뜁니다: <i>번째 노드 (id <id>)` |
| L317 | 경고 | `형식이 잘못된 Collector 노드를 건너뜁니다: <i>번째 노드 (id <id>): <원인>` |

- L304는 쓰지 않는 번호입니다(L302가 수준 거부를 모두 다룸).
- L306의 `<원인>`은 BR-29 표의 글자입니다. L312의 `<원인>`은 `포털 연결 끊김` 또는 `서비스 멈춤`입니다.
- L313의 괄호 안은 노드를 응답 순서대로 `, `로 이은 글자입니다. BR-50으로 건너뛴 노드가 있으면 L313·L315 끝에 ` (건너뛴 노드 <n>개)`가 붙습니다.
- L316·L317의 `<i>`는 배열 안에서 1부터 센 위치이고, `<id>`는 `id`가 글자가 아니면 `""`입니다.

### 4.5 응답 `message` 문구 (글자 그대로)

`header.message`에 들어가는 글자입니다. "원본과 같음"인 문구는 포털이 이미 그 글자를 알고 있을 수 있어 바꾸지 않습니다.

| ID | 메시지 | 문구 | 출처 |
| --- | --- | --- | --- |
| R1 | `log_level_change` | `허용되지 않는 레벨: <level>. ERROR, WARN, INFO, DEBUG만 사용 가능합니다.` | 원본과 같음 |
| R2 | `log_level_change` | `level 필드가 없습니다. ERROR, WARN, INFO, DEBUG만 사용 가능합니다.` | 새로 정함 |
| R3 | `log_level_change` | `디스크 사용률 <정수>% >= <LogDiskThresholdPercent>%. DEBUG 전환이 차단되었습니다.` | 원본과 같음 |
| R4 | `log_runtime` | `lines는 1~5000 사이의 정수여야 합니다` | 새로 정함 |
| R5 | `log_runtime` | `No log files found` (`success`는 `true`) | 원본과 같음 |
| R6 | `log_file_list` | `Log directory not found` | 원본과 같음 |
| R7 | `log_file_download` | `fileName is required` | 원본과 같음 |
| R8 | `log_file_download` | `Invalid path: <fileName>` | 원본과 같음 |
| R9 | `log_file_download` | `File not found: <fileName>` | 원본과 같음 |
| R10 | `log_runtime`, `log_file_list`, `log_file_download` | `<예외 형식>: <예외 메시지>` | 원본은 `<예외 메시지>`만. 형식을 앞에 더함 |
| R11 | `log_file_download` | `File too large: <fileName> (<바이트> bytes, limit 10485760)` | 새로 정함 |

### 4.6 설정 키

| 키 | 기본값 | 허용 | 뜻 |
| --- | --- | --- | --- |
| `LogDiskThresholdPercent` | `95` | `1~100` | 로그 드라이브 사용률이 이 값 이상이면 DEBUG 전환을 막습니다. Phase 7의 로그 정리도 씁니다 |

- `EnableLogStreaming`은 더하지 않습니다(Q1). 설정 파일에 있으면 지금처럼 모르는 키 경고만 남습니다.
- `ClusterDiscoveryIntervalSec`은 Phase 6이 더합니다.

## 5. 비기능·안전

- **안전 방향**: 이 스펙이 정하는 안전 방향은 아래와 같습니다. 모두 8절의 "사람 확인 권장" 대상입니다.
  - 드라이브 사용률을 구하지 못하면 DEBUG 전환을 허용합니다(BR-14). 디스크가 찰 위험보다 조사할 수 없는 위험을 더 크게 봤습니다.
  - 내려받기는 로그 폴더 바로 아래의 로그 파일만 엽니다(BR-36). 원본보다 엄격해서, 원본에서는 받을 수 있던 다른 이름의 파일(예: 같은 폴더의 `appsettings.json`)을 받을 수 없습니다.
  - `.log` 파일이 10MB를 넘으면 끝 10MB만 보내고 그 사실을 응답에 적지 않습니다(BR-38). 원본과 같습니다.
  - 실시간 전송은 한 차례에 100줄을 넘는 줄을 버립니다(BR-24). 원본과 같습니다.
  - Collector 목록을 받지 못해도 보호와 서비스는 그대로입니다(BR-52).
- **비밀**: BR-54. 포털이 보내는 파일 이름과 수준 이름은 BR-6으로 다듬어 로그에 넣으므로 로그 줄을 꾸며 넣을 수 없습니다.
- **남는 위험**: 로그 폴더 안의 파일이 심볼릭 링크(다른 파일을 가리키는 바로가기 파일)이면 에이전트는 링크가 가리키는 파일을 읽습니다. 로그 폴더는 SYSTEM과 Administrators만 쓸 수 있는 `C:\ProgramData\PurpleXAgent` 아래라서, 이 링크를 만들 수 있는 사람은 이미 관리자입니다. 운영자가 `LogPath`를 다른 폴더로 바꿀 때는 그 폴더의 권한을 같게 해야 합니다(10절 운영 문서).
- **성능**: 실시간 전송은 2초마다 파일 끝을 한 번 확인합니다. 최근 줄은 끝에서부터 읽어 파일 크기와 관계없이 메모리를 적게 씁니다. 내려받기는 많아야 10MB를 메모리에 올립니다. 조각을 보내는 동안 다른 포털 메시지는 기다리며, 10MB는 조각 7개입니다.
- **동시성**: 시나리오로 확인하는 동시성은 두 가지입니다. 실시간 전송이 하나만 도는 것(BR-29)과, 조각 사이에 다른 메시지가 끼어도 조각 순서가 유지되는 것(BR-40)입니다. 받은 메시지는 PORTAL-001 BR-40대로 하나씩 처리하므로, `log_runtime` 두 개가 같은 순간에 처리되는 일은 없습니다.
- **구조 제한**: 새 코드는 R1~R3(300줄, 파라미터 3개, 주석 70%)와 A1~A12를 지킵니다. 새 NuGet과 새 C# 프로젝트는 없습니다. 실행 중 수준 바꾸기는 이미 쓰는 Serilog의 기능으로 합니다.

## 6. 수락 기준

- AC-1: `log_level_change`가 BR-8 표의 글자를 받아 수준을 바꾸고, `previous`·`current`로 응답하며, 응답 뒤의 줄부터 새 수준과 프레임워크 범주 규칙을 따르고, 다시 시작하면 설정 값으로 돌아갑니다 → S-01, S-02, S-03, S-04, S-11
- AC-2: 잘못된 수준과 `level` 없음은 R1·R2로 거부하고 수준을 그대로 둡니다 → S-05, S-06
- AC-3: DEBUG 전환은 로그 드라이브 사용률 정수가 `LogDiskThresholdPercent` 이상이면 R3로 거부하고, 사용률을 구하지 못하면 허용하고 경고합니다 → S-07, S-08, S-09
- AC-4: L301은 바꾸기 전이나 뒤 수준 중 하나라도 정보 수준을 남길 때만 파일에 있습니다 → S-10
- AC-5: `LogDiskThresholdPercent`의 기본값은 95이고 허용 밖이면 정해진 오류로 시작하지 않습니다 → S-12
- AC-6: `log_runtime`이 최근 `.log` 파일의 끝에서 빈 줄을 뺀 `lines`개를 순서대로 돌려주고, `lines` 범위 밖은 R4, 파일 없음은 R5, 읽기 오류는 R10입니다 → S-13, S-14, S-15, S-16, S-17, S-18
- AC-7: 실시간 전송은 2초마다 줄바꿈으로 끝난 새 줄만 보내고, 100줄을 넘으면 최근 100줄, 파일이 바뀌거나 줄면 BR-25·BR-26대로 읽으며, 보낼 때마다 로그를 남기지 않습니다 → S-19, S-20, S-21, S-22
- AC-8: 실시간 전송은 하나만 돌고, `log_runtime_stop`(응답 있음), 새 `log_runtime`, 연결 끊김, 서비스 멈춤에서 멈추며, 다시 연결해도 저절로 시작하지 않습니다 → S-23, S-24, S-25, S-26, S-27
- AC-9: `log_file_list`가 로그 파일만 정해진 필드·형식·순서로 돌려주고, 폴더가 없으면 R6입니다 → S-28, S-29, S-30, S-31, S-32
- AC-10: `log_file_download`는 BR-36의 검사로 로그 폴더 밖이나 로그 파일이 아닌 이름을 R8로 거부하고, 없는 파일은 R9입니다 → S-33, S-37, S-38
- AC-11: 조각은 1,572,864바이트 단위, `totalChunks`는 올림(빈 파일 1), `chunkIndex`는 0부터 차례로이고, 풀어 이으면 요청 순간의 바이트(많아야 끝 10MB)와 같으며, 10MB를 넘는 압축 파일은 R11입니다 → S-34, S-35, S-36, S-39, S-40, S-42
- AC-12: 조각을 보내다 연결이 끊기거나 서비스가 멈추면 남은 조각을 보내지 않고 다시 보내지도 않습니다 → S-41
- AC-13: 다섯 메시지의 응답은 요청과 같은 messageType과 `header`로 시작하고, 예시 파일과 바이트까지 같으며, 처리가 붙은 뒤 L17이 없고, 포털이 보낸 `log_runtime_appended`는 모르는 메시지입니다 → S-43, S-44, S-45, S-46
- AC-14: Collector 목록 요청이 BR-44의 주소·헤더로 나가고, 포털 TLS 규칙을 따르며, 5초 시간 제한과 실패 원인이 BR-47대로입니다 → S-49, S-50, S-51, S-52, S-56
- AC-15: Collector 응답에서 실행 중인 노드만 남기고, 상태 값이 없거나 형식이 잘못된 노드는 경고하고 건너뛰며, 실행 중인 노드가 없으면 경고합니다 → S-47, S-48, S-57
- AC-16: Collector 목록은 서비스 시작 때 배경에서 한 번 묻고, WebSocket을 기다리지 않으며, 실패해도 보호와 서비스 상태에 영향이 없습니다 → S-53, S-54, S-55
- AC-17: 토큰 값은 로그 파일, 보낸 메시지, 응답, REST 실패 원인 어디에도 없습니다 → S-58
- AC-18: 실제 포털과 루프백 모의 포털에서 로그 메시지와 Collector 목록이 동작합니다 → S-56, S-57, S-59, S-60, S-61, S-62, S-63

## 7. 영향 경계와 담당

| 경계 | 담당 | 테스트 프로젝트 |
| --- | --- | --- |
| Core: 수준 글자 읽기와 포털 글자(BR-8·BR-9), DEBUG 거부 판단(BR-13), 다섯 요청 읽기와 응답 만들기(BR-2~BR-6, BR-10·BR-11, BR-18, BR-20~BR-22, BR-30, BR-31, BR-41), 로그 파일 이름 판단(BR-32), 내려받기 이름 검사 1~4(BR-36), 조각 나누기(BR-39), 새 줄 뽑기(BR-24~BR-26), 목록 정렬과 시각 형식(BR-31), Collector 주소(BR-44)와 응답 읽기(BR-47~BR-50), 설정 키(BR-17), 로그·응답 문구(4.4절·4.5절) | core-engineer | `Purplex.Agent.Core.Tests`(`@unit`, `contracts/portal-ws/`·`contracts/portal-rest/` 읽기) |
| Infrastructure: 로그 폴더 읽기(목록, 최근 파일, 끝에서 줄 읽기, 위치 뒤 바이트 읽기, 상한 있는 파일 읽기), 드라이브 사용률 원천(PORTAL-001과 같은 하나) | adapter-engineer | `Purplex.Agent.Core.Tests`(`@unit`, 임시 폴더) |
| Communication: Collector 목록 REST 어댑터(요청, 헤더, 포털 TLS 판단 연결, 5초, 1MB 상한) | adapter-engineer | `Purplex.Agent.Communication.Tests`(`@unit`), `Purplex.Agent.Integration.Tests`(S-56, S-57, S-63) |
| Service: 실행 중 수준 바꾸기 연결(Serilog, 에이전트 범주와 프레임워크 범주 둘 다), 다섯 처리를 PORTAL-001 자리에 붙이기, 실시간 전송 작업(2초, 하나만, 멈춤 경우), 조각 보내기, 시작 때 Collector 목록 한 번 묻기, 조립 | adapter-engineer | `Purplex.Agent.Service.Tests`의 `Features/`(`@feature`, 메모리 모의 포털, 메모리 REST 모의 포털, 임시 폴더) |
| 의존 방향, 가변 콜백 속성 금지(A8), 협력자 묶음 금지(A11), 쌍둥이 타입 금지(A12) | adapter-engineer | `Purplex.Agent.Architecture.Tests` |
| 계약 예시 `contracts/portal-ws/`(더함), `contracts/portal-rest/`(새 폴더 또는 PORTAL-002가 만든 폴더) | test-engineer | `Purplex.Agent.Core.Tests` |
| 실제 포털·테스트 DC 시험 | 사람 | `docs/e2e-test-scenario.md`(S-59~S-62) |
| 네이티브 모듈 | 없음 | 바뀌지 않음 |

- 지금 로그 파일 로거는 시작할 때 수준을 정해 만들고 바꿀 수단이 없습니다(`purplex-agent/src/Purplex.Agent.Service/Logging/AgentLogOpener.cs`). 실행 중 바꾸려면 에이전트 범주와 프레임워크 범주의 최소 수준을 각각 바꿀 수 있는 장치가 필요하고, 수준을 바꾸는 Core 포트 하나로 Service가 그 장치를 감쌉니다.
- 드라이브 사용률은 PORTAL-001의 `diskUsage` 원천과 같은 구현 하나를 씁니다. 같은 계산을 두 번 만들지 않습니다(`purplex-agent/AGENTS.md`의 "같은 계산은 한 곳에").
- `tools/gates/AffectedTargets.ps1`의 계약 표에 `portal-rest`가 없으면 게이트가 이 폴더 변경에 네이티브 테스트를 모두 돌립니다. 승인 뒤 `'portal-rest' = @()`를 하네스 변경으로 더합니다. PORTAL-002가 먼저 더했으면 그대로 씁니다(10절).

### 7.1 원본 소스 가져오기 (clean-room 예외, 사용자 허용 2026-11-19)

사용자는 포털 통신에 한해 "PRD가 원본과 같은 부분은 원본 소스를 가져와 써도 된다"고 허용했습니다(PORTAL-001 7.1절과 같은 허용). 아래 표는 이 스펙에서 가져와도 되는 부분과 새로 만들 부분을 나눕니다. 원본 경로는 `C:\workspace\ldapfw-agent\agent\src\`입니다.

**가져와 써도 되는 부분** (PRD와 원본 동작이 같은 곳)

| 원본 위치 | 가져올 동작 | 이 스펙과 다른 점 |
| --- | --- | --- |
| `…Communication\WebSocket\WebSocketControlClient.cs`의 `log_level_change` 처리(약 1315~1392줄) | 수준 글자 표, 디스크 사용률 기준 이상이면 DEBUG 거부, `previous`·`current` 응답, R1·R3 문구 | `level`이 없으면 R2로 응답(BR-11). 디버그 전환 전 수준을 기억하는 상태는 PRD에 없어 뺌. 사용률은 PORTAL-001 원천을 씀(BR-13). 프레임워크 범주 규칙(BR-12). L301을 남기는 조건(BR-15) |
| `…WebSocket\SpecLogLevel.cs` | 수준을 포털 글자로 바꾸는 표 | `TRACE`·`Fatal` 자리는 우리 수준에 없어 뺌(BR-9) |
| `WebSocketControlClient.cs`의 `log_runtime` 처리와 실시간 전송(약 1443~1601줄), `…WebSocket\LogFileService.cs`의 끝에서 줄 읽기 | 기본 200줄, 이름이 가장 큰 파일, 끝에서부터 읽기, 2초, 100줄, 파일 바뀜·줄어듦 처리, 응답 뒤 시작 | `lines` 범위와 R4(BR-18). 줄바꿈으로 끝난 줄만(BR-24). 바뀐 파일의 남은 줄 먼저(BR-25). 연결이 끊기면 멈춤(BR-29). 실패 때 `lines`는 `[]`(BR-5). 원본의 gRPC 로그 올리기 콜백은 PRD에 없어 뺌. 보낼 때 로그 없음(BR-28) |
| `WebSocketControlClient.cs`의 `log_runtime_stop` 처리(약 1787~1798줄) | 실시간 전송 멈추기 | 응답을 보냄(BR-30) |
| `WebSocketControlClient.cs`의 `log_file_list` 처리(약 1619~1660줄) | 필드 이름, `.log`·`.log.gz`, 고친 시각 역순, 시각 형식, R6 | 이름을 `LogPath`의 틀로 다시 확인(BR-32). 같은 시각의 순서. 실패 때 `files`는 `[]` |
| `WebSocketControlClient.cs`의 `log_file_download` 처리(약 1681~1775줄), `LogFileService.cs`의 조각 나누기 | 1,572,864바이트 조각, Base64, `chunkIndex`·`totalChunks`·`chunkData`, 10MB 끝부분, R7~R9, 실패 응답 모양 | `fileName`만 받음(BR-35). 이름 검사 다섯 단계와 부모 폴더 비교(BR-36, 원본의 "시작하는지" 비교는 옆 폴더를 막지 못함). 압축 파일 상한 초과는 R11(BR-38). 끊기면 남은 조각을 보내지 않음(BR-43) |
| `…Communication\Grpc\ClusterDiscoveryService.cs`의 포털 REST 부분(약 190~335줄) | 주소, `Bearer` 헤더, 5초, `RUNNING` 비교(대소문자 무관), 노드 필드 네 개 | 포털 TLS 설정을 씀(BR-45, 원본은 `GrpcTls`). 경고 L314~L317, 1MB 상한, 필드 이름은 정확히 비교(BR-48). gRPC 주소 만들기와 gRPC로 묻기는 Phase 6 |

**새로 만들 부분** (PRD가 원본과 다르거나 원본에 없는 곳)

- 설정 키 `LogDiskThresholdPercent`의 검증(BR-17).
- 실행 중 수준 바꾸기와 프레임워크 범주 연결(BR-12, 지금 코드에 없음).
- 다섯 처리를 PORTAL-001 자리에 붙이기, 실시간 전송을 하나만 두기와 멈춤 경우(BR-29), 끊긴 뒤 조각 멈춤(BR-43).
- 시작 때 Collector 목록을 묻는 자리와 결과를 메모리에 두기(BR-51, BR-62).
- 로그 문구 L301~L317, R2·R4·R10·R11.

**가져온 코드도 지킬 것**

- 금지어(`tools/cleanroom/legacy-identifiers.txt`, `firewall`, `fw`, `LdapFw…`)를 모두 바꿉니다. 원본의 기본 로그 폴더 글자 `C:\ProgramData\LdapFwAgent\logs`는 쓰지 않습니다. 폴더는 늘 설정 `LogPath`에서 얻습니다.
- 원본 타입·멤버 이름도 새 이름으로 바꿉니다. 예: `LogFileService`, `SpecLogLevel`, `ClusterDiscoveryService`, `CollectorInfo`, `ResolveSafeLogPath`, `SplitIntoBase64Chunks`, `ReadTailLinesAsync`, `HandleLogLevelChangeAsync`, `HandleLogRequestAsync`, `StartRuntimeLogAppend`, `HandleLogListRequestAsync`, `HandleLogDownloadRequestAsync`, `HandleLogStreamStopAsync`, `GetLogDiskUsagePercent`, `DiscoverNodesAsync`, `FetchFromPortalRestAsync`, `LogUploadCallback`(Q15).
- 통신 규약의 글자는 바꾸지 않습니다: messageType 값, 필드 이름(`level`, `previous`, `current`, `lines`, `files`, `fileName`, `fileDate`, `fileSize`, `chunkIndex`, `totalChunks`, `chunkData`, `id`, `ip`, `grpcPort`, `status`), `RUNNING`, 4.5절의 "원본과 같음" 문구.
- 원본은 이 처리를 1,800줄 남짓한 한 파일에 모았습니다. 메시지마다, 그리고 판단(Core)·파일 읽기(Infrastructure)·보내기(Service) 책임마다 나눕니다. 300줄(R1), 파라미터 3개(R2), 주석은 "왜"만(R3), A1~A12를 지킵니다. 원본의 C# 문법 설명 주석은 옮기지 않습니다.
- 원본의 빈 `catch { }`와 백그라운드 작업을 버리는 `_ = Task.Run(...)`은 쓰지 않습니다. 실시간 전송 작업은 멈출 때 끝나기를 기다릴 수 있어야 합니다.
- 로그는 구조화 템플릿만 씁니다(CA2254).
- 구현하는 사람은 가져온 원본 파일과 범위를 이 스펙의 변경 이력에 파일 단위로 적습니다. 최종 보고의 "사람 확인 권장"에 올립니다.

## 8. 승인 지점

`docs/harness-guide.md` 13.4절 기준입니다.

1. **스펙 승인**: 상태를 `approved`로 바꾸기 전에는 테스트도 구현도 시작하지 않습니다. 사용자 위임에 따라 메인 세션이 9절의 질문을 권장안으로 정하고 변경 이력에 남깁니다.
2. **안전 방향 — 사람 확인 권장**: 5절 "안전 방향"의 항목 전부입니다. 특히 사용률을 못 구하면 DEBUG 허용(BR-14), 내려받기를 로그 파일로만 좁힘(BR-36, 원본보다 엄격), 큰 `.log` 파일을 알리지 않고 끝 10MB만 보냄(BR-38)입니다.
3. **경계 계약 신설**: 로그 메시지 예시(4.2절), Collector 응답 예시와 새 폴더 `contracts/portal-rest/`(4.3절), 로그와 응답 문구(4.4절·4.5절), 설정 키 `LogDiskThresholdPercent`(4.6절).
4. **clean-room 예외**: 원본 소스 가져오기(7.1절). 가져온 파일과 범위를 변경 이력에 남기고 "사람 확인 권장"에 올립니다. 원본 이름을 금지어 목록에 더하는 것(Q15)은 clean-room 목록 변경이라 결정 지점입니다.
5. **하네스 변경**: `AffectedTargets.ps1`에 `portal-rest` 매핑(PORTAL-002와 같이 한 번만).
6. **새 의존성**: 없습니다. 새 NuGet과 새 C# 프로젝트가 없습니다.
7. **멈추는 관문**: 실제 포털·테스트 DC 시험(S-59~S-62)은 사람이 합니다. 개발 PC에서 서비스를 띄우지 않습니다. `git commit`·`push`·PR은 사용자가 요청할 때만 합니다.

## 9. 확인 필요 질문

각 질문에 권장안을 적었습니다. 위의 BR은 권장안으로 썼습니다.

- **Q1. `EnableLogStreaming` 키를 더할까요?** PRD 5.9절 표는 이 키(기본 `false`)를 "선택 기능"으로 적었습니다. 원본은 키를 두었지만 실제 `log_runtime` 처리에서는 보지 않았습니다(옛 메시지 `log_stream_start`에만 쓰던 흔적). 권장: 더하지 않습니다. 기본값 `false`로 더하면 포털 로그 보기 화면이 기본 설치에서 동작하지 않습니다. PRD 표에서 이 키를 지웁니다(10절). 대안: 기본 `false`로 더하고, `false`이면 `log_runtime`을 실패 응답합니다.
- **Q2. DEBUG 차단 기준을 설정 키로 둘까요?** 권장: `LogDiskThresholdPercent`(기본 95, 허용 1~100)를 지금 더합니다(BR-17). PRD 5.9절에 있는 키이고, D-45는 키를 쓰는 단계에서 더하라고 정했습니다. Phase 7 로그 정리가 같은 키를 씁니다. 대안: 95를 코드에 고정하고 Phase 7에서 키를 더합니다.
- **Q3. 드라이브 사용률을 구하지 못하면 DEBUG 전환을 허용할까요?** 권장: 허용하고 경고 L303을 남깁니다(BR-14, 원본과 같음). 사용률을 못 구하는 경우는 드물고, 그때 조사 수단을 막는 쪽이 더 불편합니다. 대안: 거부합니다. 디스크를 지키는 쪽이 더 안전합니다.
- **Q4. 바꾼 로그 수준을 다시 시작한 뒤에도 유지할까요?** 권장: 유지하지 않습니다(BR-16, 원본과 같음). DEBUG를 켜 둔 채 잊어도 다시 시작하면 설정 값으로 돌아옵니다. 대안: 설정 파일에 써서 유지합니다. 에이전트가 설정 파일을 쓰게 되어 설정 계층 규칙이 복잡해집니다.
- **Q5. `WARNING`, `INFORMATION` 같은 별칭과 소문자를 받을까요?** 권장: 받습니다(BR-8, 원본과 같음). 응답은 늘 네 글자 표기(`WARN`, `INFO`)입니다. 대안: `ERROR`, `WARN`, `INFO`, `DEBUG` 대문자만 받습니다. PORTAL-001이 messageType을 대소문자까지 비교한 것과 맞지만, 포털 화면이 다른 표기를 보내면 거부됩니다.
- **Q6. `lines`의 범위를 둘까요?** 원본은 정수가 아니면 200을 쓰고, 정수는 범위 없이 받았습니다. 권장: 없으면 200, 1~5000 정수만 받고 그 밖은 R4로 실패합니다(BR-18). 아주 큰 값은 응답 하나가 받는 쪽 상한(10MB)을 넘길 수 있고, 잘못된 값을 조용히 바꾸지 않으려는 것입니다. 대안: 원본처럼 잘못된 값은 200으로 바꿉니다.
- **Q7. 실시간 전송에서 한 차례 100줄을 넘으면 어떻게 할까요?** 권장: 원본처럼 최근 100줄만 보냅니다(BR-24). 대안: 100줄씩 여러 메시지로 나눠 모두 보냅니다. 줄을 잃지 않지만 DEBUG 로그가 많을 때 포털로 가는 양이 크게 늘어납니다.
- **Q8. (결정됨, 질문 아님)** `log_runtime_stop`에도 응답합니다. PRD FR-PORTAL-11이 "모두 `header{success, message}`로 응답"이라고 정했고, 원본만 응답하지 않았습니다(BR-30). 포털이 응답을 기다리지 않아도 받는 데 문제는 없습니다.
- **Q9. 내려받기 크기 상한을 어떻게 할까요?** 권장: 원본처럼 10MB로 두고, `.log`는 끝 10MB를 알림 없이 보내고, 10MB를 넘는 `.gz`는 R11로 거부합니다(BR-38). 대안 1: 상한 없이 파일 전체를 조각으로 보냅니다. 조각을 보내는 동안 다른 포털 메시지가 오래 기다립니다. 대안 2: 잘라 보낸 경우 `message`에 `Truncated to last 10485760 bytes`를 적습니다. 포털이 이 글자를 어떻게 보여 줄지 모릅니다.
- **Q10. `fileName` 대신 소문자 `filename`도 받을까요?** 원본은 하위 호환으로 받았습니다. 권장: 받지 않습니다(BR-35). D-46이 옛 이름을 받지 않기로 정했고, PORTAL-001도 필드 이름을 대소문자까지 비교합니다. 대안: 원본처럼 받습니다.
- **Q11. Collector 목록은 언제 물을까요?** PRD 5.11절은 "포털 WebSocket `register` → Collector 목록 받기" 순서를 적었습니다. 권장: 포털 연결을 배경에서 시작한 바로 뒤에, `register`를 기다리지 않고 배경에서 한 번 묻습니다(BR-51). REST와 WebSocket은 따로 실패할 수 있어, WebSocket이 실패해도 목록을 받으려는 것입니다. 실패하면 Phase 5에서는 다시 묻지 않고, 다시 묻는 주기는 Phase 6이 정합니다. 대안: 첫 `register`가 성공한 뒤에 묻습니다. PRD 순서와 글자 그대로 맞지만, WebSocket이 막힌 현장에서는 목록도 받지 못합니다.
- **Q12. Collector 응답의 필드 이름을 대소문자 무관하게 읽을까요?** 원본은 필드 이름(`Id`, `IP` 등)과 `status` 값 모두 대소문자를 가리지 않았습니다. 권장: 필드 이름은 정확히 비교하고(PORTAL-001 BR-30과 같은 방식), `status` 값만 대소문자를 가리지 않습니다(BR-48). 대안: 원본처럼 필드 이름도 대소문자를 가리지 않습니다.
- **Q13. Collector 요청의 시간 제한 5초와 본문 상한 1MB가 맞을까요?** 권장: 그대로 둡니다. 5초는 원본과 같고, 1MB는 노드 수천 개를 담고도 남는 크기입니다. 대안: 상한을 두지 않습니다(원본).
- **Q14. 포털 REST 예시를 어디에 둘까요?** 권장: `contracts/portal-rest/`에 두고 PORTAL-002의 규칙 미리 받기 응답 예시와 같은 폴더를 씁니다(4.3절). PORTAL-002가 다른 폴더 이름을 정했으면 그 이름을 따르고 이 스펙을 고칩니다. 대안: `contracts/portal-ws/` 한 폴더에 둡니다. WebSocket 메시지와 REST 응답이 섞입니다.
- **Q15. 원본 이름을 금지어 목록에 더할까요?** 권장: 7.1절의 원본 타입·멤버 이름을 구현 단계에서 이름을 바꾼 뒤 `tools/cleanroom/legacy-identifiers.txt`에 더합니다(PORTAL-001 Q22와 같은 결정). 대안: 목록은 그대로 두고 리뷰로만 봅니다.

## 10. 승인 뒤 함께 고칠 기준 문서 (PRD 반영 필요 목록)

이 스펙은 아래 문서를 고치지 않았습니다. 승인 뒤 메인 세션이 같은 변경에서 고치도록 맡깁니다.

| 문서·위치 | 지금 | 바꿀 내용 | 근거 |
| --- | --- | --- | --- |
| PRD FR-PORTAL-11 | 메시지 이름과 `header` 응답만 | 요청 필드(`level`, `lines`, `fileName`), 응답 필드와 순서, 조각 1,572,864바이트·Base64·`chunkIndex` 0부터·`totalChunks` 올림, 10MB 상한, 실시간 전송 2초·100줄·멈추는 경우, DEBUG 차단 기준 | 3.2~3.5절 |
| PRD FR-PORTAL-13 | 요청 주소와 경고만 | 시간 제한 5초, 본문 1MB, 노드 읽기 규칙, 시작 때 배경에서 한 번(다시 묻기는 Phase 6), 실패해도 영향 없음 | 3.6절 |
| PRD FR-LOG-01 | "포털의 `log_level_change`로 실행 중에 바꿀 수 있습니다" | 바꾼 수준은 다시 시작하면 설정 값으로 돌아감, 프레임워크 범주 규칙 유지, DEBUG는 로그 드라이브 사용률이 `LogDiskThresholdPercent` 이상이면 거부 | BR-12~BR-16 |
| PRD 5.9절 설정 표 | `EnableLogStreaming` false, `LogDiskThresholdPercent` 95(허용 없음) | `EnableLogStreaming` 지움(Q1의 결정대로), `LogDiskThresholdPercent` 허용 1~100과 DEBUG 차단 용도 | BR-17, Q1 |
| PRD 5.11절 "서비스 시작" 행 | "포털 WebSocket `register` → Collector 목록 받기" | 포털 연결 시작 뒤 배경에서 한 번(Q11의 결정대로), 다시 묻기는 Phase 6 | BR-51 |
| PRD 7장 계약 표 | 포털 REST 응답 예시 없음 | `contracts/portal-rest/` | 4.3절 |
| `docs/operations.md` | 포털 로그 기능 없음 | 설정 키 `LogDiskThresholdPercent`, 포털에서 할 수 있는 로그 일 다섯 가지, 로그 L301~L317, 내려받기는 로그 폴더의 로그 파일만, `LogPath`를 바꿀 때 폴더 권한 | 3장, 4.4절, 5절 |
| `contracts/README.md` | `portal-rest/` 없음 | 행 추가: 쓰는 쪽 포털(저장소 밖), 읽는 쪽 `Purplex.Agent.Core.Tests`. `portal-ws/` 행에 로그 메시지 예시 | 4.2절, 4.3절 |
| `tools/gates/AffectedTargets.ps1`(하네스) | `portal-rest` 없음 | `'portal-rest' = @()`, `tools/tests/Test-RunGates.ps1` 사례(PORTAL-002가 먼저 했으면 생략) | 7절 |
| `tools/cleanroom/legacy-identifiers.txt` | 원본 로그·Collector 목록 이름 없음 | 7.1절의 원본 이름(Q15의 결정대로) | Q15 |
| `docs/specs/README.md` | 이 스펙의 행 없음 | 이 스펙의 행(이번 작업 범위가 스펙 두 파일이라 고치지 않음) | 스펙 목록 |
| `docs/glossary.md` | 없음 | 로그 수준, 실시간 로그 전송, 조각, Base64, Collector 노드 | 2절 |
| `docs/e2e-test-scenario.md` | 없음 | `@manual` S-59~S-62 항목 | 7절 |

## 변경 이력

| 날짜 | 변경 | 사유 |
| --- | --- | --- |
| 2026-11-19 | 초안 작성(draft). 원본 `WebSocketControlClient.cs`의 로그 처리 다섯 가지(약 1300~1800줄)와 받기 나누기, `LogFileService.cs`, `SpecLogLevel.cs`, `ClusterDiscoveryService.cs`(포털 REST 부분과 호출 위치 `ConnectionManager.cs`), `AgentOptions`의 `EnableLogStreaming`·`LogDiskThresholdPercent`를 읽고 같은 동작은 원본 글자를 따름. 지금 코드의 로그 쓰기(`AgentLogOpener.cs`: 시작 때 수준 고정, 프레임워크 범주 덮어쓰기, 날짜별 파일 이름), 설정 키 목록(`SettingKeys.cs`: 로그 키는 `LogLevel`·`LogPath`뿐), 수준 값 네 개(`AgentLogLevel.cs`)를 읽고 맞춤. 로그 보관·압축 코드는 아직 없음을 확인 | PRD 16장 Phase 5, 기획 입력 `artifacts/phase5/00-input.md`, D-46 |
| 2026-11-19 | clean-room 예외 기록: PORTAL-001 7.1절과 같은 사용자 허용을 이 스펙의 범위에 적용. 가져와도 되는 부분과 새로 만들 부분, 가져온 코드도 금지어·이름 교체·300줄·파라미터 3개·A1~A12를 지켜야 함을 7.1절에 적음. 실제로 가져온 파일과 범위는 구현할 때 이 표에 파일 단위로 더함 | 사용자 허용(2026-11-19) |
| 2026-11-20 | **승인(approved)**. 사용자 위임(2026-11-04)에 따라 메인 세션이 9절 질문 Q1~Q15를 모두 권장안대로 결정함(`EnableLogStreaming` 키 없음, `LogDiskThresholdPercent` 기본 95 추가, 사용률을 못 구하면 DEBUG 허용+경고, 수준은 재시작 때 설정값으로 복귀, 별칭·소문자 허용, `lines` 1~5000, 실시간 100줄 상한, 내려받기 10MB 상한과 로그 파일 이름 제한, Collector 목록은 시작할 때 배경에서 한 번·5초·1MB, 예시는 `contracts/portal-rest/`). BR-62 번호 정리는 하지 않음(서로 가리키는 곳은 맞음). 사람 확인 권장: 사용률 미확인 때 DEBUG 허용, 내려받기를 로그 파일로만 좁힘, 큰 로그는 끝 10MB만 보냄, 실시간 100줄 초과 줄 버림, 원본과 같은 응답 문구(R1·R3·R5~R9)는 포털 팀 확인, clean-room 예외 | 승인 위임, 스펙 승인 절차 |
| 2026-11-24 | **구현 완료(implemented)**. 구현·게이트 기준(코드 리뷰 전). 원본 소스는 가져오지 않았음. 어긋남 보고: 내려받기 조각 하나의 보내기 제한은 10초가 아니라 2분(S-42가 조각 보내기에 31초를 씀), BR-36 4번은 R8이 아니라 R9로 답함, L314 문구 상수를 Core가 아닌 Service(`CollectorListReport`)에서 만듦. 따옴표 `"`는 .NET 기본 인코더 표기로 결정 | Phase 5 구현·게이트 통과, 문서·하네스 반영 |
| 2026-11-30 | BR-51의 "Phase 5에서는 다시 묻지 않음"에 COLL-001의 다시 묻기(BR-35)와 같은 결과 로그 생략(BR-39)을 적음. BR-62의 "Phase 6이 이 목록을 읽음"을 COLL-001의 찾은 목록(BR-36~BR-38)으로 고치고 `ServerGrpcUrls`는 두지 않는다고 적음(COLL-001 BR-76). 1절 범위 밖 표의 Phase 6 행에 COLL-001을 붙임. 이 스펙의 시나리오와 기대값은 바뀌지 않음. 상태는 implemented 그대로 | COLL-001 승인(2026-11-30, 10절 기준 문서 목록) |
| 2026-11-30 | S-53·S-54에 준비 조건 `ClusterDiscoveryIntervalSec`=0을 더함. 두 시나리오가 확인하려던 것(시작 때 한 번만 묻기, 실패해도 다시 묻지 않음)은 그대로 둠 | COLL-001 BR-35가 기본 10초마다 목록을 다시 묻게 바꿔, 기본 설정에서는 "120초 동안 요청 하나"가 성립하지 않음(adapter 보고) |
