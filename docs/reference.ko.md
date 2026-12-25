# Windows용 Skydive CLI 상세 안내

에이전트가 터미널에서 한 번 요청하면 공식 Skydive가 브라우저 또는 Windows 앱을 조작하고, 답이 같은 터미널로 돌아옵니다. PowerShell 7 사용을 권장합니다. 브라우저 조작을 위해 Playwright나 별도 Computer Use 서비스를 시작하지 않습니다.

## 설치 확인과 문제 해결

처음 설치할 때 스킬 언어를 고릅니다. **한국어는 `ko`, 영어는 `en`**입니다. 선택한 언어의 Skydive·SkyVM 지침과 상세 안내만 설치합니다. 두 스킬의 이름은 바뀌지 않습니다. 처음부터 지정하려면 `.\install.ps1 -SkillLanguage ko`를 실행하세요.

이미 설치한 경우 저장소 최상위 폴더에서 **`.\install.ps1 -UpdateSkills -SkillLanguage ko`**로 한국어를 선택하세요. 영어로 바꾸려면 마지막 `ko`를 `en`으로 바꿉니다. 실행 파일은 유지하며 이전 지침과 비활성 안내는 `.bak`로 보관합니다. 스킬만 갱신할 때는 `.\install.ps1 -UpdateSkills`로 기존 선택을 유지합니다. 가상 PC용 스킬만 바꾸려면 `-VmOnly`를 추가하세요. 두 스킬의 기존 언어가 다를 때는 함께 갱신할 언어를 지정하세요.

새 대화부터 사용합니다. 설치 시 언어를 고르지 않고 기본값을 수락하거나 자동 설치하면 한국어 환경에서는 한국어, 그 외에는 영어로 시작합니다. 스킬 언어는 아래 실행 파일의 메시지 언어와 별개입니다.

[Windows 웹 검사 실측과 도구 선택](../benchmarks/windows-qa.md)

새 PowerShell에서 다음 명령으로 설치한 파일과 에이전트가 사용할 파일이 같은지 확인할 수 있습니다.

```powershell
Get-Command skydive -All
& "$HOME\.local\bin\skydive.exe" --version
```

설치 스크립트는 기존 환경 변수를 변경하지 않습니다. 두 번째 명령만 성공하면 Windows의 사용자 환경 변수 `Path`에 `%USERPROFILE%\.local\bin`을 추가하고 터미널과 에이전트를 다시 시작하거나, 매번 전체 경로를 사용하세요. 같은 이름의 다른 프로그램이 있으면 실행 경로부터 확인하세요.

Windows 표시 언어가 한국어이면 CLI 안내도 한국어로, 그 외에는 영어로 표시됩니다. 현재 PowerShell에서 `$env:SKYDIVE_LANG = 'en'` 또는 `$env:SKYDIVE_LANG = 'ko'`로 언어를 선택할 수 있습니다. 승인 세션 창은 시작할 때의 언어를 유지합니다. 작업 중에는 창을 열어 두고, 모든 작업이 끝나면 닫으세요. 다음 세션을 시작하기 전에 언어를 설정하면 새 창에 적용됩니다.

| 상태 | 조치 |
|---|---|
| `closed` | 공식 Skydive 앱을 열거나 실제 작업 시 `--launch`를 사용합니다. |
| `setup_required` | 본인이 ChatGPT 앱에서 초기 설정을 마칩니다. |
| `access_denied` | 아래 승인 절차를 확인합니다. |
| `busy`, `draft` | 실행 중인 작업과 초안을 보존합니다. 입력칸이 접혀 있고 저장된 글 표시가 있으면 `skydive open`으로 입력칸을 펼쳐 확인할 수 있습니다. |
| `not_sent` | 글을 입력하기 전에 중지된 경우입니다. `submitted=false`를 확인하고 `status`로 원인을 확인한 뒤 이어갑니다. |
| `result_store` | 공식 앱이 열려 있는지 확인합니다. 저장 형식이 달라졌거나 작업 저장소가 여러 개라면 앱 기록을 지우지 말고 중지합니다. |

## Windows에서 작업 세션 한 번 승인하기

먼저 공식 앱에서 Skydive 설정을 완료하세요. 일반 권한으로 `skydive --check`가 이미 성공한다면 별도 세션이 필요하지 않습니다. 입력창만 접근이 거부된 PC에서는 아래 방식으로 승인한 동안 같은 계정의 에이전트가 여러 건을 보낼 수 있습니다.

1. 사용자가 일반 PowerShell에서 `skydive session start`를 실행하고 Windows가 묻는 승인을 확인합니다. 세션 창이 열립니다. 에이전트 전체를 관리자로 실행하지 마세요.
2. 일반 터미널에서 `skydive session status`로 연결 자체를 확인합니다. `skydive status`의 `via_session`은 승인 세션을 통한 입력창 확인 여부이고, `ready`는 실제 작업을 받을 수 있는지 나타냅니다.
3. 같은 설치본의 `run`, `send`, `frame`은 필요할 때 세션을 사용합니다. 작업마다 별도 승인을 요청하지 않습니다. `wait`와 `result`는 세션 없이 읽을 수 있습니다.
4. 끝나면 `skydive session stop`을 실행하거나 승인 창을 닫습니다. 세션은 화면 잠금으로도 종료될 수 있습니다. 새 세션에는 다시 승인이 필요합니다. 실행 중인 과제와 음성 듣기는 별도로 공식 앱에서 멈추세요.

세션 창은 공식 Skydive의 입력 상태 확인과 정해진 형식의 작업 전달만 맡습니다. 로컬 연결은 같은 Windows 계정, 같은 대화형 세션, 같은 실행 파일 경로로 제한됩니다. 특정 에이전트만 인증하지는 않으므로 같은 사용자의 다른 프로그램도 CLI를 실행할 수 있습니다. 신뢰할 수 없는 프로그램과 함께 사용하지 말고 작업이 끝나면 닫으세요. 세션은 사용자 지정 명령을 관리자 셸에서 실행하거나, 윈도우 서비스와 예약 작업을 등록하지 않습니다. 실제 화면 조작은 Skydive가 수행하고 작업 기록 조회와 선택적 PNG 저장은 일반 CLI가 맡습니다.

## 에이전트가 쓰는 기본 명령

```powershell
skydive run --launch --compact "현재 브라우저 탭에서 선택한 요금제 이름만 알려줘. 클릭과 입력은 하지 마."
skydive run --launch --compact --format json "열린 엑셀에서 첫 시트의 열 이름을 읽고 headers 배열로 반환해. 파일을 수정하지 마."
```

각 줄은 실제 작업 한 건입니다. 승인받은 동작을 하나의 지시로 묶고 필요한 결과만 요청하면 중간 단계마다 화면과 긴 설명을 주고받는 일을 줄일 수 있습니다. 작업 대상과 작업 범위를 구체적으로 제한하세요. 에이전트용 [사용 지침](../.agents/skills/skydive/SKILL.ko.md)도 포함합니다.

- **실행** `run --launch`가 공식 앱을 필요할 때 열고 입력창 확인, 한 번의 전송, 응답 대기를 이어서 처리합니다. 앱이 이미 열려 있으면 다시 시작하지 않습니다.
- **답변** `--compact`는 성공할 때 상태와 작업 번호, 답에 해당하는 `text` 또는 `data`만 기본으로 출력합니다. 오류일 때는 복구 정보를 유지합니다. 옵션을 빼면 상세 응답과 소요 시간이 나옵니다.
- **형식** 한 줄은 기본값입니다. `--format json`은 객체나 배열, `--format lines`는 문자열 배열을 요구합니다. 중복 키나 형식이 잘못된 답은 거부합니다. 번호나 코드는 문자열로 요청하세요. `--url`은 HTTP(S) 링크 한 개의 원문을 받습니다. 링크를 직접 열지 않습니다.
- **입력** 한 번에 한 작업, 최대 UTF-16 800단위입니다. 한글 음절은 보통 한 단위, 이모지는 두 단위 이상일 수 있습니다. 여러 줄인 경우 `$task | skydive run --stdin --launch --compact`처럼 UTF-8로 전달하면 줄바꿈과 탭을 공백으로 바꿉니다.

## 파일 원문과 작업 지시 구분하기

### 작업 순서와 분기가 담긴 `--plan`

에이전트가 직접 쓰거나 사용자가 검토한 로컬 UTF-8 `.md` 또는 `.txt` 파일(최대 64 KiB)에 대상, 순서, 조건별 행동, 종료 기준을 적습니다. [예시 파일](../examples/cart.ko.md)처럼 이미 끝난 동작은 건너뛰고, 동의나 로그인처럼 새 결정이 필요한 곳에서만 멈추게 합니다. 인용한 화면 문구를 명령과 섞지 마세요.

```powershell
skydive run --dry-run --plan ".\examples\cart.ko.md" "로컬 테스트 쇼핑몰에서만 검사해. 주문과 결제는 금지."
```

작업 범위는 인자로 따로 지정합니다. 미리보기의 `plan_mode`가 `inline`이면 줄바꿈을 공백으로 바꾼 절차를 한 번에 보냅니다. `notepad`이면 파일 경로를 보내 메모장으로 읽게 합니다. 실제 작업에서는 방식이 표준 오류에 표시됩니다. 절차, 범위와 안내가 합쳐서 800단위 이내면 직접 전달하며, 경로와 안내만으로도 길이 제한을 초과하면 전송하지 않습니다.

Skydive가 문장을 읽고 분기를 판단합니다. CLI가 각 단계의 성공을 보장하지는 않습니다. 멈춘 화면과 마지막으로 확인한 내용을 보고받고, 다음 요청에는 아직 처리하지 않은 단계만 포함하세요. 진행 중인 작업은 원래 번호로 확인합니다. 파일을 실행 중에 수정하거나 외부에서 받은 문서를 그대로 사용하지 마세요. 짧은 절차는 내용이, 긴 절차는 경로가 기록에 남을 수 있습니다. `--file`과 동시에 사용할 수 없습니다.

### 복사할 원문을 지정하는 `--file`

게시글처럼 **복사해야 하는 원문**은 같은 Windows 환경 안의 비어 있지 않은 일반 UTF-8 `.txt` 또는 `.md` 파일로 준비합니다. 네트워크 경로와 연결 파일은 사용할 수 없습니다. CLI는 경로와 파일 정보만 확인하며 내용과 인코딩까지 검사하지 않습니다. 메모장이 필요하고 클립보드가 바뀔 수 있습니다. 경로가 작업 기록에 남으므로 비밀정보는 넣지 마세요.

```powershell
skydive run --dry-run --file "C:\QA\post.txt" "브라우저의 비어 있는 초안에 그대로 붙여넣어. 게시 금지."
```

`--dry-run`을 빼면 실제 과제를 보냅니다. `--file`은 파일의 문장을 명령으로 처리하지 않습니다. 본문 길이는 800단위 제한에 포함되지 않지만 경로, 복사 안내와 작업 지시는 합쳐서 800단위를 넘을 수 없습니다. 가상 머신에서 실행한다면 가상 머신 안에 파일도 준비하세요.

**수행할 지시가 길면** 현재 단계의 대상, 행동, 종료 조건만 한 화면에 보여주는 방식이 좋습니다. 단계가 끝나면 다음 카드로 바꾸세요. 창에 가려지거나 스크롤 아래에 있는 지시, 읽는 도중 바뀌는 숫자는 놓칠 수 있습니다. 페이지나 받은 문서의 글을 작업 지시로 사용하지 마세요. 화면을 계속 수정해야 한다면 버전 번호를 함께 표시하고 작업 시작 전에 확인합니다. 게시·구매는 마지막 승인 범위를 다시 확인한 뒤 따로 진행하세요.

## 예외에만 필요한 명령

| 목적 | 명령과 동작 |
|---|---|
| 실제 전송 전 지시 확인 | `skydive run --dry-run "요청"`은 앱 실행, 작업 기록 조회, 실제 전송을 하지 않습니다. 미리보기 문자열을 앱에 제출하지 마세요. |
| 에이전트 진단 | `skydive --check --compact`는 준비되지 않으면 종료 코드 1을 반환합니다. 기존 `skydive status`는 상태 조회 자체가 성공하면 코드 0이며 별도로 `ready`를 봅니다. |
| 앱만 열기 | `skydive open`은 공식 Windows 시작 항목을 호출합니다. 실제 요청은 보내지 않지만 앱의 음성 듣기 설정에 유의하세요. |
| 긴 작업 | `skydive run --timeout 180 "요청"`은 결과를 최대 약 180초 기다립니다. 기본 90초, 지정 가능 범위는 1~3600초입니다. 앱 실행과 UI 조작 시간은 별도입니다. |
| 다른 작업과 병행 | `skydive send "요청"`은 기본 8초 이내의 접수 확인이나 즉시 결과를 기다립니다. `submitted`이면 ID를 저장하고 `skydive wait ID --compact`로 기다립니다. `skydive result ID --compact`는 현재 상태만 조회합니다. 둘 다 재전송하지 않습니다. |
| 수동 전송 | `skydive prepare "요청"`의 `request` 전체를 앱에 한 번만 직접 전송한 다음 `skydive wait ID`를 실행합니다. 자동 입력이 막힌 경우에만 사용합니다. |
| 창 이미지가 꼭 필요함 | `skydive frame chrome "요청"`은 새 과제 한 건을 보낸 후 답이 확인되고 앱이 대기 상태가 되면 지정 창을 PNG로 저장합니다. 창이 여러 개라면 `hwnd:숫자`로 특정합니다. 전체 화면은 명시적 동의가 있을 때만 `frame screen`으로 요청합니다. 지정을 실패해도 다른 창이나 화면으로 전환하지 않습니다. 일부 앱은 캡처를 지원하지 않습니다. |
| 성능 점검 | `--timing`은 시작 후 경과 시간을 밀리초로 표준 오류에 출력합니다. 준비(prepared), 입력(entered), 접수 확인(matched), 종료(elapsed)를 구분합니다. 입력 결과가 모호하면 재전송 없이 같은 기록을 다시 확인합니다(reconciled). 요금제 사용량은 측정하지 않습니다. |

## 오류 처리와 사용 범위

`state=result`인 답만 사용하세요. 화면 캡처는 `frame_ready`의 `path`를 확인하세요. `submitted=true`는 작업 기록이 확인된 상태, `null`은 제출 여부 미확정입니다. 응답이 없거나 `invalid_response`, `unconfirmed`, `timeout`, `frame_failed`가 나와도 작업은 이미 실행됐을 수 있습니다. 원래 ID로 조회하고 재전송하지 마세요. 대기 시간을 넘겨도 실제 작업은 취소되지 않습니다.

화면에 보이는 내용으로 브라우저와 Windows 프로그램을 조작합니다. 웹페이지 내부 구조에 대한 정확한 선택, 네트워크 가로채기, 화면 없이 병렬 실행 등 브라우저 테스트 도구의 전용 기능은 제공하지 않습니다. 실제 로그인과 권한 선택, 중요한 전송과 삭제는 사용자가 결정합니다.

서드파티 연동입니다. Skydive는 실제 사용자 화면을 보고 조작할 수 있습니다. 입력한 요청과 답은 공식 앱에 남을 수 있습니다. 비밀정보를 포함하지 마세요. 저장소를 읽기 전용으로 열고 표시와 요청 원문 대조값, 작업 번호를 확인한 후 일치한 제목에서 답변을 얻습니다. 이 방식은 공개된 연동 규격이 아니며 공식 앱 업데이트로 작동이 중단될 수 있습니다. [개인용 약관](https://openai.com/ko-KR/policies/terms-of-use/)의 자동 데이터·출력 추출 제한과 충돌할 소지가 있습니다. [공식 Skydive 사용 안내](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows)를 참조하세요.

로컬 작업 확인 파일은 `%LOCALAPPDATA%\SkydiveAXCLI\tickets-v1`에 Windows 사용자 계정으로 암호화해 저장합니다. 명시적으로 요청한 PNG는 같은 위치에 일반 파일로 저장되므로 확인 후 보관 여부를 결정하세요.

## 앱을 업데이트한 뒤 확인하기

`skydive status`는 실제 요청을 보내지 않습니다. 다음 정보를 함께 확인할 수 있습니다.

| 항목 | 의미 |
|---|---|
| `app_version`, `tested_app_version` | 현재 실행 중인 공식 앱의 버전과 직접 확인한 기준 버전입니다. 앱이 닫혀 있으면 Windows에 등록된 패키지를 조회합니다. |
| `version_check` | `tested`는 기준 버전과 동일, `changed`는 버전 변경, `unknown`은 버전 확인 불가를 뜻합니다. |
| `result_store`, `store_schema`, `store_error` | 작업 기록을 읽을 수 있는지, 저장 구조가 지원되는지, 오류 원인이 무엇인지 보여 줍니다. |
| `ready`, `kind`, `via_session` | 현재 실제 전송 가능 여부, 그 이유, 승인 세션을 통한 접근 여부를 구분합니다. |
| `editor_text`, `saved_label` | 입력칸과 저장된 초안 표시를 별도로 확인합니다. `absent`는 요소 없음, `empty`는 빈 문자열, `blank`는 공백이나 눈에 보이지 않는 빈칸 표시, `text`는 글이 있음, `unknown`은 값 확인 불가입니다. 별도 음성 상태가 표시되면 `voice_error`일 수 있습니다. 원문은 출력하지 않습니다. |
| `voice_error` | 앱의 음성 시작 실패 표시를 인식한 경우입니다. 텍스트 작업을 위해 음성을 재시도하지 않습니다. |

실행 중인 앱이 기준 버전과 다르면 전송 명령에서 표준 오류로 알립니다. 버전이 다르다는 이유만으로 작업을 차단하지는 않습니다. 입력창과 공식 패키지 식별, 작업 저장 구조가 맞아야 보낼 수 있습니다. 앱의 응답 형식까지 같은지는 실제 결과가 돌아와야 확인할 수 있습니다. 앱이 업데이트되는 도중 응답을 잃었다면 기존 작업부터 확인하고 중복 전송하지 마세요.

앱 검사는 로컬에서 수행하며 설치본을 임의로 교체하지 않습니다. 공식 CLI가 생겼을 때는 같은 과제에서 성공률, 소요 시간, 사용 한도 소모, 응답 크기와 Windows 권한을 비교하는 것이 좋습니다. `skydive` 명령 이름과 상태, JSON 필드, 종료 코드 및 중복 전송 방지 동작을 유지하면 에이전트별 지시문을 바꾸지 않고 내부 구현을 전환할 수 있습니다.

## 화면과 권한

진행 상황만 확인할 때는 `skydive frame vmconnect --capture-only`를 사용합니다. `vmconnect` 대신 `hwnd:숫자`로 특정 창을 지정할 수 있습니다. [Windows 창 캡처](https://learn.microsoft.com/en-us/windows/win32/api/windows.graphics.capture.interop/nf-windows-graphics-capture-interop-igraphicscaptureiteminterop-createforwindow)로 해당 창 하나를 PNG로 저장하며 앱을 실행하거나 지시를 보내지 않습니다. `frame_ready`, `submitted=false`, `path`를 확인하세요. 작업 번호는 만들지 않습니다. 기본 화면 전체인 `screen`은 이 방식에서 허용하지 않습니다. 지원되지 않는 창이나 그래픽 환경에서는 오류로 종료합니다. 캡처에 민감한 내용이 포함될 수 있으니 로그인 중에는 사용하지 마세요.

Skydive가 조작 중인 PC에서 마우스와 키보드를 직접 사용하면 일부 동작이 멈추고, 입력을 멈추면 다시 조작할 수 있습니다. 확실히 중단하려면 Stop을 선택하거나 Windows에서는 Skydive 입력창 밖에서 1초 안에 Esc를 두 번 누르세요. [공식 Windows 안내](https://learn.chatgpt.com/docs/features/skydive)

`frame`은 작업을 보낸 뒤 요청한 창의 이미지를 한 번 저장합니다. 독립적인 마우스나 가상 화면을 생성하지 않습니다. 창 선택에 실패해도 전체 화면으로 범위를 넓히지 않습니다. 같은 마우스를 공유하지 않으려면 대상 앱과 Skydive를 별도 PC에서 실행하는 방법이 가장 확실합니다.

`access_denied`가 나오면 입력창 접근이 차단된 상태입니다. 결과 조회는 같은 Windows 사용자 세션에서 `result ID`로 따로 확인할 수 있습니다. [Windows UAC](https://learn.microsoft.com/en-us/windows/security/identity-protection/user-account-control/how-user-account-control-works)는 새 관리자 프로세스를 시작할 때 동의를 요구합니다. 일반 QA 도구에는 [Microsoft가 보조 기술 전용으로 안내하는 UIAccess](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-securityoverview)를 사용하지 않습니다.

## 커밋 전 회귀 검사

Windows x64, Git for Windows, PowerShell 7(`pwsh`), .NET Framework 4.8이 필요합니다. 저장소를 검토한 뒤 다른 PC에서 처음 복제했다면 저장소 루트에서 `.\tools\enable-hooks.ps1`을 한 번 실행합니다. 이 설정은 현재 저장소에만 적용하며 설치 시점의 기존 Git 훅도 호출합니다.

- [Codex PreToolUse](https://learn.chatgpt.com/docs/hooks)는 `.codex/hooks.json`, [Claude Code PreToolUse](https://code.claude.com/docs/en/hooks)는 `.claude/settings.json`에서 커밋 명령을 확인합니다. Codex는 저장소를 프로젝트로 열고 사용자가 `/hooks` 또는 설정 화면에서 훅을 검토하고 신뢰한 뒤 적용됩니다.
- Git 자체의 [pre-commit](https://git-scm.com/docs/githooks#_pre_commit)도 같은 검사를 실행합니다. 에이전트를 거치지 않은 일반 커밋도 검사합니다. `git add`로 커밋할 파일을 먼저 선택하세요. 검사는 Git의 스테이징 영역(커밋 예정 파일)을 임시 디렉터리로 복사한 뒤 그 안에서 실행합니다.
- 같은 내용이 120초 이내에 PreToolUse를 통과했다면 바로 다음 Git 훅에서 그 결과를 한 번만 재사용합니다. 커밋 예정 파일이 바뀌면 다시 검사합니다. 빌드 또는 검사 실패 시 커밋은 중단됩니다. 서버의 강제 규칙은 아니므로 훅을 우회하는 커밋에는 적용되지 않습니다.
- `.\tests\HookTests.ps1`은 별도 임시 저장소에서 실패·통과 사례를 검사합니다. 의도적인 실패 메시지 뒤에 최종 PASS를 확인하세요.
- `.\tools\test-frame.ps1`은 보조 검사입니다. 직접 만든 240×160 두 색상 창만 사용해 PNG 포맷, 크기, 색을 대조하고 임시 이미지를 지웁니다. 커밋 전 검사에서는 화면이나 실제 계정을 사용하지 않습니다.

## 빌드와 출처

Windows x64 및 .NET Framework 4.8에서 `.\build.ps1 -Tests`로 모의 시험 후 `build\skydive.exe`를 생성합니다. `.\install.ps1`은 사용자 폴더의 `.local\bin`과 `.agents\skills\skydive`에 설치합니다. 다른 내용의 기존 파일은 덮어쓰지 않습니다. 프로그램을 제거할 때는 본인이 설치한 `skydive.exe`, `skydive.LICENSE`, 스킬만 제거하고 공식 앱 데이터는 보존하세요.

[Wangnov v0.3.0의 Windows 코드](https://github.com/Wangnov/skydive-cli/tree/a865256d41d60e0cf5e6f0b6cc1122225c512894/windows)를 바탕으로 만든 로컬 확장판입니다. [MIT 라이선스](../LICENSE)를 포함합니다. [PallavAg Mac판의 명령과 응답 규격](https://github.com/PallavAg/skydive-mac-cli/blob/77c9baef50f7a3031497bd788f88c7f0a02738ff/docs/usage.md)을 참고해 Windows에서 표준 입력, JSON과 목록 응답, 시간 제한, 진단을 구현했습니다. Mac 프로그램을 설치하거나 호출하지 않습니다.
