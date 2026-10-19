# Map format, staleness rules, and manual fallback

This file is reference material for the `code-map` skill. Read it only when you need the
full detail — e.g. writing a map entry by hand, or debugging output that doesn't look
right — not on every use of the skill.

## Where maps live
Maps mirror the source tree under `.codemap/`, one file per source file:

```
.codemap/
  src/
    Services/
      UserService.cs.map.md
  frontend/
    src/
      components/
        TokenBuffer.js.map.md
```

## Exact format (as produced by scripts/generate_codemap.py)

```markdown
# Sample.cs  (last synced: source has 24 lines)

## namespace MyApp.Services   L3
  - UserService   L5
    - _repo   L7 | (field)
    - UserService(IUserRepository repo)   L9
    - GetUserAsync(int userId, bool includeDeleted = false)   L14
    - ValidateEmail(string email)   L19
```

JavaScript/TypeScript example:

```markdown
# sample.js  (last synced: source has 25 lines)

## class TokenBuffer   L1
  - constructor(size = 1024)   L2
  - push(token)   L7
  - flush()   L11

## parseConfig(path, strict = false)   L18

## normalizeWhitespace(text)   L23
```

Field notes:
- Each symbol line is `name(signature)` (params only, no return type — see below), then
  `L<start line>`. Kind annotations like `| (field)` appear for non-function/class/method
  symbols.
- Nesting (namespace → class → method) is shown purely through indentation; a symbol's
  parent is whatever container it's indented under.
- The header's line count is the staleness check for the whole file — it reflects the
  actual source line count at generation time.
- Line numbers are **start line only**, never a range. Do not assume a symbol's body ends
  where the next listed symbol begins — read the source to confirm extent.

## Why staleness matters more than it seems
Line numbers drift the instant code above them changes. A stale map that's trusted blindly
is worse than no map, because it produces confident wrong answers: editing the wrong
location, or assuming a function still has a signature it no longer has.

Rules (also stated in SKILL.md, repeated here for emphasis since this is the most common
failure mode):
1. Never treat a line number as ground truth for an edit — use it to navigate, then
   confirm the actual symbol/name at that location before changing anything.
2. Regenerate a file's map in the same turn you edit that file. Don't defer it.
3. If you open a source file for any other reason and notice its map looks out of sync,
   regenerate it before moving on — treat that as part of the task.
4. Don't assume an untouched file's map is still accurate just because you didn't edit it
   this session. Spot-check the header's line count against reality before relying on it
   for anything precise.

## Manual fallback (only when ctags can't run for a file)
If the language isn't supported by the installed ctags build, or the tool can't be
installed in the current environment, write the map entry by hand instead of skipping it:

1. Read the file once, fully.
2. For every function, method, and class/interface/namespace worth noting, write one line
   in the exact format shown above: name + signature (params only) + start line, indented
   to reflect nesting.
3. Skip trivial getters/setters and one-liners unless they do something non-obvious.
4. You may append a short `| ` note after a symbol's line for anything a caller needs to
   know but wouldn't guess from the name — throws, mutates input, not thread-safe,
   deprecated. The script itself never adds these; they're a manual-mode-only addition and
   should be sparse (one short clause, not a paragraph).
5. Set the header to `# <path>  (last synced: source has <N> lines)` using the file's
   actual current line count, exactly like the script does — this is what step 6 in
   SKILL.md checks against later.
6. As soon as ctags becomes available again for that language/environment, prefer
   re-running the script over continuing to hand-maintain the file.
