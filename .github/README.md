# GitHub-Vorlagen

Dieser Ordner enthält den Release-Workflow und die Issue-/PR-Vorlagen.
**Vor dem ersten Push auf GitHub in `.github` umbenennen**, damit GitHub sie erkennt:

```bat
ren github .github
```

- `workflows/release.yml` – baut bei jedem Tag `v*` die EXE und hängt sie an das Release an
- `ISSUE_TEMPLATE/` – Vorlagen für Fehlermeldungen und Tweak-Vorschläge
- `pull_request_template.md` – Checkliste für Pull Requests
