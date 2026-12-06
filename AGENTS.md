# Agent instructions

Shared by every AI coding agent working in this repo (Claude Code, Gemini / Antigravity, and others).
`CLAUDE.md` and `GEMINI.md` only point here, so keep the rules in this file.

## Plans

- Save every plan in `docs/plans/` in this repo, never in a tool's own folder
  (`~/.claude/plans`, `~/.gemini/antigravity/brain/...`).
- Name files `YYYY-MM-<short-topic>.md`, e.g. `2026-12-v1.1-aso-growth-plan.md`.
- To change a plan, edit the file in `docs/plans/` so every agent sees the same version.

## Skills

- All skills live in `.agents/skills/<skill-name>/SKILL.md`.
- `.claude/skills` is a symlink to `.agents/skills`, so Claude Code sees the same skills.
  Never put a skill directly in `.claude/skills` or in a tool-specific folder.
- Refer to skill files by their `.agents/skills/...` path.
