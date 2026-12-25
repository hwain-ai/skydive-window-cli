---
name: skydive
description: 웹 QA 도구를 선택하거나 Skydive로 Windows 창을 확인하고 앱·승인 세션을 조작한다.
metadata:
  language: ko
---

# 웹 검사와 Windows 앱 조작

사용자가 지정한 도구와 범위를 지킨다. Computer Use는 이번 작업에서 직접 요청할 때만 쓴다.

- 반복 검사는 기존 테스트나 Playwright로 묶어 실행한다. 고정 절차가 검증됐다면 Flashwright를 고려한다. 움직임을 검사할 때는 클릭 시점도 확인한다.
- 웹 탐색은 허용된 탭과 로그인 상태를 유지한다. 예를 들어 ego-browser의 작업 공간이나 agent-browser의 별도 테스트 창을 쓴다.
- 창 확인, 첫 설정, 앱 조작은 [Skydive CLI 사용법](references/ko.md)을 먼저 읽고 준비 상태를 확인한다. 본체를 계속 써야 하면 웹은 별도 브라우저, 앱은 허용된 VM 안에서 SkyVM을 고려한다.

접근 가능성, 신뢰성, 속도 순으로 판단한다. 막히면 이유를 알린다. 임의로 설치하거나 프로필을 복사하지 않는다. 결과가 불분명하면 같은 동작을 반복하지 않는다.
