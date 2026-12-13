# SharedKernel consumption

SharedKernel implementations, reusable test helpers, analyzers, generators, samples, benchmarks,
and library tooling belong to the separate SharedKernel repository. ViajantesTurismo consumes
`PandaBear.SharedKernel.*` packages. C# namespace, assembly and project names use `SharedKernel.*`.
Generic documentation and repository-configuration tooling belongs to SharedKernel. Application
documentation configuration, CI and coverage policy, setup scripts, and compatibility orchestration stay here.

The app pins [`0.1.0-alpha.1430.1`](https://github.com/danigutsch/PandaBear.SharedKernel/releases/tag/v0.1.0-alpha.1430.1)
from clean library revision `74985da25dea918220fb1e82d23d4e5cddafb3e7`. The pin records Linux and Windows package
consumption and NativeAOT for `net11.0` as `passed`, merged with `dotnet release merge-evidence`.
[Published candidate validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/49078444062)

The library repository keeps only its newest prereleases and the versions that consumers pin; a pruned release keeps its
tag but cannot be staged again.

## Compatible dependency updates

The Npgsql driver and EF provider use 11.0.0. EF Core, EF-backed Data Protection and the
ASP.NET Core and extension packages use 11.0.1. The Aspire EF adapter uses 17.0.1, whose
`net11.0` dependencies name the 11.0.0 Npgsql provider. EF Design 11.0.1 allows Roslyn
Workspaces 5.9.0, so `Directory.Packages.props` keeps both Workspaces packages on the
compiler's 5.12.0. Each central transitive pin there
records the graph an unpinned restore selects and when to remove it.

The application keeps a central OpenAPI.NET 3.11.1 version for the extension preservation
fix. Recheck that entry when adopting a candidate with the same upstream dependency floor.
[OpenAPI.NET release](https://www.nuget.org/packages/Microsoft.OpenApi/3.11.1)

AWS SDK for S3 4.1.4 includes the fix for intermittent rejection of seven-day presigned URL expiry.
The SeaweedFS tests cover storage compatibility with TLS and workload identity.
EF and gRPC OpenTelemetry instrumentation use preview versions because their package lines have
only preview releases.
[S3 package](https://www.nuget.org/packages/AWSSDK.S3/4.1.4) ·
[AWS release notes](https://github.com/aws/aws-sdk-net/releases/tag/4.1.10.0) ·
[Dependency review](../ci/dependency-license-evidence.md)

## Package conventions

- `SKTEST018` requires execution traits in test projects. `.editorconfig` sets it to `warning`, which the repository
  treats as an error during builds.
- HTTP test factories apply `AddTestRequestBindingDefaults` from `PandaBear.Testing.AspNetCore`. Direct TestServer and
  Kestrel test hosts register the same extension. Invalid bodies return HTTP 400 in Development and Production test
  environments; ordinary application startup keeps framework defaults.
- The named HTTP clients use `SharedKernel.AspNetCore.Authentication.Bff.IdentityProvider`,
  `SharedKernel.AspNetCore.WebAnalytics.Umami`, and `SharedKernel.Aspire.Hosting.Umami` in their log and HTTP client
  identifiers.
- The Results runtime includes its generator, so do not add a separate Results generator package.
- CSV structure parsing and advisory-lock hashing use the Tabular and Npgsql packages. Application import interfaces,
  accepted headers, normalization, business errors, and lock identities stay local. The CSV parser splits on commas
  only; quoted commas, escaping, and multiline fields are unsupported.
- Dependency review uses its own reviewed, immutable generator source revision. Its shared `dependency snapshot`
  command compares committed lock files without restoring packages. Review generator source independently of the
  runtime package pin.
- Generic outbox and idempotency implementation tests live in the library persistence test project. Application tests
  verify domain dispatch, saved envelopes, registration, and schema policy through public package interfaces.

## Stage the candidate

Install the SDK pinned by `global.json`; this repository's and SharedKernel's `global.json` files
must agree on `sdk.version` and `sdk.rollForward`. The committed `.config/sharedkernel-candidate.json` pins the
library revision, package version, and SHA-256 hashes. `setup-dev.sh` and `setup-dev.ps1` stage it
before they restore dependencies and local tools:

```sh
bash setup-dev.sh [--install-sdk] [--library-root <path>] [--feed <dir>]
pwsh ./setup-dev.ps1 [-InstallSdk] [-LibraryRoot <path>] [-Feed <dir>]
```

Without a library root, setup clones the public
[PandaBear.SharedKernel source](https://github.com/danigutsch/PandaBear.SharedKernel) into the ignored
`.local/sharedkernel-source/SharedKernel.CI.Tool` as a blobless, cone sparse checkout of `src` and
`tools`, which hold every library the tool can reference, fetches the pinned `libraryRevision`, and checks
it out detached. It reuses that directory only when it is this sparse clone; otherwise it stops and
leaves the directory in place. `--library-root` names a clean checkout of the exact revision instead.

Setup builds the CI tool inside the checkout with a locked restore, then runs:

```sh
dotnet run --project <checkout>/tools/SharedKernel.CI.Tool -c Release --no-build -- \
  stage-candidate --pin .config/sharedkernel-candidate.json --library-root <checkout> \
  --output .local/sharedkernel-feed --repository danigutsch/PandaBear.SharedKernel
dotnet restore --locked-mode
dotnet tool restore
```

`--feed <dir>` replaces `--repository` with a directory holding the unchanged pinned packages. With
`--repository`, `stage-candidate` downloads the release `candidate.json` from GitHub prerelease
`v<packageVersion>` and requires its identity to equal the pin, then downloads only missing packages
without a token. Both sources verify the clean library revision and every package hash before
packages enter the ignored `.local/sharedkernel-feed`; different existing packages are refused, and
the pin is written there as `candidate.json` last. Repeating setup with an identical candidate
changes nothing. Package source mapping sends `PandaBear.SharedKernel.*` exclusively to that local
feed, preventing public-feed fallback. Third-party packages and vulnerability auditing continue to
use nuget.org. The devcontainer runs `setup-dev.sh` from `.devcontainer/on-create.sh`.

Then validate the application:

```sh
dotnet build ViajantesTurismo.slnx -c Release --no-restore
dotnet ci openapi generate
dotnet test --solution ViajantesTurismo.slnx -c Release --no-build --no-restore
```

Do not substitute another preview's package files or use cached retired artifacts to bypass missing
releases.

## Adopt a library change

Commit and validate library changes first. Use its C# `validate-candidate` command to create a new,
unique prerelease candidate. Never overwrite an existing candidate version. Run the library's full
suite, API checks, package-consumption checks, and promised NativeAOT checks before adoption.

Update the committed candidate manifest, central package versions, local tool versions, and lock files
in an application worktree. Stage the exact artifacts, run the application checks above, commit
those changes, and use a published candidate with recipe support to record compatibility.
On a clean machine, run the [SDK and candidate setup](#stage-the-candidate) first.

```text
dotnet release verify-consumer --candidate .local/sharedkernel-feed/candidate.json --recipe .config/consumer-verification.json
```

The [committed recipe](../../.config/consumer-verification.json) runs the same ordered .NET commands
on Linux and Windows where the test prerequisites are installed. It restores tools and audited
locked dependencies, verifies lock coverage, builds Release, generates OpenAPI contracts, and tests
the solution. OpenAPI generation runs in the verification clone.

When adopting a candidate that adds or updates the isolated Podman runner, run the full solution
and focused Hosted storage checks in two sequential private engines from the same verified clone.
The Linux recipe binds the caller's image store, runtime parent, and separate retained output
directories. [Isolated consumer validation](../../tests/ViajantesTurismo.AppHost.Tests/README.md#verify-a-consumer-candidate-with-podman)

Compatibility records both committed repository revisions and package hashes in
`TestResults/consumer-compatibility.json` as `passed`, `failed`, or `pending` (uncommitted changes run
nothing). Validation runs in a temporary local clone of the recorded application commit with an isolated
package cache, then removes both. The working checkout's restore assets and binaries remain unchanged. A renamed package
identity does not establish compatibility with previously published `SharedKernel.*` packages.
Rollback may use only an approved, non-retired compatible candidate after validation. Update the
application dependency configuration, candidate manifest, and lock files together, then stage
that candidate's exact artifacts. Never recreate or consume a retired release.

### Guard local consumer validation on Linux

After staging a published candidate that includes `dotnet repo run-with-budget`, run the opt-in
guard from the application root. Set `VALIDATION_SCRATCH` to an existing absolute directory on
disk and `VALIDATION_REPORT` to an absolute path for a new JSON report. Set the two `_MIB` floors
to the available host RAM and scratch space you want to reserve. Set `VALIDATION_SAMPLE_SECONDS`
to the interval between resource checks. The guard uses the scratch directory for `TMPDIR` and
leaves the report at the caller's path after the verifier cleans up.
Use paths outside the working tree or ignored by Git to keep the application checkout clean
for the committed-revision check.

On a host with a delegated cgroup v2 memory controller, set `VALIDATION_MEMORY_HIGH` and
`VALIDATION_MEMORY_MAX` for the transient user scope. The scope applies limits to processes
that stay in it. Run `dotnet repo run-with-budget` directly on hosts without user scopes.
[Transient scopes](https://www.freedesktop.org/software/systemd/man/latest/systemd-run.html) ·
[Memory controls](https://www.freedesktop.org/software/systemd/man/latest/systemd.resource-control.html)

```sh
systemd-run --user --scope \
  -p "MemoryHigh=$VALIDATION_MEMORY_HIGH" -p "MemoryMax=$VALIDATION_MEMORY_MAX" -p MemorySwapMax=0 \
  dotnet repo run-with-budget --working-directory "$PWD" --scratch "$VALIDATION_SCRATCH" \
  --report "$VALIDATION_REPORT" --minimum-host-memory-mib "$VALIDATION_HOST_FLOOR_MIB" \
  --minimum-scratch-mib "$VALIDATION_SCRATCH_FLOOR_MIB" --reject-memory-filesystem \
  --sample-seconds "$VALIDATION_SAMPLE_SECONDS" \
  -- dotnet release verify-consumer --candidate .local/sharedkernel-feed/candidate.json \
     --recipe .config/consumer-verification.json
```

For the Linux Podman recipe, pass the recipe path and the same caller inputs shown in the
[isolated validation instructions](../../tests/ViajantesTurismo.AppHost.Tests/README.md#verify-a-consumer-candidate-with-podman).
The guard stops its observed owned child process tree when a limit is crossed. Podman may put
containers in separate scopes. Keep the host OOM, swap and shared-memory monitor active and
check each private engine and its cleanup through the isolated runner.

Retain the guard report together with the consumer compatibility record and pinned artifact
hashes. For a safe preflight control, repeat with a new report path and set
`VALIDATION_HOST_FLOOR_MIB` above the host's `MemTotal` converted to MiB. Expect exit 125,
`reason` set to `HostMemoryFloor`, and `childStarted` set to `false` in the report.

#### Cooperate with private Podman teardown

The pinned candidate's guard supports `--cooperative-podman-cleanup`. Add it to the outer
guard before `--`. The nested `run-isolated-podman` commands inherit the guard's
cleanup request through the verifier. The launcher and each engine share the active, caller-owned
user slice named by `VALIDATION_BUDGET_SLICE`. Keep its existing memory and zero-swap caps, and
pass the existing host, disk and pressure limits to the guard.
[Budgeted Podman recipe](../../.config/consumer-verification-podman-budget.json) ·
[SharedKernel resource guard](https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/tools/SharedKernel.RepoConfig.Tool/README.md#command-resource-budgets)

Set `VALIDATION_IMAGE_STORE` to the existing read-only image store for the private engines.
Use an existing private `VALIDATION_RUNTIME_PARENT` under the user runtime directory. Put
`VALIDATION_COMPATIBILITY_REPORT`, `VALIDATION_SOLUTION_RESULTS` and `VALIDATION_STORAGE_RESULTS`
outside disposable engine paths. Use fresh, separate directories for the two sets of results.

The command also needs these prerequisites:

- **Readable clone:** run it under `umask 022`. The verifier clones the application into the scratch directory, and
  rootless containers read bind-mounted configuration, such as the collector's `privacy.yaml`, as another user. Under
  `umask 077`, every Hosted test that starts the collector fails with `permission denied`.
- **WCAG engine:** export `VT_WCAG_ENGINE_PATH` to the verified browser bundle, as in
  [Web quality](../testing/WEB_QUALITY.md). Without it, the full solution step fails the WCAG smoke tests.
- **Budget slice:** start the slice with its caps before the guard. `systemd-run` cannot start a slice on its own, so
  ask the user manager for a transient one:

```sh
busctl --user call org.freedesktop.systemd1 /org/freedesktop/systemd1 \
  org.freedesktop.systemd1.Manager StartTransientUnit 'ssa(sv)a(sa(sv))' "$VALIDATION_BUDGET_SLICE" fail \
  4 MemoryAccounting b true MemoryHigh t "$VALIDATION_SLICE_MEMORY_HIGH_BYTES" \
  MemoryMax t "$VALIDATION_SLICE_MEMORY_MAX_BYTES" MemorySwapMax t 0 0
```

The recipe turns off the compiler server, MSBuild node reuse and the MSBuild server for OpenAPI generation and for
each isolated child. The caller's environment does not need those settings. The restore and Release build steps run
without build servers.

```sh
systemd-run --user --scope --slice="$VALIDATION_BUDGET_SLICE" \
  dotnet repo run-with-budget --working-directory "$PWD" --scratch "$VALIDATION_SCRATCH" \
  --report "$VALIDATION_REPORT" --minimum-host-memory-mib "$VALIDATION_HOST_FLOOR_MIB" \
  --minimum-scratch-mib "$VALIDATION_SCRATCH_FLOOR_MIB" --reject-memory-filesystem \
  --maximum-memory-pressure-percent "$VALIDATION_PRESSURE_PERCENT" \
  --pressure-samples "$VALIDATION_PRESSURE_SAMPLES" --sample-seconds "$VALIDATION_SAMPLE_SECONDS" \
  --cooperative-podman-cleanup -- dotnet release verify-consumer \
  --candidate .local/sharedkernel-feed/candidate.json --output "$VALIDATION_COMPATIBILITY_REPORT" \
  --recipe .config/consumer-verification-podman-budget.json \
  --recipe-input "image-store=$VALIDATION_IMAGE_STORE" --recipe-input "runtime-parent=$VALIDATION_RUNTIME_PARENT" \
  --recipe-input "cgroup-parent-slice=$VALIDATION_BUDGET_SLICE" \
  --recipe-input "cgroup-parent-environment=VT_TEST_PODMAN_CGROUP_PARENT_SLICE=$VALIDATION_BUDGET_SLICE" \
  --recipe-input "solution-results=$VALIDATION_SOLUTION_RESULTS" \
  --recipe-input "storage-results=$VALIDATION_STORAGE_RESULTS"
```

On a guard stop, the original reason and exit status still apply. Check `cleanup.isolatedPodmanTeardown`
separately from the observed process count. `Completed` means enrolled engines finished verified teardown
or stopped before allocation. `NoActiveEngine` means no active engine was enrolled when the guard stopped.
For `Retained`, `Unacknowledged`, `TimedOut` or `Unavailable`, keep the report, wrapper output and any retained
cleanup directory. Look for `run-isolated-podman: retained private engine files at` and
`run-isolated-podman: retained private runtime files at` in the wrapper's standard error.

Keep the slice caps in force during cleanup. Verify the recorded private engine processes, runtime paths
and mounts before recovering any retained workspace. Retire the exact caller-owned scope and slice, and
remove its scratch only after the owned processes, paths and mounts are gone. Once the scope has exited
and the slice's `cgroup.events` reports `populated 0`, stop it with
`systemctl --user stop "$VALIDATION_BUDGET_SLICE"` and confirm that its cgroup directory is gone.
If the slice is still populated, it holds a process the guard did not observe. Leave the slice
running under its caps and inspect that process before removing anything.

## Shared CI references and the pin bump

Generic CI pieces come from SharedKernel's
[reusable workflows and actions](
https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/docs/ci/reusable-workflows.md),
referenced by full commit SHA. Each workflow reference uses the `libraryRevision` of
`.config/sharedkernel-candidate.json`. Every pin bump must change all of these in the same commit, and
`SharedKernelConsumerWorkflowTests` fails when they disagree:

| Reference | File |
| --- | --- |
| `.github/workflows/pr-metadata-reusable.yml@<sha>` and `source-ref` | `.github/workflows/pr-metadata.yml` |
| `.github/workflows/actionlint-reusable.yml@<sha>` | `.github/workflows/actionlint.yml` |
| `.github/workflows/dependency-snapshot-reusable.yml@<sha>` and `source-ref` | `.github/workflows/dependency-review.yml` |
| `.github/workflows/dependency-review-reusable.yml@<sha>` and `source-ref` | `.github/workflows/dependency-review.yml` |
| `.github/actions/setup-dotnet-tool@<sha>` | `.github/actions/build-sharedkernel-tool/action.yml` |
| `revision:` of the action pin check | `.github/workflows/ci.yml` (Lint job) |
| `.github/actions/setup-security-scanner@<libraryRevision>` | `.github/workflows/secret-scan.yml` |
| `libraryRevision`, package version and hashes | `.config/sharedkernel-candidate.json` |

`secret-scan.yml` stays a local workflow: SharedKernel offers only the scanner setup action, which it already uses,
and the SARIF upload permission belongs to the caller. Its reference must equal `libraryRevision`. After the bump,
also compare SharedKernel's `.github/action-pins.json` with the third-party pins and update the SHA and version
comment of each differing reference in the same change.

Callers keep the triggers, concurrency groups, ignored-label rules, change planning, license values and permissions.
GitHub reports a reusable call as `<caller job> / <called job>`, so the checks are named
`PR Metadata / Validate squash header`, `Dependency Review / Review`, `Dependency snapshot (base) / Snapshot`,
`Dependency snapshot (head) / Snapshot`, and `Actionlint / Actionlint`. The `main` ruleset requires the first two
together with `Build and Test`, `Lint`, `Quality Gate` and `Secret Scan`.

## CI and platform evidence

Hosted Linux and Windows jobs stage the candidate through `.github/actions/setup-ci-prerequisites`.
It runs `.github/actions/build-sharedkernel-tool`, which reads the pinned `libraryRevision`, checks out
`danigutsch/PandaBear.SharedKernel` at that revision into `.local/sharedkernel-source/<tool>` as a cone
sparse checkout of `src` and `tools` without persisted credentials, builds the tool
there with a locked restore, and exports `SHAREDKERNEL_SOURCE`. The setup action then runs
`stage-candidate --repository danigutsch/PandaBear.SharedKernel`, which downloads the pinned assets
from GitHub prerelease `v<packageVersion>` without a token. Missing assets, revision mismatches, and
hash mismatches fail visibly; missing retired releases must not be recreated to unblock checks. The
secret-scan workflow also pins the shared scanner action to an immutable library revision.

`build-sharedkernel-tool` delegates the SDK, the lock-file NuGet cache and the locked restore and Release build to
SharedKernel's `.github/actions/setup-dotnet-tool`, referenced by full SHA. It keeps the sparse checkout of the
pinned `libraryRevision`, the library-root override and `SHAREDKERNEL_SOURCE`; `setup-ci-prerequisites` keeps
`NUGET_PACKAGES`, candidate staging, `dotnet tool restore` and dev certificate trust. A stale lock file still fails
the restore.

## Action pins

Every third-party action in `.github/workflows` and `.github/actions` pins the SHA and trailing version comment of
SharedKernel's `.github/action-pins.json`. The CI Lint job builds the RepoConfig tool from the shared revision
(`revision:` and `sparse-extra: .github` inputs of `build-sharedkernel-tool`) and runs `verify-action-pins`
against that manifest. To bump an action, or to use a new one, change the SharedKernel manifest first, then every
reference here in the same change.

Optional repository variables `SHAREDKERNEL_LIBRARY_ROOT` and `SHAREDKERNEL_CANDIDATE_FEED` reach the
setup action as explicit inputs. A library-root override skips the hosted checkout, requires a clean
Git top level at the pinned revision, builds the tool there, and stages from
`<library-root>/artifacts/api-compat/packages/<packageVersion>` unless a feed override is also
provided. A feed-only override stages from that feed with the automatically checked-out tool source.

Linux and Windows must consume the same hashed packages. Record platform tests and NativeAOT results
separately; an unavailable platform remains pending. Registry publication remains deferred: this
workflow consumes GitHub release assets and publishes nothing to nuget.org.

Generic commands use `dotnet repo <command>` and documentation commands use
`dotnet docs <command>`. Endpoint metadata methods and audience classification
are consumer settings in `docs/architecture/generated-diagrams.json`. Shared telemetry privacy processors
always enforce the baseline, with additional business-sensitive attribute policy supplied by ServiceDefaults.

## Shared security tooling

Security baseline checking and deterministic scanner orchestration are provided by the pinned
`dotnet repo security` commands. Application document contracts, endpoint policies, CI
permissions, and runtime security tests remain here. SharedKernel also uses the same implementation
for its own baseline. The Linux scanner installer pins and verifies Gitleaks separately from NuGet
packages; see [the application baseline](../security/security-baseline.md).
