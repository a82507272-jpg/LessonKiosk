---
trigger: always_on
---

## Persistent Project Memory

For every workspace, maintain a concise Markdown file named
`PROJECT_MEMORY.md` at the project root. This file is the
project's curated persistent memory across conversations.

### When starting work
- When beginning a new task or resuming work after a context
  reset, read `PROJECT_MEMORY.md` if it exists before planning
  or making assumptions.
- Verify important claims against the current code,
  configuration, tests, and repository state. Memory is a guide,
  not proof that something is still true.
- If the file does not exist and the project would benefit from
  persistent memory, create it after inspecting the project.

### What to remember
Keep only information likely to improve future work:
- Project purpose, architecture, and important file locations.
- Confirmed technical decisions and the reasons behind them.
- Non-obvious behavior, recurring pitfalls, and bugs with their
  confirmed causes and fixes.
- Relevant commands, constraints, conventions, and environment
  details.
- Current status, unresolved questions, known limitations,
  and the next useful steps.

Distinguish verified facts from hypotheses and untested ideas.
Record evidence or a source when useful.

### When to update
- Update memory after a significant milestone, confirmed
  discovery, important decision, or meaningful debugging result.
  Do not wait until the conversation ends.
- Before wrapping up a substantial task, review the memory and
  update the current status, unresolved issues, and next steps.
- When the user asks to save or summarize progress, perform
  the update immediately.

### How to maintain it
- Treat the file as a concise, curated summary, not a transcript
  or diary. Do not copy entire conversations, large code blocks,
  routine actions, or information that can easily be rediscovered.
- Update existing entries instead of repeatedly appending duplicates.
- When a decision or fact is superseded, update the current state.
  Preserve the old decision briefly only when its history or
  rationale is useful.
- Remove obsolete details when they no longer help future work,
  but do not discard important lessons from failed approaches.
- Keep the file short enough to scan quickly. Split out a separate
  document only when a topic genuinely needs more detail, and link
  to it from the memory file.
- Never claim that a change, test, or fix succeeded unless the
  available evidence supports that claim.
- Never store secrets, API keys, passwords, or credentials.

Memory updates must not replace appropriate code changes, tests,
documentation, or version control. If no meaningful new information
emerged, do not update the file just for the sake of updating it.

### Memory quality and maintenance
- Preserve the existing structure of PROJECT_MEMORY.md when it
  is useful. Do not recreate the file from scratch or replace
  useful project-specific organization with a generic template.
- Prioritize information that would be difficult to reconstruct,
  affects future decisions, or prevents repeated mistakes.
- Keep stable project rules and architectural decisions separate
  from temporary implementation status. Update the existing status
  instead of accumulating a chronological list of completed tasks.
- Before adding information, check whether it already exists and
  update the relevant section rather than adding a duplicate.
- Prefer linking to source files, specifications, tests, and
  detailed plans over copying their contents into memory.
- Periodically remove implementation details that are no longer
  useful for future work. Preserve important decisions, their
  rationale, constraints, and lessons from failed approaches.
- Add a Last updated date and keep the current state and next
  steps accurate. Do not treat old memory as verified merely
  because it is written there.
- Use project-relative paths for references whenever possible.
- Do not spend time rewriting the memory when nothing material
  has changed.