# Dependency snapshot and license evidence

Owner: repository maintainers. Re-review on every package, SDK, or Aspire change that alters an
approved archive. This record does not grant general license approval.

## Contents

- [License exception enforcement](#license-exception-enforcement)
- [Magick.NET 15.1.2 license exception](#magicknet-1512-license-exception)
- [StreamJsonRpc license exception](#streamjsonrpc-license-exception)
- [Playwright ObjectModel dependency](#playwright-objectmodel-dependency)
- [Dependency snapshots](#dependency-snapshots)
- [Native distribution review](#native-distribution-review)

## License exception enforcement

The pinned review Action's `purlsMatch` implementation ignores package versions when matching
`allow-dependencies-licenses`. Supplying a version in that option would exempt future versions too,
contrary to the intended scope. `dependency verify-license-exceptions` therefore checks the
`licenseExceptions` section of `.config/sharedkernel-repo.json`: the approved candidate version,
revision, and clean marker must equal `.config/sharedkernel-candidate.json`, and every approved
package must resolve to its approved version in every tracked lock file on the reviewed head commit,
before the workflow emits the package-specific exception. A changed candidate (including a
stable version), missing package, or unexpected dependency version fails visibly and requires
removing or explicitly re-reviewing the exception. The purl alone is not the boundary. See the
[exact pinned source](https://github.com/actions/dependency-review-action/blob/2031cfc080254a8a887f58cffee85186f0e49e48/src/purl.ts).

No general MS-PL, NOASSERTION, or LGPL allowance is granted. Only the named package identities
receive a license metadata exception, and vulnerability checks and the moderate severity gate stay
active. A candidate bump renews the `licenseExceptions` approval values in the same change.

## Magick.NET 15.1.2 license exception

The app owner approved the license-metadata exception for the exact `Magick.NET-Q8-AnyCPU` `15.1.2`
archive and approved carrying it forward to each SharedKernel candidate whose archive and hashes below
stay unchanged. A candidate that changes the Magick.NET version or archive needs a new approval. The
exception classifies the archive's Apache-2.0 nuspec metadata for dependency review. Native
redistribution obligations stay with the [native distribution review](#native-distribution-review).

| Verified input | SHA-256 |
| --- | --- |
| `Magick.NET-Q8-AnyCPU` `15.1.2` package | `2a212263e72a67a5ed4f97ddaf72ed12eff0437c9b6f8a749b0134b9eb8933ad` |
| `Magick.NET-Q8-AnyCPU` `15.1.2` nuspec | `c715729e171af2423794a3c319969cd434e0dd8d498826c707e846173c2edd56` |
| `Magick.NET-Q8-AnyCPU` `15.1.2` notice | `558a23e8d3dfc50d06263f571c805e02f4df62c9c7c7fd6128bf705b6777b74c` |
| `Magick.NET.Core` `15.1.2` package | `f2d1086dfd8a58088ce33bc1efc2c94878e4ecccf4972228c133fd46f5c1dd6b` |

The restored archives equal the NuGet flat-container downloads byte for byte. Both vendor packages
pass `dotnet nuget verify` with the ImageMagick Studio LLC author signature and the NuGet.org
repository signature. Every lock context resolves `15.1.2` with one content hash, and
`dotnet repo dependency verify-license-exceptions` accepts both approved packages.

The publisher release moves ImageMagick to 7.1.2-37 and names eight ImageMagick advisories fixed
since `15.1.1`: GHSA-vv46-hfqg-834x, GHSA-2f4j-mw5x-pwj5, GHSA-4245-c586-mpqr, GHSA-8gq7-vwh9-5pj8,
GHSA-fhgm-cvxq-2mrx, GHSA-mgx5-6pwr-j4wc, GHSA-qcxq-qcc7-c3v2 and GHSA-5gg9-p566-q4cg. It also
updates fontconfig, harfbuzz, libffi, liblzma, openexr and zstd.
[Publisher release](https://github.com/dlemstra/Magick.NET/releases/tag/15.1.2)

### Magick.NET-Q8-AnyCPU 15.1.2 native provenance

Each native member traces to Magick.Native release
`2026.1207.1204`, built by
[run `47816397244`](https://github.com/dlemstra/Magick.Native/actions/runs/47816397244). The review
read archives, source metadata, run and artifact metadata and file headers, and executed no native
member. Hosted job logs were not read. The
[FOSS compliance record](../FOSS_COMPLIANCE.md#magicknet-native-provenance) summarizes the
lineage and lists the inputs that are still pending.

| Runtime member under `runtimes/` | Packaged SHA-256 | Released binary SHA-256 | Match |
| --- | --- | --- | --- |
| `linux-x64/native/Magick.Native-Q8-x64.dll.so` | `88d0718c00423db4c81eb86a37948448ac3464aca2fd584d8f73e2a5a6364b5d` | Same | Exact bytes |
| `linux-arm64/native/Magick.Native-Q8-arm64.dll.so` | `864c0fb6b45344762f5f532267c480f003a832af257600afcf0f09e535710aed` | Same | Exact bytes |
| `linux-musl-x64/native/Magick.Native-Q8-x64.dll.so` | `01dc5247b6d1bde2d101c408ac4c24d86d92f99671b0e4257e0c46068309aa6b` | Same | Exact bytes |
| `linux-musl-arm64/native/Magick.Native-Q8-arm64.dll.so` | `5626cbb343eca8caa5899380b12135d888f2d95c6b293ce5ebb465f1e592bbd2` | Same | Exact bytes |
| `osx-arm64/native/Magick.Native-Q8-arm64.dll.dylib` | `1e3054ceff8130f8b896234e85e1e07075e997f370c5ece5e8b7a32f1fb13be5` | Same | Exact bytes |
| `win-x64/native/Magick.Native-Q8-x64.dll` | `d663479fbde9743f9e016137a8a03a5cac0167ee593045f7073e396bf3ef2631` | `425e6b7869fec82f48b735d27d66ccdfc1374e14861c42a558c9688246448979` | After PE signing fields; same CodeView |
| `win-x86/native/Magick.Native-Q8-x86.dll` | `e4392b312cd8dcc7ea079a32d9130f2b351e0c254274bb6ff67b5022a622bd1c` | `a27f3ab91b2c8bfdbc229e21c17a2f70b2a883f340b56d2e16c32da5a83e2a39` | After PE signing fields; same CodeView |
| `win-arm64/native/Magick.Native-Q8-arm64.dll` | `0bd5fb89ae8c61b96e6d1e75f8319936085a50407638f448f9a3626f6c8c3811` | `741d39ee06029776b6b295fc418fd23a05d92c9425643c8d41db6a825d557cda` | After PE signing fields; same CodeView |

The eight release archives and `metadata.zip` match the artifacts of that run by digest and size.
The Windows build script configures `/static /Q8 /noOpenMP /linkRuntime`, and the pinned ImageMagick
commit `7f2697b5` downloads ImageMagick
[Dependencies `2026.12.05.2320`](https://github.com/ImageMagick/Dependencies/releases/tag/2026.12.05.2320).
The native notice of all three Windows archives is one file with 38 vendor source headings, and the
package notice contains it verbatim. The audited artifacts include no full PDB, linker map
or vendor inventory, so static object attribution and native redistribution obligations remain open.
[Native release](https://github.com/dlemstra/Magick.Native/releases/tag/2026.1207.1204) ·
[Native version pin](https://github.com/dlemstra/Magick.NET/blob/6ae4bd45160b9de0b6e16f7f7a30602ab452b817/src/Magick.Native/Magick.Native.version) ·
[Dependencies pin](https://github.com/ImageMagick/ImageMagick/blob/7f2697b5372ddd9ee47a8ee9ddedfa996090b07f/.github/build/shared/download-dependencies.sh)

## StreamJsonRpc license exception

Package: `pkg:nuget/StreamJsonRpc@2.25.29`. The repository owner approved using its declared MIT
license for dependency review. The approval is limited to this exact version and follows the
[enforcement rules](#license-exception-enforcement) above.

The installed NuGet package declares MIT and repository commit
`332cc170a82fa424e0b4f902ab9f9a876e827f38`. The Aspire hosting packages reference it, so the AppHost,
PostgreSQL, and Redis hosting graphs resolve it. It is not an obsolete direct application dependency
to delete from lock files.

The packaged NOTICE also lists build/test dependencies including `Xunit.Combinatorial` and
`Xunit.StaFact` with MS-PL notices. The nupkg assembly inventory contains StreamJsonRpc libraries,
resources, and its analyzers/code fixes, not those xUnit assemblies; its nuspec does not declare
those test dependencies. GitHub's repository-level mixed classification must not replace inspection
of the actual package's declared license and distribution. Preserve the upstream NOTICE when
redistributing the package.

Local exact-package evidence (SHA-256):

Local exact-package evidence (SHA-256):

| File | Digest |
| --- | --- |
| `streamjsonrpc.nuspec` | `ded76e786e0f2f58f33c9a56e06cf1d0f564a674f01947714fffaed23b0098f7` |
| `NOTICE` | `398758d9e312d3070dcb15d19fdfdc9c699635dceeedf8037c1c703405bbe19e` |

Re-review a new version's archive and notices rather than assuming the same conclusion. The
approval does not cover future versions or remove notice and redistribution obligations.

## Playwright ObjectModel dependency

`Microsoft.Playwright.TestAdapter` declares `Microsoft.TestPlatform.ObjectModel 17.3.0` as its minimum.
That archive declares `LICENSE_NET.txt`, the Microsoft .NET Library terms, which the repository's
license policy does not allow. Central transitive pinning selects `Microsoft.TestPlatform.ObjectModel
18.12.0`, whose `.nuspec` declares MIT and source revision `8c03f23cd7df6ab28c3f1e3d112dea978eae8b0c`.
Its `net8.0` asset has no dependencies and is compatible with the `net11.0` test host.
[Official package metadata](https://www.nuget.org/packages/Microsoft.TestPlatform.ObjectModel/18.12.0)

## Dependency snapshots

GitHub's automatic NuGet submission restores the first 20 project paths emitted by `find`, without
sorting, and does not discover the `.slnx` solution, so base and head can restore different subsets
of identical dependency inputs. It also cannot stage the pinned local candidate feed.

The repository Dependency Review workflow instead submits the complete committed lock graph for the
exact PR base/head SHAs with the stable `viajantes-solution-nuget` correlator. Each target is checked
out into an isolated `dependency-input` directory. The shared `dependency snapshot` engine verifies
the exact clean target revision, discovers the committed solution's projects, and requires their
lock files. It emits the locked package versions, framework-specific nodes, direct/transitive
classification, and dependency edges; malformed, missing, or unresolved graph input fails visibly.
Snapshot JSON is retained as CI evidence. This describes the committed restore graph, not a claim
that all build-time dependency inputs have been dynamically evaluated.

Both targets use one generator implementation: `.github/actions/build-sharedkernel-tool` builds
`SharedKernel.RepoConfig.Tool` from a cone sparse checkout of the SharedKernel `source-ref` that the
`dependency-snapshot-reusable.yml` caller passes (the shared-workflow SHA that moves with
`.config/sharedkernel-candidate.json` in the pin bump), with the SDK of that checkout. Only the
generator's own prerequisites are restored. No application solution is restored, and neither
target's candidate packages, release assets, or local feed are needed, so a base snapshot never
depends on packages that base once consumed. There is no fallback to a mutable branch or detector
binary.

The write-capable snapshot job runs only for same-repository PRs from non-Dependabot actors. It does
not use `pull_request_target`, repository secrets, or persisted checkout credentials. The scoped
`contents: write` token exists only in the `dependency submit --force` step. That step posts the
snapshot file unchanged to GitHub's snapshot endpoint and fails on a non-2xx response or an
`INVALID` result. A failed/canceled generation or submission job fails the required review rather
than allowing a successful aggregate. Fork and Dependabot PRs use the read-only review against
available GitHub graph data; this does not claim complete dynamic snapshot coverage for them.

The snapshot comes from this source-built engine rather than a component-detection Action, which
downloads the latest detector binary and needs restore assets/binlogs instead of reading
`packages.lock.json`. The engine adds no external package or scanner dependency. GitHub manual
submissions take precedence over automatic submissions per
[its documented deduplication](https://docs.github.com/en/rest/dependency-graph/dependency-submission).
The same repository-owned submission runs on `main` pushes and manual dispatches.

## Native distribution review

Magick.NET's notice covers statically linked native vendor components whose obligations differ from
the managed Apache-2.0 declaration. The open decision is an explicit native-component review for the
actual deployment RIDs and distribution model: required notices, corresponding source or relinking
obligations where applicable, and how releases provide them. Do not interpret LGPL as automatically
prohibiting use or the Apache package declaration as automatically satisfying every native obligation.

Retain required notices and evidence in release artifacts. The metadata exception does not replace
that distribution review. If the distribution cannot satisfy the selected policy, evaluate a reduced
native build or a different image provider in the owning library repository. Keep license and
vulnerability findings visible; never add global NOASSERTION or LGPL allowances to turn the check
green.
