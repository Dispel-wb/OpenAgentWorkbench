# 1.0.3 targeted validation

Recorded 2026-12-10. These are local checks, not independent certification or a GitHub Actions result.

## Candidate scope

- OpenSource EXE SHA-256: `E7F40629168AF45CB5AF381FBE05CFD03D0EC3B07DCE020D85A3EB44B20FDD2C`.
- Unsigned Store MSIX 1.0.3.0 SHA-256: `E7A6E19F87DC5D147A4F5481E5AB34271E131CE7A636CE885E85EED48DB90342`.
- Package identity: `6078ADF6.OpenAgentWorkbench`. The unpacked EXE matches the tested candidate.
- Local build input line endings can affect embedded resources. The hashes above identify those particular artifacts; a new source checkout build must be identified and tested separately.

## Checks completed

Thirteen selected scripts passed on that EXE: input provenance, DSH alignment, native storage, background job reconciliation, background loop fault isolation, provider health, Pi Host integration, startup animation, tray branding, brand appearance, preview reflow, secondary disclosures and image gallery.

The Pi check used a locked genuine core and a deterministic loopback model: five cycles, ten turns, permission rejections and process-tree cancellation. Browser checks covered eighteen preview layouts, thirty-six disclosure combinations and six brand/theme combinations. Gallery checks included persistence across Host restart. Narrow preview and light welcome captures were also inspected.

Additional checks reproduced the old hidden Host's visible tray, verified the new isolated tray and the unchanged normal tray, distinguished tray/update exits, rejected unsafe or unsigned updates, and checked package identity, payload hash and four RGBA icons. Signed update handoff and actual Store installation require a trusted signed artifact and were not proven by these checks.

## Exit investigation

The interrupted run recorded an allowed `UserClosing` path. The old hidden test Host still exposed the normal tray menu; selecting full exit reproduced the same log. No required update handoff files were present in the retained test workspace. The evidence points to the tray exit path but cannot identify who activated it. Test Hosts now omit that tray icon, and future exits record `tray-menu` or `update-apply` explicitly.

No 72-hour run passed: earlier runs stopped after 119121, 59341 and 21811 effective seconds, respectively. Their durations are never added together. The current delivery uses scoped checks; 72 hours is not a prerequisite for this source update.

## Remaining boundaries

WACK, Microsoft Store signing/review, independent clean Windows environments, full accessibility review and the reviewed six-category stable-release evidence remain incomplete. No formal stable release is approved by this document. Private logs, databases, credentials, conversations and backups are not included in the public source.
