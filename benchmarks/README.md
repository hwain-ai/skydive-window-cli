# Windows agent pilot · Windows 에이전트 비교

[Raw measurements / 건별 측정값](results.csv) · [Fixture / 테스트 화면](lab.html) · [Runner / 실행기](lab.py) · [Text counter / 텍스트 계수기](score.cjs)

## What the nine trials measure

Windows 11 Pro x64 build 26300, Chrome 159.0.8154.113, Skydive Windows CLI 0.5.0, OpenAI.Codex 26.1218.5643.0, Playwright Python 1.58.0, Codex Windows Computer Use with the local `@oai/sky` accessibility interface. The host desktop was used, outside the guest VM. The sample is a narrow pilot, not a general ranking.

Each driver got one fresh local order page per trial, in order Maple, Cedar, Birch. The page generated a new six-digit receipt for each attempt. A pass required exactly one click on the requested item, one click on Confirm, and a reply matching the receipt visible on the page. A fixture log checked the click sequence independently. The order page used no real customer account or purchase. Skydive used the signed-in desktop account and its allowance. The same Chrome launch configuration prepared and scored all pages. Playwright only drove clicks in its own trials.

- **Playwright** used a prewritten role-based script. Its timer started before the first locator and ended after reading the receipt. No model generated the script during the measured interval.
- **Computer Use** used Windows accessibility text, not the separate OpenAI developer API. After selecting and activating the unique lab window, timing began with the first window-state read. The agent inspected the UI, selected an item, inspected again, confirmed, and read the receipt. Timing included model/tool round trips between these three observations through the last state read. No screenshot was requested. Only lines containing the heading, product buttons, confirmation and receipt text were returned as observations.
- **Skydive** ran one `run --compact --timing` task per trial. Timing included CLI startup through return of the result, including the desktop app's work. A single Windows session approval covered all three trials and the three extra checks. The session was closed after testing.

Times exclude browser creation, setup, session approval, staging the page, and the independent score check. Setup is recorded separately. Human interventions are approvals, corrections or manual actions needed **during** each timed task. There were none. The order was Playwright, Computer Use, Skydive. Three runs per tool are too few to draw broad conclusions about reliability or cost.

### Token boundary

The count is a comparable **text volume**, not total tokens consumed or invoiced. The tokenizer is `tiktoken 1.0.20`, `o200k_base`. Each row counts the common English task string once (28 tokens), plus separately tokenized visible observations. The prewritten script returns six digits (2 tokens), Skydive returns a short JSON object (17), and the Computer Use agent sees three filtered UI extracts (111, 85, 127). Different representations contribute to the difference. Service-internal prompts, the CLI's matching instructions, screenshots, video, hidden reasoning, code, tool wrappers and billing data are excluded. Total model token consumption cannot be inferred. UI language and formatting also affect the count. No numeric charge or savings claim follows from this test.

## 실행과 해석

매회 같은 테스트 페이지를 초기화했습니다. 지정 상품 선택과 확인을 각각 한 번만 누르고, 실제 화면에 나타난 여섯 자리 번호까지 맞아야 성공입니다. 테스트 준비와 최초 승인 시간은 제외했습니다. 사용자 개입은 측정 동안 사람이 누른 승인, 입력 수정, 재시도를 뜻합니다.

Playwright는 미리 작성한 코드가 직접 버튼을 찾아 클릭합니다. Computer Use는 이 PC의 Windows 접근성 정보(화면 요소 이름과 상태)를 에이전트가 세 번 읽고 다음 동작을 정했습니다. Skydive는 자연어 요청 한 번으로 진행했습니다. 세 방법의 차이가 포함된 측정입니다. 같은 AI 모델끼리 비교하거나 서비스 이용료를 측정한 실험이 아닙니다. 브라우저를 띄우고 결과를 채점하는 공통 준비 코드는 모두 Playwright를 사용했습니다.

1. Use Python 3.13 with Playwright 1.58 and desktop Chrome. Build with `.\build.ps1 -Tests`. Run on an unlocked test desktop. Use a fresh `build/bench` directory to avoid mixing results.
2. Run `python benchmarks/lab.py playwright`. The fixture creates its own temporary Chrome profile. No network access is required for the page.
3. Run `python benchmarks/lab.py computer-use`. In the Computer Use client, select the single **Skydive QA Lab** Chrome window. Start the clock before the first observation. Read the current UI, click the named item, refresh, click Confirm, and refresh again. Stop the clock at the last state read. For each case, write one measured record to `build/bench/cu-1.json`, `cu-2.json`, and `cu-3.json` in turn. Each record is a JSON object with `elapsed_ms` (number), `answer` (six-digit string), and `observations` (three UI extracts). Use the API in the current Computer Use session; the harness never simulates its clicks. The task transcript filter matches lines containing `Select (Cedar|Maple|Birch)|Confirm|Receipt |Not confirmed|SKYDIVE QA LAB|Sample order` and joins them using LF, trimming the outside of each observation.
4. In the same user session, use the project build of the CLI. Open Skydive, confirm readiness, and approve `.\build\skydive.exe session start` if needed. Only after approving **three real tasks** run `python benchmarks/lab.py skydive --live`. If a reply is missing, recover by ID and check the page before any further action. No automatic replay is permitted.
5. With Node.js and `tiktoken@1.0.20` available, run `node benchmarks/score.cjs`. The score script emits per-trial text counts and timing. The published CSV adds the manually recorded `in_task_interventions` column. Keep raw local records out of Git. The published CSV contains no real ticket IDs.

## Hyper-V

[Six guest trials / VM 측정 6건](vm-results.csv)

같은 Windows 11 Pro 가상 머신에서 Maple, Cedar, Birch 순으로 검사했습니다. 본체에서 SkyVM으로 직접 조작한 3건과, SkyVM으로 VM의 터미널을 열어 그 안의 Skydive CLI에 맡긴 3건입니다. 상품과 확인을 정확히 한 번씩 누르고 화면에 나온 여섯 자리 번호를 맞혀야 통과했습니다. VM 준비, 화면 위치 확인, 스크립트 작성, 앱 첫 설정과 Windows 승인 시간은 제외했습니다. 직접 조작은 화면 위치에 맞춘 코드와 OCR(이미지에서 글자를 읽는 기능)을 썼습니다. 클릭 위치가 달라지면 코드를 수정해야 할 수 있습니다.

The Windows 11 Pro guest used 4 virtual CPUs, 8 GB RAM, a 1024×768 console, Chrome 159.0.8154.113 in guest mode, Skydive CLI 0.5.2 and OpenAI.Codex 26.1218.6710.0. SkyVM 0.1.0 ran on the physical host. This is a separate sample from the host trials. No Playwright or Computer Use comparison was repeated inside the VM.

For both paths use a fresh load of [lab.html](lab.html) per case. In a temporary copy, append the script below. This replaces the original Playwright setup and exposes the recorded click order only after confirmation. Compare the returned number against the visible receipt separately.

```html
<script>
window.serial = 100000 + Math.floor(Math.random() * 900000);
confirmButton.addEventListener("click", () => {
  document.getElementById("summary").textContent = events.join(" / ");
});
</script>
```

1. **Direct**. A prewritten host script compared sampled pixels against the approved guest screen before acting. The input coordinates were (360,364), (188,364) and (528,364) for the three products in trial order, then (169,454) for Confirm. Never use these on an unverified window. Each trial timed three `skyvm frame` calls, two `click` calls, the screen checks, a 100 ms wait after each click and Windows English OCR on the receipt. The timer stopped before checking the click trace. One preparatory check stopped before any click when Chrome's translation popup changed the toolbar. The reference was taken again after dismissing it.
2. **Skydive in VM**. The guest PowerShell timer surrounded one `skydive run --compact --timing --timeout 65` with the original `lab.py` task per case. This includes CLI process startup and the app response. It excludes focusing Chrome, sending the test command over SkyVM and reading back the terminal. The CSV also records the CLI's internal cumulative timing marks in milliseconds.
3. **Counting**. Both rows use the same 28-token reference task. Direct results count the OCR text including the word Receipt. Skydive results count compact JSON. The three guest images per direct trial were processed by local code. Neither images nor SkyVM control traffic, code generation, model internals, startup or billing appear in these text counts. Nobody intervened during the six measured tasks. No overall cost or success-rate prediction follows from this small sample.

### Separate, one-off Skydive checks / 별도 단건 실험

Each command `python benchmarks/extra.py MODE --live` consumes **one** real task. Use only in a controlled desktop session. The three cases below are excluded from the comparison above.

| MODE | Test | Result | Time |
|---|---|---|---:|
| fixed | 835 characters of on-screen instructions, two selections | Maple → Cedar and the correct receipt | 6.967 s |
| updated | 865 characters initially, replaced after the first selection | Cedar → Birch and the correct receipt | 24.365 s |
| file | Local UTF-8 file opened in Notepad, pasted into a local draft | 2,974 of 2,974 characters matched, including line breaks | 29.185 s |

두 지시판 모두 같은 Chrome 창에서 작업에 필요한 내용이 보였습니다. 변경형은 첫 선택 직후 두 번째 지시를 표시했습니다. 별도 모니터에서 임의의 시점에 내용이 바뀌거나, 창이 가려지거나, 긴 글이 스크롤되는 경우는 검증하지 않았습니다. 한 건의 차이를 실시간 갱신의 고정 비용으로 해석하지 마세요. 파일 전달은 긴 원문을 그대로 옮기기 위한 방식이며 빨라진다는 보장은 없습니다. `session stop`을 실행하면 승인 연결이 종료됩니다.
