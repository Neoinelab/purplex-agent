# Purplex Agent 제품 요구사항 정의서 (PRD)

| 항목 | 내용 |
| --- | --- |
| 문서 버전 | 0.2 (초안, 쉬운 표현으로 개정) |
| 작성일 | 2026-11-02 |
| 상태 | Draft — 검토 전 |
| 작성 방식 | 기존 제품 `ldapfw-agent-new`(버전 1.1.0, develop 브랜치 2026-11-02 기준)의 문서·소스·통신 규격·설치 스크립트를 거꾸로 분석해서 "이 제품은 무엇을 해야 하는가"를 정리 |
| 대상 독자 | 제품 관리자, 설계자, 개발자(C#·C++), 설치 담당자, QA, 운영 담당자. **경력이 길지 않은 개발자도 읽을 수 있도록 썼습니다.** |

> **이 문서를 읽는 방법**
>
> - 0장 "읽기 전에"를 먼저 보세요. 이 제품을 이해하는 데 꼭 필요한 개념 8가지를 쉬운 말로 설명합니다.
> - 처음 보는 용어는 **13장 용어집**에 있습니다. 본문에서도 용어가 처음 나올 때 괄호로 짧게 풀어 썼습니다.
> - 기존 제품의 결정 가운데 **새 제품에서 다시 정해야 하는 것**은 **[결정 필요]**, 기존 제품에서도 **아직 답을 못 낸 것**은 **[미결]**로 표시했습니다.
> - 제품 이름, 서비스 이름, 파일 경로는 기존 제품의 값을 그대로 적었습니다. 새 이름은 14장에서 따로 정합니다.

---

## 0. 읽기 전에: 꼭 알아야 할 개념 8가지

이 제품은 Windows 서버 깊숙한 곳에서 동작합니다. 아래 개념만 알면 나머지는 따라 읽을 수 있습니다.

### 0.1 도메인 컨트롤러(DC)와 LSASS

- **도메인 컨트롤러(DC)**: 회사 안의 모든 사용자 계정, 비밀번호, 그룹, 컴퓨터 정보를 가진 서버입니다. Active Directory(AD)라는 데이터베이스를 운영합니다. 공격자가 가장 노리는 서버입니다.
- **LSASS(lsass.exe)**: DC 안에서 로그인 검사와 AD 데이터베이스 처리를 담당하는 핵심 프로세스입니다. **이 프로세스가 죽으면 서버가 자동으로 재부팅됩니다.** 그래서 이 안에서 도는 코드는 극도로 조심해야 합니다.
- **LDAP**: AD 데이터를 읽고 쓰는 표준 프로토콜입니다. "사용자 목록을 달라", "이 계정의 속성을 바꿔라" 같은 요청이 LDAP 요청입니다. LSASS 안의 `ntdsai.dll`이 이 요청을 처리합니다.
- **RPC**: Windows 프로그램끼리 네트워크를 통해 함수를 호출하는 방식입니다. 계정 복제(DCSync), 원격 서비스 제어, 프린터 등 많은 기능이 RPC로 동작하고, 그만큼 공격에도 많이 쓰입니다.

### 0.2 DLL 주입(injection)과 후킹(hook)

- **DLL 주입**: 이미 실행 중인 다른 프로세스(여기서는 LSASS)에 우리가 만든 DLL 파일을 억지로 로드시키는 기술입니다. 프로세스 안에 "우리 코드가 사는 방"을 하나 만드는 것과 같습니다.
- **후킹(hook)**: 프로세스 안의 특정 함수(예: "LDAP 검색 요청 처리 함수")가 호출될 때, 원래 함수 대신 **우리 함수가 먼저 실행되도록 가로채는** 기술입니다. 우리 함수가 검사를 마친 뒤 원래 함수를 부를 수도 있고(허용), 부르지 않을 수도 있습니다(차단).
- **왜 이렇게 하나**: LDAP 요청은 암호화되어 네트워크에서는 내용을 볼 수 없고, Windows가 공식 API를 제공하지도 않습니다. 그래서 요청이 처리되는 바로 그 지점(LSASS 안)에 들어가야 합니다.
- **함수 주소(오프셋)**: 후킹하려면 "그 함수가 메모리 어디에 있는지"를 알아야 합니다. 이 위치는 Windows 업데이트마다 바뀝니다. 잘못된 위치에 후킹하면 LSASS가 죽습니다. 그래서 이 제품은 **매번 시작할 때 주소를 새로 계산**하고, 하나라도 못 구하면 주입을 포기합니다.

### 0.3 규칙(rule)과 판정(verdict)

- **규칙**: "누가, 어디서, 무엇을 하면, 허용(allow)할지 차단(block)할지"를 적은 한 줄입니다. 예: "`unicodePwd` 속성을 검색하는 요청은 차단한다."
- **판정**: 요청 하나가 들어왔을 때 규칙들을 보고 allow/block을 정하는 일입니다. **이 제품에서 판정은 LSASS 안의 DLL이 직접 합니다.** 에이전트는 규칙을 전달하고 결과만 받습니다.
- **감사(audit)**: 판정 결과를 기록으로 남기는 일입니다. 차단이든 허용이든 "무슨 일이 있었는지"를 이벤트로 남겨 수집 서버로 보냅니다.

### 0.4 세 가지 서버: 에이전트, 포털, Collector

| 구성 요소 | 어디에 | 하는 일 |
| --- | --- | --- |
| **에이전트(Agent)** | 각 DC 안 | 이 문서의 제품. DLL 주입, 규칙 전달, 이벤트 수집·전송, 상태 보고 |
| **포털(Portal)** | 중앙 관리 서버 | 관리자가 규칙을 만들고 배포하는 웹 화면. 에이전트에 명령을 보내고 상태를 받음 |
| **Collector** | 수집 서버(여러 대) | 에이전트가 보내는 이벤트를 받아 저장하고 화면에 보여 줌 |

에이전트는 포털과는 **WebSocket**(서버가 먼저 말을 걸 수 있는 양방향 연결)으로, Collector와는 **gRPC**(대량 데이터를 빠르게 보내는 통신 방식)로 연결합니다.

### 0.5 Named Pipe: 같은 컴퓨터 안의 프로세스끼리 대화

LSASS 안의 DLL과 에이전트 서비스는 서로 다른 프로세스입니다. 프로세스는 서로의 메모리를 직접 볼 수 없으므로, 둘 사이에 **Named Pipe**(이름 붙은 파이프)라는 통로를 만들어 데이터를 주고받습니다. 파이프는 세 개입니다.

| 파이프 이름 | 서버(파이프를 만드는 쪽) | 클라이언트(접속하는 쪽) | 흐르는 내용 |
| --- | --- | --- | --- |
| `\\.\pipe\LDAPFW` | 에이전트 | ldapFW.dll(LSASS 안) | 규칙과 함수 주소 (에이전트 → DLL) |
| `\\.\pipe\LdapFwAgentPipe` | 에이전트 | ldapMessages.dll(LSASS 안) | LDAP 판정 이벤트 (DLL → 에이전트) |
| `\\.\pipe\RpcFwAgentPipe` | 에이전트 | rpcMessages.dll(RPC 프로세스마다) | RPC 판정 이벤트 (DLL → 에이전트) |

#### Named Pipe가 무엇인가

- **파일처럼 다루는 통신 통로**: Windows에서 Named Pipe는 `\\.\pipe\<이름>`이라는 경로를 가진 **파일 모양의 커널 객체**입니다. 디스크에 실제 파일이 생기는 것은 아니고, NPFS(Named Pipe File System)라는 드라이버가 메모리 안에서 관리합니다. 그래서 `CreateFile`, `ReadFile`, `WriteFile` 같은 **일반 파일 API로** 읽고 씁니다.
- **서버와 클라이언트**: 한쪽(서버)이 `CreateNamedPipe`로 파이프를 만들고 `ConnectNamedPipe`로 누가 붙기를 기다립니다. 다른 쪽(클라이언트)은 `CreateFile`로 그 경로를 열어 접속합니다. 접속이 되면 양쪽 모두 읽고 쓸 수 있습니다(양방향).
- **인스턴스**: 파이프 하나에 클라이언트 여러 개가 동시에 붙으려면 서버가 같은 이름으로 **인스턴스를 여러 개** 만들어야 합니다. 인스턴스 하나는 클라이언트 하나와만 연결됩니다. 이 제품에서 RPC 이벤트 파이프는 수십 개 프로세스가 동시에 붙으므로 인스턴스를 32개 둡니다(`RpcPipeMaxInstances`). LDAP 쪽은 LSASS 하나뿐이라 인스턴스 하나로 충분합니다.
- **바이트 모드와 메시지 모드**: 바이트 모드는 데이터가 경계 없는 연속 흐름이고(TCP 소켓과 비슷), 메시지 모드는 `WriteFile` 한 번이 메시지 하나로 전달됩니다. 이 제품은 **바이트 모드**를 쓰고, 메시지 경계는 데이터 안에서 정합니다. 이벤트 파이프는 **줄바꿈**(JSON 한 줄 = 이벤트 하나, NDJSON), 규칙 파이프는 **연결 끊김**(서버가 JSON을 다 쓰고 끊으면 끝)을 경계로 씁니다.
- **접근 권한(ACL)**: 파이프를 만들 때 보안 설명자(`SECURITY_ATTRIBUTES`)로 "누가 열 수 있는지"를 정할 수 있습니다. 이 제품은 세 파이프 모두 **SYSTEM 계정만** 열 수 있게 합니다. 에이전트 서비스도, LSASS도, RPC 매니저가 주입한 프로세스도 SYSTEM 권한으로 돌기 때문에 가능하고, 일반 사용자 프로세스가 가짜 이벤트를 밀어 넣거나 규칙을 가로채는 것을 막습니다.
- **네트워크 너머도 가능하지만 쓰지 않음**: 경로를 `\\<서버이름>\pipe\<이름>`으로 쓰면 SMB를 통해 다른 컴퓨터의 파이프에도 붙을 수 있습니다. 이 제품은 같은 컴퓨터 안(`\\.\` = 로컬)에서만 씁니다.

#### 왜 소켓이나 공유 메모리가 아니라 Named Pipe인가

| 방법 | 장점 | 이 제품에서 안 쓴 이유 |
| --- | --- | --- |
| TCP 소켓(localhost) | 익숙함 | 포트를 열어야 하고, 방화벽·포트 충돌·권한 제어가 번거로움. LSASS가 네트워크 소켓을 여는 것 자체가 보안 도구에 수상하게 보임 |
| 공유 메모리 | 가장 빠름 | 동기화(누가 언제 읽고 쓰는지)를 직접 구현해야 하고, 이벤트처럼 "순서대로 흘러가는 데이터"에는 큐 구현이 추가로 필요. RPC 규칙처럼 "한 번 쓰고 여러 프로세스가 읽는" 데이터에는 적합해 그쪽에서는 사용(`Global\RpcFwRules`) |
| Named Pipe | 파일 API로 간단, 커널이 버퍼와 순서를 관리, ACL로 권한 제어, 포트 불필요 | — |

#### 이 제품에서 파이프를 쓰는 방식

- **규칙 파이프(`LDAPFW`)**: "요청 메시지"가 없습니다. DLL이 접속하는 행위 자체가 "규칙 주세요"이고, 에이전트는 JSON을 쓰고 바로 끊습니다. DLL은 1KB씩 읽다가 0바이트(EOF)가 나오면 끝으로 봅니다. 바뀐 것이 없으면 에이전트가 **아무것도 안 쓰고 끊어** "변경 없음"을 알립니다. DLL은 10초마다 다시 접속합니다. 에이전트 쪽(.NET)은 `NamedPipeServerStream`으로 15초마다 새 인스턴스를 만들어 기다립니다.
- **이벤트 파이프(`LdapFwAgentPipe`, `RpcFwAgentPipe`)**: DLL 안의 전송 스레드가 `CreateFileW(..., FILE_FLAG_OVERLAPPED)`로 접속하고, `WriteFile`을 **비동기(overlapped)** 로 호출해 500ms 안에 끝나지 않으면 실패로 처리합니다. 이렇게 해야 에이전트가 멈춰 있어도 LSASS 안의 스레드가 영원히 기다리지 않습니다. 쓰기가 실패하면 줄은 큐에 남아 다음에 재시도합니다. 에이전트는 줄 단위로 읽어 JSON으로 해석합니다.
- **후킹 스레드는 파이프를 만지지 않습니다.** 파이프 접속·쓰기·재접속은 전부 DLL 안의 별도 전송 스레드가 합니다. 후킹 스레드는 메모리 큐에 넣기만 합니다. 파이프 I/O가 느려져도 LDAP 요청 처리가 느려지지 않게 하기 위해서입니다.
- **에이전트가 재시작되면** 파이프 서버가 사라졌다가 다시 생깁니다. DLL의 전송 스레드는 접속 실패를 감지하면 100ms부터 두 배씩 늘려 최대 5초 간격으로 재접속을 시도하고, 그동안 이벤트는 DLL 안의 큐(최대 8,192줄)에 쌓입니다.

### 0.6 "허용이 이긴다" 원칙

규칙이 여러 개 맞을 때 어떤 규칙을 따를지 정하는 원칙입니다. 이 제품은 **allow 규칙이 하나라도 맞으면 무조건 허용**합니다. 규칙 목록의 순서는 상관없습니다. 그리고 **어떤 규칙에도 맞지 않으면 허용하되 기록은 남깁니다.** 자세한 내용은 5.3절에 있습니다.

### 0.7 큐(queue)와 WAL: 이벤트를 잃어버리지 않는 방법

- Collector가 꺼져 있어도 이벤트를 버리면 안 됩니다. 그래서 에이전트는 보내지 못한 이벤트를 **디스크에 임시 저장**했다가 나중에 다시 보냅니다.
- 이 디스크 저장소를 **WAL**(Write-Ahead Log, 순서대로 기록만 덧붙이는 로그 파일)이라고 부릅니다. 이 제품은 Microsoft의 FASTER Log 라이브러리를 씁니다.
- 평소에는 메모리 큐에서 바로 보내고, **보내기에 실패한 이벤트만** WAL에 씁니다. 그래서 정상일 때는 디스크를 건드리지 않습니다.

### 0.8 실패했을 때 어느 쪽으로 기울 것인가 (fail-open / fail-closed)

- **fail-open**: 문제가 생기면 **허용 쪽**으로 기웁니다. 예: 후킹 코드 안에서 예외가 나면 원래 함수를 그냥 호출합니다. 이유는 "검사 실패로 DC 전체 LDAP이 멈추는 것"이 "한 요청을 놓치는 것"보다 훨씬 큰 피해이기 때문입니다.
- **fail-closed**: 문제가 생기면 **동작하지 않는 쪽**으로 기웁니다. 예: 함수 주소를 하나라도 못 구하면 주입 자체를 하지 않습니다. 잘못된 주소에 후킹하면 LSASS가 죽기 때문입니다.
- 이 두 방향을 바꾸는 변경은 **반드시 사람이 승인**해야 합니다.

---

## 1. 개요

### 1.1 제품 한 줄 정의

Purplex Agent는 **Windows 도메인 컨트롤러(DC)에 설치되어, LSASS 안의 LDAP 요청과 여러 프로세스의 RPC 호출을 가로채고, 중앙 포털에서 배포한 규칙으로 그 자리에서 허용/차단을 정하며, 그 결과를 감사 이벤트로 Collector 서버에 보내는 보안 에이전트**입니다.

### 1.2 배경

- Active Directory를 노리는 공격은 대부분 LDAP이나 RPC 위에서 일어납니다. 예를 들면:
  - **BloodHound/SharpHound**: LDAP으로 AD 전체를 훑어 공격 경로를 찾는 정찰 도구
  - **DCSync**: RPC로 DC인 척하며 모든 계정의 비밀번호 해시를 복제해 가는 공격
  - **Kerberoasting**: LDAP으로 서비스 계정을 찾아 비밀번호를 오프라인에서 깨는 공격
  - **Shadow Credentials, LAPS 비밀번호 탈취, DACL 남용, PetitPotam, PrintNightmare** 등
- 오픈소스 **LDAP Firewall**과 **RPC Firewall**(zeronetworks 제작)은 DC 안에서 이 두 프로토콜을 가로채는 검증된 기술입니다. 하지만 한 서버에서 명령줄로만 쓰는 도구이고, 여러 서버를 중앙에서 관리하거나 이벤트를 모으는 기능이 없습니다.
- 기존 제품은 이 두 오픈소스를 **.NET 8 Windows 서비스**로 감싸 포털(규칙 배포·제어)과 Collector(이벤트 수집)에 연결했습니다. Purplex Agent는 같은 역할을 하는 다음 세대 에이전트입니다.

### 1.3 목적과 성공 기준

| 목표 | 이렇게 되면 성공 |
| --- | --- |
| DC 안에서 LDAP·RPC 공격을 **실시간으로 차단**한다 | 차단 규칙에 맞는 요청이 처리되기 전에 거부된다. LDAP은 "결과 0건" 또는 "권한 부족(오류 코드 50)", RPC는 "접근 거부(ACCESS_DENIED)"로 끝난다 |
| 판정을 **빠짐없이 기록**한다 | 어떤 규칙에도 맞지 않는 요청도 기록된다. Collector가 꺼져 있어도 디스크 용량 한도 안에서는 이벤트를 잃지 않는다 |
| 규칙을 **포털에서 한 번에 배포**한다 | 포털에서 배포 버튼을 누르면 LDAP·RPC 모두 10초 안에 DLL에 반영된다 |
| DC를 **절대 멈추지 않는다** | 후킹 안의 예외는 허용으로 넘기고(fail-open), 함수 주소가 불확실하면 주입하지 않는다(fail-closed). LSASS 크래시나 반복 재부팅이 0건이다 |
| 규칙이 많아져도 **느려지지 않는다** | 규칙 8,192개에서도 LDAP 요청 하나의 판정이 10µs(백만분의 10초) 이하, RPC는 1µs 이하다 (개발 PC 기준) |
| 운영자가 **혼자서 설치·점검·장애 대응**을 할 수 있다 | 운영 가이드의 체크리스트만으로 인수 점검, 장애 대응, 진단 자료 수집을 할 수 있다 |

---

## 2. 누가 쓰는가

| 역할 | 하는 일 | 주로 신경 쓰는 것 |
| --- | --- | --- |
| 보안 관리자 | 포털에서 규칙을 만들고 배포하고 이벤트를 분석 | 규칙이 의도대로 적용됐는지(이벤트에 적힌 규칙 이름), 보호가 빠진 프로세스가 있는지 |
| AD/DC 운영자 | DC에 에이전트를 설치·업그레이드·제거하고 서비스를 돌봄 | 화면 없이 설치하기, 재부팅 피하기, 큐·디스크·인증서 관리, 장애 대응 절차 |
| SOC 분석가 | Collector/포털 화면에서 이벤트를 검색하고 알림을 설정 | 이벤트 필드가 정확한지, 이벤트 종류·심각도 분류 |
| 에이전트 개발자(C#) | 서비스·통신·큐·설정 부분 개발 | 코드 경계가 깔끔한지, 테스트하기 쉬운지 |
| 네이티브 개발자(C++) | LSASS·RPC 프로세스 안에서 도는 후킹·판정 코드 개발 | 후킹 안전 규칙, 판정 로직을 따로 테스트할 수 있는지, 양쪽(C#↔C++) 데이터 형식 맞추기 |
| 릴리스 담당자 | 설치 파일(MSI) 빌드·서명·버전 관리 | 빌드 스크립트 하나로 끝나는지, 코드 서명, 보안 정책(WDAC)과의 호환 |

---

## 3. 범위

### 3.1 이 제품이 하는 일 (포함)

1. **LDAP 방화벽**: LSASS에 DLL 주입, LDAP 처리 함수 후킹, 규칙 판정, 감사 이벤트 생성
2. **RPC 방화벽**: RPC를 쓰는 프로세스들에 DLL 주입(매니저 서비스가 담당), `RpcFw.conf` 파일 기반 규칙, Windows 내장 RPC 필터(`flt:` 줄), 주입이 빠진 프로세스 찾기
3. **규칙 모델과 판정 원칙**(LDAP·RPC 공통)
4. **포털과의 통신**: 등록, 생존 신호(하트비트), 상태 보고, 규칙 받기/보내기, 로그 제어
5. **Collector로 이벤트 전송**: gRPC 스트리밍, Collector 서버 목록 자동 발견, 여러 대에 나눠 보내기, 암호화 통신
6. **이벤트 파이프라인**: 파이프로 받기 → 버퍼 → 메모리 큐 → 실패 시 WAL
7. **상태 판정·지표·로그·로그 정리**
8. **설정 파일 구조와 설정 키**
9. **설치 파일(MSI) 설치·업그레이드·제거, 서비스 등록, 코드 서명**
10. **시작·종료·제거·업그레이드 시 동작과 실패 시 동작**

### 3.2 이 제품이 하지 않는 일 (제외)

- 포털과 Collector 서버 자체(별도 제품). 이 문서는 에이전트가 **지켜야 할 약속(계약)**만 정합니다.
- RPC DLL 주입이 빠진 프로세스에 **다시 주입 시도**하기. 기존 제품은 "빠진 프로세스를 찾아 알리기"까지만 하고, 재시도는 나중에 결정하기로 했습니다. **[미결]**
- LSA 보호(RunAsPPL, LSASS를 보호 프로세스로 띄우는 Windows 설정)가 켜진 서버의 LSASS 주입. 일반 코드 서명으로는 불가능합니다.
- Linux 등 Windows가 아닌 플랫폼

---

## 4. 전체 구조 한눈에 보기

```
┌─────────────────────── 도메인 컨트롤러 (Windows Server 2016 / 2019 / 2022) ───────────────────────┐
│                                                                                                     │
│  lsass.exe (SYSTEM 권한)                     RPC를 쓰는 프로세스들 (spoolsv, svchost, lsass …)       │
│  ├─ ntdsai.dll  ← AD 데이터베이스 엔진        ├─ rpcrt4.dll  ← Windows RPC 런타임                   │
│  ├─ ldapFW.dll  ← 우리 DLL: 후킹·판정·집행    ├─ rpcFireWall.dll ← 우리 DLL: 후킹·판정·집행         │
│  └─ ldapMessages.dll ← 이벤트를 JSON으로 만듦 └─ rpcMessages.dll ← 이벤트를 JSON으로 만듦            │
│        │ 파이프 LdapFwAgentPipe                     │ 파이프 RpcFwAgentPipe                           │
│        ▼                                            ▼                                               │
│  ┌──────────────────── 에이전트 Windows 서비스 (.NET 8, LocalSystem 권한) ────────────────────┐   │
│  │ 주입 · 함수 주소 계산 · 규칙 전달(파이프 LDAPFW) · 이벤트 처리 · 메모리 큐 + WAL            │   │
│  │ 규칙 검증·저장(config.json / RpcFw.conf) · 상태 판정 · 로그 · Prometheus 지표              │   │
│  └──────────┬──────────────────────────────────────────┬────────────────────────┬───────────────┘   │
│             │ rpcFwManager.exe /update all, /injection   │                        │                   │
│             ▼                                            │                        │                   │
│  rpcFwManager.exe (RPC 매니저 서비스: RPC 프로세스에 주입, Windows RPC 필터 생성)                      │
└──────────────────────────────────────────────────────────┼────────────────────────┼───────────────────┘
                                                           │ WebSocket + REST (토큰 인증)
                                                           ▼                        │ gRPC 스트리밍 (인증서 암호화 선택)
                                                   관리 포털                        ▼
                                                   (규칙 배포 · 명령 · 상태)    Collector 서버들 (여러 대에 돌아가며 전송)
```

**핵심 세 가지**

1. 프로세스는 셋입니다: **에이전트 서비스**, 에이전트가 DLL을 넣는 **LSASS**, RPC 주입을 맡는 **RPC 매니저 서비스**.
2. **판정은 DLL이 합니다.** 에이전트는 규칙을 전달하고, 이벤트를 받아 나르고, 상태를 보고할 뿐 규칙을 다시 계산하지 않습니다.
3. 에이전트가 죽어도 DLL은 LSASS 안에 남아 **마지막 규칙으로 계속 보호**합니다.

---

## 5. 기능 요구사항

표기법: `FR-<영역>-<번호>`. 우선순위는 **M**(Must, 반드시) / **S**(Should, 가능하면) / **C**(Could, 여유가 있으면).

### 5.1 LDAP 방화벽 (FR-LDAP)

**이 절이 하는 일**: LSASS에 DLL을 안전하게 넣고, LDAP 요청을 가로채 판정하고, DLL을 안전하게 뺍니다.

#### 함수 주소 계산

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LDAP-01 | 에이전트는 **서비스가 시작할 때마다** 지금 설치된 `ntdsai.dll` 파일에서 후킹할 함수들의 위치(오프셋)를 새로 계산한다. 먼저 DLL이 공개한 함수 목록(export)에서 찾고, 거기 없으면 Microsoft 심볼 서버(함수 이름과 위치를 담은 공개 정보)에서 찾는다. 한 번 계산한 값은 서비스가 도는 동안 재사용한다. | M |
| FR-LDAP-02 | 필요한 함수 16개 중 **하나라도 못 찾으면 주입하지 않는다**(fail-closed). 못 찾은 함수 이름을 로그에 남기고, 서비스 자체는 계속 돈다(포털 연결·상태 보고는 DLL 없이도 되어야 하므로). | M |
| FR-LDAP-03 | 함수 중 둘(검색 요청, 확장 요청)은 Windows 버전에 따라 모양이 다르다. 실제로 찾은 함수 이름을 보고 어떤 모양인지(버전 번호) 판단해 DLL에 알려 준다. | M |

> **왜 매번 계산하나**: Windows 업데이트가 `ntdsai.dll`을 바꾸면 함수 위치가 달라집니다. 옛 위치에 후킹하면 LSASS가 죽고 서버가 재부팅됩니다. 설치할 때 한 번 계산한 값을 믿으면 안 됩니다.
>
> **폐쇄망 주의**: 심볼 서버에 접속할 수 없는 서버에서는 미리 받아 둔 심볼 캐시(`C:\Symbols`)가 있어야 주입됩니다.

#### DLL 주입

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LDAP-04 | 에이전트는 표준 방식(대상 프로세스를 열고 → 메모리를 할당하고 → DLL 경로를 써 넣고 → 그 프로세스 안에서 `LoadLibrary`를 실행하는 스레드를 만듦)으로 LSASS에 DLL을 로드한다. 실패하면 5초 간격으로 최대 3번 다시 시도한다. | M |
| FR-LDAP-05 | 주입하기 전에 두 가지를 준비한다. (1) "DLL을 빼라"는 신호용 이벤트 객체(`Global\LdapFwUninstalledEvent`)를 만들고 **꺼진 상태로** 초기화한다(이전 실행에서 켜진 채 남아 있으면 새 DLL이 들어가자마자 빠져나가므로). (2) 이벤트를 받을 파이프 서버를 먼저 열어 둔다. DLL이 30초 안에 이벤트 파이프에 붙으면 주입 성공으로 본다. | M |
| FR-LDAP-06 | LSASS에 DLL이 **이미 들어 있으면**(에이전트만 재시작된 경우) 다시 주입하지 않는다. 규칙 전달용 파이프만 다시 열고, 이벤트 파이프에 DLL이 다시 붙기를 30초 기다린다. | M |

#### 규칙 전달 (설정 파이프)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LDAP-07 | 규칙은 파이프 `\\.\pipe\LDAPFW`로 전달한다. 에이전트가 서버, DLL이 손님이다. SYSTEM 계정만 접근할 수 있게 권한(ACL)을 건다. DLL이 연결하면 에이전트는 규칙과 함수 주소를 담은 JSON을 쓰고 연결을 끊는다(끊김 = 메시지 끝). 직전에 보낸 것과 같은 내용이면 아무것도 쓰지 않고 끊어 "바뀐 게 없다"고 알린다. 1MB를 넘는 규칙은 보내지 않고 경고한다. | M |
| FR-LDAP-08 | DLL은 **10초마다** 파이프에 접속해 새 규칙이 있는지 묻는다. 처음 받을 때는 함수 주소까지 모두 적용해 후킹을 걸고, 그 뒤로는 규칙과 디버그 설정만 바꾼다(주소는 이미 후킹한 곳이므로 바꾸지 않음). 새 규칙을 읽다가 실패하면 **이전 규칙을 그대로 쓴다**. | M |
| FR-LDAP-09 | "조건 없음"을 뜻하는 여러 표기를 에이전트가 하나로 통일해 보낸다. 배열 조건의 없음·null·`[]`는 `["*"]`로, 문자열 조건의 없음·null·`"*"`는 `""`로, 검색 범위(scope)는 base / one level / subtree / `""` 중 하나로. DLL은 그 한 가지 표기만 보면 된다. | M |

#### 후킹과 요청 처리

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LDAP-10 | DLL은 Microsoft Detours(함수 입구를 바꿔치기하는 라이브러리)로 LDAP 요청 함수 7종(추가, 삭제, 수정, 이름 변경, 비교, 검색, 확장 작업)과 연결 관리 함수 3종(연결 생성, 연결 종료, 로그인 정보 설정)을 후킹한다. 하나가 실패해도 나머지를 계속 걸고, 마지막에 한꺼번에 확정한다. 성공하면 "보호 시작됨(protection_added)" 이벤트를 보낸다. | M |
| FR-LDAP-11 | 요청 한 건의 처리는 종류와 상관없이 같은 순서다: ① 정보 모으기(누가, 어디서, 무엇을) → ② 판정 → ③ 집행(허용이면 원래 함수 호출, 차단이면 막기) → ④ 감사(이벤트를 큐에 넣기만 하고 즉시 돌아옴). | M |
| FR-LDAP-12 | 차단 방법은 요청 종류별로 다르다. **검색**은 검색 조건을 "아무것도 안 맞는 조건"으로 바꿔 원래 함수를 호출해 결과를 0건으로 만든다. **그 외(추가·삭제·수정·이름 변경·비교·확장)**는 원래 함수를 부르지 않고 "권한 부족"(LDAP 오류 코드 50)을 돌려준다. | M |
| FR-LDAP-13 | 요청자 정보는 이렇게 얻는다. **IP·포트**는 연결 생성 함수를 후킹해 연결마다 기록해 둔 값. **사용자**는 로그인(bind) 시 기록한 이름, 없으면 요청 스레드의 토큰에서 얻은 SID(Windows가 계정마다 붙이는 고유 번호)를 `DOMAIN\user`로 바꾼 값, 그것도 안 되면 SID 문자열 그대로. **그룹**은 요청자의 토큰에서 켜진 그룹 SID 목록이며, 그룹 조건이 있는 규칙을 확인할 때만 요청당 최대 한 번 읽는다(비싸기 때문). | M |
| FR-LDAP-14 | 규칙 묶음(정책)은 한 덩어리의 **불변 스냅샷**으로 만들어 원자적으로 교체한다. 스냅샷에는 원본 규칙, 그룹 이름을 SID로 바꿔 둔 사본, 규칙마다 미리 만든 JSON 문자열, 빠른 판정용 색인, 규칙 묶음의 해시값이 들어 있다. 요청을 처리하는 경로에서는 **잠금도, 외부 조회도, 파일/네트워크 I/O도 하지 않는다.** | M |
| FR-LDAP-15 | 모든 후킹 함수의 본문은 공용 **예외 울타리(hookGuard)** 안에서 실행한다. 규칙은 네 가지다. (1) 판정 전에 예외나 메모리 접근 오류가 나면 원래 함수를 그냥 호출한다(fail-open). (2) 판정 후(로그·이벤트 중)에 예외가 나면 이미 내린 판정을 유지한다. (3) 원래 함수 자신이 던진 예외는 그대로 통과시키고 다시 부르지 않는다. (4) 하드웨어 오류가 아닌 특수 예외(RPC가 차단을 알리는 신호 등)는 그대로 통과시킨다. | M |
| FR-LDAP-16 | LSASS 내부 데이터를 읽을 때는 상한을 둔다. 문자열은 1MiB까지만 읽고, 검색 조건의 중첩 깊이에 상한을 둬 조작된 요청이 스택을 넘치게 하지 못하게 한다. 속성이 1,024개를 넘는 이벤트는 버린다. | M |

#### DLL 빼기와 교체

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LDAP-17 | "DLL을 빼라" 이벤트가 켜지면 DLL은 10초 안에 후킹을 모두 풀고 "보호 해제됨(protection_removed)" 이벤트를 보낸 뒤 스스로 빠져나간다. 에이전트는 **제품을 제거(언인스톨)할 때만** 이 신호를 보낸다. 서비스 재시작, 업그레이드, 재부팅 전 종료에서는 보내지 않는다(DLL이 LSASS에 남아 마지막 규칙으로 계속 보호). | M |
| FR-LDAP-18 | 디스크의 DLL 파일을 새 버전으로 바꿔도 LSASS에 이미 로드된 옛 DLL이 계속 돈다. 새 DLL을 쓰려면 재부팅이 필요하며, 설치 프로그램은 이를 종료 코드 3010("성공, 재부팅 필요")으로 알린다. | M |

### 5.2 RPC 방화벽 (FR-RPC)

**이 절이 하는 일**: RPC를 쓰는 여러 프로세스에 DLL을 넣고, 규칙 파일 하나로 RPC 호출을 판정하며, 주입이 빠진 프로세스를 찾아냅니다.

**LDAP과 다른 점**: LDAP은 LSASS 한 프로세스만 다루지만, RPC는 수십 개 프로세스를 다룹니다. 그래서 주입은 별도 **RPC 매니저 서비스**(`rpcFwManager.exe`, 오픈소스 RPC Firewall의 관리 도구)가 맡고, 규칙은 **공유 메모리**(여러 프로세스가 같이 읽는 메모리 영역)로 전달합니다.

#### 매니저와 규칙 파일

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RPC-01 | RPC 매니저는 Windows 서비스로 등록되어(`/install`, `/start all`) `rpcrt4.dll`(Windows RPC 런타임)을 로드한 프로세스에 RPC 방화벽 DLL을 주입한다. 시작할 때 전체 프로세스를 한 번 훑고, 그 뒤로는 새 프로세스가 생길 때 알림(WMI 이벤트)을 받아 주입한다. 또 `flt:` 줄로 Windows 내장 RPC 필터(WFP RPC Filters)를 만든다. | M |
| FR-RPC-02 | RPC 규칙의 **유일한 원본은 매니저 옆의 `RpcFw.conf` 텍스트 파일**이다(별도 JSON 저장소 없음). 에이전트는 이 파일을 안전하게(임시 파일에 쓰고 이름 바꾸기) 저장한 뒤 `rpcFwManager.exe /update all`을 실행한다. 매니저는 파일 전체를 공유 메모리 `Global\RpcFwRules`로 옮기고, Windows RPC 필터를 모두 지웠다가 다시 만든다. | M |
| FR-RPC-03 | RPC 방화벽 DLL은 공유 메모리의 `fw:` 줄을 **최대 10초 안에** 다시 읽어 적용한다. `; name: …` 주석 줄은 바로 다음 규칙의 이름으로 읽어, 판정 결과에 그 이름을 실어 보낸다. `;`로 시작하는 다른 줄과 `fw:`/`flt:`로 시작하지 않는 줄은 무시한다. 규칙 줄은 줄 **맨 앞**이 `fw:`여야 한다(줄 중간의 `fw:`는 규칙이 아님). | M |
| FR-RPC-04 | 포털이 보낸 버전·배포 시각은 `RpcFw.conf` **첫 줄**에 `; meta version=<값> updatedAt=<UTC 시각>` 형식으로 저장한다. 버전 값에서 공백과 `fw:`/`flt:` 글자를 **남지 않을 때까지** 지운다(지우고 나서 다시 생기는 교묘한 입력도 막기 위해). | M |
| FR-RPC-05 | 새 `rpc_config_push`가 오면 기존 메타 줄을 새 값으로 바꾼다(쌓이지 않음). 버전을 안 보내면 null, 시각을 안 보내면 받은 시각(UTC)으로 채운다. 서비스 재시작 때 내부적으로 다시 적용하는 경우는 "새 배포"가 아니므로 메타 줄을 그대로 둔다. | M |
| FR-RPC-06 | 규칙 이름은 포털이 보낸 **그대로** `; name:` 줄에 쓴다(포털과 파일의 이름이 달라지지 않게). 이름에 줄바꿈이 있으면 첫 줄만 이름이 된다. | M |
| FR-RPC-07 | 에이전트가 쓰는 `fw:` 줄의 `action`/`audit` 값은 항상 **소문자**로 바꿔 쓴다. DLL이 대소문자를 구분해서 `Block`처럼 쓰면 조용히 allow로 오인하기 때문이다. | M |
| FR-RPC-08 | 운영자가 `RpcFw.conf`를 직접 고쳐도 자동으로 감지하지 않는다. `rpcFwManager.exe /update all`을 직접 실행하거나 에이전트 서비스를 재시작하면 반영된다. 에이전트는 시작할 때 파일을 읽어 한 번 다시 적용하는데, 이때 실패해도 서비스는 멈추지 않고 경고만 남긴다. | M |

#### 메타 줄과 이름 줄이 DLL을 방해하지 않는 이유

> RPC DLL의 파서는 각 줄에 `fw:`가 있는지만 봅니다. 메타 줄과 이름 줄은 `;`로 시작하고 `fw:`를 포함하지 않게 만들어지므로 DLL은 이 줄을 그냥 건너뜁니다. DLL 코드를 바꿀 필요가 없습니다.

#### Windows 내장 RPC 필터 (`flt:` 줄)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RPC-09 | `flt:` 줄은 포털로 배포할 수 없고 운영자가 파일을 직접 고쳐서만 넣는다. 포털이 RPC 규칙을 다시 배포하면 파일이 포털 규칙만으로 다시 써지므로, 직접 넣은 `flt:` 줄은 그때 **사라진다**. | M |
| FR-RPC-10 | `flt:` 줄도 `fw:`와 같은 문법·같은 판정 원칙(허용 우선, 어느 규칙에도 안 맞는 원격 호출은 허용 + 기록)을 따른다. 매니저가 Windows 필터를 그 결과가 나오도록 배치한다. `flt:` 줄이 없으면 필터를 아예 만들지 않는다. 프로토콜 이름은 정확히 써야 하고(ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote), 함수 번호(opnum) 조건은 지원하는 Windows 버전에서만 필터가 만들어진다. | S |

#### 이벤트와 차단

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RPC-11 | RPC 이벤트는 각 프로세스 안의 RPC DLL이 파이프 `\\.\pipe\RpcFwAgentPipe`로 JSON 한 줄씩 보낸다. 여러 프로세스가 동시에 붙으므로 에이전트는 파이프 서버를 여러 개(기본 32개) 열어 둔다. | M |
| FR-RPC-12 | 차단된 RPC 호출은 호출한 쪽에 "접근 거부(ERROR_ACCESS_DENIED)"로 끝난다. | M |

#### 주입이 빠진 프로세스 찾기 (주입 가시성)

> **왜 필요한가**: DLL이 안 들어간 프로세스는 이벤트가 아예 안 옵니다. "그 프로세스에 RPC 호출이 없어서 조용한 것"과 "보호가 빠져서 조용한 것"을 구분할 수 없습니다. 그래서 매니저에게 주기적으로 "어느 프로세스에 DLL이 빠졌나"를 물어 상태에 반영합니다.

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RPC-13 | 에이전트는 `RpcInjectionProbeIntervalSec`(기본 60초, 0 이하면 끔) 간격으로 `rpcFwManager.exe /injection`을 실행해 출력을 읽는다. 같은 프로세스(PID+이름)가 **두 번 연속** 빠져 있을 때만 "확정 공백"으로 보고 상태를 fail로 바꾼다(막 시작한 프로세스는 몇 초 뒤 주입되므로 한 번은 봐준다). 메시지는 `RPC firewall not injected: spoolsv.exe(1234), …`이며 PID 순으로 5개까지 적고 나머지는 `(+n more)`. 조사 자체가 실패하면(exe 없음, 오류 종료, 시간 초과, 출력 해석 실패) `RPC injection status unknown: <원인>`으로 따로 보고한다. 보호 프로세스(PPL, Windows가 주입을 막는 프로세스)와 정보를 읽지 못한 프로세스는 fail이 아니다. LDAP 전용 모드면 조사하지 않는다. | M |
| FR-RPC-14 | `/injection` 출력 형식(계약): 첫 줄 `injection: injected=<n> missing=<n> protected=<n> unreadable=<n>`, 그다음 `missing: <pid> <이름>` 줄들, `protected: <pid> <이름>` 줄들. 종료 코드는 항상 0. 모르는 줄은 무시한다. 매니저 자신은 세지 않는다. | M |
| FR-RPC-15 | 상태를 계산하는 코드는 프로세스를 띄우지 않는다. 조사 결과는 주기 루프가 미리 구해 둔 값(캐시)을 읽는다. | M |

### 5.3 규칙 모델과 판정 원칙 (FR-RULE)

**이 절이 하는 일**: 규칙이 어떻게 생겼고, 여러 규칙이 동시에 맞을 때 무엇을 따르는지 정합니다. LDAP, RPC, Windows RPC 필터 모두 **같은 원칙**을 씁니다.

#### 5.3.1 공통 판정 원칙

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RULE-01 | **허용(allow)이 항상 이긴다.** 맞는 allow 규칙이 하나라도 있으면 목록에서 어디에 있든 허용한다. (옛 방식인 "위에서부터 처음 맞는 규칙" 방식이 아니다.) | M |
| FR-RULE-02 | 맞는 allow가 없고 차단(block) 규칙이 맞으면 차단한다. | M |
| FR-RULE-03 | 어떤 규칙에도 맞지 않으면 **허용하고 기록한다.** 그래서 "나머지는 모두 허용" 같은 규칙은 필요 없고, 규칙이 하나도 없으면 모든 요청이 허용 + 기록된다. | M |
| FR-RULE-04 | 같은 쪽(allow끼리, 또는 block끼리)에서 여러 규칙이 맞으면 **목록에서 앞에 있는 규칙**을 대표로 이벤트에 적는다. 순서가 영향을 주는 곳은 이것뿐이다. | M |
| FR-RULE-05 | 한 규칙 안에서 조건 종류끼리는 **모두 맞아야**(AND) 하고, 한 조건 안의 여러 값은 **하나만 맞으면**(OR) 된다. 예: `operations: [search], users: [A, B]`는 "검색이면서 사용자가 A 또는 B". | M |
| FR-RULE-06 | **기록(audit)은 허용/차단과 별개로 정한다.** block + audit:off면 기록 없이 조용히 차단한다. 단 두 경우는 설정과 상관없이 **항상 기록**한다. (1) allow가 같은 요청에 맞은 block을 이긴 경우(Overrode, "예외가 차단을 뒤집었다"). (2) 면제(except)로 규칙을 건너뛴 경우. 한 줄로 쓰면 `기록 = audit이 on || Overrode || 면제됨`. | M |
| FR-RULE-07 | **조건이 없는 allow("모두 허용")는 둘 수 없다.** allow가 항상 이기므로 이 규칙 하나가 모든 block을 무력화하기 때문이다. 포털 배포에 이런 규칙이 들어 있으면 **배포 전체를 거부**하고 기존 규칙을 유지한다. allow로 인정되는 최소 조건: LDAP은 사용자·그룹·IP 중 하나 이상에 실제 값이 있어야 하고, RPC는 uuid·opnum·addr·prot·sid 중 하나만 있으면 된다. action을 안 쓴 규칙은 allow로 본다. | M |
| FR-RULE-08 | 조건이 없는 block("명시적으로 허용한 것만 통과")은 허용한다. 단 DC의 복제·로그온 RPC까지 막히므로 필요한 allow를 먼저 넣고 적용해야 한다. | M |
| FR-RULE-09 | 규칙 하나만 잘못돼도 그 배포 전체를 적용하지 않는다(일부만 적용하는 일은 없다). | M |
| FR-RULE-10 | 판정 엔진은 Windows API나 후킹 라이브러리에 의존하지 않는 **순수 로직**으로 분리한다. 그래야 LSASS 없이 일반 테스트 프로그램에서 직접 호출해 검증할 수 있다. | M |

> **예시로 이해하기**
>
> ```
> #0 block  search  attributes=[ms-Mcs-AdmPwd]                        name="LAPS 비밀번호 읽기 차단"
> #1 allow  search  attributes=[ms-Mcs-AdmPwd] users=[CORP\laps-reader] name="LAPS 관리자 허용"
> ```
>
> - 일반 사용자 alice가 `ms-Mcs-AdmPwd`를 검색 → #0만 맞음 → **차단**, 기록.
> - 관리자 laps-reader가 같은 검색 → #0도 맞고 #1도 맞음 → allow가 이겨 **허용**, Overrode이므로 **항상 기록**.
> - 누군가 `cn`을 검색 → 아무 규칙도 안 맞음 → **허용**, 기록.

#### 5.3.2 LDAP 규칙 (config.json)

| 필드 | 값/형식 | 뜻 |
| --- | --- | --- |
| `name` | 문자열(겹치지 않게) | 규칙 이름. 판정에는 안 쓰고 이벤트에 "이 규칙이 맞았다"고 적는 용도 |
| `operations` | add, delete, modify, modifydn, search, compare, extended, `*` | 요청 종류 |
| `ips` | 단일 IP, IPv4/IPv6 CIDR(`10.0.0.0/24`처럼 대역을 적는 표기), `*` | 요청을 보낸 클라이언트 주소 |
| `users` | `DOMAIN\User`, `*` | 요청한 사용자. 대소문자 무시, 정확히 일치 |
| `groups` | `DOMAIN\Group`, `*` | 요청자가 속한 그룹(중첩 그룹 포함). 규칙을 받을 때 그룹 이름을 SID로 한 번 바꿔 두고 비교. 못 찾은 이름은 로그에 남고 아무에게도 안 맞음 |
| `dn` | DN 접미사, `*` | 대상 객체의 경로(DN)가 이 값으로 **끝나는지**. 예: `DC=corp,DC=local`이면 그 도메인 전체. 대소문자 무시 |
| `attributes` | 속성 이름 배열 | 요청한 속성 중 하나라도 있으면 맞음. 삭제·확장 요청은 속성이 없으므로 이 조건을 통과 |
| `oid` | 확장 작업 식별자 | 정확히 일치 |
| `filter` | LDAP 검색 조건식(RFC 4515 형식) | **뜻으로 비교**한다. 조건식을 분석해 정규화(괄호 평탄화, 정렬, 중복 제거, 소문자)한 뒤 "규칙의 조건이 요청 조건 안에 들어 있는지" 본다. 그래서 `(&(a)(b))`와 `(&(b)(a))`는 같고, 요청에 조건이 더 붙어도 맞는다. 조건식 문법이 틀리면 글자 포함 여부로 대신 비교 |
| `scope` | base, one, subtree | 검색 범위. 요청에 범위가 없으면 통과 |
| `action` | allow, block | `deny`라고 써도 block으로 바꿔 줌 |
| `audit` | on, off | 안 쓰면 on |
| `info` | 자유 글 | 설명. 판정에 안 씀 |
| `except` | `{"users":[…],"groups":[…],"ips":[…]}` | **이 규칙에서만** 빼 줄 대상. 지정한 항목끼리는 모두 맞아야 면제, 각 배열 안은 하나만 맞으면 됨. 아무것도 안 쓰거나 `*`만 쓰면 아무도 면제하지 않음(실수로 규칙 전체가 꺼지는 것을 막기 위해). except는 allow의 조건으로 치지 않음 |

추가 규칙:

- "조건 없음"은 여러 표기가 같은 뜻이다. 배열 조건: 안 씀·null·`[]`·`["*"]`. 문자열 조건(dn/oid/filter): 안 씀·null·`""`·`"*"`.
- 배열 안의 빈 문자열(`[""]`)은 뜻이 모호하므로 거부한다.
- 파일 맨 위에 `version`, `updatedAt`, `debug`, `rules`가 있다.
- 검색 조건식 분석 상한: 깊이 32, 항목 512개.

#### 5.3.3 RPC 규칙 (JSON ↔ `RpcFw.conf` 한 줄)

포털은 JSON으로 보내고, 에이전트가 `fw:` 한 줄로 바꿔 파일에 씁니다. 모든 필드는 선택이며, 안 쓴 필드는 "조건 없음"입니다.

| 필드 | 타입 | 기본값 | 뜻 / 파일에서의 토큰 |
| --- | --- | --- | --- |
| `name` | 문자열 | 없음 | 규칙 이름. `; name: …` 줄. 판정에 안 씀 |
| `uuid` | 문자열 | 조건 없음 | RPC 인터페이스 번호(어떤 RPC 서비스인지). 예: DCSync에 쓰이는 DRSUAPI = `e3514235-4b06-11d1-ab04-00c04fc2dcd2`. 정확히 일치, 대소문자·중괄호 무관 → `uuid:` |
| `opNum` | 정수 | 조건 없음 | 그 인터페이스 안의 함수 번호, 0~65535 → `opnum:` |
| `addr` | 문자열 | 조건 없음 | 호출한 쪽 IP 또는 CIDR 대역 → `addr:` |
| `protocol` | 문자열 | 조건 없음 | 전송 방식. 요청의 프로토콜 이름에 이 글자가 들어 있으면 맞음(`ip_tcp` → `ncacn_ip_tcp`) → `prot:` |
| `sid` | 문자열 | 조건 없음 | 호출자 SID 또는 짧은 별칭(`BA`=Builtin Administrators, `DA`=Domain Admins 등 Windows SDDL 별칭; 규칙을 받을 때 실제 SID로 바꿔 둠) → `sid:` |
| `action` | 문자열 | allow | allow/block, 소문자로 통일 → `action:` |
| `audit` | 불리언 | true | → `audit:` |
| `verbose` | 불리언 | false | DLL이 상세 디버그 출력을 남김(문제 진단용) → `verbose:true` |

추가 규칙:

- 값이 잘못된 규칙(uuid·opnum·addr 형식 오류, allow/block이 아닌 action, 값 안의 공백)은 포털 배포에서 거부한다. 파일을 직접 고쳐 넣었다면 DLL이 **그 줄을 통째로 버린다**. (조건만 빼고 쓰면 규칙이 조용히 넓어져 위험하기 때문. 옛날에는 `opnum:abc`가 "모든 opnum"으로 해석되는 문제가 있었다.)
- 호출한 쪽 IP를 알 수 없는 호출(named pipe 경유 등)에서 `addr` 조건은 **차단 쪽으로** 판정한다. 즉 addr가 있는 block에는 맞고, addr가 있는 allow에는 안 맞는다. ("관리 PC만 예외"라는 allow가 IP를 모르는 호출 전체를 허용하지 않게 하기 위해.) Windows 내장 필터(`flt:`)는 Windows 동작상 둘 다 안 맞는다.
- sid 조건은 다른 조건이 모두 맞은 규칙에서만, 호출당 최대 한 번 토큰을 읽는다.
- `rules`가 빈 배열이면 규칙이 모두 지워지고 "안 맞으면 허용 + 기록" 기본 동작만 남는다.
- 256자를 넘는 줄 뒤의 규칙이 사라지지 않아야 한다(옛 제품에서 고친 결함).

#### 5.3.4 빠르게 판정하는 방법 (설계 제약)

> **문제**: 요청마다 규칙 8,000개를 하나씩 다 비교하면 느립니다.
> **해법**: 규칙이 바뀔 때 한 번 "색인"을 만들어 두고, 요청마다 색인으로 후보를 몇 개로 줄인 뒤 그 몇 개만 꼼꼼히 비교합니다. 책 뒤의 찾아보기와 같습니다.

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-RULE-11 | 규칙이 바뀔 때 한 번 색인을 만든다. 규칙을 allow 그룹과 block 그룹으로 나누고, 값 하나로 찾을 수 있는 조건(LDAP: 작업·사용자·oid·범위·속성·그룹·IP, RPC: uuid·opnum·단일 IP)마다 "값 → 규칙 번호 집합" 표와 "이 조건을 안 쓴 규칙 집합"을 만든다. dn·filter·CIDR 대역은 값 하나로 못 찾으므로 꼼꼼 비교 단계에서만 본다. | M |
| FR-RULE-12 | 요청마다 조건을 "잘 걸러내는 순서"로 적용해 후보를 줄이고, 후보가 8개 이하가 되면 꼼꼼 비교로 넘어간다. 그룹 조건은 토큰을 읽어야 해서 비싸므로 맨 마지막에 둔다. **꼼꼼 비교가 최종 판단**이고 색인은 속도를 위한 보조일 뿐이다(모든 조건을 다시 확인한다). | M |
| FR-RULE-13 | 규칙 256개까지는 규칙 번호 집합(비트 묶음)을 메모리 할당 없이 다룬다. 목표: 규칙 8,192개에서 LDAP 판정 10µs 이하, RPC 1µs 이하. | S |
| FR-RULE-14 | 요청마다 비싼 값(요청자 그룹 SID 목록, 검색 조건식 분석 결과)은 처음 필요할 때 한 번만 계산해 재사용한다. | M |

### 5.4 포털과의 통신 (FR-PORTAL)

**이 절이 하는 일**: 에이전트가 포털에 자신을 알리고, 규칙을 받고, 상태를 보고하고, 로그 명령을 처리합니다.

#### 연결과 인증

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PORTAL-01 | 에이전트는 `ServerPortalUrl` + `WebSocketPath`(기본 `/ws/agent`)에 WebSocket으로 연결한다(`http://`는 `ws://`, `https://`는 `wss://`로). 연결 직후 `register`를 보낸다. 끊기면 **1초 → 2초 → 4초 … 최대 60초** 간격으로(지수 백오프) **횟수 제한 없이** 다시 연결한다. | M |
| FR-PORTAL-02 | 메시지 형식(봉투). 에이전트→포털: `{messageType, agentId, agentIp, payload}`. 포털→에이전트: `{messageType, data}`(data가 없으면 전체를 data로 봄). **응답은 요청과 같은 messageType**으로 보낸다(`_response` 같은 접미사 없음). payload 안에 messageType을 또 넣지 않는다. | M |
| FR-PORTAL-03 | 포털 인증: 설치 프로그램이 고정 토큰을 Windows DPAPI(이 컴퓨터에서만 풀 수 있는 암호화)로 암호화해 숨김 파일(`<ProgramData>\.portal-token`, SYSTEM과 관리자만 접근)에 저장한다. 에이전트는 시작할 때 한 번 읽어 WebSocket과 포털 REST 호출에 `Authorization: Bearer <토큰>` 헤더로 붙인다. Collector 통신에는 쓰지 않는다. **토큰 값은 어떤 로그에도 남기지 않는다.** 파일이 없으면 경고 한 번 남기고 그대로 시작하며, 포털이 401(인증 실패)로 거부한다. | M |

#### 메시지 목록

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PORTAL-04 | 지원하는 messageType: `register`(에이전트→포털, `{status:"running", startedAt}`), `unregister`(제거할 때만, 빈 payload), `heartbeat`(주기 전송), `health`/`health_request`, `log_level_change`, `ldap_config_push`, `ldap_config_pull`, `rpc_config_push`, `rpc_config_pull`, `rule_config_pull`/`config_pull`/`config_request`(옛 이름, LDAP 규칙 응답), `log_runtime`/`log_download`, `log_runtime_stop`, `log_file_list`, `log_file_download`. 모르는 타입(없어진 `rule_config_push`/`config_push` 포함)은 경고 로그만 남기고 무시한다(응답 없음). | M |
| FR-PORTAL-05 | `heartbeat`(생존 신호) payload: `{status, startedAt, message, eventsPerSecond, eventsPerMinute, eventsPerHour, acceptedPerDay, failedCount, pendingQueueCount}`. message는 status가 fail/off일 때만 채운다. `droppedCount` 필드는 없다(모든 유실은 최근 24시간 `failedCount` 하나로 보고). 간격 `HeartbeatIntervalSec`(기본 30초). | M |
| FR-PORTAL-06 | `health` 응답 payload: heartbeat 필드 + `cpuUsage, diskUsage, memoryUsage` + `header{success, message}`. | M |

#### 규칙 받기/보내기

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PORTAL-07 | `ldap_config_push` data: `{rules, version?, updatedAt?, debug?}`. 처리 순서: 버전 비교 → DLL용 표기 통일 → 검증(FR-RULE-07 포함) → `config.json` 안전 저장(이전 파일은 `.bak`으로) → 메모리 갱신. 응답 `{header{success, message}, validation_errors?}`. `rpcRules` 필드가 있어도 무시한다. | M |
| FR-PORTAL-08 | `ldap_config_pull` 응답: `{header, rules, version, updatedAt(UTC), debug, dllUpdated}`. `dllUpdated`는 DLL이 그 배포를 실제로 적용했는지 여부다(DLL이 10초마다 가져가므로 배포 직후에는 false일 수 있음). | M |
| FR-PORTAL-09 | `rpc_config_push` data: `{rules(필수), version?, updatedAt?}`. 처리: JSON 해석 → RPC 검증 → `RpcFw.conf` 저장 → `rpcFwManager.exe /update all`. 실패 응답 메시지는 원인별로 다르게 쓴다: RPC 꺼짐(`FirewallMode=Ldap`), JSON 해석 실패, 검증 실패(+validation_errors), 파일 쓰기 실패, 매니저 exe 없음, 매니저 오류 종료(stderr 포함). 뒤의 두 경우 "파일은 이미 저장되었고 적용만 안 됐다"고 메시지에 밝힌다. | M |
| FR-PORTAL-10 | `rpc_config_pull`은 DLL 상태가 아니라 **`RpcFw.conf` 파일**을 다시 읽어 push와 같은 형식으로 응답한다. 안 쓴 필드는 null. 메타 줄이 없으면 version/updatedAt도 null. | M |

#### 로그 제어와 REST 호출

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PORTAL-11 | 로그 제어 메시지: `log_level_change`(실행 중 로그 수준 변경), `log_runtime`(최근 로그 줄을 돌려주고 실시간 전송 시작, 이후 새 줄은 `log_runtime_appended`로 보냄), `log_runtime_stop`, `log_file_list`(로그 파일 목록), `log_file_download`(파일 전송, 나눠 보낼 수 있음). 모두 `header{success, message}`로 응답한다. | M |
| FR-PORTAL-12 | 시작할 때 REST(일반 HTTP 요청)로 규칙을 미리 받는다: `GET <포털>/api/rule/config/export?agent_id=<id>`. 받은 규칙은 push와 같은 검증을 거친다. 실패하면 5초 간격 3번 재시도한 뒤 디스크에 있는 `config.json`으로 진행한다. 검증에 실패한 규칙(조건 없는 allow 등)은 거부하고 디스크 규칙을 유지한다. | M |
| FR-PORTAL-13 | Collector 서버 목록 조회: `GET <포털>/api/cluster/collectors/running`. 이 호출은 **포털 TLS 설정**(`PortalTls`, `PortalInsecureSkipVerify`, `TlsCaCertPath`)을 따른다(Collector용 gRPC TLS 설정과 다름). 실행 중(RUNNING) 노드가 없거나 상태 값이 빠져 있으면 경고를 남긴다. | M |
| FR-PORTAL-14 | 상태 보고(HealthInfo)에 필드를 더할 때는 "포털은 모르는 필드를 무시한다"고 가정한다. 기존 필드 이름, 실패 사유 문구, 순서는 바꾸지 않는다(포털 화면이 그대로 보여 주므로). | M |

### 5.5 Collector로 이벤트 보내기 (FR-COLLECT)

**이 절이 하는 일**: 이벤트를 Collector 서버들에 빠르고 안전하게 보냅니다.

#### Collector 찾기

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-COLLECT-01 | Collector 주소는 **설치할 때 입력받지 않고 설정 파일에도 두지 않는다.** 에이전트가 포털 REST에서 목록을 받아 런타임에 채우고, LDAP·RPC 이벤트 모두 같은 목록을 쓴다. 옛 설정 키(`LdapfwGrpcUrls`/`RpcfwGrpcUrls`)는 비상용으로만 남긴다. 포털이 꺼져 있으면 직전 목록을 쓰거나, Collector에 직접 물어본다(gRPC `GetClusterMembers`). | M |
| FR-COLLECT-02 | 정상 연결 중에도 `ClusterDiscoveryIntervalSec`(기본 10초, 0 이하면 끔, 5보다 작으면 5로 올림)마다 목록을 다시 받고, 바뀌었을 때만 로그를 남긴다. 실제 전송 대상 노드 집합은 `TopologyRefreshIntervalSec`(기본 60초) 안에 반영된다. | M |

#### 전송 방식

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-COLLECT-03 | LDAP 이벤트는 `LdapfwCollectorService.IngestEvents`, RPC 이벤트는 `RpcfwCollectorService.IngestRpcEvents`로 보낸다. 둘 다 **클라이언트 스트리밍**(연결을 한 번 열고 이벤트를 계속 밀어 넣는 방식)이고, 같은 연결(포트)을 나눠 쓴다. 스트림을 닫으면 서버가 받은 수/실패한 수를 돌려준다. | M |
| FR-COLLECT-04 | 여러 Collector에 **돌아가며**(라운드 로빈) 보내고, 한 노드가 실패하면 다음 노드로 넘어간다(failover). 노드 프로세스가 죽은 경우(연결 끊김)와 응답이 없는 경우(시간 초과) 모두 다른 노드로 넘어가야 한다. 3번 연속 연결 실패는 상태 fail 사유 `Collector disconnected after 3 consecutive attempts: <LDAP/RPC gRPC> - <오류>`가 된다. | M |
| FR-COLLECT-05 | 스트림은 오래 쓰지 않는다. `GrpcStreamMaxMessages`(기본 10,000건) 또는 `GrpcStreamMaxAgeMinutes`(기본 60분)에 이르면 새 스트림을 연다. gRPC 오류가 나면 그 스트림은 버리고 다음 전송 때 새로 연다. | M |
| FR-COLLECT-06 | 암호화: `GrpcTls`가 true면 TLS(mTLS, 서버와 클라이언트가 서로 인증서로 신원을 확인하는 방식)를 쓴다. 클라이언트 인증서·개인키·서버 검증용 CA 경로(`GrpcTlsCertPath/KeyPath/CaCertPath`, 기본 `<ProgramData>\certs\client.crt / client.key / collector-ca.crt`)를 쓰고, 검증 생략(`GrpcInsecureSkipVerify`)은 기본 false. 인증서가 없으면 "mTLS 클라이언트 인증서가 설정되지 않았습니다…"처럼 원인이 분명한 오류를 남긴다. 검증을 우회하지 않고 재연결한다. | M |

#### 이벤트 내용

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-COLLECT-07 | LDAP 이벤트 변환(`GrpcOutputMode`): `enriched`(기본)는 메타 정보 5개(message_id = 고유 UUID, event_type, agent_id, agent_ip, timestamp) + DLL이 보낸 원본 12개 + 맞은 규칙 정보(matched_rule_json, matched_rule_name)를 채운다. `raw`는 DLL 원본만 채운다(디버깅용). source_ip는 IPv4 형식으로 통일한다. | M |
| FR-COLLECT-08 | `matched_rule_name`(LDAP·RPC)과 `matched_rule_json`(LDAP만)은 맞은 규칙이 있으면 **허용이든 차단이든** DLL이 보낸 값 그대로 채우고, 아무 규칙도 안 맞았으면 빈 문자열이다. 에이전트가 다시 계산하지 않는다. | M |
| FR-COLLECT-09 | event_type 값(LDAP): search→`LDAP_SEARCH_CALL`, add→`LDAP_ADD_CALL`, delete→`LDAP_DELETE_CALL`, modify→`LDAP_MODIFY_CALL`, modifydn→`LDAP_MODIFYDN_CALL`, compare→`LDAP_COMPARE_CALL`, extended→`LDAP_EXTENDED_CALL`, 설정 갱신→`CONFIG_UPDATED`, 보호 시작/해제→`PROTECTION_ADDED`/`PROTECTION_REMOVED`(내부 번호 257~266). RPC는 `RPC_CALL` 등. | M |
| FR-COLLECT-10 | 심각도(`level`): 차단이면 Warning, 허용이면 Information(LDAP·RPC 동일). | M |
| FR-COLLECT-11 | 통신 규격(protobuf, 구글이 만든 메시지 형식 정의 언어)을 바꿀 때 기존 필드 번호를 재사용하거나 바꾸지 않는다. 없애는 필드는 "예약(reserved)" 처리한다. 규격 변경은 Collector·포털과 함께 호환 시험을 해야 끝난다. | M |
| FR-COLLECT-12 | `SentEventLogEnabled`(기본 false)를 켜면 "실제로 Collector에 전송된" 이벤트를 `rpc-logs\ldap-sent-YYYYMMDD.log / rpc-sent-YYYYMMDD.log`에 따로 남긴다(전송 증거용). | S |

### 5.6 이벤트 파이프라인과 내구성 (FR-PIPE)

**이 절이 하는 일**: DLL이 만든 이벤트가 에이전트를 거쳐 Collector까지 가는 길을 정하고, 어느 구간에서 어떻게 잃지 않게 할지 정합니다.

```
[DLL 안]  판정 → JSON 한 줄 → 상한 있는 큐(8,192줄) → 전송 스레드 → 파이프
                                                                  │
[에이전트] 파이프 읽기 → 버퍼(8,192) → 정규화·분류·보강 → 메모리 큐(100,000) → 전송
                                                                            │ 실패하면
                                                                            ▼
                                                                     WAL(디스크) → 재전송
```

#### DLL 쪽 (LSASS·RPC 프로세스 안)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PIPE-01 | 이벤트 전송이 후킹 스레드를 **절대 막지 않는다.** 후킹 스레드는 상한 있는 큐(8,192줄·64MB)에 넣기만 하고 돌아온다. 별도 전송 스레드가 파이프에 쓰고(한 번에 500ms 제한), **성공해야** 큐에서 뺀다. 실패하면 100ms → 200ms → … 최대 5초 간격으로 재시도한다. 큐가 가득 차면 새 이벤트만 버리고 요청 처리는 영향받지 않는다(이미 판정·집행이 끝난 뒤이므로). | M |
| FR-PIPE-02 | 이벤트 번호(`NativeEventId`)와 발생 시각(`Timestamp`, 밀리초)은 큐에 넣기 전에 찍어서, 재전송해도 값이 같다. | M |
| FR-PIPE-03 | 전송 스레드는 자기 DLL이 "스레드가 도는 중에 메모리에서 내려가는" 일이 없도록 시작할 때 DLL 참조를 잡고 끝날 때 놓는다. 종료 요청은 플래그와 이벤트만 바꿔 DLL 로더가 잠겨 있는 상황에서도 안전하다. | M |

#### 에이전트 쪽

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PIPE-04 | 파이프 읽기와 처리를 **크기가 정해진 버퍼**(`PipeEventBufferCapacity` 8,192 / `RpcEventBufferCapacity` 10,000)로 분리한다. 처리가 느려져도 파이프 읽기가 막히지 않는다. 버퍼가 가득 차면 이벤트를 버리고 실패로 세며 상태를 "Queue full"로 바꾼다. 일정 비율 아래로 내려가면 정상으로 돌아온다. | M |
| FR-PIPE-05 | LDAP 이벤트 처리 단계: ① 정규화(에이전트 ID, 이벤트 번호, `"Blocked"/"Allowed"` → `"block"/"allow"`) → ② 초당 처리량 제한(`MaxEventsPerSecond`, 기본 0=무제한, 넘치면 실패로 셈) → ③ 관리 이벤트 처리(설정 갱신은 적용 이력에 기록, 보호 시작/해제는 상태 첨부) → ④ 규칙 묶음 해시 확인(DLL이 판정에 쓴 규칙이 최근 보낸 3개 중 하나인지, 아니면 경고만) → ⑤ AD 정보 보강(삭제 이벤트에 객체 종류·하위 개수, 수정류에 객체 종류를 AD에서 조회해 붙임; 검색은 너무 많아 생략; 실패해도 통과) → ⑥ 출력(큐 → Windows 이벤트 로그 → 최근 이벤트 파일). | M |

#### 메모리 큐와 WAL

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-PIPE-06 | **메모리 우선 + 실패분만 WAL**(LDAP·RPC 공용). 메모리 큐(`MaxQueueItems` 100,000)는 가득 차면 가장 오래된 것을 버리고(DropOldest) 넣는 쪽은 절대 기다리지 않는다. 전용 전송 작업이 큐에서 꺼내 바로 보내고, **실패한 이벤트만** WAL에 쓴다. WAL은 첫 실패 때 처음 초기화한다(정상일 때는 만들지도 않음). WAL에 쓰는 것도 3번 실패하면 유실로 센다. WAL에서 다시 보낼 때는 **성공한 것만** 지운다. 이전 실행이 남긴 WAL은 시작하자마자 열어 다시 보내고, 파일이 깨져 있어도 읽을 수 있는 부분부터 계속 처리한다. | M |
| FR-PIPE-07 | 전송 순서는 지키지 않는다. 이벤트마다 발생 시각이 있어 받는 쪽이 정렬할 수 있기 때문이다. 바로 보낼 수 있으면 WAL에 쌓인 것을 기다리지 않는다. | M |
| FR-PIPE-08 | WAL 한 레코드의 상한은 `FasterLogMaxRecordBytes`(500바이트). 큰 이벤트(2,000자 넘는 검색 조건 등)는 여러 레코드로 나눠 쓰고 읽을 때 합친다. 나눠 쓰는 도중의 레코드를 유실로 처리하면 안 된다. | M |
| FR-PIPE-09 | WAL에 아직 못 보낸 레코드가 `FasterLogFailurePendingThreshold`(10,000)를 넘으면 상태를 fail로 바꾸고 사유 `agent-fail: unconsumed WAL records N exceed T`를 보고한다. 아래로 내려가면 자동으로 running으로 돌아온다. | M |
| FR-PIPE-10 | 디스크 보호: 쓰고 난 뒤 사용률이 `MaxDiskUsagePercent`(95%)에 이를 것 같으면 새 WAL 쓰기를 막는다. 이 상태에서 Collector까지 꺼져 있으면 3번 확인한 뒤 실패로 세고 Critical 로그를 남긴다. | M |
| FR-PIPE-11 | 정상 종료 때는 메모리 큐에 남은 이벤트를 WAL로 옮기고, 정해진 시간 안에 포털에 종료 상태를 보낸다. 재시작하면 큐가 이어진다. | M |
| FR-PIPE-12 | 최근 LDAP 이벤트를 `recent-events.jsonl`에 남긴다(2,000줄쯤 되면 최근 1,000줄만 유지). | S |
| FR-PIPE-13 | `WriteToEventLog`(기본 false)를 켜면 에이전트의 경고 이상 로그를 Windows Application 이벤트 로그에도 기록한다. | S |

### 5.7 상태·지표 (FR-HEALTH)

**이 절이 하는 일**: 에이전트가 "지금 괜찮은가"를 스스로 판단해 포털에 알리고, 모니터링 도구가 읽을 수 있는 숫자를 내놓습니다.

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-HEALTH-01 | `HealthCheckIntervalSec`(30초)마다 상태를 수집해 판정한다. 실패 사유가 하나라도 있으면 `fail`, 없으면 `running`. 사유 여러 개는 `; `로 이어 붙인다. | M |
| FR-HEALTH-02 | 실패 사유 문구와 순서(기존 순서를 유지): `AD server down: LSASS process not found` / `AD server down: port 445 unreachable` / `DLL not injected into LSASS` / `Collector disconnected after 3 consecutive attempts: <채널>[ - <오류>]` / `Collector disconnected: WebSocket` / `LDAP queue failure: …` / `RPC queue failure: …` / `agent-fail: unconsumed WAL records N exceed T` / `[RPC ]Queue full 상태로 데이터 전송 불가` / `RPC injection status unknown: …` / `RPC firewall not injected: …`. | M |
| FR-HEALTH-03 | 상태 정보(HealthInfo) 필드: 대기 큐 수, 큐 크기(MB), 활성 규칙 수, 규칙 버전, 메모리·CPU·디스크 사용률, 디버그 모드 여부, 초/분/시간당 이벤트 수, 허용/차단 수, 총 처리 수, 하루 수락 수, 실패 수(최근 24시간을 1시간 단위로 세며 재시작하면 0), 마지막 규칙 배포 시각, 마지막 이벤트 시각, 상태, 상태 메시지, 에이전트 ID, 시각, 가동 시간, DLL 주입 여부, gRPC 연결 여부, 포털 연결 여부, RPC 주입된/빠진 프로세스 수. | M |
| FR-HEALTH-04 | RPC 처리 건수는 처리량 제한을 통과한 이벤트만 센다(LDAP과 같은 시점). | M |
| FR-HEALTH-05 | Prometheus(널리 쓰이는 모니터링 도구)가 읽을 수 있는 HTTP 주소를 연다(`MetricsPort`, Local/Dev 프로필 9101, Production은 0=끔). 지표: `ldapfw_queue_pending`, `ldapfw_queue_size_mb`, `ldapfw_queue_write_errors_total`, `ldapfw_rpc_queue_pending`. 핵심 처리에는 영향을 주지 않는다. **[결정 필요: 지표 이름 앞부분]** | S |
| FR-HEALTH-06 | 문제가 해결되면 fail 상태가 자동으로 running으로 돌아온다(사람이 손대지 않아도). | M |

### 5.8 로그와 로그 정리 (FR-LOG)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-LOG-01 | 주 로그는 날짜별 파일(`LogPath`, 예 `agent-20261102.log`)로 남긴다(Serilog 라이브러리 사용). 수준은 `LogLevel`(Debug/Information/Warning/Error)이며, 포털의 `log_level_change`로 실행 중에 바꿀 수 있다. | M |
| FR-LOG-02 | 보관: `LogRetentionDays`(30일) 지나면 삭제, `LogCompressAfterDays`(7일) 지나면 gzip 압축. 로그 드라이브 사용률이 `LogDiskThresholdPercent`(95%)에 이르면 압축·삭제를 더 적극적으로 하고, 삭제 뒤 사용률을 다시 확인한다. | M |
| FR-LOG-03 | LDAP 후킹 상세 로그는 디버그 설정이 켜졌을 때만 `<ProgramData>\ldapfw-hook.log`에 남긴다(민감한 검색 내용이 들어갈 수 있음). | S |
| FR-LOG-04 | 사람이 읽는 로그·문서·주석은 한국어로 쓴다. 코드 식별자와 커밋 제목의 기술 용어는 영어를 허용한다. | S |
| FR-LOG-05 | 토큰, 개인키, 큐 안의 이벤트 내용은 로그나 진단 수집에 절대 포함하지 않는다. | M |

### 5.9 설정 (FR-CONFIG)

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-CONFIG-01 | 설정은 여러 파일을 겹쳐 읽고 **뒤의 것이 앞의 것을 덮는다**: `appsettings.json` → `appsettings.{프로필}.json` → `appsettings.override.json`(설치 프로그램이 만듦) → 환경 변수 → 명령줄. 프로필을 정하는 환경 변수는 다른 .NET 프로그램과 겹치지 않는 전용 이름을 쓴다(기존 제품: `LDAPFW_PROFILE`, 기본 Local). **[결정 필요: 환경 변수 이름]** | M |
| FR-CONFIG-02 | 프로필(Local/Dev/Production)은 `MetricsPort`만 바꾼다(Local/Dev 9101, Production 0). 서버 주소·TLS·모드·경로는 설치 프로그램이 만든 override 파일에서 관리한다. | M |
| FR-CONFIG-03 | 기본 `appsettings.json`에 특정 고객의 URL이나 인증서를 넣지 않는다. 환경별 값은 override와 설치 옵션으로만 다룬다. | M |
| FR-CONFIG-04 | 설정 키와 기본값은 아래 표를 따른다. 키를 더하거나 기본값을 바꾸면 운영 가이드의 설정 표와 기본값 테스트를 함께 고친다. | M |

설정 키(`Agent` 구역). 괄호 없는 것은 그대로 쓰는 값입니다.

| 키 | 기본값 | 뜻 |
| --- | --- | --- |
| AgentId | auto | 포털·Collector가 이 에이전트를 부르는 이름. auto면 컴퓨터 이름 |
| ServerPortalUrl | https://mgmt-server:443 | 포털 주소 |
| WebSocketPath | /ws/agent | 포털 WebSocket 경로 |
| ServerGrpcUrls | [] | Collector 주소. 비워 두면 런타임에 포털에서 채움 |
| LdapfwGrpcUrls / RpcfwGrpcUrls | 없음 | 옛 방식 비상용 |
| FirewallMode | Both | Ldap / Rpc / Both(둘 다) |
| ConfigFilePath | `<ProgramData>\config.json` | LDAP 규칙 파일 |
| HookDllPath | `<ProgramFiles>\ldapFW.dll` | LDAP DLL 경로 |
| RpcHookDllPath | `<ProgramFiles>\rpcFireWall.dll` | RPC DLL 경로. 이 폴더가 RpcFw.conf와 매니저의 기준 위치 |
| QueueDirectory / RpcQueueDirectory | `<ProgramData>\ldap-queue` / `rpc-queue` | WAL 폴더 |
| MaxQueueItems / RpcMaxQueueItems | 100,000 | 메모리 큐 크기 |
| PipeEventBufferCapacity / RpcEventBufferCapacity | 8,192 / 10,000 | 파이프 수신 버퍼 크기 |
| RpcPipeMaxInstances | 32 | RPC 파이프 서버 개수 |
| MaxEventsPerSecond | 0 | 초당 처리 상한(0=없음) |
| MaxDiskUsagePercent | 95 | 이 사용률에 이르면 WAL 쓰기 중단 |
| FasterLogProducerCapacity / CommitBatchSize / CommitIntervalMs / MaxRecordBytes / FailurePendingThreshold / PageSizeMB / MemorySizeMB / SegmentSizeMB / ConsumerRetryMs | 32768 / 256 / 20 / 500 / 10000 / 1 / 64 / 1024 / 1000 | WAL 세부 조정값 |
| GrpcOutputMode | enriched | raw / enriched |
| GrpcStreamMaxMessages / GrpcStreamMaxAgeMinutes | 10,000 / 60 | 스트림 교체 기준 |
| GrpcTls / PortalTls | false / true | 암호화 사용 여부 |
| GrpcTlsCertPath / GrpcTlsKeyPath / GrpcTlsCaCertPath | "" (설치 시 certs 경로로 채움) | Collector 인증서 파일 |
| GrpcInsecureSkipVerify / PortalInsecureSkipVerify | false / 없음 | 인증서 검증 생략(운영에서 금지) |
| TlsCertPath / TlsKeyPath / TlsCaCertPath / InsecureSkipVerify | "" / "" / "" / true | 포털 TLS 옛 키 |
| HeartbeatIntervalSec / HealthCheckIntervalSec / RestHeartbeatIntervalSec | 30 / 30 / 5 | 각종 주기(초) |
| RpcInjectionProbeIntervalSec | 60 | RPC 주입 조사 주기(0 이하면 끔) |
| TopologyRefreshIntervalSec / ClusterDiscoveryIntervalSec | 60 / 10 | 전송 노드 집합 갱신 / Collector 목록 재조회 |
| ReconnectInitialDelaySec / ReconnectMaxDelaySec | 1 / 60 | 재연결 대기 시작값 / 최대값 |
| LogLevel / LogPath / LogRetentionDays / LogCompressAfterDays / LogDiskThresholdPercent | Information / `…\logs\agent-.log` / 30 / 7 / 95 | 로그 |
| SentEventLogEnabled / WriteToEventLog / EnableLogStreaming | false / false / false | 선택 기능 |
| MetricsPort | 9101 (Production 0) | Prometheus 포트 |
| NtdsaiOffsets | 설치 시 계산값 | 진단 기록용. 실제 후킹에는 쓰지 않음(매번 새로 계산) |

### 5.10 설치와 배포 (FR-INSTALL)

**이 절이 하는 일**: 설치 파일(MSI, Windows 표준 설치 패키지) 하나로 모든 구성 요소를 설치·업그레이드·제거합니다.

| ID | 요구사항 | 우선순위 |
| --- | --- | --- |
| FR-INSTALL-01 | 하나의 64비트 MSI(WiX 도구로 제작)로 다음을 설치한다: 에이전트 서비스(.NET 런타임을 포함한 단일 exe), 네이티브 DLL 4종(ldapFW, ldapMessages, rpcFireWall, rpcMessages), RPC 매니저 exe, 함수 주소 진단 스크립트, 심볼 서버 연동 DLL(symsrv.dll), 설정 기본값, 인증서 샘플. | M |
| FR-INSTALL-02 | 설치 위치: `Program Files\<제품>`(에이전트, 설정, 네이티브 복사본, 도구, RpcFw.conf), `ProgramData\<제품>`(규칙, 큐, 인증서, 로그, 토큰), `System32`(LSASS와 RPC 프로세스가 로드하는 네이티브 DLL). 네이티브 DLL은 C++ 런타임을 안에 포함해(정적 링크) VC++ 재배포 패키지를 따로 설치하지 않는다. | M |
| FR-INSTALL-03 | 설치 옵션(MSI 속성): `SERVER_PORTAL_URL`, `FIREWALL_MODE`(Ldap/Rpc/Both), `AGENT_PROFILE`(Local/Dev/Production 중 선택), `AGENT_ID`, `USE_TLS`(포털), `GRPC_TLS`(Collector), `TLS_CERT_DIR`, `RUN_OFFSET_EXTRACTION`(설치 중 함수 주소 계산 여부), `REBOOT`. 화면 설치와 `/qn` 무인 설치가 같은 옵션을 쓴다. Collector 주소 입력란은 없고, 옛 옵션 `SERVER_GRPC_URLS`를 주면 오류 없이 무시한다. | M |
| FR-INSTALL-04 | 설치 중 실행하는 추가 작업(Custom Action)과 순서: 파일 복사 → override 설정 파일 생성 → 포털 토큰 저장(고정 토큰을 DPAPI로 암호화, 설치·재설치·업그레이드마다 덮어씀) → 기본 규칙 파일 생성 → 함수 주소 계산(선택, 실패해도 설치는 계속) → 빈 RpcFw.conf 생성(없을 때만) → 서비스 시작 → RPC 매니저 등록·시작(Rpc/Both 모드일 때). | M |
| FR-INSTALL-05 | Windows 서비스 등록: 서비스 이름과 표시 이름, LocalSystem 계정, 자동(지연) 시작, 실패 시 1·2·3차 모두 재시작(5초 뒤, 실패 횟수는 하루 뒤 초기화). | M |
| FR-INSTALL-06 | `REBOOT=ReallySuppress`로 **DC를 자동 재부팅하지 않는다.** LSASS가 잡고 있는 DLL은 다음 부팅 때 교체되도록 예약되고(Windows의 PendingFileRenameOperations 기능), MSI는 종료 코드 3010("성공, 재부팅 필요")을 돌려줄 수 있다. | M |
| FR-INSTALL-07 | 재설치·업그레이드 때 설치 화면에 이전 입력값(레지스트리 `HKLM\Software\<회사>\<제품>\Settings`에 저장)을 미리 채운다. 인증서 3종은 설치할 때마다 덮어쓴다. **[결정 필요: 고객이 바꾼 인증서를 보존할지. 기존 제품은 덮어씀]** | M |
| FR-INSTALL-08 | 제거: 두 서비스 제거, 후킹 해제(제거 표시 파일 → DLL 빼기 신호 → 포털에 `unregister`), 데이터 폴더와 토큰 파일 삭제. MSI가 만든 RpcFw.conf도 삭제. System32의 네이티브 DLL, ProgramData 데이터, 인증서는 정책에 따라 남을 수 있다. | M |
| FR-INSTALL-09 | 업그레이드는 "옛 제품 제거 후 새 제품 설치"(MSI major upgrade) 방식. 릴리스마다 MSI 버전, .NET 버전, 어셈블리 버전, 파일 버전을 **의도적으로 올린다.** 같은 버전으로 다시 만든 MSI는 정식 업그레이드에 쓰지 않는다(파일이 교체되지 않을 수 있음). | M |
| FR-INSTALL-10 | 빌드는 PowerShell 스크립트 하나가 처음부터 끝까지 한다: LDAP 네이티브 → RPC 네이티브 → .NET 게시 → 설치 파일 모으기 → 코드 서명 → MSI 생성 → MSI 서명. Visual Studio에서는 이 스크립트를 부르는 래퍼 프로젝트를 쓴다. | M |
| FR-INSTALL-11 | 코드 서명: 네이티브 DLL 4종, 매니저 exe, 서비스 exe, MSI에 SHA256 서명과 시각 도장(RFC 3161 타임스탬프)을 붙인다. 서명 인수가 없으면 경고만 내고 서명 없이 빌드한다. WDAC(Windows Defender Application Control, 허용된 프로그램만 실행하는 보안 정책)가 켜진 서버에서는 서명자나 파일 해시를 허용 목록에 넣어야 한다. | M |
| FR-INSTALL-12 | 지원 OS: Windows Server 2016 / 2019 / 2022 DC. 설치 후 5번 이상 재부팅해도 LSASS 크래시(Application 이벤트 1000)와 자동 재부팅이 없어야 한다. | M |

### 5.11 시작·종료·제거 동작과 실패 시 동작 (FR-LIFE)

#### 상황별 동작

| 상황 | 에이전트 | DLL(LSASS 안) |
| --- | --- | --- |
| 서비스 시작 | 토큰 읽기 → 함수 주소 계산 → 포털 REST로 규칙 미리 받기 → 주입(또는 재연결) → 포털 WebSocket `register` → Collector 목록 받기 → 파이프라인·상태·주입 조사 루프 시작. 주입에 실패해도 서비스는 계속 돈다 | 첫 규칙 수신 → 후킹 → `protection_added` |
| 서비스 재시작·업그레이드·재부팅 전 종료 | 파이프와 핸들만 정리, DLL 빼기 신호는 보내지 않음, 종료 상태 하트비트 전송, 메모리 큐를 WAL로 옮김 | LSASS에 남아 마지막 규칙으로 계속 보호. 이벤트는 큐에 쌓였다가 재연결 후 전송 |
| 제품 제거 | 제거 표시 파일 감지 → DLL 빼기 신호 → `unregister` | 10초 안에 후킹 해제 → `protection_removed` → 스스로 언로드 |
| 포털이 오래 꺼짐 | 횟수 제한 없이 재연결. Collector 전송은 계속됨 | 영향 없음 |
| Collector가 모두 꺼짐 | WAL에 보관, 대기 수 증가, 복구 후 재전송 | 영향 없음 |
| 네트워크가 소리 없이 끊김(연결 거부 응답 없이 패킷만 사라짐) | 연결 유지 확인(keepalive) 시간 동안 "보냈다"고 잘못 알 수 있음 **[미결 Q-1: Collector의 수신 확인(ACK) 도입 또는 keepalive 간격 조정]** | — |

#### 실패했을 때 기본 동작 (어느 쪽으로 기우는가)

| 실패 | 동작 | 방향 |
| --- | --- | --- |
| 함수 주소 하나라도 못 구함 | 주입하지 않음, 에이전트는 계속 실행 | fail-closed(주입 안 함) |
| DLL이 첫 규칙을 못 받음·주소 누락 | `protection_removed` 보내고 스스로 빠짐 | 보호 없음(로그) |
| 새 규칙 읽기·적용 실패 | 이전 규칙 유지 | 마지막 정상 규칙 |
| 규칙이 오기 전에 요청이 들어옴 | 빈 규칙 = 전부 허용 + 기록 | fail-open |
| 후킹 안에서 예외·메모리 오류 | 판정 전이면 원래 함수 호출, 후면 판정 유지 | fail-open / 판정 보존 |
| 요청자 토큰을 못 엶 | 그룹 없음으로 처리 | 그룹 조건 allow·면제가 안 걸림 |
| 그룹 이름을 SID로 못 바꿈 | 그 이름의 조건은 아무에게도 안 맞음 | 로그 |
| 규칙의 검색 조건식 문법 오류 | 글자 포함 여부로 대신 비교 | 로그 |
| DLL 안 이벤트 큐 가득 | 이벤트만 버림, 요청 처리는 그대로 | 기록 유실 |
| 에이전트 버퍼·메모리 큐 가득 | 버리고 실패로 셈 / 가장 오래된 것 버림 | 기록 유실 |
| Collector 장애 | WAL 보관 후 재전송 | 유실 없음(디스크 한도 안) |
| RPC 매니저 exe 없음·실패 | 파일은 저장, 포털에 실패 응답, 재시작 때 재시도 | 로그 |

> 위 표의 "방향"(fail-open ↔ fail-closed)을 바꾸는 변경은 반드시 사람이 승인하는 관문을 둡니다.

---

## 6. 비기능 요구사항

| ID | 분류 | 요구사항 |
| --- | --- | --- |
| NFR-01 | 안전성 | LSASS·RPC 프로세스 안에서 도는 코드는 기다리는 I/O, 긴 대기, 되돌아오는 LDAP 조회, 상한 없는 큐를 금지한다. 후킹 본문은 예외 울타리를 반드시 통과한다. 여러 스레드가 함께 보는 데이터는 "원자적으로 바꿔 끼우는 스냅샷"과 "잠금으로 보호하는 연결 목록" 둘뿐이다. |
| NFR-02 | 성능 | 판정 시간이 규칙 수에 거의 비례하지 않는다(5.3.4). 정상일 때 에이전트 큐는 디스크를 쓰지 않는다. "안 맞는 요청도 기록"하므로 늘어난 이벤트 양을 큐·파이프·gRPC가 감당해야 한다. |
| NFR-03 | 내구성 | Collector 장애 중 이벤트 유실 0(디스크 한도 안). 서비스 강제 종료나 VM 전원 차단 뒤 재시작해도 WAL이 깨진 부분을 건너뛰고 계속 처리한다. |
| NFR-04 | 보안 | 파이프는 SYSTEM만 접근. 포털 토큰은 암호화·숨김·권한 제한, 로그 금지. 개인키 반출 금지, 운영에서 인증서 검증 우회 금지. 규칙 이름이나 버전 문자열로 Windows RPC 필터를 몰래 만드는(`flt:` 주입) 일이 불가능해야 한다. |
| NFR-05 | 호환성 | Windows Server 2016/2019/2022. VC++ 재배포 패키지 없는 서버에서 동작. WDAC 환경은 서명된 빌드. RunAsPPL LSASS는 지원 범위 밖이며 원인을 로그에 분명히 남긴다. |
| NFR-06 | 운영성 | 운영자가 운영 가이드만으로 설치 후 점검, 설정 변경, 인증서 교체, 큐·디스크 점검, 장애 대응, 진단 수집(개인키·이벤트 내용 제외, 개인정보 가림)을 할 수 있다. |
| NFR-07 | 관측성 | 하트비트와 상태 응답에 실패 사유가 사람이 읽는 문장으로 실린다. 이벤트에 규칙 묶음 해시가 실려 "어떤 규칙으로 판정했는지" 추적할 수 있다. 규칙 적용 이력 파일로 배포가 적용됐는지 증명한다. |
| NFR-08 | 테스트 가능성 | 판정·정규화·변환·파싱 같은 순수 논리는 I/O와 분리해 일반 테스트에서 직접 호출한다. C#과 C++이 주고받는 데이터 형식은 저장소 안의 **공용 예시 파일**을 양쪽 테스트가 같이 읽는다(한쪽만 바꾸면 양쪽이 같이 실패). 후킹 본문은 자동 테스트가 없으므로 빌드 + 코드 리뷰 + 실제 서버 시험으로 검증한다. |
| NFR-09 | 유지보수성 | C# 프로젝트 의존 방향: Core(모델·인터페이스·검증) ← Infrastructure / Communication / Injection ← Service(조립). 바깥 프로젝트끼리는 참조하지 않는다. 파일 300줄, 함수 인자 3개, 주석 비율 같은 구조 제한과 설계 4원칙(응집도·결합도·단일 책임·가독성)을 도구로 검사한다. **[결정 필요: 기존 제품의 개발 하네스(자동 검사·역할별 AI 에이전트)를 얼마나 가져올지]** |
| NFR-10 | 언어 | 문서·로그·주석은 한국어. 포털로 보내는 일부 메시지(`RPC firewall이 비활성화되어 있습니다(FirewallMode).` 등)는 약속된 문구이므로 그대로 유지한다. |

---

## 7. 외부와의 약속(계약)

새 제품이 포털·Collector·네이티브 DLL과 맞물리려면 아래 형식을 지켜야 합니다. **한쪽을 바꾸면 반대쪽도 같은 변경에서 바꿉니다.**

| 계약 | 쓰는 쪽 → 읽는 쪽 | 형식 요약 |
| --- | --- | --- |
| LDAP 이벤트 파이프 | ldapMessages.dll → 에이전트 | JSON 한 줄씩(NDJSON): Operation, SourceIp, SourcePort, User, Dn, Filter, Scope, Oid, Attributes[], Action("Allowed"/"Blocked"), MatchedRuleName, Overrode, RulesetHash, MatchedRuleJson, ExemptedRuleIndex, ExemptedRuleName, NativeEventId, Timestamp(밀리초). 관리 이벤트(보호 시작/해제, 설정 갱신) 포함 |
| RPC 이벤트 파이프 | rpcMessages.dll → 에이전트 | JSON 한 줄씩: FunctionName, ProcessID, ProcessName, Protocol, Endpoint, SourceAddress, UuidString, OpNum, ClientName, AuthnLevel, AuthnSvc, SrcPort, DestAddress, DstPort, ClientSID, Action, MatchedRuleName, NativeEventId, Timestamp (예시 파일 `contracts/rpc-event/allow-full.jsonl`) |
| LDAP 규칙 파이프 | 에이전트 → ldapFW.dll | `{rules[], debug, logPath, offsets{…}}` JSON. "조건 없음"은 통일된 표기(FR-LDAP-09) |
| RPC 공유 메모리 | rpcFwManager.exe → rpcFireWall.dll | `Global\RpcFwRules`. 머리말(`ver:`/`hash:`) + `!start!`…`!end!` 사이에 파일 내용 그대로 |
| `RpcFw.conf` | 에이전트 ↔ 매니저 / RPC DLL | 첫 줄 `; meta …`, 규칙마다 `; name: …` + `fw:…`, 직접 넣는 `flt:…` |
| `/injection` 출력 | rpcFwManager.exe → 에이전트 | FR-RPC-14 (예시 파일 `contracts/rpc-injection/sample-scan.txt`) |
| Collector gRPC | 에이전트 → Collector | 서비스 3개: `LdapfwCollectorService.IngestEvents`, `RpcfwCollectorService.IngestRpcEvents`, `AgentClusterService.GetClusterMembers`. LDAP 이벤트 필드 번호: 1~5 메타, 10~21 DLL 원본, 30 matched_rule_json, 31 matched_rule_name. RPC 이벤트: 1~5 메타, 11~23 DLL 원본, 30 action, 31 level, 32 matched_rule_name |
| 포털 WebSocket | 에이전트 ↔ 포털 | 봉투(FR-PORTAL-02), 메시지 종류(FR-PORTAL-04) |
| 포털 REST | 에이전트 → 포털 | `GET /api/rule/config/export?agent_id=…`, `GET /api/cluster/collectors/running`, Bearer 토큰 |
| DLL 빼기 신호 | 에이전트 → ldapFW.dll | 이벤트 객체 `Global\LdapFwUninstalledEvent` |

---

## 8. 파일과 데이터는 어디에 있나 (기존 제품 값)

| 위치 | 내용 |
| --- | --- |
| `C:\Program Files\<제품>\` | 서비스 exe, appsettings*.json, appsettings.override.json, ldapFW.dll, ldapMessages.dll, rpcFireWall.dll, rpcMessages.dll, rpcFwManager.exe, RpcFw.conf, 함수 주소 진단 스크립트 2개, symsrv.dll |
| `C:\ProgramData\<제품>\` | config.json(LDAP 규칙), config.json.bak(직전 규칙), config-apply-history.json(적용 이력), logs\, ldapfw-hook.log, recent-events.jsonl, ldap-queue\, rpc-queue\, rpc-logs\, certs\(client.crt, client.key, collector-ca.crt), .portal-token(숨김) |
| `C:\Windows\System32\` | ldapMessages.dll, ldapFW.dll, rpcFireWall.dll, rpcMessages.dll |
| 레지스트리 | `HKLM\Software\<회사>\<제품>\Settings`(설치 입력값), 시스템 환경 변수 `<접두어>_PROFILE` |
| Named Pipe | `\\.\pipe\LDAPFW`(규칙), `\\.\pipe\LdapFwAgentPipe`(LDAP 이벤트), `\\.\pipe\RpcFwAgentPipe`(RPC 이벤트) |
| 커널 객체 | `Global\LdapFwUninstalledEvent`(DLL 빼기 신호), `Global\RpcFwRules`(RPC 규칙 공유 메모리) |

---

## 9. 어떻게 검증하나

### 9.1 자동 검증

- C# 테스트: Core, Communication, Injection, Service, Architecture(의존 방향 검사) 프로젝트.
- C++ 테스트 프로그램: LDAP 공통 논리, LDAP 후킹 울타리·이벤트 JSON·재시도 큐, RPC 정책·필터 배치·공유 메모리 머리말·명령줄·주입 보고, RPC 이벤트 JSON.
- C#↔C++ 공용 예시 파일을 양쪽 테스트가 읽는다.
- 구조 제한, 네이티브 설계 규칙(후킹 울타리, 중복 파일, 인코딩), 스펙↔테스트 연결, 테스트 약화 방지 검사. **[결정 필요: 어디까지 도입할지]**

### 9.2 실제 서버에서의 수용 시험 (기존 제품의 60개 시나리오를 요약)

| 영역 | 꼭 확인할 것 |
| --- | --- |
| 설치·재설치·제거 | 포털 주소만 묻는 설치, 토큰 파일 권한·암호화, 이전 값 미리 채움, RpcFw.conf 위치, VC++ 없는 서버에서 주입, 옛 옵션 무시, 완전 제거, WDAC 서버에서 차단 이벤트(CodeIntegrity 3033) 없음 |
| 시작·LSASS 주입 안정성 | OS별로 5번 재부팅해도 크래시 없음, WS2022에서 함수 버전 정확, 잘못된/거대한 규칙에도 LSASS 생존, 값이 비어 있는 요청 처리, RunAsPPL·후킹 실패 원인 로그 |
| 포털 연결·인증 | 세 경로 모두 토큰 첨부, 토큰 삭제 시 401 + 디스크 규칙으로 진행, 자체 서명 포털 TLS 설정 분리, 오래 꺼졌다 켜져도 자동 복구 |
| Collector 찾기·암호화 | 시작 시 목록 로그 1회, 10초 안에 변경 감지, 포털 다운 시 대체 경로, 주기 보정, 인증서 누락 오류 문구, RUNNING 없음 경고 |
| 이벤트 파이프라인·장애 내성 | DLL 값이 그대로 전달, 여러 프로세스가 RPC 파이프에 동시 접속, 노드 종료/무응답 시 다른 노드로, 모두 꺼지면 WAL 증가·복구 후 감소, 소리 없는 네트워크 끊김 측정, 디스크 95%에서 Critical, 전원 차단 후 복구, 긴 검색 조건 분할·조립, 버퍼 가득·처리량 제한 복귀, 부하 |
| 하트비트·상태 | droppedCount 없음, 24시간 failedCount, 장애 해소 후 복귀, RPC 처리 건수 시점 |
| 규칙 배포/조회 | 정상 push·pull, 조건 없는 allow 거부 + 기존 유지, 메타 줄 UTC, RPC 실패 원인별 메시지, `flt:` 몰래 넣기 방지, 없어진 메시지 무시, pull 응답 UTC, 시작 시 REST 규칙 거부 |
| 실제 트래픽 판정 | 허용 우선 + Overrode, 안 맞으면 허용 + 기록, except 면제, 검색 조건·범위·그룹·`*`/null/[] 표기, RPC 차단 → ACCESS_DENIED, `flt:` 허용 우선·opnum, verbose |
| 운영 기능 | 로그 제어 5종, 로그 디스크 보호·보관, 정상 종료 시 상태 전송과 큐 이어짐 |

---

## 10. 전제와 제약

1. 포털과 Collector 코드는 이 저장소에 없다. 포털이 모르는 상태 필드를 무시하는지, `droppedCount` 삭제와 옛 메시지 이름 응답을 처리하는지는 포털 담당자에게 확인해야 한다 **[미결 Q-3]**.
2. `ntdsai.dll` 내부 구조는 Microsoft가 공개하지 않았다. Windows 업데이트로 구조가 바뀌면 후킹이 깨질 수 있다. 그래서 매번 주소를 새로 구하고, 못 구하면 주입하지 않는 것이 필수다.
3. 인터넷이 안 되는 DC는 심볼 서버에 접속할 수 없다. symsrv.dll과 미리 받아 둔 심볼 캐시(`C:\Symbols`)가 있어야 주입된다.
4. Windows 내장 RPC 필터는 named pipe로 들어온 호출의 IP를 알 수 없고, 함수 번호 조건은 일부 Windows 버전에서만 된다.
5. 포털 화면에는 audit 설정이 없어서 포털에서 만든 규칙은 모두 audit:on으로 배포된다.

---

## 11. 아직 답을 못 낸 것 (기존 제품에서 이어받음)

| ID | 결정할 내용 | 판단 근거 |
| --- | --- | --- |
| Q-1 | 전송 확인(ACK) 없이 "보냈다"로 치는 문제: Collector의 ACK 도입 또는 keepalive 조정 | 소리 없는 네트워크 끊김 측정 결과 |
| Q-2 | gRPC 전송기가 특정 예외(RpcException) 말고 다른 예외에서는 죽은 스트림을 안 닫는 문제를 고칠지 | 죽은 노드 재시도 빈도 |
| Q-3 | 포털이 droppedCount 삭제와 옛 메시지 이름 응답을 처리하는지 | 포털 담당 확인 |
| Q-4 | `ips: ["0.0.0.0/0"]`처럼 사실상 "모두"를 뜻하는 allow를 막을지 | 운영 정책 |
| Q-5 | 작업 종류만 적은 관찰용 allow를 거부하는 것이 운영 규칙에 문제없는지 | 운영 규칙 점검 |
| Q-6 | 코드 서명 인증서 확보와 고객 WDAC 정책 등록 | 설치 시험 결과 |
| Q-7 | 디스크 config.json에 직접 넣은 조건 없는 allow를 경고만 하고 적용하는 현재 동작을 받아들일지 | 운영 정책 |
| Q-8 | 주입이 빠진 RPC 프로세스에 다시 주입할지 | 주입 가시성 운영 데이터 |
| Q-9 | LDAP의 Overrode·면제 정보를 Collector 이벤트에도 실을지(지금은 에이전트까지만 전달) | 포털/Collector 요구 |
| Q-10 | `health` 응답에 RPC 전용 수치(큐·연결)를 넣을지 | 포털 요구 |

---

## 12. 새 제품에서 다시 생각해 볼 설계 결정

기존 제품의 결정 중 **그대로 가져갈지** 정해야 하는 것들입니다. 기본은 그대로 가져가되, 바꾸려면 이유와 영향(통신 규격·포털·Collector)을 적습니다.

| # | 기존 결정 | 그대로 가면 | 바꾸면 |
| --- | --- | --- | --- |
| D-1 | 판정은 DLL만 하고 에이전트는 다시 계산하지 않음 | C#은 검증과 표기 통일만 | 에이전트 재계산을 넣으면 해시 확인·규칙 정보 전달 약속이 바뀜 |
| D-2 | 허용 우선(옛 "처음 맞는 규칙" 방식 폐기) | 포털 검증 규칙과 일치 | 포털·문서·테스트 전면 수정 |
| D-3 | RPC 규칙 원본 = RpcFw.conf 텍스트 하나 | 매니저·DLL 수정 없음 | JSON 원본을 두려면 매니저 파서 변경(기존 제품에 "RPC 규칙 JSON 전환 계획" 설계안 있음) |
| D-4 | Collector 주소를 포털에서만 받음 | 설치 입력 단순 | 포털 없는 환경을 지원하려면 설치 옵션 복원 |
| D-5 | 고정 포털 토큰을 설치 파일에 내장 | 토큰 바꾸려면 MSI 재빌드 | 설치 시 토큰 입력 또는 등록 API 검토 |
| D-6 | 메모리 우선 + WAL은 실패분만(순서 비보장) | 정상일 때 디스크 I/O 0 | 순서 보장이 필요하면 WAL 상시 경로로 회귀 |
| D-7 | 하트비트에 droppedCount 없음, failedCount 24시간 창 | 포털 호환 확인 필요(Q-3) | — |
| D-8 | 인증서를 설치할 때마다 덮어씀 | 고객 인증서 유실 위험 | 덮어쓰지 않기 또는 외부 폴더 참조 |
| D-9 | 네이티브 DLL을 System32에도 설치 | 제거 후 남을 수 있음 | 설치 폴더로 단일화 검토 |
| D-10 | 개발 하네스(스펙 → 시나리오 → 테스트 순서, 자동 검사, 역할별 AI 에이전트) | 품질 보증에 비용 | 새 저장소에서 도입 범위 결정(NFR-09) |

---

## 13. 용어집

가나다·알파벳 순이 아니라 **이해 순서**로 묶었습니다.

### 기본 환경

| 용어 | 뜻 |
| --- | --- |
| AD (Active Directory) | 회사의 사용자·컴퓨터·그룹 정보를 담은 Windows 디렉터리 서비스 |
| DC (Domain Controller) | AD를 운영하는 서버. 로그인 검사와 계정 관리의 중심 |
| LSASS (lsass.exe) | DC 안에서 로그인과 AD 데이터베이스 처리를 맡는 핵심 프로세스. 죽으면 서버가 재부팅됨 |
| ntdsai.dll | LSASS 안에서 AD 데이터베이스와 LDAP 요청을 처리하는 Microsoft DLL. 내부 구조는 비공개 |
| LDAP | AD 데이터를 읽고 쓰는 표준 프로토콜. 요청 종류: 검색·추가·삭제·수정·이름 변경·비교·확장 |
| RPC | 네트워크 너머의 프로그램 함수를 호출하는 Windows 방식. 많은 공격이 이 위에서 일어남 |
| rpcrt4.dll | Windows RPC 런타임. 이 DLL을 로드한 프로세스가 "RPC를 쓰는 프로세스" |
| SID | Windows가 계정·그룹마다 붙이는 고유 번호(`S-1-5-21-…`). 이름이 바뀌어도 SID는 안 바뀜 |
| SDDL 별칭 | SID를 짧게 쓰는 약어. `BA`=Builtin Administrators, `DA`=Domain Admins 등 |
| 토큰(token) | 프로세스나 스레드가 "누구 권한으로 도는지"를 담은 Windows 객체. 사용자 SID와 그룹 SID 목록이 들어 있음 |
| CIDR | IP 대역을 `10.0.0.0/24`처럼 적는 표기. `/24`는 앞 24비트가 같은 주소 전부 |
| DN (Distinguished Name) | AD 객체의 전체 경로. 예: `CN=alice,OU=Users,DC=corp,DC=local` |
| DRSUAPI | AD 복제용 RPC 인터페이스. DCSync 공격이 이것을 악용 |

### 주입과 후킹

| 용어 | 뜻 |
| --- | --- |
| DLL 주입(injection) | 실행 중인 다른 프로세스에 DLL을 강제로 로드시키는 기술 |
| 후킹(hook) / detour | 함수 입구를 바꿔 우리 코드가 먼저 실행되게 하는 것. Microsoft Detours 라이브러리 사용 |
| 트램폴린(trampoline) | 후킹 뒤에도 "원래 함수"를 부를 수 있게 남겨 둔 입구 |
| 오프셋 / RVA | DLL 시작 주소를 기준으로 한 함수의 상대 위치. Windows 업데이트마다 바뀜 |
| export | DLL이 "이 함수는 밖에서 써도 된다"고 공개한 함수 목록 |
| 심볼(symbol) / 심볼 서버 | 함수 이름과 위치를 담은 디버그 정보. Microsoft가 공개 서버로 제공 |
| 맹글링된 이름(mangled name) | C++ 컴파일러가 함수 이름에 인자 정보를 붙여 만든 긴 내부 이름 |
| 예외 울타리(hookGuard) | 후킹 함수 안의 예외가 밖으로 새어 LSASS를 죽이지 않게 막는 공용 코드 |
| SEH | Windows의 구조적 예외 처리. 메모리 접근 오류 같은 하드웨어 예외를 잡는 방식 |
| 로더 잠금(loader lock) | Windows가 DLL을 로드/언로드하는 동안 거는 잠금. 이 안에서 오래 걸리는 일을 하면 교착 |
| PPL | Protected Process Light. Windows가 외부 접근을 막는 보호 프로세스(lsass(RunAsPPL 시), csrss 등). 주입 불가 |
| RunAsPPL | LSASS를 PPL로 띄우는 Windows 설정. 켜져 있으면 이 제품의 LDAP 주입이 불가 |

### 규칙과 판정

| 용어 | 뜻 |
| --- | --- |
| allow / block | 허용 / 차단 |
| audit | 판정 결과를 이벤트로 기록할지 여부 |
| 허용 우선(allow 우선) | 맞는 allow가 하나라도 있으면 허용하는 원칙. 목록 순서 무관 |
| Overrode | allow가 같은 요청에 맞은 block을 이긴 상태. 항상 기록 |
| except(면제) | 규칙 하나에서만 특정 사용자·그룹·IP를 빼 주는 조건 |
| 조건 없음 | 그 조건을 검사하지 않음(모든 값에 맞음). 여러 표기가 같은 뜻 |
| 정책 스냅샷 | 규칙·색인·해시를 한 덩어리로 만들어 원자적으로 교체하는 불변 객체 |
| 색인(index) / 비트 묶음(bitset) | 요청마다 규칙 전부를 보지 않고 후보만 빨리 고르기 위한 표. 규칙 번호 집합을 비트로 표현 |
| 규칙 묶음 해시(ruleset hash) | DLL이 판정에 쓴 규칙 JSON의 요약값(FNV-1a 64비트). 이벤트마다 실려 "어떤 규칙으로 판정했나"를 추적 |
| RFC 4515 | LDAP 검색 조건식(`(&(objectClass=user)(cn=a*))`)의 표준 문법 |
| fail-open / fail-closed | 실패 시 허용 쪽으로 기움 / 동작하지 않는 쪽으로 기움 (0.8절) |

### 통신

| 용어 | 뜻 |
| --- | --- |
| Named Pipe | `\\.\pipe\<이름>` 경로를 가진 파일 모양의 커널 객체. 서버가 만들고 클라이언트가 파일 API(`CreateFile`/`ReadFile`/`WriteFile`)로 열어 양방향으로 데이터를 주고받음. 자세한 설명은 0.5절 |
| 파이프 인스턴스 | 같은 이름의 파이프에 클라이언트 여러 개가 동시에 붙게 하려고 서버가 만드는 연결 자리. 인스턴스 하나 = 클라이언트 하나 |
| 바이트 모드 / 메시지 모드 | 파이프 데이터 전달 방식. 바이트 모드는 경계 없는 연속 흐름, 메시지 모드는 쓰기 한 번이 메시지 하나. 이 제품은 바이트 모드 + 줄바꿈 경계 |
| overlapped I/O | Windows의 비동기 I/O. 읽기/쓰기를 걸어 두고 끝날 때까지 다른 일을 하거나 시간 제한을 둘 수 있음. DLL의 파이프 쓰기에 500ms 제한을 거는 데 사용 |
| EOF | 읽기에서 0바이트가 돌아오는 상태. 상대가 연결을 끊었다는 뜻. 규칙 파이프는 이것을 "메시지 끝"으로 씀 |
| ACL | 접근 제어 목록. 누가 이 파이프/파일에 접근할 수 있는지 |
| NDJSON | JSON 객체를 한 줄에 하나씩 쓰는 형식 |
| 공유 메모리 | 여러 프로세스가 같이 읽는 메모리 영역. RPC 규칙 전달에 사용 |
| WebSocket | 한 번 연결하면 서버와 클라이언트 양쪽이 아무 때나 메시지를 보낼 수 있는 통신. 포털 제어 채널 |
| REST | 일반 HTTP 요청(GET/POST)으로 데이터를 주고받는 방식 |
| Bearer 토큰 | HTTP 요청 헤더에 넣는 인증 문자열(`Authorization: Bearer …`) |
| gRPC | 구글이 만든 빠른 원격 호출 방식. Collector 전송에 사용 |
| protobuf | gRPC가 쓰는 메시지 형식 정의 언어. 필드마다 번호가 있어 호환성을 지킴 |
| 클라이언트 스트리밍 | 연결을 열어 두고 클라이언트가 메시지를 계속 밀어 넣는 gRPC 방식 |
| TLS / mTLS | 통신 암호화. mTLS는 서버와 클라이언트가 **서로** 인증서로 신원을 확인 |
| CA 인증서 | 상대방 인증서가 진짜인지 확인하는 데 쓰는 발급 기관 인증서 |
| 라운드 로빈 | 여러 대에 차례로 돌아가며 보내는 방식 |
| failover | 한 대가 실패하면 다른 대로 넘어가는 것 |
| 지수 백오프 | 재시도 간격을 1초, 2초, 4초… 두 배씩 늘리는 방식 |
| keepalive | 조용한 연결이 살아 있는지 주기적으로 확인하는 신호 |
| 서킷 브레이커 | 연속 실패가 일정 횟수를 넘으면 잠시 시도를 멈추고 실패로 보고하는 패턴 |

### 큐와 내구성

| 용어 | 뜻 |
| --- | --- |
| 큐(queue) | 먼저 넣은 것을 먼저 꺼내는 대기열 |
| 상한 있는 버퍼(bounded) | 크기가 정해진 대기열. 가득 차면 넣지 못하거나 오래된 것을 버림 |
| DropOldest | 가득 찼을 때 가장 오래된 것을 버리고 새것을 넣는 정책 |
| WAL | Write-Ahead Log. 끝에 덧붙이기만 하는 디스크 로그. 보내지 못한 이벤트 보관용 |
| FasterLog | Microsoft FASTER 프로젝트의 WAL 라이브러리 |
| truncate | WAL에서 처리 완료된 앞부분을 잘라 내는 것 |
| 하이브리드 큐 | 메모리 큐 우선, 실패분만 WAL로 보내는 이 제품의 큐 |
| 원자적 저장(atomic save) | 임시 파일에 다 쓴 뒤 이름을 바꿔 "반만 써진 파일"이 생기지 않게 하는 방법 |

### 설치와 운영

| 용어 | 뜻 |
| --- | --- |
| MSI | Windows 표준 설치 패키지 형식 |
| WiX | MSI를 만드는 오픈소스 도구 |
| Custom Action | MSI 설치 중에 실행하는 사용자 정의 작업 |
| 종료 코드 3010 | "설치 성공, 재부팅 필요" |
| REBOOT=ReallySuppress | MSI가 자동 재부팅하지 않게 하는 옵션 |
| PendingFileRenameOperations | 잠긴 파일을 다음 부팅 때 바꾸도록 Windows에 예약하는 기능 |
| DPAPI | Windows 데이터 보호 API. 이 컴퓨터에서만 풀 수 있게 암호화 |
| WDAC | Windows Defender Application Control. 허용된 프로그램만 실행하는 보안 정책 |
| CodeIntegrity 3033 | WDAC가 서명되지 않은 DLL 로드를 막았을 때 남는 이벤트 |
| 코드 서명 / 타임스탬프 | 파일이 변조되지 않았음을 증명하는 전자 서명 / 서명 시각을 제3자가 증명 |
| WMI | Windows 관리 정보 체계. 프로세스 생성 같은 이벤트를 받는 데 사용 |
| WFP RPC Filters | Windows 내장 RPC 필터 기능. `flt:` 줄로 만듦 |
| Prometheus | 지표를 HTTP로 긁어 가는 모니터링 도구 |
| Serilog | .NET 로그 라이브러리 |
| LocalSystem | Windows의 최고 권한 서비스 계정 |

---

## 14. 이름과 경로를 새로 정해야 하는 것 **[결정 필요]**

기존 제품 이름을 그대로 쓰지 않는다면 아래를 함께 정합니다. 괄호 안이 기존 값입니다. **"함께 바꿔야 함"이 붙은 항목은 에이전트만 바꾸면 안 되고 DLL이나 Collector도 같이 바꿔야 합니다.**

- 제품/설치 폴더 이름 (`LdapFwAgent`)
- Windows 서비스 이름·표시 이름 (`LdapFirewallAgent` / `LDAP Firewall Agent`)
- RPC 매니저 서비스·exe 이름 (`rpcFwManager.exe`)
- 프로필 환경 변수 (`LDAPFW_PROFILE`)
- 레지스트리 회사/제품 키 (`HKLM\Software\Neoine\LdapFwAgent\Settings`)
- Named Pipe 이름 3종 (`LDAPFW`, `LdapFwAgentPipe`, `RpcFwAgentPipe`) — DLL과 함께 바꿔야 함
- 커널 객체 이름 (`Global\LdapFwUninstalledEvent`, `Global\RpcFwRules`) — DLL·매니저와 함께 바꿔야 함
- Prometheus 지표 접두어 (`ldapfw_`)
- Windows 이벤트 로그 출처 이름 (`LdapFirewallAgent`, `RPCFW`)
- protobuf 패키지·C# 네임스페이스 (`com.neoine.collector.grpc.proto`, `LdapFwAgent.Grpc`) — Collector와 함께 바꿔야 함
- MSI 파일 이름·UpgradeCode (`LdapFwAgent.Installer.msi`)

---

## 15. 참고한 기존 제품 자료

| 자료 | 이 문서에 반영한 내용 |
| --- | --- |
| `README.md`, `AGENTS.md`, `CLAUDE.md` | 저장소 구조, 빌드 규칙, 설치 파일 매핑, 양쪽 계약 목록, 설계 원칙·구조 제한, 테스트 매핑 |
| `docs/agent-operation-guide.html` | 설치 옵션, 파일 목록, 서비스 운영, 설정 키 표, 규칙 파일, 로그, 통신·인증서, 큐·디스크, 장애 대응 |
| `docs/agent-dev-guide.html` | 구조, 프로젝트 책임, 빌드·서명, 설치 파일, 설정 읽기 순서, 규칙 평가 요약, 통신 규격, 설치 구현, 버전, 회귀 시험 |
| `docs/core-code-analysis.html` | 주입 순서, 함수 주소 알고리즘, 규칙 파이프 프로토콜, 후킹 목록·차단 방법, 예외 울타리, 판정 알고리즘, 이벤트 JSON, 전송 큐, 하이브리드 큐, 실패 동작 |
| `docs/rule-matching-redesign-user-guide.html` | 허용 우선, 안 맞으면 허용+기록, audit 독립, LDAP except·조건 없음·그룹·검색 조건식, RPC 변경점, 포털 검증 단계, 성능 수치 |
| `docs/rpc-config-reference.md`, `docs/rpc-websocket-protocol.md` | RPC 규칙 필드, RpcFw.conf 형식, 메타 줄·이름 줄, 배포/조회 메시지와 실패 메시지, 봉투 형식 |
| `docs/renew/rpc-injection-visibility.html` | `/injection` 계약, 분류 규칙, 두 번 연속 확인, 상태 필드, 시나리오 |
| `docs/improve-plan.html` | 메모리 우선 + WAL 폴백 큐 설계 |
| `docs/e2e-test-scenario.html` | 9개 영역 60개 실제 서버 시험 시나리오, 미결 Q-1~Q-6 |
| `docs/harness-guide.html`, `docs/specs/README.md` | 개발 하네스(스펙 → 시나리오 → 테스트), 검증 강도, 자동 검사 |
| `agent/proto/*.proto` | 이벤트 필드 번호, 서비스 정의, event_type, Collector 목록 조회 |
| `agent/src/**` (AgentOptions, HealthInfo, WebSocket 핸들러·페이로드, 모델) | 설정 키 전체와 기본값, 상태 필드, 메시지 종류, 하트비트·상태 payload, 실패 사유 문구 |
| `contracts/` | RPC 이벤트 JSON·`/injection` 출력 예시 파일 |
| `install/LdapFwAgent.Installer/Package.wxs` | MSI 옵션, 서비스 등록, 재부팅 억제 |
| `ldapfw/README.md`, `rpcfw/README.md` | 원본 오픈소스(zeronetworks LDAP Firewall / RPC Firewall)의 목적과 구성 |
