# Rules

This directory is reserved for focused Claude Code project rules.

Project-wide instructions live in the root `CLAUDE.md`. Add separate rule files only when a set of instructions is useful enough to apply consistently to a particular area or group of files.

## Current Rules

| Rule | Applies to |
|---|---|
| `backend.md` | C# source, project and solution files. |
| `testing.md` | Files in test folders, `*Tests.cs`, `*.test.ts`, `*.test.tsx` and `e2e/`. |
| `configuration.md` | Application settings, environment files, `.gitignore` and `Program.cs`. |

The path patterns were checked against the project structure created in INC-01.

There is no separate frontend rule yet. The frontend is React, TypeScript and Vite; add a rule once it has conventions worth recording.

## Adding Rules

1. Identify a recurring convention or constraint that needs to be followed.
2. Keep the rule focused and avoid duplicating `CLAUDE.md`.
3. Use Claude Code's supported path-specific rule configuration when a rule should apply only to selected files.
4. Explain the rule clearly, including examples where useful.
5. Verify that the rule's scope matches the files it is intended to govern.

Do not create empty or speculative rule files just to populate this directory.
