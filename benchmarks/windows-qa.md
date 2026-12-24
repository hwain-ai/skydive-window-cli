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

## 2. 에이전트가 명령을 실행할 때 · CLI processes

같은 고정 화면에서 상품 선택, 확인, 번호 읽기를 각각 호출하거나 한 번에 묶었습니다. 브라우저를 준비한 뒤 명령 프로세스 시작부터 종료까지 쟀습니다. 각 조합을 6회씩 실행했습니다. 출력 토큰은 에이전트가 받은 텍스트 분량입니다. 입력, 코드, 이미지, 내부 처리, 과금량은 측정하지 않았습니다.

| 도구 / CLI | 개별 3회 / Split | 묶음 1회 / Batch | 출력 토큰 / Output tokens (split → batch) | 성공 / Passed |
|---|---:|---:|---:|---:|
| agent-browser | 309 ms | 199 ms | 11 → 11 | 12/12 |
| Playwright CLI | 3,265 ms | 1,151 ms | 62 → 6 | 12/12 |
| ego-browser | 961 ms | 428 ms | 119 → 43 | 12/12 |

Each timing includes the tool's process startup and output, with an existing session. The median token counts use `o200k_base` on stdout and stderr, including status text and paths, excluding the contents of files referenced by those paths. No human intervention was needed during timed trials. No model calls or billing were measured. The Chrome tools used the same headless Chrome version. The ego-browser CLI used its own browser in a separate pass. The tested batch commands were agent-browser `batch`, Playwright CLI `run-code` and one ego-browser script.

[명령 비교 코드 / Script](cli-pilot.cjs) · [명령별 기록 / CLI trials](cli-pilot.csv)

## 재현 방법 · Reproduce

Windows 11 Pro x64, Node 25.6.1, Chrome 159.0.8154.113. Playwright, Flashwright and Puppeteer used separate temporary headless Chrome profiles. [ego(lite) Windows beta](https://www.egolite.app/document/ko/docs/windows/product-introduce) 0.6.5.39 used its own Chromium 158.0.8127.89, Node 26.13.0 and a new task Space. Differences in browsers, runtime, visibility and waiting policies are included. The observations do not establish an overall winner for AI tasks.

저장소 최상위 폴더에서 PowerShell 7로 실행하세요. 의존성은 테스트 전용 폴더에만 설치됩니다. 마지막 두 명령은 공식 ego(lite)가 준비되어 있을 때만 실행하세요. Windows용 ego(lite)는 첫 설정 시 에이전트 스킬을 추가할 수 있습니다. 이 검사에는 기존 브라우저의 데이터 가져오기가 필요 없습니다.

Run in PowerShell 7 from the project root. The last two commands require an installed, configured ego(lite) app. Use an empty test profile. No browser data import is required.

```powershell
npm install --prefix build/qa-drivers --ignore-scripts --no-audit --no-fund --save-exact playwright@1.66.1 flashwright@1.64.1-flashwright.19 puppeteer-core@26.3.0 agent-browser@0.45.1 @playwright/cli@0.1.27 tiktoken@1.0.20
node benchmarks/web-pilot.cjs playwright 30
node benchmarks/web-pilot.cjs flashwright 30
node benchmarks/web-pilot.cjs puppeteer-core 30
node benchmarks/cli-pilot.cjs
node benchmarks/web-pilot.cjs ego-lite 30
node benchmarks/cli-pilot.cjs --ego
```

The scripts print CSV. If the ego command is outside PATH, set `EGO_BROWSER_CLI` to the installed `ego-browser.exe` path. All test pages are served on the loopback address, accessible only on the same computer.
