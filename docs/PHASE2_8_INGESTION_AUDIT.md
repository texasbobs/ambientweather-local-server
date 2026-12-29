# Phase 2.8 ingestion coverage audit

**Accepted ingestion evidence.** All 144 NUnit cases, nine standalone groups and the supplemental G1–G3 group passed. The three targeted ingestion gaps are closed. The separate [credential regression](PHASE2_8_CREDENTIAL_RESULTS.md) passed all three stages. Its child processes are counted separately.

## Evidence and scope

The [Phase 2.5 rules](PHASE2_5_VALIDATION_POLICY.md) define classification. The [Phase 2.6 policy](PHASE2_6_INGESTION_POLICY.md) and [implementation report](PHASE2_6_INGESTION.md) govern binding, source-specific dates and writes. Their historical statements about pending integration, cloud date substitution and earlier test totals describe earlier states. This audit records later evidence without changing those reports.

Run 2 used develop at `44f05102320ecfeadee874fe4672590e5d93f320` plus the six uncommitted remediation files. The exact patch is in `evidence/remediation.diff`. All 144 tracked files matched byte for byte before restore and after verification. The four fixtures matched Phase 0 after line-ending normalization. The audit document was added later.

- .NET SDK 10.0.405, full solution restore from the local package cache and non-incremental Debug build. Zero errors and one existing CS8619 in `FileBasedSettingsService.cs` line 31.
- **144/144 NUnit cases passed**, zero failed, skipped or inconclusive. Of the 126 earlier cases, 125 retained their names and one retained its original input as a parameterized case. There were 18 additional cases. The 19 real-host NUnit cases are included in 144. Fixture loops are counted once per NUnit case.
- **9/9 standalone groups passed.** The log records 11 host exits with code 0 and the final success marker. The maintainer confirmed runner exit 0. These groups are separate from NUnit. No live station or cloud service was needed.
- Original root in WSL is `/tmp/als-phase2-8-run2/`. Use `evidence/full.trx` and `full.log` in that evidence directory. The earlier `nunit.trx` and `test.log` describe a sandbox abort before execution. The successful manual run is `runtime/evidence.7aTSDX1z/results.log`. The other runtime directory is static preflight only. The supplemental run is recorded separately below. All six runner file hashes matched the successful run's manifest.

| Evidence | SHA-256 |
|---|---|
| Successful TRX | `51ad9d53dbc3b153ccc4cb3d3f445cb0b42ecea7ddca42cce66b33b23d016da5` |
| Standalone results | `b4676f6c9ce7c24e16a53868133534837d8f7248a8d2b0d971ef51b593eeb89f` |
| Supplemental results | `059a653bf728b0da74f9de38f4c5fb36388a548d44cfd8b53da515b2c72229bd` |
| Both source manifests | `c27adf779fcd82ca0905a9445e4fe716c41e28fea6ca655b890c5c4bb0b93755` |

## Standalone evidence index

| ID and results.log lines | Expected and observed | Limits |
|---|---|---|
| R1 5–16 | Default metrics 404, two ingestions 200, metrics still 404. All bodies empty. | Checks endpoint exposure with default settings. |
| R2 17–53 | 16/16 sanitized WS-5000 uploads, empty 200 and selected sample comparisons after each. | Only fields present in the replay selection. |
| R3 54–65 | 7/7 distance cases. Integer, fraction, zero and absent returned 200. Malformed, NaN and Infinity returned 400 with field errors. | Binding only. No distance gauge. |
| R4 66–96 | 13/13 soil cases, empty 200, exact channel samples, HELP and TYPE. | Channels 1–10 alone, absent, 1+4 and all zero. |
| R5 97–165 | 32/32 historical statuses matched. Only overrides were duplicate 400, fraction, distance and soil1 200. | Status comparison does not establish gauge effects or response sanitization. |
| R6 166–172 | All 43 family names, HELP and TYPE pairs, 45 observed ordered sample schemas and 14 weather unit/value probes matched. | No samples for outbound HTTP duration bucket, count or sum, or dotnet_exceptions_total. No independent process metric calibration. |
| R7 173–188 | 10/10 bare or prefixed duplicates returned 400. All 14 seeded series unchanged. Recovery with repeated unknowns changed three and created one. | Exact sample comparisons across labels. |
| R8 189–206 | All three original mixed orders/casings returned 400. Each retained 14 series and outdoor 64 °F. | Before the fix these returned 200 and published 82, 81 and 82 °F respectively. |
| R9 207–241 | 5/5 MAC, station type, PassKey, date and identical temperature cases returned sanitized 400. No sibling changes or new indoor series. Empty 200 recovery updated two and created one. | Synthetic credentials only. |

## Coverage matrix

**U** identifies in-process NUnit evidence including DTO, handler, mocked service and controller tests. **H** identifies NUnit calls to the running ALS HTTP host. Numbers refer to the complete method index below. **R** refers to the standalone groups above. **G** refers to the supplemental standalone checks. **S** marks source inspection. **Open** means no direct verification of the stated behavior. **P3** marks explicit deferrals. A passing example establishes only what it asserted.

### Binding, rejection and successful ingestion

| Approved requirement | Cases and method | Actual result | Remaining gap |
|---|---|---|---|
| Keep typed MVC binding and core route with metrics disabled | S controller GetAsync, U9,12, H31, R1,5 | Typed query model retained. Core ingestion worked with metrics unavailable. | None for this policy. |
| Malformed HTTP or request-target structure rejects before writes | G1 | Header without a colon rejected with empty 400 before endpoint dispatch. Snapshot unchanged and next upload succeeded. | Closed for the exercised parser failure. |
| Recognized binding failures produce sanitized 400 and zero writes | H34, H31, R3,5, G2, S Program validation factory | Numeric and date failures returned 400. H34 found no series for the supplied new MACs. Lightning field errors were checked. | G2 verified the populated station, sentinel suppression and full snapshot. Closed. |
| Ignore unknown, repeated unknown and unsupported nested prefixes. Accept distinct names | U18,19,27, H32,40, R5,7 | Empty 200 and valid writes. Both prefixed measurements published. | H32 asserts temperature only for the mixed distinct form. MVC selection of bare siblings is unchanged. No claim that it merges scopes. |
| Allowlist first, strip one request. prefix, count every value by ordinal case-insensitive identity | S controller duplicate detector, U18–20,23,27, H34,36, R7–9 | Repeated, multi-value, equal, unequal, reversed and case variants rejected before dispatch in controller examples. All runtime snapshots unchanged. | No repeat needed. |
| Reject metadata, credential and date duplicates. Protect existing siblings and new series. Recover | H36, R8,9 | Fixed query error, no sentinels, 400 and no mutations. Subsequent empty 200 and expected writes. | No repeat needed. |
| Successfully bound mixed packets retain valid siblings including potential hazards and explicit zero | U25,54, H37,39, R4, G3 | Valid temperature, humidity or rain survived invalid siblings. Valid zero published. | No hazard threshold or safety inference. G3 published a valid 55 mph gust. |
| All-invalid, missing-only or empty requests succeed without writes | U16, H29, H31, R5 | Empty 200 with no new station samples in H29. Blank and range statuses matched. | R5 did not compare the old station values. |
| Missing and invalid fields leave prior gauges intact | U22, H35, G3, S Prepare | Missing temperature retained 68 °F. Invalid humidity created no series. | G3 retained seeded RH 42% when RH 101 arrived. Closed. |
| Hardware and synthetic compatibility | H30,31, R2,5 | 16 empty successes and 32 expected statuses, with selected hardware samples checked independently. | No fixture changes or broader station claim. |

### Phase 2.5 measurement classes in Phase 2.6

The validator accepts text and nullable numbers. MVC and JSON contracts can reject inputs before classification. The packet writer classifies mapped fields. Its mapping does not imply validation or publication of every property in the DTO.

| Rule | Cases and method | Actual result | Remaining gap |
|---|---|---|---|
| Null, empty and whitespace missing. Invariant numeric parsing. Malformed, overflow, NaN and both infinities invalid | U47,50,53,55, H34,37, R3,5 | Helper cases passed including fr-FR. Bound float NaN omitted with humidity retained. Decimal and integer binding failures rejected. | Whitespace and culture checks primarily in-process. |
| Preserve zero, fractions and extreme finite values without invented limits, rounding, clamping or defaults | U25,47,50,60,69, H39, S ObservationValidator | Tested representative negatives, fractions, large finite inputs and zeros. Invalid inputs omitted. | Typed ranges and floating-point representation still apply. |
| Temperature, dew point, feels-like, PM and soil temperatures finite in °F | U47,60, H37,39, R2,6, S CreateFields | Outdoor, indoor and selected auxiliary values matched. Unbounded finite classification passed. | PM and soil temperature mappings inspected only. |
| RH 0–100% including auxiliary | U22,25,47,60, H29,39, R2,6 | 0 and 100 accepted, over-limit rejected. Negative omitted. | Auxiliary channel mappings inspected. G3 verified existing RH retention. |
| Speed, gust, averages and daily maximum finite ≥0 mph | U25,47,60, H39, R2,6, S CreateFields | Negative speed omitted, ordinary speed matched and generic zero passed. | Gust, maximum and averages lack individual boundary probes. |
| Wind directions 0–360°, preserve 360 | U47,60, R2,5,6 | Helper kept 360 and rejected below 0 and above 360. Normal direction matched. | R5 range was status only. Zero and 360 publication not explicitly asserted. |
| Absolute and relative pressure finite >0 inHg | U47, R6, S CreateFields | Zero invalid in helper. Both positive probes matched. | Negative exclusion inspected. |
| Nonnegative rain in documented units, no cross-window monotonicity or inferred rate | U25,47,60, H39, R2,6, S Prepare | Zero and fractional inches published. Windows mapped separately. | Exact hourly rate semantics unresolved. |
| Solar radiation finite ≥0 W/m² | U47,60, R2,6, S CreateFields | Nonnegative helper passed, 350 W/m² matched. | No dedicated negative wire probe. |
| UV finite ≥0, fractions allowed by classifier | U50,60, R2,6, S contracts | Generic nonnegative classification supports fractions. Integer UV 4 matched. | Both UV contracts use nullable short. Fractional wire acceptance is unverified and cannot be inferred from the lightning fraction case. |
| Soil moisture 0–100% | U47,60,67–71, R4,6 | Valid zeros retained, negative helper input rejected, 101 omitted, ten channels independently exercised. | Exact 100 shares the RH check, no separate soil upper endpoint assertion. |
| Lightning distance nonnegative decimal, raw units preserved | U41,42,47,50, H31, R3,5 | Cloud null, zero, integer, 5.5 and malformed cases passed. Local binding verified. | No negative distance-specific check or mapped gauge. Local units unverified. |
| Strike counts nonnegative integral, no invented count or reset | U47,60, S CreateFields | Helper accepted 3 and rejected negative and fractional inputs. | Zero inspected. No count gauge or operational count semantics. |
| Binary battery and relay representations preserved | U47,60, R6, S contracts and CreateFields | Helper accepted 0/1 and rejected 2. Outdoor battery 1 matched. | Relays and lightning battery are unmapped. No polarity inferred. |

### Time, source identity and publication

| Rule | Cases and method | Actual result | Remaining gap |
|---|---|---|---|
| Capture one receipt per packet. Establish source format before general UTC classification | S controller GetAsync, AWNBackgroundCollector, Device, Prepare, U21,49,51,59 | Both callers pass one receipt. Raw local and cloud values use their own parsers first. | Receipt capture count and propagation across multiple handlers inspected only. |
| Local yyyy-MM-dd HH:mm:ss UTC independent of culture and timezone | U21,49,51,52,59, H33, R6 | UTC, Los Angeles and Auckland helper checks passed. Exact documented local value published as 1767323045000 ms in R6. | No multi-zone host run needed for deterministic helper coverage. |
| Malformed local date 400. Bound non-protocol date 200 with timestamp omitted and siblings retained | H33,34, R5 | Malformed text rejected. Bound ISO input omitted date, retained temperature. | G2 covers the common MVC failure path. |
| Missing, invalid or unsupported times never substituted. Preserve valid siblings | U4–6,48,58, H33, S Prepare | Invalid cloud input retained 45.5 °F without a date series. Missing remained missing. | G3 verified prior date retention. |
| Cloud dateutc integer Unix milliseconds, exact UTC precision and range checks | U1,4–6,46, S Device.ParseDateUtc | Precision, oversized integer, malformed string and absence covered. Non-integer tokens rejected by inspection. | No live cloud traffic. Fractional and boolean JSON tokens lack direct cases. |
| Separate invariant ISO parser with no automatic date fallback | U2,3,45, S Device | UTC milliseconds preserved. ISO-only DTO left dateutc missing. | Simultaneous invalid dateutc and valid date inspected only. |
| Inclusive five-minute skew, beyond invalid | U56,57, G3, S Prepare | +5 min classified as skew. Next tick, local second and cloud millisecond invalid in respective helpers. Writer selects valid and skew only. | G3 verified publication at +90 seconds and retention at +24 hours. |
| Preserve historical lightning time independently. Local seconds, cloud milliseconds | U43,44,58, S contracts and Prepare | 1797998187 s and 1797998187000 ms resolved to the same UTC instant. Overflow rejected. | No lightning event metric or classification during normal apply. Combined invalid observation and historical event not explicitly exercised. |

### Preparation, application, diagnostics and compatibility

| Rule | Cases and method | Actual result | Remaining gap |
|---|---|---|---|
| Prepare complete local/cloud plans, final labels and mappings before mutation. Unexpected preparation failure writes nothing | U4,24,25, S Prepare and ProcessAsync | Injected property read failed before any apply callback. Invalid fields ordinarily skipped. | Other mapping and label exceptions covered by control flow only. |
| One process-wide gate serializes local and cloud writers. Keep polling, parsing, validation and labels outside lock | U26, S ApplyGate and both callers | Barrier confirmed serialized callbacks. Static gate covers only apply. No station lock registry. | Simulated writers. No live simultaneous cloud and station race. Legacy direct field methods are outside the audited ProcessAsync path. |
| Apply failure can retain prior writes. No rollback or transactionally consistent scrape guarantee | U17, S Apply | Injected second callback failure retained the first callback effect. | No actual Prometheus library fault injected. Concurrent scrape consistency is not promised. |
| Preserve names, types, HELP, label order, units, public labels and existing fallback. No validation metrics | H38, R2,4,6–9, S GetLabels | Baseline descriptors and all observed ordered schemas matched. Synthetic labels and missing identity fallback verified. No extra family. | Four event-dependent schemas absent in R6. The subsequent credential run verified passkey-overlap fallback. |
| Bounded validation logging with source and count only, sanitized errors, no raw credentials or query echoes | U28, H36, R9, S PrometheusHandler and Program | Rendered diagnostic excluded sentinel. Duplicate responses had fixed query errors. R9 checked scrape for credential sentinel. | G2 verified binding-error sanitization. The accepted credential run also covered logs, Loki and OTLP. |
| Preserve cloud credentials handling and local operation on integration failures | U7–15,61–66, R1 | Configuration, mocked cloud requests, sanitized failures, recovery, cancellation and release-check tests passed. | Supporting coverage only. No real cloud-service verification. |

### Explicit Phase 3 boundaries

| Requirement | Evidence | Result and boundary |
|---|---|---|
| Normalized observations, distinct source/event/receipt storage and immutable atomic snapshots | P3 | Deferred. A prepared Prometheus write set is not an authoritative snapshot. |
| Per-measurement validity, freshness and stale handling. No freshness extension from future or replayed old observations | P3 | Deferred. Clock skew and retained gauge values do not establish freshness. |
| Duplicate observations, ordering and out-of-order protection | P3 | Deferred. Query-name rejection concerns a single request only. |
| Failed snapshot preparation preserves authoritative state and downstream readers see a consistent snapshot | P3 | Deferred. U24 concerns gauge preparation only. |
| Safety decisions and invalid data never establishing safety | P3 | Deferred. Independent field acceptance makes no safety determination. |

## Supplemental verification accepted

The maintainer ran `supplemental/g1_g3.py` against the same verified build. See `supplemental/evidence.i0r4blf0/results.log` under the original run2 root or in the persistent WSL archive `~/als-phase2-8-run2-evidence.tar.gz`. The checksum is in the adjacent `.sha256` file. The harness digest matches the run log and `supplemental/SHA256SUMS`. The archive includes the original preparation README, which predates execution.

One additional loopback host (PID 23758, port 51511) exited 0. Runner exit 0. The run verified 144 source and 42 build entries, then seeded four exact series. Standalone totals across both stages are **10 groups, 12 successful host exits**. No earlier group was repeated.

| Gap and log lines | Observed result | Status |
|---|---|---|
| G1, 9–15 | Missing header colon produced empty 400 with connection close, no content type and no controller counter increment. All four series unchanged. New connection returned empty 200. | Verified and closed |
| G2, 16–19 | Malformed temperature produced a 235-byte MVC 400 with one fixed field error. Controller 400 count rose to one. No sentinel disclosure, sibling changes or indoor series. | Verified and closed |
| G3, 20–36 | RH 101 left 42% intact while a 55 mph gust published. A date 24 hours ahead left 1767323045000 ms intact. The +90 second date published exactly 1798521803000 ms. Recovery produced six matching series including 69% RH, 17 mph wind, 75 °F outdoor and 71 °F indoor. | Verified and closed |

Parser attribution uses response shape and endpoint counters. Sentinel scans here covered HTTP responses and scrapes. The harness did not capture server diagnostics. Exact clock-skew boundaries remain covered by U56–57.

### Maintainer dispositions

- Evaluate fractional UV contracts and unmapped measurements in Phase 3.
- Live cloud behavior remains deferred to Phase 9.
- Accept the four event-dependent sample gaps recorded under R6.
- Establish lightning distance units before implementing lightning-based safety evaluation.
- Address concurrent scrape visibility through Phase 3 snapshot architecture.

## Complete NUnit method index

Numbers are local to this report. Each count includes parameterized cases. U includes in-process integration checks. H starts the application and exercises HTTP. The TRX retains individual input names and outcomes.

| ID | NUnit class | Method | Passed |
|---|---|---|---:|
| U1 | CloudTimestampTests | `CloudDateUtcIntegerMillisecondsIsConsumedAndPreservesPrecision` | 1 |
| U2 | CloudTimestampTests | `CloudIsoDateDoesNotImplicitlyReplaceMissingDateUtc` | 1 |
| U3 | CloudTimestampTests | `CloudIsoDateParserRetainsDocumentedUtcMilliseconds` | 1 |
| U4 | CloudTimestampTests | `InvalidCloudDateUtcDoesNotPreventValidMetricWrites` | 1 |
| U5 | CloudTimestampTests | `InvalidCloudDateUtcDoesNotSubstituteReceiptOrDiscardMeasurements` | 1 |
| U6 | CloudTimestampTests | `MissingCloudDateUtcRemainsMissing` | 1 |
| U7 | ConfigurationTests | `AmbientWeatherSettings_IsValid` | 10 |
| U8 | ConfigurationTests | `DefaultConfigInit_AmbientWeatherSettings_ShouldHaveDefaulValues` | 1 |
| U9 | ConfigurationTests | `DefaultConfigInit_ApiSettings_ShouldHaveDefaulValues` | 1 |
| U10 | ConfigurationTests | `DefaultConfigInit_App_ShouldHaveDefaulValues` | 1 |
| U11 | ConfigurationTests | `DefaultConfigInit_Developer_ShouldHaveDefaulValues` | 1 |
| U12 | ConfigurationTests | `DefaultConfigInit_Observability_Metrics_ShouldHaveDefaulValues` | 1 |
| U13 | ConfigurationTests | `DefaultConfigInit_Observability_Traces_ShouldHaveDefaulValues` | 1 |
| U14 | CredentialTests | `CloudStillSendsBothKeysAndReadsDevices` | 1 |
| U15 | CredentialTests | `FailedCloudCallsDoNotExposeSecretsInExceptions` | 3 |
| U16 | IngestionAtomicityTests | `AllInvalidAndMissingPacketsApplyNoMetricWrites` | 1 |
| U17 | IngestionAtomicityTests | `ApplyFailureCanLeaveEarlierWritesAppliedAndDoesNotClaimRollback` | 1 |
| U18 | IngestionAtomicityTests | `ControllerReturnsEmptySuccessForUnknownParametersAndRejectsDuplicateBeforeHandler` | 2 |
| U19 | IngestionAtomicityTests | `DistinctPropertiesAndUnsupportedNamesDoNotCollide` | 1 |
| U20 | IngestionAtomicityTests | `DuplicateRecognizedParametersAreFoundCaseInsensitively` | 7 |
| U21 | IngestionAtomicityTests | `LocalWireTimestampIsExtractedWithoutChangingRecognizedNameMatching` | 1 |
| U22 | IngestionAtomicityTests | `MissingAndInvalidFieldsLeavePreviouslyPublishedGaugesUntouched` | 1 |
| U23 | IngestionAtomicityTests | `MultipleValuesOnOneRecognizedKeyAreDuplicatesEvenWhenEqual` | 2 |
| U24 | IngestionAtomicityTests | `PreparationFailureOccursBeforeAnyApplyCallback` | 1 |
| U25 | IngestionAtomicityTests | `SemanticallyInvalidFieldsAreOmittedAndValidZeroIsPublished` | 1 |
| U26 | IngestionAtomicityTests | `SharedApplyBoundarySerializesLocalAndCloudWriterOperations` | 1 |
| U27 | IngestionAtomicityTests | `UnknownDuplicateParametersRemainIgnored` | 1 |
| U28 | IngestionAtomicityTests | `ValidationDiagnosticsDoNotIncludeCredentialOrStationSentinels` | 1 |
| H29 | IngestionEndpointTests | `AllInvalidAndMissingOnlyPacketsReturnEmpty200WithoutWrites` | 1 |
| H30 | IngestionEndpointTests | `AllSixteenHardwareFixturesStillReturnHttp200` | 1 |
| H31 | IngestionEndpointTests | `AllThirtyTwoSyntheticOnlineCasesRetainApprovedHttpBehavior` | 1 |
| H32 | IngestionEndpointTests | `DistinctPropertiesAndUnknownPrefixesRemainAccepted` | 1 |
| H33 | IngestionEndpointTests | `LocalDocumentedUtcTimestampIsPublishedAndOtherBoundFormatsAreNotSubstituted` | 1 |
| H34 | IngestionEndpointTests | `MalformedValuesAndDuplicateRecognizedParametersReturn400WithoutWrites` | 1 |
| H35 | IngestionEndpointTests | `MissingAndInvalidFieldsLeaveExistingMetricValuesUntouched` | 1 |
| H36 | IngestionEndpointTests | `MixedDuplicatesRejectWholePacketWithoutEchoingInputAndAllowRecovery` | 8 |
| H37 | IngestionEndpointTests | `NonfiniteNumericIsOmittedWhileValidSiblingIsPublished` | 1 |
| H38 | IngestionEndpointTests | `PrometheusMetricNamesTypesAndLabelSchemaMatchPhaseZeroBaseline` | 1 |
| H39 | IngestionEndpointTests | `SemanticallyInvalidMixedPacketReturnsEmpty200AndPublishesOnlyValidFields` | 1 |
| H40 | IngestionEndpointTests | `UnknownAndRepeatedUnknownParametersRemainIgnored` | 1 |
| U41 | LightningDistanceTests | `CloudDistanceIsPreservedThroughSharedContract` | 5 |
| U42 | LightningDistanceTests | `CloudRejectsMalformedDistance` | 1 |
| U43 | LightningDistanceTests | `HistoricalLightningEventTimestampUsesUnixSeconds` | 1 |
| U44 | LightningDistanceTests | `LocalSecondsAndCloudMillisecondsDtoMappingsRepresentTheSameLightningInstant` | 1 |
| U45 | ObservationValidatorTests | `CloudIsoDateIsInvariantAndNormalizedToUtc` | 1 |
| U46 | ObservationValidatorTests | `CloudUnixMillisecondsPreservesMillisecondsAndRejectsOverflow` | 1 |
| U47 | ObservationValidatorTests | `InvalidAndNonfiniteMeasurementsAreRejected` | 15 |
| U48 | ObservationValidatorTests | `InvalidCloudTimestampIsClassifiedWithoutReceiptSubstitution` | 1 |
| U49 | ObservationValidatorTests | `LocalDocumentedTimestampUsesUtcAndExactReceiptTime` | 1 |
| U50 | ObservationValidatorTests | `LocalTextAndCloudTypedValuesShareClassificationWithoutContractMutation` | 1 |
| U51 | ObservationValidatorTests | `LocalWireTimestampParserAcceptsOnlyDocumentedUtcFormatAcrossCulturesAndZones` | 1 |
| U52 | ObservationValidatorTests | `LocalZoneLessTimestampResultDoesNotDependOnHostTimezone` | 1 |
| U53 | ObservationValidatorTests | `MissingRemainsDistinctFromZero` | 3 |
| U54 | ObservationValidatorTests | `MixedFieldsAreClassifiedIndependentlyWithoutApplyingUpdates` | 1 |
| U55 | ObservationValidatorTests | `NumericParsingIsCultureIndependent` | 1 |
| U56 | ObservationValidatorTests | `SourceSpecificFutureToleranceIsInclusiveAndRejectsFirstSecondBeyond` | 1 |
| U57 | ObservationValidatorTests | `TimestampFutureToleranceClassifiesClockSkewAndRejectsBeyondBoundary` | 1 |
| U58 | ObservationValidatorTests | `TimestampMissingInvalidAndHistoricalEventRemainDistinct` | 1 |
| U59 | ObservationValidatorTests | `TimestampParsingIsCultureIndependentAndReturnsUtc` | 1 |
| U60 | ObservationValidatorTests | `ValidBoundariesFractionsAndExtremeWeatherArePreserved` | 14 |
| U61 | ReliabilityTests | `ActiveCloudRequestReceivesShutdownCancellation` | 1 |
| U62 | ReliabilityTests | `CloudCollectorRecoversAndCancellationStopsPollingDelay` | 1 |
| U63 | ReliabilityTests | `CloudTimeoutIsTenSecondsAndConnectionAndDnsErrorsAreSanitized` | 1 |
| U64 | ReliabilityTests | `CollectorFailureDoesNotPreventLocalHandlerOrShutdown` | 1 |
| U65 | ReliabilityTests | `ReleaseCheckStartsAfterHostAndUnresponsiveServiceTimesOut` | 1 |
| U66 | ReliabilityTests | `ReleaseCheckTimesOutAfterThreeSecondsWhenRequestHasStarted` | 1 |
| U67 | SoilMoistureTests | `AllTenChannelsUpdateIndependently` | 1 |
| U68 | SoilMoistureTests | `EachSupportedChannelPublishesItsOwnMeasurement` | 10 |
| U69 | SoilMoistureTests | `InvalidSoilValueIsOmittedWhileExplicitZeroIsPublished` | 1 |
| U70 | SoilMoistureTests | `MissingOnlySoilMeasurementsCreateNoSeries` | 1 |
| U71 | SoilMoistureTests | `OnlySuppliedChannelsAreReported` | 6 |
