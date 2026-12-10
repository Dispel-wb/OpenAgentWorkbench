# Changelog

## 1.0.4 — Workflow image tools and simpler setup, 2026-12-11

- Add a built-in OpenAI-compatible API agent for conversations and workspace-scoped text files without a CLI; reject protected state paths, links and ungranted operations, and write files atomically.
- Generate images as task tools, return project artifacts and continue the original conversation; separate text/image services, enforce per-run grants, quotas, idempotency and cancellation, and show image cards in chat.
- Keep image tools off when migrating an old studio selection. Expose Claude/Codex MCP image wiring as experimental rather than claiming real-CLI validation.
- Show core discovery state and effective capabilities, move protocols and manual paths into details, add Antigravity discovery, and avoid silently switching account channels when configuration is missing.
- Add a dedicated runtime setup area with official source/license information, guarded Node/Git installation and locked Pi/DSH installation. Refuse high/critical or unavailable dependency audits; do not automatically install commercial CLIs.
- Retain Pi 1.0.1 and DSH 0.1.2-alpha.5 while overriding cross-spawn to 7.1.1, ws to 8.23.0 and Pi minimatch to 11.0.8. High/critical dependency audit findings are zero in this snapshot; low/moderate findings remain documented.

## 1.0.3 — Source and Store submission candidate, 2026-12-10

- Hide the tray icon of isolated test Hosts so they cannot be confused with a normal background instance; retain the normal tray and record explicit tray/update exit origins.
- Include the current conversation provenance, Skill/thinking controls, flat disclosures, responsive preview, three-layer branding, voice/collaboration interfaces and persistent image gallery work.
- Separate frequent soak liveness checks from per-cycle SQLite audits and preserve failure diagnostics. A 72-hour soak is not a prerequisite for this source update; interrupted runs are not certification evidence.
- Complete 13 targeted checks, exit-path comparisons and update trust checks for the local candidate. Prepare unsigned Store MSIX 1.0.3.0 without claiming signing, clean-environment certification or formal stable-release approval.
- Allow an explicit MakeAppx path for packaging without a system-wide SDK installation.

## 1.0.2 — Store submission candidate, 2026-11-25

- Package the current source, including drawing navigation, persistent gallery and provider-name filters, under Store package version 1.0.2.0.
- Use the previously assigned Partner Center identity and verify the unsigned MSIX payload, four visual assets, language declarations and desktop capabilities.
- Candidate startup, gallery and package checks are recorded locally. Microsoft certification and the reviewed stable-release evidence remain pending.

## 1.0.1 — Candidate, not released

- Repair conversation deletion/archive visibility, managed workspace cleanup, persistent overflow queue and rapid/restarted continuation handling.
- Add native ZIP export/import, local folder selection, safe data-root fallback and trust reset on imported extensions.
- Require signed content and trusted publisher verification on all updater channels; unsigned portable candidates cannot be installed by the automatic updater.
- Add capability-driven ACP adapters for Gemini, Qwen, OpenCode, Kimi, Grok and TRAE; real-account and major-version coverage remains explicitly incomplete.
- Repair final-answer grouping, variant persistence, internal-message provenance, output-limit continuation loops, file links and docked code/preview surfaces.
- Reduce startup database work, add phase timings, hide verified unsent initializer records and use a fixed privacy-safe empty startup frame.
- Harden tray/window restoration, terminal module-path handling and Git apply identity/hook behavior.
- Stable promotion is blocked until the exact final artifact has the six reviewed readiness reports and exact-commit CI. See docs/CERTIFICATION_STATUS_1.0.0.md; prior test results do not certify this candidate.


## 1.0.0 — 2026-10-03

- Added a Microsoft Store MSIX build path with full-trust desktop and startup-task declarations. Store mode disables portable self-install, Run-key registration, and in-place EXE replacement so Microsoft can own installation and updates.
- Added GitHub artifact attestations and Sigstore keyless bundles for the portable EXE. These prove build origin and integrity but are explicitly not represented as Windows Authenticode trust.
- Added a candidate signing workflow. Current service/issuer status is governed by CODE_SIGNING_POLICY.md; workflow templates do not establish an application outcome or Authenticode trust.
- Updated four DSHarness transitive dependency overrides after new npm advisories for the MCP SDK, compression, proxy address parsing, and Sharp; the production dependency audit returns zero known vulnerabilities and all DSH transport tests still pass.
- Updated the optional Pi runtime to 1.0.1, preserving the verified `agent_settled` RPC contract while removing known high-severity transitive dependency alerts.
- Added live-region and disclosure semantics for screen readers, a two-reader manual certification checklist, and an external security-review scope. These improvements require certification evidence tied to the new EXE hash.
- Made the clean-Windows matrix compatible with both Windows PowerShell 5.1 and PowerShell 7 when exercising Unicode paths.
- Historical long-load notes do not certify current candidates. No past duration is promoted without its matching raw evidence and artifact digest; current requirements and reviewed status are tracked separately.
- Promoted the Open Source edition and public documentation from Preview to v1.0.0. The Windows executable remains unsigned; clean-machine and third-party cloud-provider coverage remain documented limitations.

- Added an independently implemented native C# shell presentation contract, a visible command-search entry and host-driven navigation/content/work-panel sizing. Documented PI-Desktop as public design research only; no PI-Desktop code, components, styles or assets are included or linked.
- Raised native file, folder, import and export dialogs to the foreground of their Workbench owner. API auto-configuration now ignores a wrong/default selection, probes the supported provider catalog until the Key matches, and fills the provider, protocol, endpoints and models without recording failed candidate probes as provider-health failures.
- Increased workbench typography and centered/enlarged the empty new-conversation surface. Re-clicking New Conversation now reuses the current untouched draft instead of creating duplicate empty tasks.
- Pinned the Local edition to the Claude Code workspace at `D:\work\Claude`, including legacy session/settings normalization and a single-workspace UI; Open Source retains its multi-workspace project picker.
- Fixed Local file attachment selection after credentials are cleared: the picker now follows the selected Worker capability instead of API/model readiness. Claude, Codex and DSHarness can select local files without an imported Provider; Pi remains explicitly disabled until its adapter supports attachments.
- Unified settings, peripheral controls, empty archive states and the complete developer workbench chrome on a cool blue family for Open Agent, Codex and mixed skins. Dark mode keeps deep navy fills; light mode uses pale blue fills. This includes secondary buttons, native select groups, panels, dividers, file-tree glyphs, API capability cards, text and matched inner/outer focus frames; only the Local Claude skin retains the warm-brown treatment.
- Moved per-message deletion exclusively to the right-click menu, removed the message-header red ×, and limited quoting to selected text through that same menu; regeneration and answer-version controls remain available.
- Fixed recursive workspace snapshots by excluding `.claude-gui-v2` and `.git` at every depth during snapshot, change detection and rollback; stale nested run snapshots can no longer recursively copy Workbench state into themselves.
- Expanded Pi 0.85.1 on Windows: read/plan now expose workspace-scoped read/search/list tools, edit/agent expose workspace-scoped file edits, scoped mode honors its file-tool allowlist, and Full uses Pi's actual `powershell` tool instead of the unavailable `bash` name.
- Added a fail-closed Pi policy extension that canonicalizes file paths, blocks access outside the selected workspace and protects `.git`/`.claude-gui-v2` writes. PowerShell remains Full-only because this policy is not an OS sandbox.
- Fixed build bootstrap so a stale, non-runnable `.venv` launcher is rejected instead of being selected merely because the file exists.
- Made atomic JSON persistence use collision-free temporary files with bounded contention retries, preventing concurrent Host/Worker status writers from turning an already durable success into a sharing-violation failure.
- Verified the current unsigned OpenSource bytes with the complete offline regression and same-environment reproducible build; the separate frozen Local candidate subsequently completed the four-kernel 72-hour run recorded above.
- Candidate binaries carry 1.0.0 metadata and the Open Source build is now published as v1.0.0.
- Fixed duplicate rendering when a buffered streaming delta and terminal result arrive in the same poll; verified the old failure and corrected behavior in native WebView2.
- Fixed terminal polling returning stale metadata when background reconciliation wins the finalization race; a controlled two-case regression reproduces the old failure without relying on timing luck.
- Added an isolated 70-case offline regression runner with binary/script hashes and retained per-case logs; corrected stale Local-edition assumptions, explicit UTF-8 decoding, inherited provider defaults and missing offline CLI/fallback fixtures. All 100 fault cycles retain their assertions with a separate hosted-runner time budget.
- Added timed same-Host Pi workload validation with repeated two-turn conversations, permission rejection, process-tree cancellation, SQLite/health checks and active-time accounting that excludes long suspension gaps.
- Fixed cancelled and retired native Workers retaining process resources. A 60-cycle gate now verifies that Host handles plateau after warm-up; the old candidate continued to grow while the corrected candidate stayed within the bound.
- Preserved cancelled image jobs in the in-memory result index after resource cleanup so image poll/file requests keep their terminal contract.

- Added the optional, locked Pi 0.85.1 native RPC adapter with explicit permission limits, persisted sessions, process-tree cancellation and genuine loopback-model tests.
- Fixed fresh-start workspace precedence so the UI does not replace the Host's C-drive or Unicode workspace with a hard-coded D-drive default.
- Added a shared raw-frame retention budget for DSHarness, covering both the mailbox and pre-acknowledgement notifications.
- Extended CI to restore and test the actual Pi runtime and reject workspace/bootstrap and aggregate-buffer regressions.
- Signing is an explicitly disclosed exemption for v1.0.0; no trusted-publisher claim is made.

## 0.7.0-preview.1 — unreleased candidate

- 增加真正的 Codex CLI exec/resume 和 DSHarness CLI SDK 核心，独立于 Claude Code 安装。
- 加入核心选择、Codex 自有模型配置、DSHarness 锁定运行时和能力预检。
- 修复中文 stdin、Codex 累计 Token、缺失结束事件、失败事件、恢复参数和无 Provider 启动路径。
- 非 Claude 核心暂不支持的交互审批运行前拒绝；优先队列按核心能力延后执行。
- 增加锁定构建依赖、可复现构建脚本、CI/CD 与干净 Windows 测试入口。
- 长期测试增加休眠/唤醒识别、有限重试、失败证据；不占用交互任务等待。
- 提取 Artifact Store、UI Store 和 Provider catalog，补充开发和安全文档。

候选仍未完成 72 小时稳定性、全部干净 Windows 矩阵和独立安全审计，未声明 1.0.0。
