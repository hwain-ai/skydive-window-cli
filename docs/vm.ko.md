# 내 PC를 사용하면서 Hyper-V 가상 머신에서 작업하기

내 PC(호스트)에서 다른 일을 하면서 별도 Windows 가상 머신(VM, 게스트)에서 실행 중인 프로그램을 조작할 수 있습니다. VMConnect(Hyper-V의 화면 연결 프로그램)로 진행 상황을 봅니다. 모니터를 하나 더 연결하는 것만으로는 입력이 분리되지 않습니다.

| 원하는 방식 | 어디서 무엇을 실행하나요? |
|---|---|
| 내 PC의 에이전트가 VM을 직접 조작 | 호스트에서 `skyvm`을 실행합니다. 에이전트가 VM 화면을 보고 키 입력과 클릭을 하나씩 결정합니다. Skydive는 사용하지 않습니다. |
| Skydive에 자연어로 한 번에 지시 | **VM 안에서** ChatGPT, Skydive, 에이전트와 `skydive`를 실행합니다. 호스트에서 `skydive run`을 실행하면 호스트 화면을 조작합니다. |

두 방식 모두 작업 대상 앱은 VM 안에서 실행합니다. 같은 VM에는 한 번에 한 방식만 사용하세요.

## VM을 쓰는 편이 좋을 때

| 판단 기준 | 권장 환경 | 이유 |
|---|---|---|
| 작업 중 내가 같은 PC에서 타이핑하거나 마우스를 써야 함 | VM | 에이전트는 게스트(가상 PC)의 화면을 조작합니다. 내 PC에서 연결 창을 클릭하지 않으면 입력 충돌을 줄일 수 있습니다. |
| 같은 테스트를 여러 번 돌리거나 앱이 열리기를 오래 기다림 | 준비된 VM | 작업 환경을 유지하면서 내 PC에서 다른 일을 할 수 있습니다. |
| 한 번의 짧은 확인이고 잠시 입력을 멈출 수 있음 | 현재 PC | VM 시작, 로그인과 자료 준비 시간이 더 클 수 있습니다. |
| 실제 GPU 성능·카메라·USB 장치·특정 앱 로그인 상태가 결과에 중요함 | 해당 장치가 연결된 PC | 가상 하드웨어와 원격 화면에서는 결과가 달라질 수 있습니다. |
| 원문이나 계정이 내 PC에만 있음 | 먼저 반입 가능 여부 확인 | 로컬 경로와 로그인 상태는 VM에 자동으로 전달되지 않습니다. 허용된 자료만 옮기세요. |

반복 여부가 애매하면 **절약할 내 PC 사용 시간**과 **VM 준비·자료 이동·오류 복구 시간**을 비교하세요. 느린 VM이나 좁은 대역폭에서는 화면 반응이 늦어질 수 있습니다. VM이 Skydive 사용량을 줄인다는 보장은 없습니다.

## 준비

- 로컬 Windows에 Hyper-V 관리 도구와 VM 접근 권한, 사용 가능한 Windows VM이 필요합니다. 화면 선택 도구는 새 VM을 만들거나 권한을 변경하지 않습니다.
- 호스트에서 `skyvm`을 쓰려면 `skydive.exe`와 함께 설치한 `skyvm.exe`를 사용합니다. 게스트에서 Skydive를 쓴다면 게스트 안에서 공식 앱 설정과 승인을 마치세요.
- 전용 테스트 계정과 폴더를 권장합니다. 다른 사용자가 접속 중인 VM은 피하세요. **VMConnect 기본 세션**에서 관찰하고, 고급 세션이나 원격 데스크톱(RDP)은 피하세요. 화면과 입력 대상이 달라질 수 있습니다.
- 내 PC의 PowerShell 7에서 저장소 루트를 열고 아래 명령을 **한 가지씩** 선택합니다.

## Windows 11 VM이 없다면

기존 VM이 있다면 이 단계를 건너뜁니다. 별도 생성 도구의 기본 실행은 설정 미리보기입니다. 로컬 Hyper-V 관리 권한을 가진 사용자가 검토 후 `-Create`를 명시할 때만 새 VM을 만듭니다.

```powershell
# 미리보기
.\tools\New-SkydiveVM.ps1

# 설치용 ISO의 절대 경로를 입력하고 새 VM을 만들 때만 실행
.\tools\New-SkydiveVM.ps1 -VMName 'Skydive-QA' -IsoPath 'C:\ISO\Windows11.iso' -Create
```

기본 이름은 `Skydive-QA`입니다. 2세대 VM에 CPU 4개, RAM 8GB, 가상 TPM(보안 칩), 보안 부팅, 최대 80GB까지 커지는 가상 디스크를 설정합니다. Hyper-V 기본 저장 위치를 사용하며, 확인된 [기본 스위치](https://techcommunity.microsoft.com/blog/Virtualization/hyper-v-virtual-machine-gallery-and-networking-improvements/382375)가 없으면 네트워크를 연결하지 않습니다. 연결돼도 인터넷 접속은 게스트에서 별도로 확인하세요.

VM은 꺼진 상태입니다. ISO는 신뢰할 수 있는 Windows 설치 이미지인지 직접 검증하세요. ISO를 생략하면 빈 디스크만 준비합니다. Windows 설치·라이선스 활성화·로그인은 자동화하지 않습니다. 아래 화면 선택 명령에서 예시 VM 이름을 실제 이름으로 바꾸고, 처음 켤 때는 `-Start`를 사용하세요.

같은 이름이나 대상 경로가 있으면 덮어쓰지 않습니다. 중간에 실패하면 표시된 VM ID와 경로를 Hyper-V 관리자에서 확인하고, 기존 VM을 직접 마저 구성하거나 새 이름을 사용하세요. 생성 도구는 남은 디스크나 VM을 지우지 않습니다.

## 화면 선택

Windows가 인식한 화면 수에 따라 배치합니다. `-Preview`는 VM에 연결하지 않고 화면 번호, 예상 위치와 크기를 알려줍니다.

| 화면 수 | 번호를 생략한 경우 | 미리보기 |
|---|---|---|
| 한 대 | 주 화면의 오른쪽에 작은 일반 창으로 엽니다. 작업 영역의 가로 절반과 세로 80%를 기본으로 하며, 모니터 번호가 1일 필요는 없습니다. | 창을 띄우지 않고 터미널에 배치 정보를 표시합니다. |
| 두 대 | 보조 화면을 자동으로 선택합니다. | 창을 띄우지 않고 터미널에 보조 화면의 작업 영역을 표시합니다. |
| 세 대 이상 | 실제 배치도에서 보조 화면을 선택합니다. | 화면을 고르고 **선택 확인**을 누르면 터미널에 배치 정보를 표시합니다. |

화면이 여러 대면 주 화면은 내 작업용으로 남겨 둡니다. 보조 화면이 없거나 사라지면 주 화면으로 자동 전환하지 않습니다. 한 대에서 작게 보는 경우에도 입력 대상은 VM입니다. 호스트의 다른 앱 창 크기나 위치는 바꾸지 않습니다.

```powershell
# 현재 모니터 수에 따른 배치를 미리 확인합니다.
.\tools\Watch-SkydiveVM.ps1 -Preview

# 화면 번호와 좌표 조회
.\tools\Watch-SkydiveVM.ps1 -List

# 해당 화면의 배치 결과만 확인
.\tools\Watch-SkydiveVM.ps1 -Monitor 3 -DryRun
```

`-Monitor`를 지정하면 배치도 없이 해당 번호를 사용합니다. 위 예시의 3은 `-List`에 표시된 사용 가능한 번호로 바꾸세요. 번호는 Windows 디스플레이 장치 이름의 숫자입니다. 케이블을 바꾼 뒤에는 위치를 다시 확인하세요.

```powershell
# 실행 중인 로컬 VM의 실제 이름으로 바꾸세요. 세 대 이상에서만 선택 창이 뜹니다.
.\tools\Watch-SkydiveVM.ps1 -VMName 'Skydive-QA'

# 화면을 직접 지정할 때
.\tools\Watch-SkydiveVM.ps1 -VMName 'Skydive-QA' -Monitor 3

# 꺼진 VM의 전원도 켜야 할 때만
.\tools\Watch-SkydiveVM.ps1 -VMName 'Skydive-QA' -Start
```

VMConnect가 새로 만든 창만 선택한 모니터의 작업 표시줄을 제외한 영역으로 옮깁니다. 이 스크립트는 **연결 창의 위치만** 확인합니다. 게스트 로그인, Skydive 실행, 작업 완료를 보증하지 않습니다. 기존 창이 있거나 모니터 배치가 바뀌면 다른 창에 작업을 이어가지 않습니다. 연결이 실패해도 열린 창이나 켜진 VM을 강제로 종료하지 않습니다.

## Windows 설치 이미지로 처음 켤 때

1. VM이 꺼져 있으면 `-Start`를 지정하세요. 스크립트는 VMConnect 창을 먼저 열고 선택한 위치에 들어왔는지 확인한 뒤에만 VM을 켭니다. 이미 켜진 VM은 다시 시작하지 않습니다.
2. 처음 설치할 때 VMConnect 안에 **Press any key to boot from CD or DVD**가 보이면 바로 창 안을 클릭하고 키를 한 번 누르세요. 스크립트는 키를 대신 누르거나 VM을 초기화하지 않습니다. 안내를 놓쳤다면 설치 ISO가 DVD에 연결되어 있고, DVD가 첫 부팅 장치인지 Hyper-V 관리자에서 확인하세요. 빈 가상 디스크만으로는 Windows 설치를 시작할 수 없습니다.
3. Windows 설치 도중 자동으로 다시 부팅할 때는 같은 안내가 떠도 키를 누르지 마세요. 가상 하드 디스크에서 설치가 이어집니다. 설치가 끝나면 가상 DVD에서 ISO를 꺼내고 다음 부팅 장치가 Windows가 설치된 가상 디스크인지 확인하세요.

## 호스트에서 `skyvm`으로 조작하기

저장소에서 `.\build.ps1 -Tests` 후 `.\install.ps1 -VmOnly`를 실행하세요. 이 옵션은 기존 Skydive 실행 파일을 그대로 두고 사용자 폴더에 VM 도구와 스킬, 라이선스를 설치합니다. 명령을 찾지 못하면 `& "$HOME\.local\bin\skyvm.exe" Skydive-QA status`처럼 전체 경로를 사용하세요.

예시 이름을 실제 VM 이름으로 바꾸세요. **먼저 VM 전원을 켜고** 호스트의 일반 PowerShell에서 실행합니다. `skyvm`의 `start`는 이미 켜진 VM의 조작 권한을 승인하는 명령입니다.

```powershell
skyvm Skydive-QA start
skyvm Skydive-QA status
skyvm Skydive-QA frame
```

세션을 시작할 때 Windows 관리자 승인을 한 번 요청합니다. 세션 창을 열어 두면 같은 Windows 로그인 세션에서 같은 실행 파일로 후속 작업을 보낼 수 있습니다. 한 세션은 승인한 VM의 고유 번호 하나에만 연결됩니다. 같은 사용자의 다른 프로그램도 이 CLI를 호출할 수 있으니 신뢰하는 작업에만 사용하세요.

`frame`은 가상 화면을 1024×768 PNG 이미지로 저장하고 경로를 반환합니다. 에이전트가 실제 화면을 확인한 뒤 필요한 동작만 한 번씩 보냅니다. 아래는 게스트에서 실행 창을 열고 예제 문구만 적은 뒤 실행하지 않고 닫는 순서입니다.

```powershell
skyvm Skydive-QA key win+r
skyvm Skydive-QA type "Hello"
skyvm Skydive-QA key esc
```

`type`은 한 줄에 UTF-16 100단위까지 받습니다. 일반 한글 음절은 한 단위, 일부 이모지는 두 단위입니다. 포인터 좌표는 **방금 저장한 PNG의 왼쪽 위**를 기준으로 합니다. 오른쪽으로 300, 아래로 220인 지점을 가리키려면 `skyvm Skydive-QA move 300 220`을 사용합니다. 해당 위치가 원하는 버튼인지 확인한 뒤에만 `skyvm Skydive-QA click 300 220`을 실행하세요. 창 크기나 내용이 바뀌면 새 이미지를 먼저 확인하세요.

- 화면과 입력은 로컬 Hyper-V 관리 기능을 통해 전달합니다. 호스트의 마우스·키보드를 조작하지 않고, 이 연결에 네트워크나 저장된 계정 정보가 필요하지 않습니다.
- 비밀번호나 인증 코드를 복사하거나 입력 명령에 넣지 마세요. 사용한 PNG는 민감한 정보가 포함될 수 있으니 확인 후 삭제하세요.
- 응답이 없으면 입력이 이미 적용됐을 수 있습니다. 자동 재전송하지 말고 `frame`으로 상태를 확인하세요.
- 이미지가 전부 검다면 VM이 절전 상태일 수 있습니다. 조작이 허용된 작업에서만 가상 마우스를 한 번 움직인 뒤 화면을 다시 확인하세요. 키보드 언어에 따라 문자가 달라질 수 있으니 입력 결과도 확인하세요.
- 작업 후 `skyvm Skydive-QA stop`을 실행하거나 승인 창을 닫으세요. 본체를 잠그거나 연결을 끊으면 승인이 끝날 수 있습니다. 재부팅하거나 승인 창을 닫았을 때는 다시 승인해야 합니다. VM 전원은 별도로 관리합니다.

[Microsoft의 가상 화면 가져오기](https://learn.microsoft.com/en-us/windows/win32/hyperv_v2/getvirtualsystemthumbnailimage-msvm-virtualsystemmanagementservice) · [가상 키보드](https://learn.microsoft.com/en-us/windows/win32/hyperv_v2/msvm-keyboard) · [가상 마우스](https://learn.microsoft.com/en-us/windows/win32/hyperv_v2/msvm-syntheticmouse)

## 보는 중에

내 PC에서 일할 때는 연결 창 밖에 입력 초점을 두세요. 기본 설정에서 `Ctrl+Alt+←`를 누르고 포인터를 밖으로 옮기면 내 PC로 입력이 돌아옵니다. 일부만 보이면 게스트 해상도와 VMConnect 확대 비율을 조절하세요. 게스트 안에서 Skydive를 사용했다면 그곳에서 작업과 승인 세션을 종료하세요. 연결 창 닫기와 게스트 전원 끄기는 별개의 동작입니다.

[Microsoft VMConnect 사용 안내](https://learn.microsoft.com/ko-kr/windows-server/virtualization/hyper-v/virtual-machine-connection) · [Skydive 공식 사용 안내](https://learn.chatgpt.com/docs/features/skydive) · [English](vm.en.md)
