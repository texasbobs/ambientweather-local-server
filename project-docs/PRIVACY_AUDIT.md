# Commissioning privacy audit

**Forward-only remediation accepted. Public release clearance pending.** The reviewed base is develop at `ef76ac2b940244954e543ea244a093d6acea9e3e`. No history changes have been made. Counts describe the original checkout before redaction and new review tooling.

The private backup contains 203 tracked, four untracked and 799 ignored files. SHA-256 verification covered all 1,006 originals. Directories and files have owner-only permissions. The index matched HEAD. The separate credential comparison covered the checkout, index, local Git objects and Git metadata without printing the credential. No match for the installed writer credential was found. This does not establish the validity or ownership of any other candidate.

The local inventory comprised 81 commits including other refs, 532 blobs, 434 trees and one annotated tag. The 59 commits through `49a4b48` are the upstream baseline. The following IDs identify relevant file revisions, including edits retaining an earlier example. Descendant snapshots can also contain those files.

## Inherited findings

- **Potential upstream credential exposure.** README.md contained a literal PASSKEY example in `2361645`, `75d4f1a`, `2997c90` and `abf0a48`. Removed in `69f8bbb`. Authenticity, ownership and continued validity are unknown. Do not quote it, test it against a service or treat removal as revocation.
- API and former WebUI configuration examples contained private-network endpoints in `1518a20`, `6e5ffd4`, `2d00e2d` and `87c537e`. Configuration documentation carried examples in `69f8bbb` and `87c537e`. These could be illustrative. They are unsuitable as deployment-neutral defaults.
- The legacy dashboard contained instance and data source details in `9f945a3` and `87c537e`. The legacy demo GIF and its embeds were removed from the current tree. The protected original is retained privately. Upstream attribution and authorship remain recorded in `9f945a3` under the project license.

## Subsequent development

- Inherited example endpoints persisted in edits at `8e48985`, `7026081`, `6f2c777`, `16ba6b0`, `90d4713`, `14d8b7e` and `ef76ac2`.
- A home path in PHASE2_6_INGESTION_POLICY.md appeared in `0f65c1e` and `c1d3c34`. Host environment details, local time zone and hardware timing were present in baseline reports and fixtures at `6165c05`. Historical strike timing also appeared in `d430a4a`, `0f65c1e`, `c1d3c34`, `68a89b9` and `a9c0d41`.
- Phase 8 evidence at `ef76ac2` included deployment-related archive names, replay identity and times. Overlapping names in examples and InfluxTests were generalized as a precaution. Shared generic strings alone cannot establish ownership.
- Untracked commissioning notes contained site networking, station and device details and precise times. The working copies use example identifiers and illustrative times. The separate review report was preserved. Ignored build outputs include local paths. Regenerate distributable artifacts in isolation and keep the existing outputs private.
- The example MAC in PHASE3_COMPLETION.md at `a9c0d41` and example device GUIDs in SAFETY_MONITOR.md at `14d8b7e` were replaced defensively. There is no evidence that they identified installed hardware. Historical tracing templates used logging placeholders.
- Synthetic test identifiers, protocol defaults, private-range validation in the diagnostic tool, project GUIDs and software versions are distinct from observed deployment identifiers.

## Disposition

Use forward-only sanitization for the current tree. Preserve evidence privately. Contact the upstream owner through a private channel for assessment and rotation of any live credential. No contact or rotation is implied by this record. If history cleanup is required, separately authorize a coordinated rewrite covering affected branches and tags, backup and verification, hosted artifacts and downstream clones. Copies in caches and forks can survive a rewrite.

Text scanning cannot exclude steganography, unknown encodings, unrecognized identifiers or correlation of weather measurements with external observations. Remote-only objects, copies outside the checkout and published artifacts need separate review. Follow the [release checklist](RELEASE_REVIEW.md) before distribution.
