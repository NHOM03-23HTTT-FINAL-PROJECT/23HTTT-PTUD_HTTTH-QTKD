---
name: qtkd-figma
description: Use when reading QTKD screens in Figma, building frontend UI from a Figma link, drawing first screens in Figma from a spec, comparing the web UI with the design, or updating Figma after the developer finalises a frontend change.
---

# Read, draw and sync Figma

Read `figma-design-system.md` at the repo root first: colours, type, sizes, screen templates and components are all there. Do not copy its numbers elsewhere.

## When to use

| Situation | Part |
| --- | --- |
| Building or comparing a screen from Figma | A |
| Drawing first screens from a spec, on request | B |
| The responsible developer finalised a frontend change that differs from Figma | C |

## Input

- Part A: the Figma link or screen name, and the spec.
- Part B: the spec, and the user's confirmation of the screens to draw.
- Part C: the developer's explicit confirmation, the changed screens, and a running web app with demo data.

Figma source:

- File: `BF3HZlqrRjne0QChadhzJV`
- Reference page: [Luồng UI web (đồng bộ)](https://www.figma.com/design/BF3HZlqrRjne0QChadhzJV/?node-id=1136-34), node `1136:34`, with one section per role.
- Pages `01` → `09` are old drawings, useful for understanding flows. **Do not take colours, radii or sizes from them.**

In a link, `node-id=1136-34` is node `1136:34`.

If a Figma tool requires its own skill, load that skill first.

## Steps

### A. Read Figma to build the frontend

1. Read the spec with the `qtkd-read-spec` skill. Figma shows the look; the spec decides fields, permissions, statuses and errors.
2. Find the frame: read the section list of `1136:34`, then open the exact frame. The page has more than 28,000 layers, so always pass the frame's node and never read the whole page.
3. Get the frame's screenshot and design context (`get_screenshot`, `get_design_context`). Without a Figma connection, ask the user for a screenshot; do not guess.
4. Note the matching template, the blocks from top to bottom, existing components to reuse, tokens, and states that are not drawn.
5. Code with the components in `frontend/src/components` and the tokens in `tokens.css`, following `qtkd-frontend-react`. Code generated from Figma is reference only; do not paste it.
6. Add the states that the spec has but Figma does not draw: loading, empty, error, no permission, read-only, sending.
7. Run the web app at 1280 wide, take a screenshot and compare it with the Figma frame. Also check 1100 and 760.

If Figma differs from the spec or the code, state it and ask, unless the developer has already finalised the code; then sync Figma as in part C.

### B. Draw first screens

Write to Figma only when the user asks for a drawing, or to sync a finalised UI (part C). A request to read or to code does not otherwise include permission to edit the Figma file.

1. From the spec, list the screens and states to draw: the main flow, each A or E that has its own UI, and the empty state. Have the user confirm the list before drawing.
2. For each screen, pick a template in `figma-design-system.md` and duplicate that frame. It already has the correct header, menu and footer.
3. Put the new frame in the section of the right role, to the right of or below the last frame, 120 apart. If the role or group is unclear, use a new section named `Nháp · <mã UC>`. Do not edit or delete existing frames.
4. Frame name: `<số thứ tự> · <tên màn hình>`; sub-states add a dash, for example `7 · Trình duyệt – thiếu thông tin`.
5. Use auto-layout for blocks. Colour with the codes in `figma-design-system.md`, because the file's Variables still hold the old palette.
6. Content is Vietnamese with diacritics, fake data contains the word "Demo", dates are `dd/mm/yyyy`, money is `100.000.000 ₫`. Never use real customer data.
7. Screenshot each new frame, fix clipped text and overlapping blocks, then send the frame links to the user for approval.

Only approved frames are used for coding.

### C. Sync finalised UI to Figma

When the frontend changes and the responsible developer finalises it, Figma follows the frontend. This is part of finishing the change.

**Finalised** means the developer said so explicitly ("chốt", "đã duyệt giao diện") for that screen. Work in progress, passing tests or an agent's own opinion do not count. If unsure, ask.

1. List what changed: screen, state, and the visible difference in layout, fields, text, colour or component. Skip changes with no visible effect.
2. Run the web app at 1280 with demo data and screenshot each changed state. The running UI is the source, not the diff alone.
3. Find the matching frame in `1136:34` by role and screen name. Several roles may show the same screen: list every frame affected.
4. Edit **that frame in place**, only the parts that changed. Keep its name, position and node id so existing links still work. A new state gets a new frame, following the drawing rules in part B.
5. Do not delete frames. If a screen was removed from the frontend, report the frame and let the developer decide.
6. If a shared rule changed (token, size, template, component), update `figma-design-system.md` and `tokens.css` in the same change, then list other frames that use it.
7. Screenshot the edited frame, compare it with the web screenshot, and send the developer the frame links with a short list of changes. Put the links in the PR.

If the finalised UI contradicts the spec on fields, permissions, statuses or flow, sync the look but report the contradiction: the spec needs a decision too.

Without a Figma connection or edit access, do not report the sync as done. List the pending frames and changes in the PR.

## Output

- Part A: the screen in code, screenshots compared at 1280, and a list of differences or questions.
- Part B: links to the new frames, waiting for approval.
- Part C: links to the edited frames with a short list of changes, also in the PR; or the list of pending frames.
