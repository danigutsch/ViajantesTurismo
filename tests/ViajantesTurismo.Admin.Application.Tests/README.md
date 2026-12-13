# ViajantesTurismo.Admin.Application.Tests

BDD tests using [Reqnroll](https://reqnroll.net/) and Gherkin syntax for domain business scenarios.

## Scope

Business scenario tests in stakeholder-readable language verifying domain rules and workflows.

### Domain Coverage

- **Booking**: Lifecycle, validation, payments, companions
- **Tour**: Creation, pricing, scheduling
- **Customer**: Registration, validation

## Project Structure

```text
ViajantesTurismo.Admin.Application.Tests/
├── Context/     # Domain-specific POCO context classes
├── specs/       # Gherkin feature files (by aggregate)
└── Steps/       # Step definition classes
```

## Running

```powershell
# All behavior tests
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests

# By aggregate tag (Reqnroll maps Gherkin @tags to xUnit "Category" trait)
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests --filter-trait "Category=Agg:Booking"

# Living documentation
dotnet test --project tests/ViajantesTurismo.Admin.Application.Tests ; start TestResults/living_documentation.html
```

> **MTP note:** This project uses xUnit v3 on Microsoft Testing Platform. The legacy VSTest
> `--filter "TestCategory=..."` syntax does **not** work. Use `--filter-trait` instead.
> See [TEST_GUIDELINES.md](../../docs/TEST_GUIDELINES.md#filtering-tests-mtp) for all filter options.

## See Also

- [tests/README.md](../README.md) — Running tests, coverage, conventions
- [BDD Guide](../BDD_GUIDE.md) — Philosophy, feature writing, organization
- [Reqnroll Guide](../REQNROLL_GUIDE.md) — Context injection, project structure
