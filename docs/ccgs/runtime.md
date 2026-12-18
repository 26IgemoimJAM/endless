# Shared runtime for Codex and Gemini CLI

The original framework remains in `.claude/`; adapters only route to it. This is
a workflow adaptation, not an emulation of Claude Code or a cross-provider agent server.

## Loading a workflow

1. Read `project.yaml` and an existing `project.local.yaml`, then the original
   `.claude/skills/<name>/SKILL.md`. Load its referenced files only as needed.
2. Resolve `references/...`, `scripts/...`, and `${CLAUDE_SKILL_DIR}` relative to
   that original skill directory, never the adapter. Resolve project paths and
   `${CLAUDE_PROJECT_DIR}` relative to the repository root.
3. Claude's inline shell preprocessing (lines beginning with `!` followed by a
   backtick) does not execute automatically. Inspect the command and run needed
   read-only configuration resolution explicitly. A common example is:

   ```bash
   bash .claude/hooks/yaml-helper.sh resolve_config --keys automation,workflow,review_mode
   ```

   Preserve each skill's key list, system argument, and flags. Do not blindly
   execute arbitrary embedded commands. The helper uses Python's standard library;
   PyYAML is not required for normal studio operation.
4. A `/skill-name` reference means read and follow the matching original skill,
   using its requested arguments. It is not a native command guaranteed in every client.

## Tool and agent translation

| Original Claude capability | Codex / Gemini CLI equivalent |
| --- | --- |
| Read, Glob, Grep | Available file-reading and search tools |
| Write, Edit | Available patch and file-editing tools |
| Bash / PowerShell | Available shell command tool |
| AskUserQuestion | Available question tool, or a concise chat question |
| Skill | Read the named original skill and follow its workflow |
| WebSearch / WebFetch | Available web tools, when enabled |
| Agent, Task, context: fork | Native delegation only if available and authorized |
| model: opus/sonnet/haiku | Claude metadata; keep the current client's selected model |
| allowed-tools, hooks, deny rules | Claude-specific configuration; no automatic enforcement here |

On Windows use Git Bash, for example in PowerShell:

```powershell
& 'C:\Program Files\Git\bin\bash.exe' .claude/scripts/project-state.sh
```

If a helper invokes `bash` internally, add Git's `bin` directory to the current
shell's PATH. Do not change machine-wide settings just to run a workflow.

The 49 agent definitions are role descriptions. They do not start 49 running
agents, switch AI providers, or authenticate another account. If native delegation
is unavailable or not authorized, perform applicable role passes sequentially and
state that limitation; never report independent review that did not happen.

## Decisions and evidence

Follow the selected workflow's actual design decisions and project automation
settings, subject to the active client's higher-priority instructions and the
user's existing authorization. A new workflow does not expand that authorization.
Ask for missing game choices; avoid repeating approvals already given for the task.
The template's per-file approval language does not override the active client's
instruction hierarchy or invalidate a user's explicit authorization of a changeset.

Claude hooks are not installed into Codex or Gemini. Run relevant checks explicitly
and report what was tested. If a browser, engine, tool, or credential is unavailable,
mark affected checks not assessed rather than claiming success.

## Team state

Use the same tracked project settings, design documents, and source files across
clients. Use separate branches/worktrees for simultaneous edits. Never overwrite
another developer's in-progress work. Personal settings and session logs stay local.
