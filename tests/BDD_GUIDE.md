# BDD Guide for ViajantesTurismo

Project-specific BDD practices and conventions using Reqnroll.

## Overview

This guide covers **ViajantesTurismo-specific** BDD patterns, tagging conventions, and workflows.

**For general BDD/Gherkin concepts, see:**

- **[Reqnroll Documentation](https://docs.reqnroll.net/latest/)** - Complete Reqnroll guide
- **[Gherkin Reference](https://docs.reqnroll.net/latest/gherkin/gherkin-reference.html)** - Syntax and best practices
- **[Cucumber BDD Guide](https://cucumber.io/docs/bdd/)** - BDD philosophy
- **[Anti-Patterns](https://cucumber.io/docs/guides/anti-patterns/)** - Common pitfalls

## Table of Contents

- [Quick Start](#quick-start)
- [Project Tagging Conventions](#project-tagging-conventions)
- [Feature Organization](#feature-organization)
- [Step Organization](#step-organization)
- [Living Documentation](#living-documentation)
- [Gherkin Linting](#gherkin-linting)

---

## Quick Start

**Writing Features:**

1. Organize by domain aggregate
2. Tag with `@BC:<context>` and `@Agg:<aggregate>`
3. Write declarative scenarios (**what**, not **how**)
4. Keep scenarios short (3-5 steps)

**Running Tests:**

```powershell
# All behavior tests
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests

# By aggregate (Reqnroll maps @tags to xUnit "Category" trait)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=Agg:Booking"

# By invariant
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=Invariant:INV-TOUR-014"
```

See [Test Guidelines](../docs/TEST_GUIDELINES.md) for general testing patterns.

---

## Project Tagging Conventions

### Feature-Level Tags

Every feature carries `@regression`, `@BC:<BoundedContext>`, and `@Agg:<Aggregate>`. Reviewers require them;
`verify-gherkin` checks that tags match the allowed patterns, not that these are present. New or significantly
changed features also group their scenarios under `Rule` blocks.

- `@regression` - Full regression suite
- `@BC:<BoundedContext>` - e.g., `@BC:Admin`
- `@Agg:<Aggregate>` - e.g., `@Agg:Tour`, `@Agg:Booking`, `@Agg:Customer`

**Example:**

```gherkin
@regression @BC:Admin @Agg:Booking
Feature: Booking Lifecycle Management
  Manage booking state transitions
```

### Optional Tags

**Traceability:**

- `@ADR:<number>` - Links to Architecture Decision Record
- `@WI:<id>` - Links to work item/user story

**Test Execution:**

- `@smoke` - Critical happy paths
- `@critical` - Must pass before release

**Scenario Type:**

- `@happy_path` - Successful operations
- `@error_case` - Validation failures
- `@edge_case` - Boundary conditions

**Lifecycle:**

- `@wip` - Work in progress (allowed by `verify-gherkin`; CI does not exclude it, so these scenarios run)

### Running Tests by Tag

Reqnroll maps Gherkin `@tags` to xUnit traits with a `Category` key. Use
`--filter-trait` and `--filter-not-trait` to filter:

```powershell
# Single tag
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=Agg:Booking"

# Multiple tags (OR) — pass multiple values to one switch
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=smoke" "Category=critical"

# Exclude tags (a local filter; CI applies none)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-not-trait "Category=wip"
```

> **Note:** The legacy VSTest `--filter "TestCategory=..."` syntax does **not** work with MTP.
> See [TEST_GUIDELINES.md](../docs/TEST_GUIDELINES.md#filtering-tests-mtp) for all available filters.

See [Reqnroll: Executing Specific Scenarios][exec-scenarios] for advanced filtering.

[exec-scenarios]: https://docs.reqnroll.net/latest/execution/executing-specific-scenarios.html

---

## Feature Organization

### Organize by Domain Aggregate

```text
specs/
├── Bookings/
├── Customers/
├── Payments/
├── Tours/
└── Validation/
```

**Naming:** `<aggregate>-<capability>.feature` (lowercase-with-hyphens)

**Benefits:**

- Aligns with domain model
- Enables test filtering by aggregate
- Avoids [feature-coupled step definitions][anti-patterns]

[anti-patterns]: https://cucumber.io/docs/guides/anti-patterns#feature-coupled-step-definitions

---

## Step Organization

### Group Steps by Domain Aggregate

```text
Steps/
├── Bookings/             # Booking-related steps
├── Tours/                # Tour-related steps
├── Customers/            # Customer-related steps
├── Payments/             # Payment-related steps
├── Validation/           # Validation steps
└── Shared/               # Shared setup steps
```

**✅ DO:** Organize by domain aggregate (enables step reuse)
**❌ DON'T:** Create per-feature step files (causes duplication)

### Write Reusable Parameterized Steps

```csharp
// ✅ GOOD - Reusable across features
[Given(@"a tour exists with minimum (.*) and maximum (.*) customers")]
public void GivenATourExists(int min, int max)
{
    _tourContext.Tour = Tour.Create(/*...*/).Value;
}
```

See [Reqnroll: Step Definitions][step-defs] for detailed guidance.

[step-defs]: https://docs.reqnroll.net/latest/automation/step-definitions.html

---

## Living Documentation

### HTML Reports

Configure in `reqnroll.json`:

```json
{
  "formatters": {
    "html": {
      "outputFilePath": "TestResults/living_documentation.html"
    }
  }
}
```

Generate:

```powershell
dotnet test
start TestResults/living_documentation.html
```

### Coverage Validation

Track domain coverage by aggregate:

```powershell
# List all Tour tests
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=Agg:Tour" --list-tests

# Verify invariant coverage
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=Invariant:INV-TOUR-014" --list-tests
```

See [Reqnroll: Reporting][reporting] for advanced reporting options.

[reporting]: https://docs.reqnroll.net/latest/reporting/reqnroll-formatters.html

---

## Gherkin Linting

### Enforced Rules

`dotnet repo verify-gherkin` checks the tracked `.feature` files under `tests/`:

- every tag on a tag line matches an `allowedTagPatterns` entry of the `gherkin` section of
  `.config/sharedkernel-repo.json` as a whole, and forbidden tags such as `@skip` are rejected
- every file has a named `Feature:` and at least one scenario; feature names are unique across the
  checked files, at most 250 characters
- every `Scenario:` and `Scenario Outline:` is named, at most 150 characters, and unique within its file
- every `Scenario Outline:` has `Examples:`
- no trailing whitespace, no tabs outside blank and comment lines, and a newline at end of file

It does not check indentation, step style, or the presence of particular tags, and it does not
auto-fix files.

### Running the Linter

The CI Lint job runs the same command:

```powershell
# Validate all tracked feature files
dotnet repo verify-gherkin --root .

# Validate one directory or file
dotnet repo verify-gherkin tests/ViajantesTurismo.Admin.Application.Tests --root .
```

**Configuration:** The allowed tag patterns, forbidden tags, and name lengths are the `gherkin`
section of `.config/sharedkernel-repo.json`.

---

## Best Practices Summary

1. **Tag every feature** with `@BC:` and `@Agg:` (checked in review)
2. **Organize by aggregate**, not by feature file
3. **Write declarative scenarios** (business behavior, not UI)
4. **Keep scenarios short** (3-5 steps, one `When` per scenario)
5. **Reuse steps** via parameterization
6. **Link to ADRs** for traceability
7. **Generate living documentation** regularly

---

## Resources

**Reqnroll:**

- [Reqnroll Documentation](https://docs.reqnroll.net/latest/)
- [Gherkin Reference](https://docs.reqnroll.net/latest/gherkin/gherkin-reference.html)
- [Step Definitions](https://docs.reqnroll.net/latest/automation/step-definitions.html)
- [Context Injection](https://docs.reqnroll.net/latest/automation/context-injection.html)
- [Executing Specific Scenarios](https://docs.reqnroll.net/latest/execution/executing-specific-scenarios.html)
- [Reporting & Formatters](https://docs.reqnroll.net/latest/reporting/reqnroll-formatters.html)

**BDD Best Practices:**

- [Cucumber BDD Guide](https://cucumber.io/docs/bdd/)
- [Gherkin Best Practices](https://cucumber.io/docs/gherkin/)
- [Anti-Patterns to Avoid](https://cucumber.io/docs/guides/anti-patterns/)
- [Step Organization](https://cucumber.io/docs/gherkin/step-organization/)

**Project Documentation:**

- [Test Guidelines](../docs/TEST_GUIDELINES.md) - General testing strategy
- [Domain Glossary](../docs/domain/GLOSSARY.md) - Ubiquitous language
- [Architecture Decisions](../docs/ARCHITECTURE_DECISIONS.md) - ADR index
