# event-wal 예시 (PIPE-001)

보내지 못한 이벤트를 디스크에 보관하는 파일(WAL)의 형식 예시입니다. 기준은 `docs/specs/PIPE-001-event-durability/spec.md` 4.2~4.4절과 4.9절입니다.

## 쓰는 쪽과 읽는 쪽

- 쓰는 쪽: 에이전트(`Purplex.Agent.Core`가 문서·레코드·진행 위치 바이트를 만들고, `Purplex.Agent.Infrastructure`가 파일에 씀).
- 읽는 쪽: 같은 에이전트의 다음 실행과 다음 버전.
- 시험: `Purplex.Agent.Core.Tests`의 `Wal/` 시험이 이 폴더의 파일을 읽습니다. 네이티브 시험은 없습니다.

쓰는 쪽과 읽는 쪽이 모두 에이전트여도 계약으로 다룹니다. 디스크에 남은 파일을 다음 버전이 읽어야 하기 때문입니다.

## 형식을 바꿀 때

- 세그먼트 머리말의 형식 버전이나 WAL 문서의 `v`를 올립니다.
- 새 에이전트는 예전 버전도 읽습니다. 예전 에이전트는 더 새 버전의 세그먼트를 지우지 않고 건너뜁니다(PIPE-001 BR-23, Q13).
- 이 폴더의 파일을 바꾸는 것은 계약 변경이므로 스펙과 사람 승인이 먼저입니다.

## 파일

값은 제품 코드를 쓰지 않고 스펙의 표만으로 계산했습니다(파이썬으로 JSON 글자 규칙, CRC-32, 바이트 배치를 직접 계산). 모든 예시의 message_id는 `3f2b8c1e-6a4d-4f0b-9c2e-7d1a5b6e8f90`, 에이전트 ID는 `DC01`입니다.

| 파일 | 입력 | 내용 |
| --- | --- | --- |
| `layout.tsv` | 4.3·4.4절 | 줄마다 `<이름>` 탭 `<위치>` 탭 `<크기>`. `record.piece`의 크기 0은 "조각 길이만큼"이라는 뜻입니다 |
| `ldap-search-blocked.wal.json` | `contracts/ldap-event/search-blocked.jsonl` | WAL 문서, `ad`는 `null` |
| `ldap-add-allowed-ad.wal.json` | `contracts/ldap-event/add-allowed.jsonl` | 예전 버전이 쓴 문서. `ad`가 `{"objectType":"user","childCount":null}`입니다. 지금 버전은 `ad`를 늘 `null`로 쓰므로 읽기 시험에만 씁니다(PIPE-001 BR-55) |
| `ldap-protection-added.wal.json` | `contracts/ldap-event/protection-added.jsonl`, 상태 규칙 2개·가동 30초·처리 5·차단 1 | `status`가 있는 문서 |
| `rpc-call-blocked-tcp.wal.json` | `contracts/rpc-event/call-blocked-tcp.jsonl` | RPC 문서 |
| `rpc-dll-counters.wal.json` | `contracts/rpc-event/dll-counters.jsonl` | RPC 관리 이벤트 문서 |
| `ldap-search-blocked.segment.hex` | 위 LDAP 문서, 세그먼트 번호 1, 이벤트 일련번호 1, 레코드 상한 500바이트 | 세그먼트 머리말 16바이트와 레코드 둘(500바이트, 349바이트) |
| `read-position.hex` | 세그먼트 1, 위치 16 | 진행 위치 파일 28바이트 |

- `*.wal.json`: 문서 바이트 뒤에 줄바꿈 하나가 붙어 있습니다. 문서 자체에는 줄바꿈이 없으므로 읽는 쪽은 끝 줄바꿈을 지운 뒤 비교합니다.
- `*.hex`: 소문자 16진수이고 줄마다 16바이트입니다. 읽을 때 줄바꿈을 무시합니다.
- 문서를 레코드로 나눌 때 조각 경계가 UTF-8 글자 하나의 가운데에 올 수 있습니다. 조각은 바이트 단위이고, 합친 뒤에 글자로 읽습니다.
