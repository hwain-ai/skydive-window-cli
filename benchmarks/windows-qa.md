# Windows 웹 QA 도구 비교 · Browser QA on Windows

**고정된 테스트는 Flashwright가 가장 빨랐습니다.** 다만 버튼이 움직이는 동안에도 클릭하므로, 움직임이 끝나야 하는 검사에서는 같은 결과를 보장하지 않습니다. 반복 검사에는 프로젝트가 이미 사용하는 테스트를 우선하고, 도구를 바꾸기 전에 기다림과 검사 기준이 같은지 확인하세요.

Flashwright finished the fixed flow fastest. It also clicked during motion in every moving-button trial. Check the required timing and isolation before changing the project's test runner.

## 1. 작성된 코드 실행 · Prepared code

같은 [모의 주문 페이지](lab.html)에서 지정한 상품과 확인 버튼을 순서대로 한 번씩 누르고, 화면에 나온 임의의 여섯 자리 번호를 읽었습니다. 클릭 기록과 번호를 별도로 대조했습니다. 실제 계정이나 주문은 필요하지 않습니다.

| 도구 / Driver | 고정 / Fixed | 150ms 뒤 활성화 / Delayed | 180ms 이동 / Moving | 이동 중 클릭 / Early clicks | 성공 / Passed |
|---|---:|---:|---:|---:|---:|
| Flashwright | 27 ms | 179 ms | 27 ms | 30/30 | 90/90 |
| Playwright | 91 ms | 291 ms | 305 ms | 0/30 | 90/90 |
| Puppeteer | 110 ms | 244 ms | 360 ms | 0/30 | 90/90 |
| ego(lite) | 347 ms | 425 ms | 360 ms | 18/30 | 90/90 |

각 칸은 준비 실행 1회를 제외한 30회 중 중앙값(가운데 기록)입니다. 1,000ms는 1초입니다. 이동 중 클릭도 올바른 상품과 번호를 반환하면 주문 검사는 통과합니다. **버튼이 멈춘 뒤 눌렀는지**는 별도 지표입니다. [Playwright의 기본 대기 조건](https://playwright.dev/docs/actionability)과 [Flashwright의 대기·격리 정책](https://github.com/xcodebeast/flashwright)을 참고하세요. 이 시험에서는 브라우저를 다시 시작하거나 테스트 간 저장 데이터가 섞이는지 검사하지 않았습니다.

Each cell is a median of 30 trials after one warm-up per condition. Timing runs from the first click through reading the receipt. Navigation, setup, scoring, model decisions and code generation are outside the timer. Motion was recorded separately from success. The tests reused one page per tool, rotating conditions and products. These are sequential samples on one Windows machine.

[실험 코드 / Script](web-pilot.cjs) · [Chrome 기록 / Chrome trials](web-pilot.csv) · [ego(lite) 기록 / ego trials](ego-pilot.csv)

### 움직이는 버튼은 기다리게 하면 어떨까요? · Matching the wait condition

Flashwright에서 `waitForAnimations: true`를 켜고 같은 페이지로 세 가지 설정을 새로 비교했습니다. 앞 표와 측정 시점이 달라 아래 세 줄끼리 비교하는 것이 좋습니다.

| 설정 / Configuration | 고정 / Fixed | 150ms 뒤 활성화 / Delayed | 180ms 이동 / Moving | 이동 중 클릭 / Early clicks | 성공 / Passed |
|---|---:|---:|---:|---:|---:|
| Playwright | 113 ms | 314 ms | 335 ms | 0/30 | 90/90 |
| Flashwright | 36 ms | 188 ms | 35 ms | 30/30 | 90/90 |
| Flashwright + `waitForAnimations` | 82 ms | 234 ms | 299 ms | 0/30 | 90/90 |

이동 중 클릭을 막으니 Flashwright의 중앙값이 35ms에서 299ms로 늘었습니다. 기본 설정에서는 이동이 끝나기도 전에 버튼을 누르기 때문입니다. 같은 대기 조건에서 Playwright와의 차이는 약 36ms였습니다. 이 실험은 테스트 사이에 쿠키와 저장소를 어떻게 분리하는지는 검증하지 않습니다.

This additional run changed one Flashwright option. With animation waiting enabled, the moving-button median increased from 35 to 299 ms. Both waiting configurations recorded zero clicks in motion. Compare these rows with each other, since the earlier table was collected separately. Each cell uses 30 trials.

[추가 270건 / Wait comparison](animation-wait.csv)

## 2. 에이전트가 명령을 실행할 때 · CLI processes

같은 고정 화면에서 상품 선택, 확인, 번호 읽기를 각각 호출하거나 한 번에 묶었습니다. 브라우저를 준비한 뒤 명령 프로세스 시작부터 종료까지 쟀습니다. 각 조합을 6회씩 실행했습니다. 출력 토큰은 에이전트가 받은 텍스트 분량입니다. 입력, 코드, 이미지, 내부 처리, 과금량은 측정하지 않았습니다.

| 도구 / CLI | 개별 3회 / Split | 묶음 1회 / Batch | 출력 토큰 / Output tokens (split → batch) | 성공 / Passed |
|---|---:|---:|---:|---:|
| agent-browser | 309 ms | 199 ms | 11 → 11 | 12/12 |
| Playwright CLI | 3,265 ms | 1,151 ms | 62 → 6 | 12/12 |
| ego-browser | 961 ms | 428 ms | 119 → 43 | 12/12 |

Each timing includes the tool's process startup and output, with an existing session. The median token counts use `o200k_base` on stdout and stderr, including status text and paths, excluding the contents of files referenced by those paths. No human intervention was needed during timed trials. No model calls or billing were measured. The Chrome tools used the same headless Chrome version. The ego-browser CLI used its own browser in a separate pass. The tested batch commands were agent-browser `batch`, Playwright CLI `run-code` and one ego-browser script.

[명령 비교 코드 / Script](cli-pilot.cjs) · [명령별 기록 / CLI trials](cli-pilot.csv)

### 같은 방식으로 실행한 내장 CLI · Built-in CLI comparison

앞 표의 Playwright CLI는 별도 패키지 `@playwright/cli`입니다. 이번에는 두 라이브러리가 제공하는 `cli.js cli` 명령을 같은 방식으로 실행했습니다. 준비한 Chrome에서 각 조건을 6회씩 번갈아 검사했습니다.

| 내장 CLI / Built-in CLI | 개별 3회 / Split | 묶음 1회 / Batch | 출력 토큰 / Output tokens | 성공 / Passed |
|---|---:|---:|---:|---:|
| Flashwright | 2,250 ms | 767 ms | 62 → 6 | 12/12 |
| Playwright | 4,872 ms | 1,660 ms | 62 → 6 | 12/12 |

두 도구 모두 개별 명령은 클릭 두 번과 번호 읽기, 묶음 명령은 `run-code` 한 번입니다. 시간에는 명령 도구가 시작하고 끝나는 과정이 포함됩니다. 같은 형식으로 받은 출력 길이는 같았지만 Flashwright의 소요 시간은 약 54% 짧았습니다.

Both packages ran their embedded CLI with Node 25.6.1 and separate headless Chrome 159 sessions. This was a separate run from the standalone Playwright CLI above. The same three operations ran as individual commands or one `run-code` call. Each condition passed all six trials. Only command output counts toward the token comparison.

[내장 명령 실험 기록 / Built-in CLI trials](builtin-cli.csv)

## 재현 방법 · Reproduce

Windows 11 Pro x64, Node 25.6.1, Chrome 159.0.8154.113. Playwright, Flashwright and Puppeteer used separate temporary headless Chrome profiles. [ego(lite) Windows beta](https://www.egolite.app/document/ko/docs/windows/product-introduce) 0.6.5.39 used its own Chromium 158.0.8127.89, Node 26.13.0 and a new task Space. Differences in browsers, runtime, visibility and waiting policies are included. The observations do not establish an overall winner for AI tasks.

저장소 최상위 폴더에서 PowerShell 7로 실행하세요. 의존성은 테스트 전용 폴더에만 설치됩니다. 마지막 두 명령은 공식 ego(lite)가 준비되어 있을 때만 실행하세요. Windows용 ego(lite)는 첫 설정 시 에이전트 스킬을 추가할 수 있습니다. 이 검사에는 기존 브라우저의 데이터 가져오기가 필요 없습니다.

Run in PowerShell 7 from the project root. The last two commands require an installed, configured ego(lite) app. Use an empty test profile. No browser data import is required.

```powershell
npm install --prefix build/qa-drivers --ignore-scripts --no-audit --no-fund --save-exact playwright@1.66.1 flashwright@1.64.1-flashwright.19 puppeteer-core@26.3.0 agent-browser@0.45.1 @playwright/cli@0.1.27 tiktoken@1.0.20
node benchmarks/web-pilot.cjs playwright 30
node benchmarks/web-pilot.cjs flashwright 30
node benchmarks/web-pilot.cjs flashwright-wait 30
node benchmarks/web-pilot.cjs puppeteer-core 30
node benchmarks/cli-pilot.cjs
node benchmarks/cli-pilot.cjs --builtin
node benchmarks/web-pilot.cjs ego-lite 30
node benchmarks/cli-pilot.cjs --ego
```

The scripts print CSV. If the ego command is outside PATH, set `EGO_BROWSER_CLI` to the installed `ego-browser.exe` path. All test pages are served on the loopback address, accessible only on the same computer.
