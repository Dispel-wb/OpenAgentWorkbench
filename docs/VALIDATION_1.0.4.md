# 1.0.4 functionality and validation

Updated 2026-12-11. This is a development candidate, not a formal certification. Final private verification records bind each test to its EXE digest; passing older artifacts does not approve a new build.

## Implemented scope

- Built-in API execution uses OpenAI-compatible Chat Completions with optional tool calling. It can list/read project text files and atomically write files within the selected task workspace. It does not provide shell execution, arbitrary MCP extensions, attachment/vision input, or per-action interactive approval. Models explicitly marked without tools are not offered file/image capabilities.
- Image calls are a task capability. The Host owns service credentials and validates a limited token, parent run, selected image model, call budget and idempotency key. It records a child run and artifacts, returns a project-relative image path, and keeps the original conversation active for subsequent work. Existing studio choices migrate to OFF rather than implicitly authorizing calls.
- Duplicate requests reuse completed results. Unconfirmed submitted requests do not cause another image submission. Cancelling the parent revokes access and cancels in-flight image work. An upstream service may still charge an accepted request; cancellation is not a refund guarantee.
- Text and image services are independently selected. The interface names the image service and provides image cards that survive reload.
- Core choices distinguish built-in, not found, found/unverified, launch-checked and needs-attention states. A launch probe does not verify login, complete inference or all permissions. ACP/SDK/RPC details and manual paths are collapsed. Antigravity uses an independent `agy acp` profile; consumer Gemini access is marked legacy.
- Automatic execution honors the last explicit valid choice and snapshots the selected core when a task starts. It does not infer consent to use another CLI account merely because an API is missing.

## Runtime setup and third-party boundaries

Discovery checks configured paths, PATH and known runtime/package locations, including managed runtimes, npm/pnpm Pi entries and standard Node installation locations. It is not an unrestricted scan of every drive.

Node.js and Git installation delegates to the Windows Package Manager's exact package IDs and may require Windows administrator confirmation. Pi and DSH install into a per-edition managed directory from embedded lockfiles, with lifecycle scripts disabled. High/critical advisory checks run before installation and fail closed on errors. Existing managed `node_modules` are not silently overwritten. Other CLI entries link to official setup and license pages. No commercial runtime or account entitlement is bundled, and no account is created or signed in automatically.

The retained runtime cores are Pi 1.0.1 and DSH 0.1.2-alpha.5. Their patched dependency locks override cross-spawn 7.1.1 and ws 8.23.0; Pi additionally uses minimatch 11.0.8. The advisory snapshot reports zero high and critical findings, with one low finding for Pi and three moderate findings for DSH. This is not a claim that dependencies are vulnerability-free. Installed user runtimes outside this source snapshot require their own updates.

Sources: [cross-spawn advisory](https://github.com/advisories/GHSA-w3gc-668g-rf8f), [ws advisory](https://github.com/advisories/GHSA-37g9-w4hg-h9qr), [Google migration announcement](https://developers.googleblog.com/an-important-update-transitioning-gemini-cli-to-antigravity-cli/), [Antigravity ACP](https://antigravity.google/docs/cli/acp/), [archived Kimi CLI](https://github.com/MoonshotAI/kimi-cli).

## Verification method and limits

Local verification covers the complete UI/Host/API path using distinct loopback text and image services: generate one image, receive its path, write a web page and continue the reply without navigation or a duplicate user message. It also covers quota, duplicate IDs, changed parameters, invalid tokens, read-only/write restrictions, path traversal, parent cancellation, in-flight cancellation, reload and guarded installation requests.

Browser checks cover all eleven interface languages, Arabic RTL, narrow/wide runtime controls and image-enabled composers. Existing message, storage, background recovery, provider health, ACP fixture, SDK fixture, gallery, preview, disclosure and branding regressions are run on each relevant edition. Patched genuine Pi and DSH packages are checked against local model fixtures; these are distinct from fake-protocol tests.

Claude/Codex image-tool session wiring exists, but it is explicitly experimental: the built-in API loopback result is not proof of real paid CLI/account compatibility. New Antigravity integration has protocol fixture coverage, not consumer login/inference certification. Actual third-party installation and elevated installer dialogs are not executed by the automated UI tests. WACK, Microsoft Store certification, clean-environment coverage, accessibility sign-off and independent security review remain external gates. No 72-hour run is required for this scoped delivery, and earlier interrupted runs are not converted into passes.
