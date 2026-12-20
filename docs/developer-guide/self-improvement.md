# Self-improvement

**Audience:** whoever runs the `sdlc` skill, a developer or a coding agent. The **Improve** phase of `sdlc` follows this page at the end of every change,
and the **Orient** phase reads the [lessons](#lessons) below before the work starts.

Each change should leave the next one easier: a mistake made once is turned into something that stops it from happening again.

## Where the method comes from

- **Compound engineering** (Every): the loop is plan, work, review, then *compound*, where the lesson of a solved problem is written down where the next change will find it,
  in the cheapest durable form that stops the repeat: a test or lint rule first, then a coding standard, and a written learning only for what neither can hold
  ([guide](https://every.to/guides/compound-engineering), [plugin](https://github.com/EveryInc/compound-engineering-plugin), [an independent review](https://lethain.com/everyinc-compound-engineering/)).
- **Agentic Context Engineering** (ICLR 2026): a playbook improves through small, itemized updates. Rewriting it whole loses detail over time ("context collapse"),
  and a playbook that only grows needs regular deduplication and pruning ([paper](https://arxiv.org/abs/2510.04618)).
- **Accumulated behavioral rules**: every review comment the author accepted becomes a versioned rule, aiming at zero avoidable review comments ([paper](https://huggingface.co/papers/2607.13091)).
- **Practice with Claude Code**: a rule that keeps being broken belongs in a hook rather than in an instruction file, a failed approach becomes an explicit "do not",
  and instruction files stay short so they are read ([Towards Data Science](https://towardsdatascience.com/how-to-make-claude-code-improve-from-its-mistakes/), [run, log, distill](https://dev.to/vavilov2212/run-log-distill-a-self-improving-memory-for-ai-assisted-development-bgo)).

## The Improve phase

Run it at the end of every `sdlc` run, before the commit, so the lesson ships with the change that taught it. A lesson that arrives later (a review comment, a red CI run, a failed deploy)
goes through the same steps in a follow-up commit on the same branch.

1. **Collect the signals of this run.** The owner corrected you; a review finding was fixed; a guard blocked a command; a check, a test, CI or a deploy failed;
   an assumption or a document turned out wrong; something took long to rediscover; a step of a skill was missing or misleading.
2. **Apply the bar.** Would someone working from the current tree repeat the mistake, or redo substantial investigation, without a record of it?
   Effort, diff size or "it was hard" do not count. If the answer is no, record nothing and say so in the summary ("Improve: nothing to record, because ...").
3. **Choose the cheapest form that stops the repeat.** Take the first that holds:
   1. **A guard** in `.apm/hooks/` with its cases in `.apm/tests/guards.test.sh`: a command or an edit that breaks a written rule.
   2. **A test or an analyzer rule** (`tests/PostAgent.UnitTests`, `tests/PostAgent.IntegrationTests`, `ArchitectureTests`, `.editorconfig`): the defect can be detected in code.
   3. **A convention or a folder rule**: [`code-conventions.md`](code-conventions.md) for how code is written, the folder's instruction in `.apm/instructions/` for a rule of one part.
   4. **A skill step** in `.apm/skills/`: a step of a workflow was missing or in the wrong order.
   5. **A lesson** on this page: reasoning none of the above can carry (why an approach failed, a fact about a tool, a trap that leaves no trace in the code).

   A hard-to-reverse decision gets an ADR instead (`write-adr`). If a stronger form already states the lesson, record nothing: it was a lapse, not a gap.
4. **Write it as a small edit.** Add or change one entry; never rewrite a rules file or this page as a whole. Update an existing entry rather than adding a near-duplicate.
5. **Keep the store lean.**
   - A lesson that comes back (it happened again although it is written here) failed as a note: promote it to a stronger form and delete the entry.
   - A lesson promoted to a guard, a test, a convention or a skill is deleted here; the commit that promotes it says so.
   - At most 25 lessons. At the limit, merge, promote or drop one before adding another.
   - When a change renames or removes something a lesson names, fix or drop that lesson in the same change.
6. **Report it.** The final summary of the change says what was recorded and where, or why nothing was.

## Lesson template

```markdown
### YYYY-MM-DD: <the rule, in the imperative>
- **Trigger:** what happened, with the commit, pull request or check that showed it.
- **Rule:** what to do or not to do, concretely.
- **Why:** the cause, in one or two sentences.
- **Applies to:** the paths, tools or `sdlc` phase where it matters.
- **Promote when:** what would let a guard, a test or a convention hold it instead.
```

## Lessons

Newest first. Only lessons that passed the bar and that no stronger form holds yet.

### 2026-12-20: Run a test that draws from `Any` several times before committing it
- **Trigger:** moving the tests to `Any` (ADR-0033): one run in eight failed when a message id above 479 put a `TgMessageFactory` post before midnight of `TestClock.Now`, and fixed "other chat" ids (43, 99) could equal the random `TestChats.Owner`.
- **Rule:** run a test you changed to draw from `Any` five times or more (`--filter-class`), bound a range by the clock and the fixtures it meets, and take a value that must differ from another with `Any.Except` or `TestChats.Other()`, never a literal.
- **Why:** a random value fails only on the draws that hit a hidden dependency, so one green run proves little.
- **Applies to:** `tests/`, the Verify phase of `sdlc`.
- **Promote when:** CI repeats the unit tests, or a test checks the ranges against the factories.

### 2026-12-17: Render a diagram through an `<img>` to check it
- **Trigger:** checking the redrawn `chat-flow.drawio.svg` and `memory.drawio.svg` (ADR-0030 change): Playwright's `page.goto` on the `.svg` file and `screenshot` timed out after 30 s.
- **Rule:** to look at a `*.drawio.svg` after an edit, load it as `<img src="data:image/svg+xml;base64,...">` with `page.setContent` and screenshot that element; change a label in both places it is written (the `content` attribute and the rendered `<tspan>`), keeping the number of lines so the layout holds.
- **Why:** a page that is a bare SVG document never settles for the screenshot; a drawio SVG keeps its model and its drawing separately, and no tool here regenerates one from the other.
- **Applies to:** the Diagrams phase of `sdlc`.
- **Promote when:** the repository gets a script that renders or checks the diagrams.

### 2026-12-09: Run the guards by hand after moving or renaming a hook
- **Trigger:** the APM migration moved the hooks from `.claude/hooks/` to `.claude/hooks/signal-feed/`; the session kept the old paths, so every guard silently stopped running.
- **Rule:** after a change that moves a hook or edits `.apm/hooks/guards.json`, run `/hooks` or start a new session, and until then pipe the planned command into each deployed guard before committing.
- **Why:** Claude Code loads hooks when a session starts; a hook command that no longer exists fails without blocking anything.
- **Applies to:** `.apm/hooks/`, the Commit phase.
- **Promote when:** Claude Code can report a hook command that cannot be found, or a Stop check can compare the loaded hooks with `guards.json`.

### 2026-12-09: Write a script that holds a heredoc to a file first
- **Trigger:** a Bash call that wrapped a test script containing `<<'EOF'` in another `<<'EOF'` ended the outer heredoc early and ran the rest of the lines in the repository.
- **Rule:** write a multi-line script or patch that contains a heredoc to a file in the scratchpad (the Write tool), then run that file; never nest heredocs with the same delimiter.
- **Why:** the shell ends a heredoc at the first line equal to its delimiter, whatever the nesting.
- **Applies to:** any Bash call that writes scripts, tests or hooks.
- **Promote when:** a guard can spot a heredoc delimiter repeated inside its own body.
