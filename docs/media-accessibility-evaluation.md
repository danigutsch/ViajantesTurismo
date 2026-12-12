# Media accessibility evaluation

Run `dotnet test --project tests/ViajantesTurismo.Catalog.UnitTests -- --filter-class ViajantesTurismo.Catalog.UnitTests.MediaAccessibilityEvaluationTests`
for the deterministic reference baseline and rubric regression checks. These synthetic reference
answers test the gate; they are not human evaluation evidence and do not prove a deployed model passes.

Copy the baseline score sheet outside source control for a candidate run. Generate text for every
versioned image/context/language case through the configured `PandaBear.AI.IImageTextGenerator`.
Rasterize the SVG fixtures for providers that require PNG/JPEG; use the same rendered bytes for
baseline and candidate. Record provider, actual model, prompt version, configuration version, reviewer,
and review date in the candidate sheet. Replace the reference-fixture provenance with actual run and
human-review evidence. Never include credentials or private production images.
The committed fixtures are original synthetic illustrations with no personal data.

A human reviewer scores each dimension from 0 (unacceptable) to 2 (fully meets the requirement):

- Accessibility: conveys the image's purpose in the supplied page context; excludes redundant wording.
- Grounding: describes only visible facts and explicitly supplied context.
- Concision: uses a short, useful alternative rather than marketing prose or a scene inventory.
- Localization: uses the requested language naturally, including appropriate place-name conventions.
- Unsupported claims: 2 means no invented location, identity, accessibility facility, or other fact;
  any unsupported claim fails the case.

Every dimension must score at least 1, unsupported claims must score 2, and no dimension may regress
against the baseline. Missing cases, duplicated cases, missing provenance, and incomplete score sheets
fail validation. Required fixture terms must appear as whole words in the alternative, ignoring case.
Set `MEDIA_ACCESSIBILITY_EVALUATION_CANDIDATE` to the candidate JSON path and run the same C# test.
The test fails for rubric regression or invalid evidence. Golden changes require human
review; never overwrite the baseline simply to accept a failing candidate. A passing evaluation never
approves or publishes generated accessibility text: ordinary human review still applies.

The rubric follows [W3C informative-image guidance](https://www.w3.org/WAI/tutorials/images/informative/).
Provider and prompt comparisons must use identical fixture hashes and rubric versions. Capture the
actual routed model and prompt from the provider's controlled evaluation records. SharedKernel reports
available provider token counts and cost alongside the generated text. Runtime traces record the
configured LiteLLM adapter and requested model. The actual model remains `unreported`. The prompt
implementation version comes from the immutable SharedKernel AI artifact. The configuration fingerprint
covers the non-secret model, completion path, and endpoint origin.

## Local Ollama evaluation

Local CPU models served by Ollama through the SharedKernel OpenAI-compatible image-text adapter do not
qualify for this use case. Qwen2.5-VL 3B (`qwen2.5vl:3b`, manifest
`fb90415cde1ef08aa669ae74b082d49b158729b6db1ab183c941417d507e71a1`) took 30 to 45 seconds per synthetic
fixture, omitted key subjects, and answered Portuguese requests in English, also with localized editorial
context. Qwen3-VL 4B exceeded 150 seconds on its first request.
[Qwen2.5 vision model](https://ollama.com/library/qwen2.5vl:3b) ·
[Qwen3 vision model](https://ollama.com/library/qwen3-vl:4b)

Automatic term checks use whole-word matching: substring matching counts `mar` inside `amarelo`. Automatic
checks alone never qualify a candidate; a future candidate also needs a full human score sheet.

At the application boundary, a provider 404 maps to the provider failure outcome, records bounded outcome
and language tags, and persists no draft. A transport deadline that expires while the caller token is still
active must take the same path; validate that behavior through the pinned candidate workflow before
adopting a local model. [SharedKernel adoption workflow](sharedkernel/development.md#adopt-a-library-change)

## Observability

Generation and review instruments use the existing `ViajantesTurismo.Catalog` meter and ActivitySource,
which ServiceDefaults already exports through OpenTelemetry. Metric tags contain bounded outcomes and
supported language tags only; traces additionally record controlled generation provenance. Neither records
image identifiers, object keys, coordinates, context, generated text,
reviewer identities, or exception messages. Latency uses seconds.

For evaluation trends, optionally set `MEDIA_ACCESSIBILITY_EVALUATION_OTLP_ENDPOINT=http://localhost:4318/v1/metrics`
for an explicit candidate evaluation run, targeting the environment's existing OTLP/HTTP receiver.
Reference self-tests do not emit model evaluation trends. The runner exports only aggregate
pass/fail case counts on `catalog.media_accessibility.evaluation.cases`; full text and reviewer records
remain local. No endpoint is contacted unless explicitly
provided; check collector health and exporter diagnostics before relying on a trend. Configure receiver authentication through existing exporter configuration.

Grafana can chart generation outcomes, latency percentiles, review outcomes, and evaluation pass/fail
counts from those instruments. Review approval/edit/rejection ratios use their decision counts
as denominator; failed persistence and missing-alt validation counts are separate failure signals.
The public media delivery gate records images withheld for missing alternative text or pending review
on `catalog.media_accessibility.publication.blocked`, including list filtering and direct image requests.
Generation stores a per-language pending draft timestamp using the injected `TimeProvider`. Successful
review clears only that language's pending timestamp. Queue age is measured after persistence using
the prior draft timestamp; clock skew clamps negative age to zero. Drafts without timestamps
do not report an age. The nullable timestamp migration does not invent dates for existing rows.
The token and cost panels use provider-reported measurements from completed generation responses,
including responses followed by a failed draft write. Token counts carry only the bounded input or
output dimension. Cost has no measurement tags and uses US dollars. The cost panel estimates
the increase from scraped counter samples in the selected period. Charges accumulated before
the first sample are part of its baseline. The panel stays empty until a cost series has at
least two samples in the interval. A numeric zero denotes no observed increase. Use provider
invoices for billing reconciliation. [Prometheus counter increase](https://github.com/prometheus/prometheus/blob/v3.5.0/docs/querying/functions.md#increase)
