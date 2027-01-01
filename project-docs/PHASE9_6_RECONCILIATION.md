# Phase 9.6 requirements and documentation reconciliation

**Status: in progress; not a release sign-off.** This record preserves the distinction between approved intent, implementation, evidence and release qualification. It does not claim that a general regression pass verifies every requirement.

## Authority and review rules

Use maintainer-approved decisions and requirement sources as normative authority. Phase completion records and audit reports are evidence with the scope and date they state; an old observation does not override a later approved decision. Current implementation is evidence of conformance or a discrepancy, not authority to rewrite intent. Preserve all existing requirement IDs. Obtain maintainer approval before materially changing, splitting, retiring or adding approved requirements.

The register contains **199 unique IDs** in its original order: approved, deferred and retired entries. Keep retired IDs reserved. Deferred requirements are not implementation authorization. An approved requirement is not automatically verified or qualified.

## Traceability status

`project-docs/REQUIREMENTS.md` currently links each ID to an authoritative source and a verification reference. That is a useful baseline, but those references do not consistently distinguish the implementation path, executed automated test, hosted result, manual evidence, and outstanding gap. A test class or CI job named in a row is a planned verification pointer unless an accepted result is explicitly recorded. In particular, do not infer per-requirement coverage from a passing unfiltered NUnit suite.

Use the following evidence distinctions in subsequent reconciliation and release review:

| Evidence class | What it establishes | What it does not establish |
|---|---|---|
| Implementation reference | Current source/configuration location that realizes the requirement | That the code was exercised or conforms |
| Automated regression | Named test or fixture executed against the recorded tree | Hosted platform, hardware, operational or manual acceptance |
| Hosted CI | A recorded run, exact revision, job and result | Hardware behavior outside the runner or a different release candidate |
| Manual qualification | Scope, revision/artifact, procedure, observer and result | Other targets or untested cases |
| Deferred/excluded | Explicit approved boundary and responsible future action, if any | Qualification or removal of continuing application requirements |

Current accepted hosted distribution evidence remains scoped to develop revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc` for Windows x64, Linux x64, Linux ARM64, Docker AMD64 and Docker ARM64. It is not exact-preview-tag qualification or physical Raspberry Pi evidence. Candidate-SHA and final-tag qualification procedures are in `project-docs/RELEASE_REVIEW.md` and `project-docs/TESTING.md`; hosted runs remain pending.

## Approved decisions recorded

- **ALS-FUT-005:** Keep Approved status and existing prerequisite wording. Rename the containing requirements heading to include approved, proposed and deferred future-version requirements. This distinguishes an approved prerequisite from authorization to implement the future feature.
- **Phase 8 failure injection:** Remove only the ambiguous standalone checkpoint wording. Keep approved application durability, storage-failure, continuity and fail-unsafe requirements. Track application fault-injection evidence under `ALS-SAF-007`, `ALS-SAF-024` and `ALS-SAF-027`. Removing a broad checkpoint is not acceptance of any outstanding evidence. Physical power-loss and infrastructure certification remain excluded from ALS application qualification.
- **Cloud compatibility:** Schedule the comprehensive Ambient Weather review after public preview and before stable v1.0.0. `ALS-FUT-003`, `project-docs/ROADMAP.md` and `project-docs/UPSTREAM_ISSUE_REVIEW.md` now share that boundary. Issues #29, #43 and #23 remain unresolved pending review.
- **Atomicity:** Preserve all 199 requirement IDs and order; do not split or renumber solely for atomicity. Keep independently verifiable subordinate criteria under existing IDs, with separate implementation and verification evidence where appropriate. Applied to `ALS-SAF-007`, `ALS-SAF-024` and `ALS-SAF-027`; no requirement meaning or status was weakened.

## Reconciliation findings

1. **Normative statement shape.** The register generally uses `shall` statements and preserves conditional context. Several approved entries bundle multiple independently verifiable clauses. Examples include `ALS-API-011` (field names, precision, zero, counts, strike times and distance mapping), `ALS-SAF-017` (clock divergence, regression, overflow and trust), `ALS-SAF-026` (ring, serialization, sleep, progress, delivery and recovery), and `ALS-GOV-002` (distribution lifecycle, configuration/state compatibility and release-note migration guidance). Per the approved decision, keep these IDs and create subordinate verification criteria instead of splitting or renumbering requirements solely to achieve atomicity.
2. **Verification granularity.** Some rows cite a test class, manual record or future evidence without an exact test case, revision/run, or result. Rows needing targeted evidence reconciliation include local firmware route compatibility (`ALS-ING-002`), configured resource-bound qualification (`ALS-DAT-017`), official Alpaca conformance (`ALS-ALP-007`), and operational/manual safety and release governance requirements. Keep their verification status open wherever the referenced evidence is absent or narrower than the requirement.
3. **Status presentation reconciled.** `ALS-FUT-005` remains Approved with its existing prerequisite intent. The section heading is now “Approved, proposed and deferred future-version requirements.” The prerequisite does not authorize lightning implementation. `ALS-GOV-026` remains approved future dashboard direction while telemetry implementation is deferred.
4. **Historical conflicts.** Phase 0 and initial audit material records original behavior and defects. Later approved Phase 2+ policy and maintainer decisions supersede those records only where their scope is explicit. Keep historical records attributed and label them as historical evidence; do not delete or silently normalize them. A complete supersession map for every historical normative-looking sentence is still needed.
5. **User-facing drift corrected in this review.** `README.md` had described the lightweight REST snapshot as planned and advised installing a second application and retiring the previous process. It now describes the implemented snapshot and approved stop, deploy, start upgrade lifecycle. Other platform, configuration, interface and operational claims still require the full cross-document review before closure.
6. **Failure-injection checkpoint reconciled.** The ambiguous standalone Phase 8 “failure-injection testing” item was removed from `project-docs/ROADMAP.md`, `project-docs/PHASE8B_PLAN.md` and the current Phase 8 completion summary. This does not accept application verification evidence. Application fault-injection criteria remain attached to `ALS-SAF-007`, `ALS-SAF-024` and `ALS-SAF-027`; retain each criterion's verification status independently. Physical power-loss testing and infrastructure certification remain outside ALS qualification.
7. **Cloud review boundary reconciled.** `ALS-FUT-003`, the roadmap and upstream-issue review now schedule comprehensive cloud compatibility review after public preview and before stable v1.0.0. Issues #29, #43 and #23 remain unresolved, and existing payload limitations remain disclosed.
8. **Atomicity decision recorded.** Preserve all 199 IDs and their order; do not split or renumber requirements solely to achieve atomicity. For approved requirements with multiple verifiable clauses, keep subordinate verification criteria under the existing ID and maintain separate implementation/evidence records where appropriate. `ALS-API-011`, `ALS-SAF-017`, `ALS-SAF-026` and `ALS-GOV-002` remain intact.

## Approved boundaries and release gates

- Distribution startup and compatibility follow `ALS-GOV-002`: download, deploy, start; upgrades stop, deploy and start. Administrators own deployment architecture, backups, service registration and rollback orchestration. Required configuration/migration guidance belongs in version-specific release notes. No automatic configuration or safety-state migration is approved.
- SafetyMonitor remains disabled by default. Client communication loss is unsafe; external clients own failure detection and configured response. Physical Raspberry Pi, lightning field qualification, external client reconnection and unattended commissioning are deferred until after preview. Physical power-loss and infrastructure certification are outside application qualification. Application durability and fail-unsafe requirements remain active.
- Keep the seven-day endurance acceptance requirement and pending status unchanged.
- Keep the January 6, 2027 reassessment of the temporary SDK exception and runtime libc6 unavailable-fix assessment pending, before their January 7, 2027 expiry. Neither disposition is extended here.
- Other previously recorded software, dependency advisory, CodeQL, Pages, privacy/history, branch-protection, exact-candidate artifact/layer and release authorization gates remain open until their recorded evidence is reviewed. Do not infer closure from this documentation update.

## Work required before Phase 9.6 closure

1. Review every requirement row against its authoritative decision/source and the corresponding current implementation; record discrepancies without changing approved intent.
2. Add or link precise verification evidence for each applicable row, marking implementation, automated test, hosted CI, manual evidence, deferral/exclusion and remaining gap separately. Do not invent hosted run IDs or manual results.
3. Complete subordinate criteria and exact implementation/test/hosted/manual evidence for applicable requirements without changing IDs. Keep outstanding results open, including any unverified application fault-injection cases under `ALS-SAF-007`, `ALS-SAF-024` and `ALS-SAF-027`.
4. Finish cross-document checks for architecture, configuration/default precedence, interfaces, lifecycle/concurrency, security/network neutrality, packaging and release instructions. Check README, Pages, install guides, examples and preview notes against authoritative contracts.
5. Review the remaining release gates and record each exact disposition/evidence. Mark Phase 9.6 complete only after this work and maintainer review; do not use it to close Phase 9.5 or any independently pending gate.
