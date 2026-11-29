# Documentation

Start here when looking for repository-wide guidance.

## Source-of-truth map

Use this map before adding or changing repository-wide guidance. Keep the canonical page focused, and link to it from
specialized docs instead of repeating the same policy.

<!-- doc-content:documentation-index-table:start -->

| Topic | Canonical source | Related detail |
| --- | --- | --- |
| Setup and tooling | [README](../README.md#getting-started) | [Local tool security](local-tool-security.md), [Dev containers](DEVCONTAINERS.md) |
| Coding standards | [Coding guidelines](CODING_GUIDELINES.md) | [.editorconfig](../.editorconfig), [Code quality](CODE_QUALITY.md) |
| Testing | [Test guidelines](TEST_GUIDELINES.md) | [Tests README](../tests/README.md), [BDD guide](../tests/BDD_GUIDE.md), [Web quality checks](testing/WEB_QUALITY.md) |
| Architecture and ADRs | [Architecture overview](architecture/README.md) and [Architecture decisions](ARCHITECTURE_DECISIONS.md) | [Bounded contexts](bounded-contexts/Admin.md), [Domain aggregates](domain/AGGREGATES.md) |
| Domain validation | [Domain validation](DOMAIN_VALIDATION.md) | [Rich domain model](domain/RICH_DOMAIN_MODEL.md), [Domain aggregates](domain/AGGREGATES.md), [Glossary](domain/GLOSSARY.md) |
| API request and client boundaries | [API request shape policy](API_REQUEST_SHAPES.md), [API I/O and streaming contracts](API_IO_AND_STREAMING.md), and [API client boundaries](API_CLIENT_BOUNDARIES.md) | [API compatibility](API_COMPATIBILITY.md), [API versioning](API_VERSIONING.md) |
| Async integration contracts | [Async contracts](ASYNC_CONTRACTS.md) | [AsyncAPI contract](asyncapi.json), [Events and messaging](domain/EVENTS_AND_MESSAGING.md) |
| Configuration and feature flags | [Configuration standards](CONFIGURATION.md) | [OpenTelemetry custom telemetry](OPEN_TELEMETRY.md) |
| Documentation governance | [Documentation governance](DOCUMENTATION_GOVERNANCE.md) | [Architecture decisions](ARCHITECTURE_DECISIONS.md), [Local tool security](local-tool-security.md) |
| Roadmap and prioritization | [Roadmap](../roadmap/README.md) | [Roadmap maintenance workflow](../.github/workflows/roadmap-maintenance.yml) |
| CI, release, and contribution workflow | [Contributing](../CONTRIBUTING.md) | [CI overview](ci/overview.md), [CI governance](ci/governance.md), [Pull request template](pull_request_template.md) |
| FOSS compliance | [FOSS compliance](FOSS_COMPLIANCE.md) | [SharedKernel consumption](SHAREDKERNEL_CONSUMPTION.md), [Local tool security](local-tool-security.md) |
| Production operations | [Production readiness and operations](operations/production-readiness.md) | [Document retention and legal-hold policy](operations/document-retention-and-legal-hold.md), [Data-subject requests](operations/data-subject-requests.md), [Records of processing](operations/records-of-processing.md), [Privacy incident response](operations/privacy-incident-response.md), [Runtime wiring and deployment mapping](architecture/runtime-wiring-and-deployment.md) |

<!-- doc-content:documentation-index-table:end -->

Machine-readable conformance identifiers:

<!-- doc-fact:documentation-index:start -->
- current-requirement: `api-and-client-boundaries`
- current-requirement: `architecture-and-adrs`
- current-requirement: `async-integration-contracts`
- current-requirement: `ci-release-and-contribution-workflow`
- current-requirement: `coding-standards`
- current-requirement: `configuration-and-feature-flags`
- current-requirement: `deprecated-docs-reviewed`
- current-requirement: `documentation-governance`
- current-requirement: `domain-validation`
- current-requirement: `foss-compliance`
- current-requirement: `guidance-centralized`
- current-requirement: `production-operations`
- current-requirement: `roadmap-and-prioritization`
- current-requirement: `setup-and-tooling`
- current-requirement: `testing`
<!-- doc-fact:documentation-index:end -->

Deprecated docs: none identified.

Centralized guidance:

- Commit-message policy: [Contributing](../CONTRIBUTING.md#commit-messages).
- Test taxonomy: [Tests README](../tests/README.md).
- BDD/Gherkin guidance: [BDD guide](../tests/BDD_GUIDE.md).
- Generic related-documentation lists: this map.
- Scoped architecture/domain indexes own their detailed child links.

Mark more pages here only after proving they repeat a canonical source or point contributors to
outdated behavior.

## Architecture

- [Architecture overview](architecture/README.md) - system, runtime, project, and async-flow maps.
- [System architecture diagram](architecture/system-overview.md) - top-level system map with trust boundaries.
- [Diagram guidance](architecture/diagram-guidance.md) - diagram type selection and generation policy.
- [Architecture decisions](ARCHITECTURE_DECISIONS.md) - ADR index and decision history.
- [Branding](branding.md) - SharedKernel Branding rules and ViajantesTurismo adapter boundaries.
- [Domain validation](DOMAIN_VALIDATION.md) - validation patterns and links to domain-specific details.

## Engineering guidance

- [Coding guidelines](CODING_GUIDELINES.md)
- [Rich domain model](domain/RICH_DOMAIN_MODEL.md)
- [Domain model audit](domain/domain-model-audit.md)
- [Exception documentation](EXCEPTION_DOCUMENTATION.md)
- [Code quality](CODE_QUALITY.md)
- [Test guidelines](TEST_GUIDELINES.md)
- [Coverage ownership](COVERAGE_OWNERSHIP.md)
- [Reusable test helpers](REUSABLE_TEST_HELPERS.md)
- [Configuration standards](CONFIGURATION.md)
- [Documentation governance](DOCUMENTATION_GOVERNANCE.md)
- [Documentation inventory and consolidation](documentation-inventory.md)
- [API request shape policy](API_REQUEST_SHAPES.md)
- [API endpoint I/O and streaming contracts](API_IO_AND_STREAMING.md)
- [Upload and binary data guidelines](UPLOAD_AND_BINARY_DATA_GUIDELINES.md)
- [API versioning](API_VERSIONING.md)
- [Async contracts](ASYNC_CONTRACTS.md)
- [AsyncAPI contract](asyncapi.json)
- [OpenTelemetry custom telemetry](OPEN_TELEMETRY.md)
- [Mutation testing evaluation](MUTATION_TESTING.md)
- [File and stream benchmark baselines](file-and-stream-benchmark-baselines.md)
- [Dev containers](DEVCONTAINERS.md)
- [Configurable model source generation](MODEL_SOURCE_GENERATION.md)
- [FOSS compliance](FOSS_COMPLIANCE.md)
- [Roadmap](../roadmap/README.md)

## Generated travel documents

- [Use cases, source boundaries, and first-slice status](generated-travel-documents.md)
- [Intermediate format decision](adr/20260710-generated-travel-document-format-and-workflow.md)
- [Review and finalization workflow](generated-travel-documents.md#manual-review-and-finalization-workflow)
- [Retention and legal-hold policy](operations/document-retention-and-legal-hold.md)
- [Data-subject requests](operations/data-subject-requests.md)

## Research and operational design

- [Coupling and cohesion measurement proposal](architecture/coupling-and-cohesion-metrics.md)
- [Integration and system test diagnostics](ci/test-diagnostics.md)
- [Media metadata and object ownership](adr/20261020-catalog-media-metadata-and-object-ownership.md)

## Maintenance notes

- [Production readiness and operations](operations/production-readiness.md)
- [Document retention and legal-hold policy](operations/document-retention-and-legal-hold.md)
- [Data-subject requests](operations/data-subject-requests.md)
- [Records of processing](operations/records-of-processing.md)
- [DPIA and RIPD triggers](operations/dpia-ripd-triggers.md)
- [Privacy incident response](operations/privacy-incident-response.md)
- [Privacy incident tabletop record](templates/privacy-incident-tabletop-record.md)
- [Analyzer hardening roadmap](ANALYZER_HARDENING_ROADMAP.md)
- [DDD analyzer rule catalog](DDD_ANALYZER_RULE_CATALOG.md)
- [SharedKernel observability/runtime grouping](SHAREDKERNEL_OBSERVABILITY_RUNTIME_GROUPING.md)
- [Vertical slice migration plan](vertical-slice-migration-plan.md)
- [Local tool security](local-tool-security.md)
- [Error handling and OWASP alignment](security/error-handling-and-owasp.md)
- [Line endings](LINE_ENDINGS.md)
