v0.3.12 설치 경로 수정: 신규·재설치 모두 경로와 Browse 표시. 신규 전체 사용자 설치 기본 위치는 Program Files. 기존 설치 모드·선택 경로·설정·연결파일 유지. 현재 사용자 설치 선택 시 관리자 권한 불필요. 통신 규약·수집·입력 동작 변경 없음. GitHub Windows runner에서 설치·재설치·삭제 검증, Win7/Win11 실기 확인 별도.

# 설치·업그레이드·운영 안내 — v0.3.13

v0.3.13은 밤새 켜 두는 운용이 사람 없이도 이어지도록 한 Master·Slave 변경판입니다(입력 전에 막힌 `Master Ready` 재시도, 어긋난 화면 읽기 1회 재시도, Slave 수신 자동 복구, 운용·수신 중 유휴 절전 방지). 명령·통신 규약·연결파일·설정은 그대로이며 두 역할을 함께 올리는 것을 권장합니다.

**밤새 켜 두기 전 확인:** 두 PC 모두 로그온된 채 잠기지 않아야 합니다. 프로그램은 유휴 절전만 막으며 화면 꺼짐, 화면 보호기, 자동 잠금은 막지 않습니다. 절전 방지가 걸렸는지는 관리자 명령 프롬프트의 `powercfg /requests`에서 SYSTEM 항목의 실행 파일 이름으로 확인할 수 있습니다.

v0.3.11은 2026-10-04 현장 로그(Master·Slave 0.3.10)에서 긴 `pwrsi` 회신 도중 운용이 멈춘 문제에 대한 Master·Slave 변경판입니다. Master는 `pwrsi`의 대상별 Output을 끝 3,000자만 표시하고(머리글 `…마지막 3,000자:`와 생략 글자 수 표시, 전송 이력은 전체 본문 기준), 버퍼·자동 복사로 읽은 대상에 완료 판정 줄을 붙이며, 긴 회신 중 메신저가 대화 기록 위쪽 행을 8개 이하로 정리해도 접수한 명령을 본문으로 다시 찾아 이어 갑니다. 앞부분이 정상 전송된 뒤 멈추면 `보고 전송을 중단했습니다 (c/p 전송됨). …` 안내와 새 `Master Ready`를 보냅니다. Slave는 PowerSI와 같은 실행 파일인 PowerDC 모드 창을 읽기·입력 없이 제외하고(watchdog은 그 PID를 알리고 감시에서 뺌), 65,535자를 넘는 Unicode RichEdit Output을 직접 읽으며, 창 핸들 없는 Output 영역을 찾아 대체 복사에 씁니다. LM Studio 설정 창의 새 확인란 "LLM을 쓰지 않을 때도 대체 복사 허용 (저장 위치·Output 창 구조로 Ctrl+A/C)"(`local-vision.json`의 `blind_copy`)은 기본 꺼짐이고 업그레이드나 설정 초기화로 켜지지 않으며, 켜면 LLM 판독이 꺼져 있어도 PowerSI 창에 Ctrl+A/C 입력을 보냅니다. 접수·전송·Pending 규칙과 프로토콜 0.3.0은 그대로이고 현장 확인 전입니다.

v0.3.10은 Slave의 로컬 LLM이 PowerSI Output 위치를 확인하지 못할 때(LM Studio 서버 꺼짐·모델 미로드·시간 초과·판독 불가 등) LLM 없이 위치를 정해 기존 자동 복사를 시도하는 Slave 변경판입니다. 순서는 같은 PowerSI에서 이전에 LLM이 확인했던 위치, PowerSI 창이 알려 주는 Output 창 영역, 같은 창 크기의 다른 PowerSI에서 확인했던 위치이며, 자동 복사의 기존 확인(같은 창·크기, 본문 위치, 가림·입력·커서·앞 창, 클립보드)을 모두 거칩니다. Slave의 LM Studio 설정에서 "PowerSI 화면의 로컬 LLM 판독 사용"과 "모든 PowerSI Output 자동 탐색·복사"가 모두 켜져 있을 때만 동작합니다. 성공하면 `pwrsi` 답장의 출처가 "자동 복사(LLM 위치 확인 실패 → …)"로 표시되며, Master 0.3.10은 이 경로와 모두 실패한 경우의 안내를 표시합니다. 접수·전송·이력·watchdog 규칙은 바뀌지 않았고 현장 확인 전입니다.

v0.3.9는 휴대폰 명령 `watchdog on`/`watchdog off`(뒤에 PID 지정 가능)와 `help watchdog`을 추가한 Master 변경판입니다. 감시를 켜면 Master가 정해진 주기마다 Slave의 PowerSI Output을 `pwrsi`와 같은 방법으로 수집해, 버퍼·자동 복사로 읽은 Output에 `AFS Finished`와 `Total Sampling Points`가 보이면 완료 알림을 보내고 새 `Master Ready`를 보냅니다. 확인 주기는 Master 시작 화면의 "watchdog 확인 주기"에서 30분(기본) 또는 60분으로 고르며, `%LOCALAPPDATA%\RemoteMonitorMaster\state\master-settings-v1.txt`에 저장되어 다음 운용 시작부터 적용됩니다. 감시 목록은 저장하지 않으므로 운용 세션이 끝나면(Stop·잠금·절전) 감시도 끝납니다. 기존 명령·접수·전송·이력 규칙은 바뀌지 않았고 현장 확인 전입니다. Slave는 버전 표기만 0.3.9입니다.

v0.3.8은 0.3.6 Master의 야간 현장 로그에서 확인된 중단의 수정판입니다. 대화 기록이 길어지면 회신 직전에 쓰는 화면 증거의 유효기간(15초)이 화면 읽기 두 번보다 짧아져, 명령을 인식하고도 회신 전에 중단되고 세션이 끝났습니다. v0.3.8은 이 유효기간을 35초(한 번 읽기 상한 15초의 두 배 + 5초)로 맞추고, 실제 입력이 시작되기 전에 중단된 요청은 새 `Master Ready`를 보내 다시 대기합니다(연속 3회까지, 그 뒤에는 세션 종료). 입력이 시작된 뒤의 중단은 종전처럼 세션을 끝내며 자동 재전송은 하지 않습니다. 재개되면 회신 없이 새 `Master Ready`만 도착하므로 명령을 다시 보내면 됩니다. 사용자 조작 방법과 접수·전송·이력 규칙은 바뀌지 않았고 현장 확인 전입니다. Slave는 버전 표기만 0.3.8입니다.

v0.3.7은 0.3.6 현장 로그의 항목별 시간에 따른 Master 변경판입니다. 대화창을 한 번 읽는 시간의 약 80%가 형제 요소를 하나씩 건너뛰는 이동이었으므로, 이 이동을 없애고 요소마다 자식 목록을 한 번의 질의로 받아 같은 순서로 읽습니다. 사용자 조작 방법과 접수·전송·이력 규칙은 바뀌지 않았고, 실제 개선 폭은 현장 확인 전입니다. Slave는 버전 표기만 0.3.7입니다.

v0.3.6은 회신 속도를 줄이기 위한 첫 Master 변경판이었습니다(노드당 UIA 호출 축소, 같은 실행 파일의 서명 검증 1회 재사용, Master 자신의 클릭을 입력 대기에서 제외, 명령 대기 중 대화 기록 끝부분 구조만 0.25초 간격 확인). 현장 로그에서 뒤의 세 가지는 동작했지만 화면을 한 번 읽는 시간 자체는 줄지 않았습니다.

v0.3.5는 Ready 발송 전 PC 입력 대기가 끝나지 않던 Win7 현장 결함의 수정판입니다(마우스 버튼·수정 키만 검사, 대기 원인 표시, 60초 한도). v0.3.4는 2026-09-21 독립 검토 반영판이며 정식 Release로 배포되었습니다. 0.3.13 Master는 기존 Slave v0.3.0~0.3.12와, 0.3.13 Slave는 Master 0.3.x와 호환되며(프로토콜 0.3.0), 연결파일·설정·송부 이력을 유지합니다. 0.3.4의 사용자 관점 변화: 운용 창의 중단 사유 설명과 다음 행동 표시, 5초 선택 카운트다운과 선택한 창 표시, 한국어 `Master Ready`/`Processing …` 안내(선두 토큰 유지), 세 줄 `help`, Slave IP 목록 새로고침과 연결파일 저장 경고, 자동 복사 좌표의 디스플레이 배율 보정. Slave 디스플레이 배율은 100%를 권장합니다.

v0.3.3은 분할 회신 중 접수한 명령을 다시 확인할 때 이전 Ready 문구를 과거 기록으로만 처리하는 Master 수정입니다. 새 명령의 처음 접수는 보이는 enabled 전체 메시지로 계속 엄격히 확인하며, 접수 명령·현재 enabled 상태·같은 대화와 요소·이력 행의 식별 또는 순서가 달라지면 회신을 중단합니다. 두 번의 최신 화면 확인, 첫 확인 시각, 한 번만 보내기, 불확실한 전송 중단, 모든 부분 완료 뒤 이력 갱신도 유지합니다. 이력 정리·rebase는 지원하지 않으며 v0.3.2의 화면 조회 속도 개선은 유지합니다. Master만 v0.3.3으로 교체하면 기존 Slave v0.3.0/0.3.1/0.3.2와 호환됩니다. 프로토콜은 0.3.0을 유지하며, 이전 0.2.x에서 업그레이드할 때에는 두 역할을 모두 교체해야 합니다. 기존 연결파일·사용자 설정·송부 이력은 유지됩니다.

운용 Start 후 5초 안에 한 번 선택한 나와의 대화창만 연결합니다. 그 검증이 끝나면 회차 번호가 붙은 `Master Ready`가 메신저로 전송됩니다. 그 뒤의 첫 명령만 접수합니다. `pwrsi`/`total status` 처리 시작 안내는 한 번 보내며, 처리 중 추가 명령·일반 메시지는 대기열에 넣지 않고 무시합니다. 결과 회신 뒤 다음 `Master Ready`가 오면 새 명령을 보내세요. Ready의 대괄호 번호는 명령에 입력하지 않습니다. 프로그램 실행 직후 대화창이 선택되기 전에는 메시지를 보내지 않습니다.

다른 일반 창이 선택한 대화를 덮어도 읽기는 계속합니다. 선택한 대화를 최소화하면 읽기 전에 그 창만 원래 크기로 복원하므로 동작 중에는 최소화 상태로 남지 않습니다. Ready·처리 안내·각 회신 부분 전에는 PC 입력이 1초 이상 멈추고 메뉴·끌기·누른 키가 없어야 합니다. 원래 프로그램·창·대화를 다시 확인한 뒤 회신 입력 직전에만 그 창을 한 번 앞으로 가져옵니다. 다른 창을 움직이거나 크기를 바꾸지 않습니다. Windows가 이를 거부하면 `TARGET_ACTIVATION_REJECTED`로 입력 전 중단하고 자동 재시도하지 않습니다. 잠금·세션 전환·절전도 중단하며 자동으로 다시 시작하지 않습니다.

이전 실패로 입력창에 초안이 남았다면 내용을 확인하고 직접 비운 뒤 새 세션을 시작하세요. 프로그램은 초안을 덮어쓰거나 불확실한 전송을 재시도하지 않습니다. 전송 경로 자체가 실패하면 추가 안내 전송도 중단하며 Master 화면·로그에 사유를 남깁니다.

## 받을 파일

| 파일 | 용도 |
|---|---|
| `Messenger-Remote-Control-Master-Setup-0.3.13.exe` | Windows 7 SP1 이상 Desktop Master 설치 (기본 권장) |
| `Messenger-Remote-Control-Slave-Setup-0.3.13.exe` | Windows 11 Workstation Slave 설치 (기본 권장) |
| `Messenger-Remote-Control-v0.3.13-win7-win11-net48.zip` | 선택 가능한 ZIP 실행 방식, 두 역할 포함 |
| `Messenger-Remote-Control-Slave-v0.3.13-win11-net48.zip` | 선택 가능한 오프라인 Slave용 ZIP 실행 방식 |
| `SHA256SUMS.txt` | 위 네 파일의 SHA256 |

[공개 Releases](https://github.com/yunhyok/Messenger-Remote-Control/releases)에서 다운로드합니다. 오프라인 Slave에는 Slave 설치 파일 하나를 옮기면 됩니다. ZIP은 압축을 풀어 해당 역할 EXE를 실행합니다.

## 설치

1. 해당 역할의 기존 Remote Monitor 프로그램만 종료합니다. PowerSI와 HFSS를 종료할 필요는 없습니다.
2. 설치 파일을 실행하고 설치 위치를 확인합니다. 신규 전체 사용자 설치의 기본 위치는 Windows Program Files(64비트 Windows에서는 `C:\Program Files (x86)`) 아래 `Messenger Remote Control\Master` 또는 `Slave`입니다. Browse로 다른 드라이브·폴더를 선택할 수 있습니다. 기존 현재 사용자 설치의 모드·경로는 유지됩니다. 전체 사용자 설치와 .NET 런타임 설치에는 관리자 승인이 필요합니다.
3. 시작 메뉴의 **Messenger Remote Control Master** 또는 **Messenger Remote Control Slave**를 실행합니다. 창 제목에서 **v0.3.13**을 확인합니다. 0.3.10부터 설치파일·바로가기와 Master/Slave 창의 제목 표시줄·작업 표시줄에 새 아이콘(Master: 메신저 말풍선과 원격 신호, Slave: 작업용 화면과 주파수 스윕·완료 체크)이 표시됩니다. Master 허브 화면의 "Slave 통신 규약"은 앱 버전이 아니라 프로토콜(0.3.0)입니다.

Master 설치 파일에는 Microsoft 공식 .NET Framework **4.8** 오프라인 설치본이 들어 있습니다. 런타임이 이미 있으면 설치를 건너뛰며, 없으면 포함된 설치본을 실행합니다. 재부팅이 필요하면 안내한 뒤 사용자가 재부팅하고 Master 설치를 다시 실행합니다. 강제로 재부팅하지 않습니다.

Slave는 Windows에 설치된 .NET Framework 4.8 이상을 확인합니다. 이 런타임이 없는 환경에서는 설치를 중단하고 런타임 설치를 안내합니다. 설치 중에는 인터넷에서 파일을 다운로드하지 않습니다. LM Studio와 모델은 이 설치 파일에 포함되지 않습니다.

## 업그레이드와 제거

같은 Windows 사용자로 같은 역할의 새 설치 파일을 실행하면 기존 설치 위치와 등록을 사용해 갱신합니다. Master와 Slave는 각각 별도의 프로그램으로 등록됩니다. 제어판의 프로그램 이름·버전과 시작 메뉴 바로가기로 구분합니다.

사용자 설정, 연결정보, Slave의 로컬 LM Studio 설정은 기존 저장 위치를 사용합니다. 설치·업그레이드·제거 시 이를 지우지 않습니다. 0.3.10 Slave는 `%LOCALAPPDATA%\RemoteMonitorSlave\output-anchors-v1.txt`에 LLM이 확인한 Output 위치(프로세스 식별값·창 크기·좌표와 복사 본문 앞부분의 해시, 최대 128줄)만 저장하며 Output 본문은 저장하지 않습니다. 이 파일도 지우지 않으며, 없으면 다음 LLM 확인 복사 때 다시 만들어집니다. 프로그램 제거는 제어판에서 역할을 선택합니다. 보존된 연결파일에는 인증정보가 있으므로 공개해서는 안 됩니다.

## 처음 연결

Slave에서 통신 IP를 선택하고 Start한 뒤 연결파일을 내보냅니다. 사내 Master에서 이 파일을 열고 KI-Messenger 나와의 대화를 연결합니다. 사용자가 요청한 `pwrsi`는 한 번만 수집하며, `watchdog on`으로 켠 감시는 설정 주기마다 같은 수집을 반복합니다. 대기 중 일반 창 뒤에 가려지는 것은 허용하며, 회신 입력 전에 선택한 대화를 앞으로 가져옵니다. 실제 입력 중 다른 창으로 전환되거나 전송 확인이 불명확하면 회신을 중단합니다. 첫 조회는 수집된 전체 Output을 보내고, 다음 조회는 같은 대상 식별자에서 새로 추가된 내용만 보냅니다. Output이 변하지 않았다는 표시는 계산 중단 판정이 아닙니다.

원문 수집으로 상태를 알 수 있으면 그 결과를 사용합니다. 화면 판독이 필요한 경우 Slave의 LM Studio 로컬 서버를 실행하고 이미지 모델을 로드해 두세요. 앱은 서버 실행·모델 로드·클라우드 대체를 자동으로 하지 않습니다.

## 빌드와 배포

```powershell
powershell -ExecutionPolicy Bypass -File scripts/build-package.ps1
powershell -ExecutionPolicy Bypass -File scripts/build-installers.ps1
powershell -ExecutionPolicy Bypass -File scripts/test-installers.ps1 -Role Both
powershell -ExecutionPolicy Bypass -File scripts/check-release-assets.ps1
```

빌드 PC는 .NET SDK와 Windows 빌드 환경이 필요합니다. Windows 10 개발 PC에서 설치 검사를 실행할 때는 `test-installers.ps1 -Role Master`로 Master만 검사합니다. Slave의 Windows 11 설치 조건을 우회하지 않습니다. 인스톨러 빌드는 Inno Setup 7.1.0과 Microsoft 런타임 배포본을 공식 경로에서 받아 SHA256과 서명을 확인해 캐시합니다. 다운로드만 준비하려면 `build-installers.ps1 -DependenciesOnly`를 사용합니다. 이후 설치 파일 자체는 오프라인에서 동작합니다.

CI의 `workflow_dispatch`에 새 소스 버전과 일치하는 미사용 `release_tag=v<version>`을 지정하면 새 태그와 정식 Release를 만들고 Latest로 표시합니다. 배포 전에 `docs/RELEASE-NOTES.md` 첫 줄을 `## v<version>`으로 맞춰 변경 내용을 적습니다(다르면 빌드가 실패합니다). 0.3.13 배포에는 `release_tag=v0.3.13`을 사용하며, 이미 배포된 `v0.3.3`~`v0.3.12`는 재사용하지 않습니다. 설치 검사 스크립트는 설치파일 종료 코드 3010(재부팅 필요)을 "재부팅 후 다시 실행"으로 보고합니다. 설치 EXE가 기본 배포물이고 ZIP은 선택 사항입니다. 기존 태그·자산은 덮어쓰지 않습니다. CI는 Windows Server 2025에서 두 역할을 검사하며, 실제 Windows 7 SP1·Windows 11 또는 현장 PowerSI/메신저 확인을 대신하지 않습니다. 실제 검증 결과는 [HANDOFF.md](HANDOFF.md)에 기록합니다.

참조: [Inno Setup 공식 지원 환경](https://jrsoftware.org/ishelp/topic_whatisinnosetup.htm), [Microsoft .NET Framework 배포 지침](https://learn.microsoft.com/en-us/dotnet/framework/deployment/deployment-guide-for-developers).
