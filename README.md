# Skydive Windows CLI

**한국어** · [English](README.en.md)

Claude Code, Codex, Antigravity에서 Windows용 ChatGPT의 Skydive에 일을 맡기고 결과를 같은 대화에서 받아보세요.

> 방금 수정한 쇼핑몰을 Skydive로 테스트해 줘. 상품을 장바구니에 넣고 수량을 2개로 바꿔서 합계가 맞는지 확인해. 결제는 하지 마.

에이전트가 요청을 Skydive에 전달하고, 화면에서 확인한 결과를 받아 합계가 맞는지 알려 줍니다. 문제가 발견되면 같은 대화에서 코드 수정과 재검사를 이어갈 수 있습니다.

## 직접 쓸 때와 뭐가 다른가요?

CLI는 터미널에 명령을 입력해 프로그램을 사용하는 방식입니다. 이 도구를 설치하면 에이전트가 그 명령을 대신 실행할 수 있습니다.

| | Skydive 직접 사용 | Skydive CLI 사용 |
|---|---|---|
| 작업 지시 | 내가 말하거나 입력 | 에이전트가 대화 내용을 바탕으로 지시문을 작성하고 전송 |
| 화면 조작 | Skydive가 수행 | 같은 Skydive가 수행 |
| 결과 확인 | 내가 답을 읽고 다음 단계 결정 | 에이전트가 답을 받아 다음 작업에 활용 |
| 반복 작업 | 내가 다시 지시 | 에이전트가 정해진 범위 안에서 다음 작업을 요청 |

## 왜 만들었나요?

Skydive의 빠른 화면 조작을 개발과 테스트에도 쓰고 싶었습니다. 특히 두 가지가 불편했습니다.

- **직접 설명하는 동안에도 사용 한도가 줄었습니다.** Skydive는 음성을 듣거나 사용자가 입력을 시작할 때부터 [사용량을 계산합니다](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows). 이미 에이전트에게 설명한 내용을 다시 말하는 시간을 줄이고 싶었습니다.
- **브라우저를 한 단계씩 조작하면 대기 시간과 토큰 소모가 컸습니다.** 토큰은 AI가 읽고 쓰는 글의 분량을 세는 단위입니다. Playwright나 Computer Use로 매번 화면을 주고받던 작업을 Skydive에 한 번에 맡기고, 에이전트는 필요한 결과만 짧게 받도록 만들었습니다.

실제 계산 한 건에서 같은 결과를 담은 출력이 기본 274바이트에서 `--compact` 사용 시 53바이트로 줄었습니다. 출력 길이를 비교한 수치이며 실제 요금과 작업 시간은 작업마다 다릅니다. Skydive와 Codex는 요금제에 따라 사용 한도를 공유합니다.

## 어떻게 사용하나요?

### 1. 처음 한 번 준비하기

Windows x64 PC에서 [ChatGPT 데스크톱 앱의 Skydive](https://learn.chatgpt.com/docs/features/skydive)를 열고 초기 설정을 마칩니다. PowerShell 7과 .NET Framework 4.8이 필요합니다. 이 저장소를 내려받은 뒤 폴더에서 PowerShell을 열고 실행합니다.

```powershell
.\build.ps1 -Tests
.\install.ps1
```

새 터미널에서 `skydive --version`을 실행합니다. 명령을 찾지 못하면 [설치 경로와 문제 해결](docs/reference.ko.md)을 확인하세요.

### 2. 작업을 시작할 때 에이전트에게 요청하기

PC에 설치된 에이전트에서 다음 문장을 사용하세요. 인터넷의 원격 실행 환경은 내 Windows 화면에 직접 접근할 수 없습니다.

> 이 PC에 설치된 skydive 명령으로 브라우저와 Windows 앱을 조작해 줘. 세션 상태를 먼저 확인하고 입력 권한이 필요하면 skydive session start를 한 번 실행해 줘. Windows 승인은 내가 할게. 작업은 한 번에 하나씩 보내고 결과만 짧게 알려 줘.

| 에이전트 | 첫 요청 방법 |
|---|---|
| [Claude Code](https://code.claude.com/docs/en/skills) | 이 저장소에서 `/skydive` 뒤에 요청문을 적습니다. 다른 폴더에서는 위 문장을 그대로 사용해도 됩니다. |
| [Codex CLI](https://developers.openai.com/codex/skills/) | 새 대화에서 `$skydive`를 선택하고 요청문을 적습니다. |
| [Antigravity](https://antigravity.google/docs/customization-discovery/?tab=cli) | 로컬 작업 공간에서 Skydive를 지정합니다. CLI에서는 `/skills`로 확인하고 `/skydive`를 사용할 수 있습니다. |

승인 창이 뜨면 사용자가 직접 승인합니다. 세션 창이 열려 있는 동안에는 같은 Windows 계정의 같은 설치본으로 연속 작업을 보낼 수 있습니다. 세션을 닫거나 재부팅하면 다시 승인이 필요합니다. 각 에이전트의 터미널 실행 승인과 Windows 승인은 별개입니다.

### 3. 평소처럼 작업 요청하기

> 현재 브라우저에서 검색과 필터가 제대로 작동하는지 Skydive로 확인해 줘.

> 열린 엑셀에서 중복된 주문 번호만 찾아 줘. 원본은 바꾸지 마.

> 설정을 바꾼 뒤 해당 프로그램 창만 캡처해서 보여 줘.

에이전트가 직접 실행할 수 있는 명령의 예입니다.

```powershell
skydive run --launch --compact "현재 브라우저 탭의 제목만 알려줘. 클릭하거나 입력하지 마."
```

### 4. 작업을 마칠 때

> Skydive 승인 세션을 종료해 줘.

직접 종료하려면 `skydive session stop`을 실행합니다. 진행 중인 작업이나 음성 듣기는 공식 앱에서 따로 멈춰야 합니다.

## 작업 중에 내 PC를 써도 되나요?

마우스와 키보드를 직접 사용할 수 있습니다. 다만 Skydive와 화면을 공유하므로 내가 조작하면 작업이 잠시 멈추거나 서로 입력이 꼬일 수 있습니다. `frame`은 작업 후 지정한 창의 이미지를 저장합니다. 별도 작업 공간은 만들지 않습니다.

## 사용 전 알아둘 점

- OpenAI의 공식 CLI가 아닙니다. 앱 내부 작업 기록에서 답을 읽으므로 업데이트로 동작이 달라질 수 있고, [개인용 약관](https://openai.com/ko-KR/policies/terms-of-use/)의 자동 출력 추출 제한과 충돌할 소지가 있습니다.
- 세션이 열려 있으면 같은 Windows 로그인 세션의 다른 프로그램도 설치된 CLI를 실행할 수 있습니다. 작업이 끝나면 세션을 닫으세요.
- 요청과 답변이 앱 기록에 남을 수 있습니다. 비밀번호나 인증 코드를 넣지 마세요. 응답이 늦으면 재전송하기 전에 원래 작업을 확인하세요.

[상세 명령어 · 문제 해결 · 회귀 검사](docs/reference.ko.md) · [MIT 라이선스](LICENSE)

[Wangnov의 Windows 구현](https://github.com/Wangnov/skydive-cli)을 바탕으로 [PallavAg의 Mac CLI](https://github.com/PallavAg/skydive-mac-cli)를 참고했습니다.
