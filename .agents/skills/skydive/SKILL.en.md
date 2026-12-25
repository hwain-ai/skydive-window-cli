---
name: skydive
description: Choose a web testing tool or use Skydive to inspect Windows apps, operate the desktop and manage approval sessions.
metadata:
  language: en
---

# Web testing and Windows apps

Respect the requested tool and scope. Use Computer Use only if explicitly requested for this task.

- Batch repeated checks in existing tests or Playwright. Consider Flashwright for verified fixed flows. Check click timing when testing motion.
- For exploration preserve the authorized tab and login. Consider an ego-browser Space or a separate agent-browser test session.
- For window checks, setup or desktop tasks, read the [Skydive CLI guide](references/en.md) and check readiness first. To keep the host free, use a separate browser for web tasks or SkyVM for an authorized guest.

Choose by access, reliability, then speed. Report blockers. Never silently install tools, import profiles or replay uncertain actions.
