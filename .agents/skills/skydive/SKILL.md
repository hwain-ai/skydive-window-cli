---
name: skydive
description: Choose how to test web UI or operate Windows apps, including Skydive tasks and sessions. 웹 QA 도구 선택, Windows 앱 조작, Skydive 작업·승인 세션 관리.
---

# Windows QA

**한국어** · 사용자가 지정한 도구와 범위를 지킨다. **Computer Use는 이번 작업에 명시적으로 요청했을 때만** 쓴다.
- 반복 웹 검사는 기존 테스트나 Playwright로 묶어 실행한다. Flashwright는 동작이 검증된 고정 절차에서 고려한다. 움직임 자체를 검사할 때는 클릭 시점도 검증한다.
- 웹 탐색은 로그인과 탭을 유지할 수 있는 도구로 한다. 예를 들어 ego-browser의 허용된 작업 공간이나 agent-browser의 별도 테스트 창을 쓴다.
- 창 확인·첫 설정·앱 조작은 [Skydive CLI](references/ko.md)를 우선한다. 막히면 이유를 알린다. 본체 동시 사용은 별도 브라우저나 허용된 가상 PC의 SkyVM을 쓴다.

**English** · Respect tool and scope choices. Use Computer Use only on explicit request for this task.
- Batch repeated web checks in existing tests or Playwright. Consider Flashwright for verified fixed flows. Check click timing when testing motion.
- For exploration match the authorized login and tab, e.g. an ego-browser Space or a separate agent-browser test session.
- Prefer [Skydive CLI](references/en.md) for window checks, setup and desktop workflows. Report blockers. For concurrent work use a separate browser or SkyVM in an authorized guest.

Choose by access, reliability, then speed. Read only the matching guide. Never silently install, import profiles, switch targets or replay uncertain actions.
