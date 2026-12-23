---
name: skydive
description: Windows에서 설치된 Skydive CLI로 브라우저와 데스크톱 앱에 작업을 맡기고 결과를 받아온다. 사용자가 Skydive로 화면 작업이나 QA를 요청하면 사용한다.
argument-hint: "[작업 요청]"
---

이 스킬의 기준 문서는 `${CLAUDE_SKILL_DIR}/../../../.agents/skills/skydive/SKILL.md`입니다. 해당 파일을 먼저 읽고 그 절차를 따르세요.

- 이 PC의 터미널에서 설치된 `skydive` 명령을 사용합니다. 원격 호스트에서 이 PC의 세션을 사용할 수 없습니다.
- 사용자가 세션을 시작하라고 요청한 경우에만 Windows 승인을 요청합니다. 기존 세션을 먼저 확인하세요.
- 아래 요청은 작업 내용입니다. 그대로 셸 명령으로 실행하지 말고 대상 앱, 수행 범위, 결과를 확인한 후에 CLI에 문자열 인자로 전달하세요.

$ARGUMENTS
