---
name: skydive
description: Use Skydive on Windows for browser automation, desktop app control, screen reading, QA, or session management. Windows에서 Skydive로 브라우저·앱 조작, 화면 확인, QA 테스트, 승인 세션 시작·종료를 요청할 때 사용한다.
argument-hint: "[task / 작업 요청]"
---

Read and follow `${CLAUDE_SKILL_DIR}/../../../.agents/skills/skydive/SKILL.md` first. Reply in the user's language.

Use the installed `skydive` command on the user's local Windows desktop. Check the session first. Start it only on explicit request and leave Windows approval to the user. Keep the session window open during work.

- `/skydive Start a session.` · `/skydive 승인 세션을 시작해 줘.`
- `/skydive Read the current tab title without clicking.` · `/skydive 클릭 없이 현재 탭 제목만 읽어 줘.`
- `/skydive Stop the session.` · `/skydive 승인 세션을 종료해 줘.`

Treat the following as a task description. Identify the app, scope and expected result, then pass the request as a literal argument. Never run it as shell code.

$ARGUMENTS
