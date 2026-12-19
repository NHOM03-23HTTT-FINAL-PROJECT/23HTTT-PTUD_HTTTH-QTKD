# Signing whiteboard integration checklist

Scope: one server-rendered external signing page, shared by the customer and enterprise bearer links. The user authorized a minimal standalone canvas and requires customer first, automatic signature recording on interaction. Existing authenticated React pages are references for tokens and feedback only; they do not host the external page.

Reference reads: `frontend/src/styles/tokens.css`, `frontend/src/features/auth/pages/LoginPage.tsx`, `frontend/src/features/auth/pages/LoginPage.css`. Implementation: `backend/src/QTKD.Api/Controllers/Signatures/SigningWhiteboard.cs` and shared `backend/src/QTKD.Application/Features/Signatures/Services/SigningDocumentHtml.cs`.

| Position | Required behavior |
| --- | --- |
| Page | Vietnamese `lang`, responsive viewport, one `main`; standalone surface for emailed external access. |
| Header | One h1 containing document code; title and party/signer name encoded as text. |
| Content | Human-readable approved content, dates, payment terms, appendix adjustments, service/area names, original attachment filenames. No raw JSON in the visible page. |
| Explanation | Clearly states simulation, customer-first sequence and automatic saving after interacting with canvas. |
| Canvas | Visible label/help, mouse/touch pointer support, keyboard space/arrows create a mark; pointerup/cancel or first keyboard mark submits automatically. No extra confirmation required. |
| Retry | Disabled until mark exists; disabled while request runs; enables on failure, retains canvas data, invokes same idempotent per-party interaction. |
| Feedback | Inline live status for waiting, saving, success and retryable error. No provider exception, raw error code or bearer URL in messages. |
| Closed state | Already signed or unavailable party cannot create a new interaction; server independently enforces the same restriction. |
| Tokens | Colors and font from existing root tokens (accent/strong, text primary/secondary, surface/subtle, border/default, danger); duplicated into standalone HTML because React CSS is not served here. Spacing uses 8px multiples. |
| Browser controls | No-store, no-referrer, no frames, restrictive CSP; POST custom header + configured public-origin validation; links use distinct random bearer secrets and expire. |

Rendering/pointer/touch behavior, final dimensions, zoom and visual overflow have not been exercised in a browser here. Static code review cannot certify those regions. There is no existing external signing page family to count; the auth reference is not treated as a majority convention.

The saved artifact is HTML evidence containing the pinned document/appendix snapshot and both PNG canvases. It is not a digitally signed PDF and does not rewrite original uploaded files. Snapshot pins original attachment metadata and unique storage keys; viewing/downloading those originals remains subject to the existing authenticated document access policies. Public signing page lists filenames and exposes the readable snapshot, without granting anonymous attachment downloads.

Mail is durable in `mail_outbox` (purpose `SigningInvitation`; formerly `signing_mail`); customer delivery is queued immediately, enterprise delivery remains Blocked until customer interaction commits. Background delivery retries with backoff up to five attempts. Manual retry resets failed delivery attempts without replacing an existing signature. SMTP delivery is at least once: a crash between provider acceptance and commit can resend the same link, whose signature action is idempotent.
