# Dependency snapshot and license evidence

Owner: repository maintainers. Reviewed October 24, 2026. Re-review on package/SDK/Aspire changes
or by January 20, 2027, whichever comes first. This record does not grant general license approval.

## Contents

- [Magick.NET 15.1.2 security update](#magicknet-1512-security-update)
- [Published .970.1 candidate](#published-9701-candidate)
- [Snapshot failure and correction](#snapshot-failure-and-correction)
- [StreamJsonRpc metadata review](#streamjsonrpc-metadata-review)
- [Magick native audit](#magick-native-audit)
- [Security candidate renewal](#security-candidate-renewal)
- [Payments rebase candidate](#payments-rebase-candidate)
- [Rate-limit and reconciliation candidate renewal](#rate-limit-and-reconciliation-candidate-renewal)
- [Local resource guard candidate](#local-resource-guard-candidate)
- [Foundation and tooling candidate qualification](#foundation-and-tooling-candidate-qualification)
- [Durable maintenance scheduler candidate](#durable-maintenance-scheduler-candidate)
- [DDD standards candidate](#ddd-standards-candidate)
- [ShouldThrow message candidate](#shouldthrow-message-candidate)
- [Published testing helpers candidate](#published-testing-helpers-candidate)
- [Registration and tool rename candidate](#registration-and-tool-rename-candidate)
- [Hosted-test lease candidate](#hosted-test-lease-candidate)
- [Playwright ObjectModel dependency](#playwright-objectmodel-dependency)
- [Remaining decision](#remaining-decision)
- [Candidate that targets net11 only](#candidate-that-targets-net11-only)

## Magick.NET 15.1.2 security update

On December 8, 2026, the app owner approved the license-metadata exception for the exact
`Magick.NET-Q8-AnyCPU` `15.1.2` archive. The exception applies to clean SharedKernel candidate
`0.1.0-alpha.1074.1` at revision `48d7170804c8a839a78c6bef1d005e66cd05367d` and carries forward unchanged to
candidates `0.1.0-alpha.1182.1` at revision `2da578d7d27e5ea8d55104f80518283b0ad5adfe`, `0.1.0-alpha.1286.1` at
revision `3e591e6ea4ebc1ec1d0cbba6303d06577ce1bfed` and `0.1.0-alpha.1314.1` at revision
`4086a9e42a51e79cbe875d6c68616b1ba4cfe32e`. On December 10, 2026, the app owner confirmed these carry-forwards
and approved carrying the exception forward to later candidates while the archive and its hashes below stay unchanged.
Under that approval it carries forward to candidates `0.1.0-alpha.1349.1` at revision
`f0f3a36f2d7419e6a163be8610904394186d1dc6` and `0.1.0-alpha.1359.1` at revision
`8efb27090422214947df957b848c348e034187e3`, whose archives are unchanged.
A candidate that changes the Magick.NET version or archive needs a new approval. The exception classifies the archive's
Apache-2.0 nuspec metadata for dependency review. Native redistribution obligations remain in the
distribution audit. The existing approval for `StreamJsonRpc` `2.25.29` carries forward on its
unchanged archive.

| Verified input | SHA-256 |
| --- | --- |
| `Magick.NET-Q8-AnyCPU` `15.1.2` package | `2a212263e72a67a5ed4f97ddaf72ed12eff0437c9b6f8a749b0134b9eb8933ad` |
| `Magick.NET-Q8-AnyCPU` `15.1.2` nuspec | `c715729e171af2423794a3c319969cd434e0dd8d498826c707e846173c2edd56` |
| `Magick.NET-Q8-AnyCPU` `15.1.2` notice | `558a23e8d3dfc50d06263f571c805e02f4df62c9c7c7fd6128bf705b6777b74c` |
| `Magick.NET.Core` `15.1.2` package | `f2d1086dfd8a58088ce33bc1efc2c94878e4ecccf4972228c133fd46f5c1dd6b` |

The restored archives equal the NuGet flat-container downloads byte for byte. Both vendor packages
passed `dotnet nuget verify` with the ImageMagick Studio LLC author signature and the NuGet.org
repository signature. All 11 lock contexts resolve `15.1.2` with one content hash, and
`dotnet repo dependency verify-license-exceptions` accepts both approved packages.
`PandaBear.SharedKernel.ImageProcessing` `0.1.0-alpha.1074.1` declared `15.1.1` as its minimum, so
the central version selected `15.1.2`; candidates `0.1.0-alpha.1182.1`, `0.1.0-alpha.1286.1`, `0.1.0-alpha.1314.1`,
`0.1.0-alpha.1349.1` and `0.1.0-alpha.1359.1` are built on `15.1.2`.

The publisher release moves ImageMagick to 7.1.2-37 and names eight ImageMagick advisories fixed
since `15.1.1`: GHSA-vv46-hfqg-834x, GHSA-2f4j-mw5x-pwj5, GHSA-4245-c586-mpqr, GHSA-8gq7-vwh9-5pj8,
GHSA-fhgm-cvxq-2mrx, GHSA-mgx5-6pwr-j4wc, GHSA-qcxq-qcc7-c3v2 and GHSA-5gg9-p566-q4cg. It also
updates fontconfig, harfbuzz, libffi, liblzma, openexr and zstd.
[Publisher release](https://github.com/dlemstra/Magick.NET/releases/tag/15.1.2)

### Magick.NET-Q8-AnyCPU 15.1.2 native provenance

All eight native members changed from `15.1.1`. Each one traces to Magick.Native release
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

## Published .970.1 candidate

On November 26, 2026, the app owner approved the license-metadata exception for the exact
`Magick.NET-Q8-AnyCPU` `15.1.1` archive. The exception applies to clean SharedKernel candidate
`0.1.0-alpha.970.1` at revision `f164e9716d8c1e598cafb9dc954f884cbab4eb4f`. It classifies the archive's
Apache-2.0 nuspec metadata for dependency review. Native redistribution obligations remain in the
distribution audit. The existing approval for `StreamJsonRpc` `2.25.29` carries forward on its
unchanged archive.

| Verified input | SHA-256 |
| --- | --- |
| `Magick.NET-Q8-AnyCPU` `15.1.1` package | `0b7948aac734b12557ff0c496690a1ab62f3f16a0cf8fbe7bd3780e1ecd741c8` |
| `Magick.NET-Q8-AnyCPU` `15.1.1` nuspec | `73b4b2549e079c9208599cabe23839241d7640eb25d3a608e607a6ea78bae961` |
| `Magick.NET-Q8-AnyCPU` `15.1.1` notice | `5c264d5301136cf5e454f37e0beb78ae969245681ab0c7832f881deb3e71f103` |
| `Magick.NET.Core` `15.1.1` package | `eadde82a3fa80df7e57bd191ebc06d57d245616ccdb4e9d09e1104f1db4db931` |
| `StreamJsonRpc` `2.25.29` package | `d0f7be6b1b623df638a35371eb297aa0f7df18ff50555fc9448573e7a5c1111b` |

Both vendor packages passed signature verification. The private locked application graph passed 39
Catalog unit cases and 62 Catalog and Branding HTTP cases. Loaded managed assemblies and the
Linux x64 native library matched their exact archive members. The published SharedKernel candidate
passed Linux and Windows package consumption and NativeAOT for all 157 package hashes.
[Publisher release](https://github.com/dlemstra/Magick.NET/releases/tag/15.1.1) ·
[Published candidate validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/45862186309)

### Magick.NET-Q8-AnyCPU 15.1.1 native provenance

All eight native members changed from `15.1.0`. Each one traces to Magick.Native release
`2026.1124.1839`, built by
[run `45461873947`](https://github.com/dlemstra/Magick.Native/actions/runs/45461873947). The review
read archives, signed source metadata, hosted logs and file headers, and executed no native member.
The [FOSS compliance record](../FOSS_COMPLIANCE.md#magicknet-native-provenance) summarizes the
lineage and lists the inputs that are still pending.

| Runtime member under `runtimes/` | Packaged SHA-256 | Released binary SHA-256 | Match |
| --- | --- | --- | --- |
| `linux-x64/native/Magick.Native-Q8-x64.dll.so` | `27fd033b3cf3e8f19c4dab4cea69010a8a80097588cba0fe234246b117dee8d5` | Same | Exact bytes |
| `linux-arm64/native/Magick.Native-Q8-arm64.dll.so` | `d67bca26ff20e463da3f44329f2649505373638031ea3062c1bec6299a7a86d9` | Same | Exact bytes |
| `linux-musl-x64/native/Magick.Native-Q8-x64.dll.so` | `3e2c90719ce608966f35ea1722b20571972757dfb2def19e7c5ef971ccada524` | Same | Exact bytes |
| `linux-musl-arm64/native/Magick.Native-Q8-arm64.dll.so` | `d9196c93b8de479305f3d6afb352e8a4708ca718b408cec7fd36bcf92eebfffe` | Same | Exact bytes |
| `osx-arm64/native/Magick.Native-Q8-arm64.dll.dylib` | `95568b4fc7d64ad2532fd84773c0ef86da9f61882c673dc325e6cf6cd5689efb` | Same | Exact bytes |
| `win-x64/native/Magick.Native-Q8-x64.dll` | `9023952362d3a9eec20639b554564e11457da6eac37f9ea1354c54f4379df5fe` | `162fe771d167e7e4ca07fa09b6d0b2d230fd571a47643d57b61c375bcee8d51a` | After PE signing fields; same CodeView |
| `win-x86/native/Magick.Native-Q8-x86.dll` | `7d5939231bfc87015564abbfc2177fe128fac0c6f85120a83a37a6d71b543ee2` | `d52325c7506cf278105c951af398f2b28a58639f1a9f42d0ed205ed92c836678` | After PE signing fields; same CodeView |
| `win-arm64/native/Magick.Native-Q8-arm64.dll` | `0649ba1be6ce31d9002d82c855534b39b748488f0a385edac180753267d8b94d` | `53bc22028864c75353f8d97babd65c08d800133752e93e1d9348425b60bbe7d6` | After PE signing fields; same CodeView |

The three Windows build jobs provisioned the same 38 static libraries from ImageMagick
[Dependencies `2026.11.16.0952`](https://github.com/ImageMagick/Dependencies/releases/tag/2026.11.16.0952)
with the `/static /Q8 /noOpenMP /linkRuntime` configuration. The native notice contains the same 38
vendor source headings as the package notice. The audited artifacts include no full PDB, linker map
or vendor inventory, so static object attribution and native redistribution obligations remain open.
[Native release](https://github.com/dlemstra/Magick.Native/releases/tag/2026.1124.1839) ·
[Native version pin](https://github.com/dlemstra/Magick.NET/blob/971fff54d619b8bba4e600e6706c70f18fc5e7f6/src/Magick.Native/Magick.Native.version)

## Local resource guard candidate

Candidate `0.1.0-alpha.963.1` uses clean library revision
`9d5a1975e147989630f75e5345117462575ca3be`. The 32 refreshed locks preserve all
2,184 third-party dependency rows from `.954.1`. The approved StreamJsonRpc `2.25.29`
and Magick.NET-Q8-AnyCPU `15.1.0` archives retain their SHA-256 values. The three
StreamJsonRpc and eleven Magick lock contexts retain their versions and NuGet content hashes.
The two metadata exceptions apply to this exact candidate.
[Published candidate](https://github.com/danigutsch/PandaBear.SharedKernel/releases/tag/v0.1.0-alpha.963.1) ·
[Published platform and API validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/45772572655)

## Foundation and tooling candidate qualification

Candidate `0.1.0-alpha.954.1` uses clean library revision
`691b489eb98b4114ff5bc6e76c8899f10cca9222`. The audited lock refresh preserves the
third-party dependency graph. The approved StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU
`15.1.0` archives match the existing SHA-256 evidence. All three StreamJsonRpc and eleven
Magick locked contexts retain the same package versions and content hashes.
[Published candidate](https://github.com/danigutsch/PandaBear.SharedKernel/releases/tag/v0.1.0-alpha.954.1) ·
[Published platform validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/45709861091)

## Durable maintenance scheduler candidate

Candidate `0.1.0-alpha.927.1` uses clean library revision `b0c75f3193a352bf95fb80453008c023ca8f07c5`.
The locked application restore preserves all three StreamJsonRpc `2.25.29` contexts and all eleven
Magick.NET-Q8-AnyCPU `15.1.0` contexts from `0.1.0-alpha.860.1`, with identical package versions
and NuGet content hashes. The restored archives match their previously approved SHA-256 values.
The two license-metadata exceptions remain bound to this candidate's version and clean revision.
Native redistribution remains under the [application compliance policy](../FOSS_COMPLIANCE.md).
[SharedKernel candidate validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/45663147899)

## Published testing helpers candidate

Candidate `0.1.0-alpha.795.1` at library revision
`b9bbffe72f8c0899eed6606a229e4bf451344fa4` carries the approved exceptions for StreamJsonRpc
`2.25.29` and Magick.NET-Q8-AnyCPU `15.1.0`. Both package archives match their previously
approved SHA-256 values, and all three StreamJsonRpc and 11 Magick locked contexts
retain their existing package versions and content hashes. The candidate's 143 package hashes
match both published platform consumption records.
[Published candidate validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/45229639704)

## Registration and tool rename candidate

The preview approval pins `0.1.0-alpha.774.1` at library revision
`3c5e0df4ef801809449ea47372ce2c129c245acd`. The approved StreamJsonRpc `2.25.29` and
Magick.NET-Q8-AnyCPU `15.1.0` archives retain their exact hashes across three and 11 locked scopes,
respectively. Both platform consumption records match the artifact's 142 package hashes.
The version-specific exception continues to apply within the existing dependency-review policy.
[SharedKernel candidate validation](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/45171146106)

## Hosted-test lease candidate

The exact preview approval now pins `0.1.0-alpha.159.1` at library revision
`afaaa2994edd43e82cb4b3ff622cd7ef17fa0f4d` in `.config/sharedkernel-repo.json` and the candidate
manifest. The new internal `PandaBear.SharedKernel.Npgsql.Testing` package reuses existing Npgsql,
Aspire and xUnit dependencies. The StreamJsonRpc and Magick package exceptions remain unchanged.
All 78 package hashes and all 133 release-asset hashes match the immutable artifacts from
[CI run 40114059506](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/40114059506).
Linux/Windows package consumption and NativeAOT passed; published-feed staging verified the hashes.

## Playwright ObjectModel dependency

Consolidating the system tests into the hosted manifest caused Dependency Review to inspect the
existing `Microsoft.Playwright.TestAdapter` dependency on `Microsoft.TestPlatform.ObjectModel 17.3.0`.
That archive declares `LICENSE_NET.txt`, the Microsoft .NET Library terms, which the repository's
license policy does not allow. This was present in the former system-test lock file.

Central transitive pinning selects `Microsoft.TestPlatform.ObjectModel 18.12.0`. The Playwright
adapter declares 17.3.0 as its minimum. The pinned archive's `.nuspec` declares MIT and source
revision `8c03f23cd7df6ab28c3f1e3d112dea978eae8b0c`. Its `net8.0` asset has no dependencies and
is compatible with the `net11.0` test host. The license allowlist and exceptions remain unchanged.
[Official package metadata](https://www.nuget.org/packages/Microsoft.TestPlatform.ObjectModel/18.12.0)

## Snapshot failure and correction

The inspected GitHub automatic NuGet submission restores the first 20 project paths emitted by
`find`, without sorting, and does not discover the `.slnx` solution. Base and head restored different
subsets despite identical dependency inputs. The dependency comparison reported 1,134 additions and
287 removals on a documentation-only change. Rerunning the base submission did not resolve it.

The repository Dependency Review workflow submits the complete committed lock graph for the exact
PR base/head SHAs with the same stable `viajantes-solution-nuget` correlator. Each target is checked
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
generator's own prerequisites are restored. No application solution is restored, and neither target's historical candidate packages, release
assets, or local feed are needed. There is no fallback to a mutable branch, retired preview, or old
detector binary.
Retiring a prior release therefore cannot break a base snapshot merely because that base once
consumed its packages.

The write-capable snapshot job runs only for same-repository PRs from non-Dependabot actors. It does
not use `pull_request_target`, repository secrets, or persisted checkout credentials. The scoped
`contents: write` token exists only in the `dependency submit --force` step. That step posts the
snapshot file unchanged to GitHub's snapshot endpoint and fails on a non-2xx response or an
`INVALID` result. A failed/canceled generation
or submission job fails the required review rather than allowing a successful aggregate. Fork and
Dependabot PRs retain the read-only review against available GitHub graph data; this does not claim
complete dynamic snapshot coverage for them. Merge-group events retain their existing review path.

The snapshot comes from this source-built engine rather than a component-detection Action, which
downloads the latest detector binary and needs restore assets/binlogs instead of reading
`packages.lock.json`. The engine adds no external package or scanner dependency and never downloads
retired candidate artifacts. GitHub manual submissions take precedence over
automatic submissions per [its documented deduplication](https://docs.github.com/en/rest/dependency-graph/dependency-submission).
The same repository-owned submission runs on `main` pushes and manual dispatches. GitHub's managed
NuGet auto-submission still cannot stage the pinned local candidate feed; rerunning it does not fix
that missing prerequisite. Use this committed-lock submission to retain dependency graph data,
complete PR snapshots, and the required Dependency Review without historical restore coupling.

## StreamJsonRpc metadata review

Reviewed package: `pkg:nuget/StreamJsonRpc@2.25.29`. On October 21, 2026, the repository owner
explicitly approved accepting this package while consuming the current SharedKernel preview.
The owner also approved using the consumed packages' declared licenses for this preview:
StreamJsonRpc `2.25.29` declares MIT; Magick.NET-Q8-AnyCPU `15.0.0` declares Apache-2.0.
Both nuspec declarations were rechecked against the installed exact versions on October 21, 2026.
This approval is limited to candidate `1.0.0-alpha.20261021.2`, clean library revision
`f5975b60601e245bda6bb8e45559d8ce3a24a8e0`, and these two exact dependency versions.
Vulnerability checks and the moderate severity gate remain active.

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
Complete base/head snapshots still resolve false additions. No general MS-PL or NOASSERTION
allowance is granted. Only the two named package identities receive a license metadata exception.

The installed NuGet package declares MIT and repository commit
`332cc170a82fa424e0b4f902ab9f9a876e827f38`. Aspire.Hosting 13.6.4 still references it directly;
AppHost, PostgreSQL, and Redis hosting packages resolve it transitively. It is not an obsolete direct
application dependency to delete from lock files.

The packaged NOTICE also lists build/test dependencies including `Xunit.Combinatorial` and
`Xunit.StaFact` with MS-PL notices. The nupkg assembly inventory contains StreamJsonRpc libraries,
resources, and its analyzers/code fixes, not those xUnit assemblies; its nuspec does not declare
those test dependencies. GitHub's repository-level mixed classification must not replace inspection
of the actual package's declared license and distribution. Preserve the upstream NOTICE when
redistributing the package; this correction does not delete attribution obligations.

Local exact-package evidence (SHA-256):

| File | Digest |
| --- | --- |
| `streamjsonrpc.nuspec` | `ded76e786e0f2f58f33c9a56e06cf1d0f564a674f01947714fffaed23b0098f7` |
| `NOTICE` | `398758d9e312d3070dcb15d19fdfdc9c699635dceeedf8037c1c703405bbe19e` |

Sources: the package's versioned NuGet archive and
[Aspire 13.6.4 source](https://github.com/microsoft/aspire/blob/v13.6.4/src/Aspire.Hosting/Aspire.Hosting.csproj).
Re-review a new version's archive and notices rather than assuming the same conclusion. This
record preserves provenance. The preview approval does not cover future versions or remove notice
and redistribution obligations.

## Magick native audit

Exact package: `Magick.NET-Q8-AnyCPU@15.0.0`, repository commit
`79bb8700d7fe3a564f62926ab299fc2520cb2269`. Its nuspec declares Apache-2.0, but its `Notice.txt`
also covers native dependencies with LGPL notices, including GLib, libheif, liblqr, libraw, Pango,
and librsvg. The managed license alone is insufficient evidence for the complete distribution.
The owner's preview approval corrects the review classification using this exact package's
Apache-2.0 declaration. It does not resolve the native components' distribution obligations or
grant an exception to other Magick.NET package identities or future versions.

Audited the installed nupkg extracted by NuGet without executing native code. A byte-string probe
looked for `heif_context_alloc`, `g_malloc`, `rsvg_handle_new`, `libraw_init`, and `lqr_carver_new`.
Linux ELF inspection additionally checked defined dynamic symbols and `DT_NEEDED` entries.

| Runtime artifact under `runtimes/` | SHA-256 | Evidence |
| --- | --- | --- |
| `linux-x64/native/Magick.Native-Q8-x64.dll.so` | `604a949384414fece8ded77d6d9f93aadec0b79cc665d5bb7086dcc6674e59ff` | All five symbols are defined inside the ELF library; runtime-needed libraries are system libc/math/thread/resolver/loader, not separate HEIF/GLib/etc. libraries |
| `linux-arm64/native/Magick.Native-Q8-arm64.dll.so` | `42a69c012f2164fec2ce1539ccc6e63b2e1064bfe516b6d9169f85ab7fca712a` | All five sampled symbol strings present; linkage not separately verified |
| `linux-musl-x64/native/Magick.Native-Q8-x64.dll.so` | `0c854669df8dc30975c2e13435dbe17f010beaaf71cb23ed328c944be448c626` | All five sampled symbol strings present; linkage not separately verified |
| `osx-arm64/native/Magick.Native-Q8-arm64.dll.dylib` | `6a6d52a85784ca710fdc473adadd5cd87d0c6664ffcdf4ad840233ded45f4295` | All five sampled symbol strings present; linkage not separately verified |
| `win-x64/native/Magick.Native-Q8-x64.dll` | `8e317b3eca8bb01119b7436908da9de5bc9d8466dba866e54db646fb525d45e7` | Sampled strings absent; this is not evidence those dependencies or obligations are absent |
| `win-arm64/native/Magick.Native-Q8-arm64.dll` | `f1cb00830672bb4755e5b1147f1a93962d1c6f31acf6e78640a4592a09f589b8` | Same limitation as Windows x64 |
| `win-x86/native/Magick.Native-Q8-x86.dll` | `aca548de9a54645577043c9f3e66153c21b5a6043c5202c16b2e90482cf3da19` | Same limitation as Windows x64 |

Evidence hashes: nuspec `63e1eb3796c8cfe8e068d05976343466f4fd106826a76b47e3aa8a1eb71c7919`;
Notice.txt `a08ce0f18e36f83c971ab35a7504523fa25a797e99eec57e67c96ab4648b1409`.
The binary probes are technical inclusion evidence, not a legal compliance determination or an
exhaustive dependency inventory. Windows and non-x64 linkage need platform-appropriate inspection.

## Security candidate renewal

Status: **owner-approved October 23, 2026** for candidate `0.1.0-alpha.70.1`, clean library
revision `ef0dd0a67b8982dfdf0cb8f5e23224c397971a5b`. The owner explicitly renewed the same two
metadata exceptions for StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0`, preserving all
existing gates. Earlier approvals for `1.0.0-alpha.20261021.2` and retired
`1.2.0-alpha.20261023.1` remain historical evidence; this renewal applies only to the newly named
fresh candidate. Retired release artifacts must not be consumed again.

Rechecked the installed exact archives, nuspec declarations, and notices against the recorded audit.
StreamJsonRpc `2.25.29` still declares MIT; Magick.NET-Q8-AnyCPU `15.0.0` still declares Apache-2.0.
All 8 StreamJsonRpc and 14 Magick package entries across the tracked lock graph retain the exact
version, content hash, and dependency edges from application base `7a6be4ec`. The four previously
recorded nuspec/notice SHA-256 values above match. Archive SHA-256 values are:

| Package archive | SHA-256 |
| --- | --- |
| `StreamJsonRpc.2.25.29.nupkg` | `d0f7be6b1b623df638a35371eb297aa0f7df18ff50555fc9448573e7a5c1111b` |
| `Magick.NET-Q8-AnyCPU.15.0.0.nupkg` | `7ed7338e11721c0a11ab9480c5e00bb119b5b0ac59c994fa2cc553df21662cf5` |

The renewal changes only the exact candidate version/revision boundary. It retains the
same two package identities and exact versions, every-lock-entry verification, missing-package
failure, moderate vulnerability threshold, and both license/vulnerability checks. It grants no
NOASSERTION, MS-PL, LGPL, other package, future version, stable release, or native redistribution
approval. The Magick native inclusion evidence and unresolved distribution obligations above remain.

NuGet distinguishes the signed package archive hash from its unsigned content hash. The lock-file
content hash is compared with the same previous locked graph, rather than incorrectly comparing it
with the whole signed ZIP SHA-512; see
[NuGet's content-hash implementation](https://github.com/NuGet/NuGet.Client/blob/dev/src/NuGet.Core/NuGet.Packaging/PackageArchiveReader.cs).

## Payments rebase candidate

Prepared candidate `0.1.0-alpha.94.1` uses clean library revision
`d08008cd3e8901c304377edcc4683de7c3a85ecb`. It combines the accepted security changes with merged
request-binding defaults, assertion helpers and the shared snapshot generator. Linux/Windows package
consumption and NativeAOT passed in the exact-source CI run. All 74 archive hashes were verified.

Comparison of the complete external package version/content-hash sets against application base
`f460444b` found no additions or removals. The prepared workflow still permits only the same exact
StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category,
vulnerability threshold or native distribution gate was relaxed. On October 23, 2026, the owner
authorized GitHub prerelease distribution and renewed these unchanged exact-package exceptions
for this candidate. Publication remains conditional on successful application validation; registry
publication and the native distribution obligations remain outside this approval.

## Rate-limit and reconciliation candidate renewal

On October 24, 2026, the owner approved unchanged GitHub prerelease
`0.1.0-alpha.112.1`, clean library revision
`e4d13f63ff872a86478a16e5a3c3ce1ecba0fcb1`, and renewed the same exact
StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions
for this candidate. The 8 StreamJsonRpc and 14 Magick lock entries retain their
versions, content hashes, and dependency edges compared with application main
`f2337a26`. Both archive SHA-256 hashes match the recorded evidence above.

Producer run `40039601794` passed API validation and Linux/Windows packed
consumption, including NativeAOT. The application Release build passed without
warnings or errors. The owner requested no application test rerun after the merge;
this build evidence does not claim a new full isolated compatibility run.

The workflow remains bounded to this exact clean candidate and the same two
package versions. Vulnerability and forbidden-license gates remain enabled.
NuGet publication, future candidates, stable promotion, and native distribution
approval remain excluded; the native obligations described above are unchanged.

## DDD standards candidate

Candidate `0.1.0-alpha.133.1` uses clean library revision
`078adf2b2b158f38a211f48274af548d12a85752`. It adds the domain encapsulation analyzers and code fix,
the opt-in assertion `userMessage` rule, packaged repository tooling and the other library changes
merged since `0.1.0-alpha.112.1`. Linux/Windows package consumption and NativeAOT passed in the
exact-source CI run. All 77 archive hashes were verified.

Comparison of the complete external package version/content-hash sets across all 61 lock files
against application main `a92f03fb` (candidate `0.1.0-alpha.112.1`) found no additions or removals;
both sets hold the same 283 entries. The workflow still permits only the same exact StreamJsonRpc `2.25.29` and
Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability threshold or
native distribution gate was relaxed. On October 24, 2026, the owner authorized GitHub prerelease
distribution and renewed these unchanged exact-package exceptions for this candidate. Publication
remains conditional on successful application validation; registry publication and the native
distribution obligations remain outside this approval.

## ShouldThrow message candidate

Candidate `0.1.0-alpha.144.1` uses clean library revision
`ee4126348011b2ddf60d3e580428867689c412dd`. It gives `ShouldThrow<T>` a `userMessage` overload,
removes its `paramName` overloads, moves candidate staging to `sharedkernel-ci stage-candidate`, and
includes the other library changes merged since `0.1.0-alpha.133.1`. Linux/Windows package
consumption and NativeAOT passed in the exact-source CI run. All 77 archive hashes were verified.

Comparison of the complete external package version/content-hash sets across all 61 lock files
against application main `c93781a4` (candidate `0.1.0-alpha.133.1`) found no additions or removals;
both sets hold the same 283 entries. The workflow still permits only the same exact StreamJsonRpc
`2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability
threshold or native distribution gate was relaxed. On October 24, 2026, the owner authorized GitHub
prerelease distribution and renewed these unchanged exact-package exceptions for this candidate.
Registry publication and the native distribution obligations remain outside this approval.

## Explicit messaging default candidate

Candidate `0.1.0-alpha.159.1` uses clean library revision
`afaaa2994edd43e82cb4b3ff622cd7ef17fa0f4d`. It requires an explicit default for co-hosted outboxes and
inbox stores, adds the `PandaBear.SharedKernel.Npgsql.Testing` package, and includes the other library
changes merged since `0.1.0-alpha.144.1`. Linux/Windows package consumption and NativeAOT passed in the
exact-source CI run. All 78 archive hashes were verified against the CI artifacts and the GitHub
prerelease manifest.

Comparison of the complete external package version/content-hash sets across all 61 lock files
against application main `e2f3c6e1` (candidate `0.1.0-alpha.144.1`) found no additions or removals;
both sets hold the same 283 entries. The workflow still permits only the same exact StreamJsonRpc
`2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability
threshold or native distribution gate was relaxed. On October 24, 2026, the owner approved these
unchanged exact-package exceptions for this candidate. Registry publication and the native
distribution obligations remain outside this approval.

## OpenAPI restore candidate

Candidate `0.1.0-alpha.161.1` uses clean library revision
`b40822b58c9f6c1797dbea6de1e2a12319906b5b`. It differs from `0.1.0-alpha.159.1` only in restoring and
building the projects of a slice's OpenAPI targets during `sharedkernel-ci run`. Linux/Windows package
consumption and NativeAOT passed in the exact-source CI run `40123246622`. All 78 archive hashes were
verified. Against application main, the external package version/content-hash set adds nothing; the 57
lock files hold 282 entries, and the only removal is `Microsoft.Extensions.TimeProvider.Testing` `10.11.0`,
whose sole user was the deleted local repository tool's test project. The workflow still permits only
the same exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability
threshold or native distribution gate was relaxed. On October 24, 2026, the owner renewed these
unchanged exact-package exceptions for this candidate. Registry publication and the native
distribution obligations remain outside this approval.

## Bounded retry and named bearer scheme candidate

Candidate `0.1.0-alpha.167.1` uses clean library revision
`301f7fcce859e4bb5237b2e4a9abaefc71b4b90a`. It adds bounded transport retry with a poison state, the
envelope-publisher generator fix for assemblies that both produce and consume, and named exact-audience bearer
schemes, and otherwise matches `0.1.0-alpha.161.1`. Linux/Windows package consumption and NativeAOT passed in
the exact-source CI run
[40172425545](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/40172425545). All 78 archive
hashes were verified against the CI artifacts and the GitHub prerelease manifest.

Against application main `a756abb3` (candidate `0.1.0-alpha.161.1`), the external package
version/content-hash set across all lock files adds and removes nothing. The workflow still permits only the
same exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category,
vulnerability threshold or native distribution gate was relaxed. On October 25, 2026, the owner renewed these
unchanged exact-package exceptions for this candidate. Registry publication and the native distribution
obligations remain outside this approval.

## Repository tooling wave 3 candidate

Candidate `0.1.0-alpha.169.1` uses clean library revision
`72625116fe443f123bf07f64c02aeb20c1456efd`. It adds the `sharedkernel-repo` content checks, label sync and dev
container validation, `sharedkernel-ci run-mutation-tests`, and the new `PandaBear.SharedKernel.K6.Tool`
package, and otherwise matches `0.1.0-alpha.167.1`. Linux/Windows package consumption and NativeAOT passed in
the exact-source CI run
[40174979248](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/40174979248). All 79 archive
hashes were verified against the CI artifacts when the candidate was staged.

Against application main `b4d234ea` (candidate `0.1.0-alpha.167.1`), the external package
version/content-hash set across all lock files adds and removes nothing (283 entries); removing the local
performance tool and its test project removed no external package. The workflow still permits only the same
exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category,
vulnerability threshold or native distribution gate was relaxed. On October 25, 2026, the owner renewed these
unchanged exact-package exceptions for this candidate. Registry publication and the native distribution
obligations remain outside this approval.

## Remaining decision

Keep current versions and library behavior unchanged while resolving distribution obligations.
The recommended next decision is an explicit native-component review for the actual deployment
RIDs and distribution model: required notices, corresponding source/relinking obligations where
applicable, and how releases provide them. Do not interpret LGPL as automatically prohibiting use
or the Apache package declaration as automatically satisfying every native obligation.

Retain required notices/evidence in release artifacts. The preview metadata exception does not
replace that distribution review. If the distribution cannot satisfy the selected
policy, evaluate a reduced native build or a different image provider with the owning library
repository separately; this application PR does not change SharedKernel implementations.

A zero dependency delta after full snapshots means this docs PR introduces no package change. It
does not approve existing Magick.NET distribution or remove the need for the native review. Keep
license and vulnerability findings visible; never add global NOASSERTION or LGPL allowances to
turn the check green.

## Hosted-test support candidate — 2026-10-24

The local candidate `0.1.0-alpha.local.hosted.20261024.3` at
`46f58093464ef6893a46417b32e9cf5fa91bc1f6` adds the MIT-licensed
`PandaBear.SharedKernel.Npgsql.Testing` package. Its Npgsql, Aspire and xUnit dependencies are
already used by the consuming hosted tests. The exact candidate version and library revision
remain bound in the dependency-review workflow. Existing external-package exceptions are unchanged;
vulnerability and license review remain enabled. The candidate is prepared locally and has not
been published as a GitHub release.

## Management Branding client removal candidate

Candidate `0.1.0-alpha.171.1` uses clean library revision
`753f94c9a8dfd09084cb3b0e6d49739c0a16cac1`. It removes the unused management Branding client
and otherwise matches `0.1.0-alpha.169.1`. Linux/Windows package consumption passed in the exact-source
CI run [40179021750](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/40179021750). All 79
archive hashes were verified against the CI artifacts and the GitHub prerelease manifest.

Against application main `0d81d43b` (candidate `0.1.0-alpha.169.1`), the external package version/content-hash
set across all lock files adds nothing and removes 20 entries, the dependency chain of the removed client
(Polly, `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.ServiceDiscovery` and related
packages). The workflow still permits only the same exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU
`15.0.0` metadata exceptions; no license category, vulnerability threshold or native distribution gate was
relaxed. On October 25, 2026, the owner renewed these unchanged exact-package exceptions for this candidate.
Registry publication and the native distribution obligations remain outside this approval.

## Test selection, Aspire K6 hosting and volume cleanup candidate

Candidate `0.1.0-alpha.187.1` uses clean library revision
`12864e0bc2a490d5343f5a11ff7876919ea6c190`. It adds the `run --exclude-trait` option, `selection.testPaths`, the
shared PostgreSQL test server, anonymous volumes for isolated ClamAV and SeaweedFS instances, and the MIT-licensed
`PandaBear.SharedKernel.Aspire.Hosting.K6` package. All 80 archive hashes were verified against the CI artifacts of
run [40247466553](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/40247466553) and the GitHub
prerelease manifest.

Against application main `ab05b1da3` (candidate `0.1.0-alpha.171.1`), the external package version/content-hash set
across all lock files adds nothing and removes nothing. The workflow still permits only the same exact StreamJsonRpc
`2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability threshold or
native distribution gate was relaxed. Registry publication and the native distribution obligations remain outside
this approval.

## OpenAPI environment preservation candidate

Candidate `0.1.0-alpha.210.1` uses clean library revision
`768d4c3994ff6a88dbdd25ab713e13f72e762fad`. It adds the optional `openApi[].preserveEnvironment` setting of
`sharedkernel-ci`, which rejects credential-like, loader and runtime-hook variable names, and the k6 container run
directory and log files. All 80 archive hashes were verified against the CI artifacts of
run [40315305723](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/40315305723) and the GitHub
prerelease manifest.

Against application main `2b2ec86d3` (candidate `0.1.0-alpha.209.1`), the external package version/content-hash set
across all lock files adds nothing and removes nothing. The workflow still permits only the same exact StreamJsonRpc
`2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability threshold or
native distribution gate was relaxed. Registry publication and the native distribution obligations remain outside
this approval.

## AspNetCore split candidate

Candidate `0.1.0-alpha.511.1` uses clean library revision `2fa85f6ddc03e0ad854c5b34f5c3628f1ef67e54`. It splits
`PandaBear.SharedKernel.AspNetCore` into a core, `AspNetCore.Authentication`, `AspNetCore.RateLimiting`,
`AspNetCore.Seo` and `Idempotency.AspNetCore`, and adds the Testing.Http success assertions, versioned REST helpers and
the other changes merged since `0.1.0-alpha.461.1`. All 103 package hashes were verified by `stage-candidate` against the
pin, which is the unedited `candidate.json` of CI run
[42700134714](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/42700134714) and the GitHub prerelease.
The pin records NativeAOT and stable promotion as `pending`.

Against application main `9613b3ff` (candidate `0.1.0-alpha.461.1`), the external package version set across all lock
files adds nothing and removes nothing; only the first-party `PandaBear.SharedKernel.AspNetCore.Authentication`,
`.RateLimiting`, `.Seo` and `Idempotency.AspNetCore` packages are new, and JwtBearer stays only in the Authentication
package. The workflow still permits only the same exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0`
metadata exceptions; no license category, vulnerability threshold or native distribution gate was relaxed.

## Coverage gate and ordered blocks candidate

Candidate `0.1.0-alpha.521.1` uses clean library revision `e65cb83570dbb331e871f5a2264a801822c19fe6`. It makes the
coverage gate ignore compiler-generated methods, adds ordered document blocks and the `ProblemDetailsOptions`
documentation, and adds the sandbox settings and packages updates commands of the tools, on top of `0.1.0-alpha.511.1`.
All 103 package hashes were verified by `stage-candidate` against the pin, which is the unedited `candidate.json` of CI
run [42892764135](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/42892764135) and the GitHub
prerelease. The pin records Linux/Windows package consumption, NativeAOT and stable promotion as `pending`.

Against the `0.1.0-alpha.511.1` branch of this repository, the external package version and content-hash set across all
lock files (2641 file, framework and package entries) adds nothing and removes nothing, and no lock file was added or
removed. `global.json` and the SharedKernel `action-pins.json` are unchanged between the two library revisions. The
workflow still permits only the same exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata
exceptions; no license category, vulnerability threshold or native distribution gate was relaxed. The preview approval in
`.config/sharedkernel-repo.json` now names this exact version and revision.

## Aspire security candidate

Candidate `0.1.0-alpha.530.1` uses clean library revision `b943f5ed8c1e0b8f645f8e8b2ad4df421aa11696`. It adds
`EditSession` to the Blazor package, makes the unhandled-exception handler answer a client that accepts only HTML with the
problem body, and moves Aspire to 13.6.5, on top of `0.1.0-alpha.521.1`. All 103 package hashes were verified by
`stage-candidate` against the pin, which is the unedited `candidate.json` of CI run
[43055566816](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/43055566816) and the GitHub prerelease. The
pin records Linux/Windows package consumption, NativeAOT and stable promotion as `pending`.

This repository's main CI failed restore audit on Aspire 13.6.4: NU1903 for `Aspire.Hosting` and `Aspire.Hosting.AppHost`
(CVE-2026-120006, GHSA-f7vh-h5g3-7jrh) and NU1904 for `Aspire.Dashboard.Sdk.linux-x64` (CVE-2026-118740,
GHSA-4g86-54fm-h9h8). Both advisories are fixed in 13.6.5 and the candidate requires it, so the `Aspire.*` packages, the
`Aspire.AppHost.Sdk` in `global.json` and the `aspire.cli` tool moved to 13.6.5. 13.6.5 raises the floors of
`Microsoft.Extensions.*` and `Microsoft.EntityFrameworkCore.Relational` to 10.0.14, so those pins moved too. No
`NuGetAuditSuppress` was added and the audit mode and level are unchanged.

Against the `0.1.0-alpha.521.1` state of this repository, the set of external package ids across all lock files is
identical and no lock file was added or removed; only versions move: the `Aspire.*` family from 13.6.4 to 13.6.5 and the
`Microsoft.Extensions.*`, EF Core and related packages from 10.0.12 or 10.0.13 to 10.0.14. A vulnerability scan of the
solution including transitive packages reports nothing. The workflow still permits only the same exact StreamJsonRpc
`2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability threshold or native
distribution gate was relaxed. The SharedKernel `action-pins.json` is unchanged between the two library revisions, and
`global.json` differs only in its `Aspire.AppHost.Sdk`. The preview approval in `.config/sharedkernel-repo.json` now names
this exact version and revision.

## Public-site building blocks candidate

Candidate `0.1.0-alpha.541.1` uses clean library revision `324f99162a3249f628c33f87088136415af989d9`. On top of
`0.1.0-alpha.530.1` it adds the public-site building blocks, BFF token management and system-test infrastructure, image
format and animation probing with PNG encoding, and raises the ASP.NET Core floors to 10.0.14. All 112 package hashes were
verified by `stage-candidate` against the pin, which is the unedited `candidate.json` of CI run
[43628733143](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/43628733143) and the GitHub prerelease. The
pin records Linux/Windows package consumption, the API baseline comparison and stable promotion as `pending`.

The candidate requires `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.OpenApi`,
`Microsoft.AspNetCore.Mvc.Testing` and `Microsoft.AspNetCore.TestHost` 10.0.14 (NU1109 otherwise), so the remaining
10.0.13 ASP.NET Core and EF Core pins moved to the same 10.0.14 servicing release. No `NuGetAuditSuppress` was added and
the audit mode and level are unchanged.

Against the `0.1.0-alpha.530.1` state of this repository, the lock files add no external package id; they add the
first-party `AspNetCore.Authentication.Bff`, `AspNetCore.Localization`, `Aspire.Hosting`, `Blazor.Site`,
`EntityFrameworkCore.Npgsql`, `ServiceDefaults` and `UploadSanitizing` SharedKernel packages and remove
`Duende.AccessTokenManagement`, `Duende.AccessTokenManagement.OpenIdConnect`, `Duende.IdentityModel` and
`Microsoft.Extensions.Caching.Hybrid`, which the SharedKernel BFF token management replaces. No lock file was added or
removed. A vulnerability scan of the solution including transitive packages reports nothing. The workflow still permits
only the same exact StreamJsonRpc `2.25.29` and Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category,
vulnerability threshold or native distribution gate was relaxed. The SharedKernel `action-pins.json` and `global.json` are
unchanged between the two library revisions. The preview approval in `.config/sharedkernel-repo.json` now names this exact
version and revision.

## Shared test doubles candidate

Candidate `0.1.0-alpha.547.1` uses clean library revision `cd5a2da6c4e7de4d21ff8ebd430f5b1731cd7965`. On top of
`0.1.0-alpha.541.1` it adds the shared object-store, malware-scanner, HTTP-handler, form-file and stream test doubles, the
`prune-prereleases` command of the SharedKernel CI tool, and a shorter default local candidate version. All 114 package
hashes were verified by `stage-candidate` against the pin, which is the unedited `candidate.json` of CI run
[43635924026](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/43635924026) and the GitHub prerelease. The
pin records Linux/Windows package consumption, the API baseline comparison and stable promotion as `pending`.

Against the `0.1.0-alpha.541.1` state of this repository, the lock files add no external package id; they add the
first-party `Testing.MalwareScanning` and `Testing.ObjectStorage` SharedKernel packages, and `Testing.Http` to the public
web tests. No package was removed and no lock file was added or removed. A vulnerability scan of the solution including
transitive packages reports nothing. The workflow still permits only the same exact StreamJsonRpc `2.25.29` and
Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability threshold or native distribution
gate was relaxed. The SharedKernel `action-pins.json` and `global.json` are unchanged between the two library revisions;
the only workflow change in between is the new manually dispatched `prune-prereleases.yml`, which this repository does not
call. The preview approval in `.config/sharedkernel-repo.json` now names this exact version and revision.

## Test method name casing candidate

Candidate `0.1.0-alpha.557.1` uses clean library revision `4e3c3bbd36b84d48082027ed395f3d02d3680850`. On top of
`0.1.0-alpha.547.1` it makes SKTEST002 require the canonical casing of listed acronyms and type names in test method names,
adds the SKTEST021 warning for malformed repository-defined segments, and makes the CI tool report a parse error for a
non-numeric `--timeout-minutes` or `--advisory`. All 114 package hashes were verified by `stage-candidate` against the pin,
which is the unedited `candidate.json` of CI run
[43693831933](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/43693831933) and the GitHub prerelease. The
pin records Linux/Windows package consumption, the API baseline comparison and stable promotion as `pending`.

Against the `0.1.0-alpha.547.1` state of this repository, the lock files change only SharedKernel package versions and
hashes: no package id was added or removed and no external package version changed. A vulnerability scan of the solution
including transitive packages reports nothing. The workflow still permits only the same exact StreamJsonRpc `2.25.29` and
Magick.NET-Q8-AnyCPU `15.0.0` metadata exceptions; no license category, vulnerability threshold or native distribution
gate was relaxed. The SharedKernel `.github` directory and `global.json` are unchanged between the two library revisions.
The preview approval in `.config/sharedkernel-repo.json` now names this exact version and revision.

## Security release and tool engine candidate

Candidate `0.1.0-alpha.649.1` uses clean library revision `db8fd3fcec1c362e8741c59ef441596e9499a7c3`. On top of
`0.1.0-alpha.557.1` it moves to the .NET 10.0.15 security release and SDK 10.0.404, moves the tool engines from
`tools/Shared` into `src` libraries, and adds the SharedKernel changes listed in
[SharedKernel consumption](../sharedkernel/development.md). All 132 package hashes were verified by `stage-candidate` against
the pin, which is the unedited `candidate.json` of CI run
[44121623166](https://github.com/danigutsch/PandaBear.SharedKernel/actions/runs/44121623166) and the GitHub prerelease. The
pin records Linux/Windows package consumption, the API baseline comparison and stable promotion as `pending`.

The candidate's packages require newer external versions than this repository pinned, which NuGet reports as NU1109
downgrades. The central versions move to the .NET 10.0.15 packages, OpenTelemetry 1.21.0 (its two beta instrumentations to
1.21.0-beta.1), Microsoft.OpenApi 2.13.0, Playwright 1.64.1, xunit.v3.mtp-v2 4.0.3, AWSSDK.S3 4.0.104.12 and
Magick.NET-Q8-AnyCPU 15.1.0, the versions SharedKernel's own central package file uses at that revision.
`Microsoft.Extensions.Configuration.EnvironmentVariables` gains a central 10.0.15 pin: `Aspire.Npgsql` requests 10.0.14, which
the lock-exempt infrastructure projects would otherwise resolve while every locked project resolves 10.0.15. Against the
`0.1.0-alpha.557.1` state of this repository, the lock files change 98 external package versions, all upgrades, and add one
package id, `System.Diagnostics.DiagnosticSource` 11.0.0 (MIT, with a `net10.0` asset), which `OpenTelemetry.Api` 1.21.0
requires and SharedKernel's locks already resolve. No package was removed and no lock file was added or removed. A
vulnerability scan of the solution including transitive packages reports nothing. The SharedKernel `action-pins.json` is
unchanged between the two library revisions; its reusable workflows change only their sparse checkout to `src` and `tools`.
The preview approval in `.config/sharedkernel-repo.json` now names this exact version and revision.

On November 17, 2026, the repository owner approved the declared Apache-2.0 license of Magick.NET-Q8-AnyCPU `15.1.0`, which
replaces `15.0.0` in the package exception because the candidate's packages require it. The StreamJsonRpc `2.25.29` exception
is unchanged. The approval is limited to candidate `0.1.0-alpha.649.1` at clean revision
`db8fd3fcec1c362e8741c59ef441596e9499a7c3` and this exact version. It retains every-lock-entry verification, missing-package
failure and the moderate vulnerability threshold, and grants no NOASSERTION, MS-PL, LGPL, other package, future version,
stable release, or native redistribution approval.

### Magick.NET-Q8-AnyCPU 15.1.0 native audit

The same static audit as for `15.0.0` above, on the installed `Magick.NET-Q8-AnyCPU@15.1.0` without executing native code.
The nuspec still declares Apache-2.0 and depends on `Magick.NET.Core` 15.1.0. `Notice.txt` lists the same native components
with the same license texts; only their versions moved (ImageMagick 7.1.2-35, aom 3.15.2, brotli 1.2.1, freetype 2.15.0,
fribidi 1.0.18, harfbuzz 15.0.0, libheif 1.23.7, libjpeg-turbo 3.2.1, libraw 0.22.3, libzip 1.12.1 and openh264 2.7.0) and
libzip's copyright year changed. It keeps the 67 GNU Lesser General Public License mentions. The package adds a
`linux-musl-arm64` runtime.

| Runtime artifact under `runtimes/` | SHA-256 | Evidence |
| --- | --- | --- |
| `linux-x64/native/Magick.Native-Q8-x64.dll.so` | `b60c277cfd305efa7cf23f3c054cf559f9567a2b21b9107cf228ed6cdc21956c` | All five symbols are defined inside the ELF library; runtime-needed libraries are system libc/math/thread/resolver/loader |
| `linux-arm64/native/Magick.Native-Q8-arm64.dll.so` | `9c73309dddd16cd75452f9e2835c8e416e8f01f26ca96977921916c6d710fba9` | All five sampled symbol strings present; linkage not separately verified |
| `linux-musl-x64/native/Magick.Native-Q8-x64.dll.so` | `d4440d5aebe8ad6ef951439121d93b5012b80a063bcc1552306dbd46506ec9cf` | All five sampled symbol strings present; linkage not separately verified |
| `linux-musl-arm64/native/Magick.Native-Q8-arm64.dll.so` | `9d85e5da03db930de7f4187e5a162e93272c38fe52bbed5386df9f48aae556c1` | All five sampled symbol strings present; linkage not separately verified |
| `osx-arm64/native/Magick.Native-Q8-arm64.dll.dylib` | `1f5f75f17157d55403228d913caf6100e6550e5f8643a2b497fabddb63ddfd51` | All five sampled symbol strings present; linkage not separately verified |
| `win-x64/native/Magick.Native-Q8-x64.dll` | `be0646326c15206e57c86542896278451126254dd7bf946084ac8b4199890d6a` | Sampled strings absent; this is not evidence those dependencies or obligations are absent |
| `win-arm64/native/Magick.Native-Q8-arm64.dll` | `2624208e4fb242ececb941e456f604d819f289c9e9543c63db31b7ea744584f6` | Same limitation as Windows x64 |
| `win-x86/native/Magick.Native-Q8-x86.dll` | `37250cf890413e5174d9b395686a69c5d64f9ccad249eb48609d7d5465206e08` | Same limitation as Windows x64 |

Evidence hashes: package archive `32cea3cc74c2f104b1410ed8d62c4c6ab799bb90c22b3fddd09ab4c70247a33a`; nuspec
`30265d8dd1c0b0805d3500a0d9c2aeb051f14949ecc1390faa00939474eb1586`; Notice.txt
`d66c427812efbf0fccb98957e47dde3fc47b41b991cb79e7b5f11d5a76185efe`. As for `15.0.0`, the probes are technical inclusion
evidence, not a legal compliance determination, and the native components' distribution obligations remain unresolved.

## Candidate that targets net11 only

Candidate `0.1.0-alpha.653.1` uses clean library revision `d1a0676a24a8c0fbe876cf0986bf9db378c6377d` (the SharedKernel change
"target .NET 11 only"). On top of `0.1.0-alpha.649.1` its packages target `net11.0` only, so this repository moves to
`net11.0` and SDK 11.0.100, which `stage-candidate` requires to equal SharedKernel's. All 132 package hashes were verified
by `stage-candidate` against the pin, which is the unedited `candidate.json` of the candidate. The action pin manifest
(`.github/action-pins.json`) and the reusable workflows are unchanged between the two revisions, except that the shared
`setup-dotnet-tool` action also installs the runtime of an older repository framework. The preview approval in
`.config/sharedkernel-repo.json` names this exact version and revision. The Magick.NET-Q8-AnyCPU `15.1.0` and StreamJsonRpc
`2.25.29` exceptions are unchanged, and so are their approvals and the native audit above.

The candidate's packages require newer external versions than this repository pinned, which NuGet reports as NU1109
downgrades. Following SharedKernel's rule that a package keeps an older major when that works and nothing requires the newer
one, the central versions move as follows:

- ASP.NET Core packages `Microsoft.AspNetCore.Authentication.JwtBearer`, `Mvc.Testing`, `TestHost` (the candidate's
  `AspNetCore.Authentication` and `Testing.*` packages require 11.0.0), `OpenApi` and `Extensions.ApiDescription.Server`
  (`Microsoft.AspNetCore.OpenApi` 11 pairs with `Microsoft.OpenApi` 3.11.0, which the candidate's OpenApi package requires),
  and `Components.QuickGrid`, aligned to the 11.0.0 ASP.NET Core line although 10.0.15 restored.
- `Microsoft.Extensions.*` `DependencyInjection`, `Diagnostics`, `Diagnostics.HealthChecks`, `Hosting`,
  `Logging.Configuration`, `Options.ConfigurationExtensions`, `Configuration.EnvironmentVariables`, `Compliance.*`,
  `Telemetry`, `Http.Resilience` and `ServiceDiscovery` to 11.0.0.
- Roslyn to 5.12.0, `Microsoft.Build.Framework` and `Microsoft.NET.StringTools` to 18.12.2, and bUnit to 2.15.2 (bUnit 2.11.3
  resolved ASP.NET Core 11.0.0-rc.1 packages for `net11.0`; 2.15.2 is the version SharedKernel uses and leaves no
  prerelease in any lock file).
- The Entity Framework family (EF Core 10.0.15, Npgsql 10.0.3 and its EF provider 10.0.3, the data protection and Sqlite
  packages) and `dotnet-ef` stay on the EF Core 10 line.
- The direct references to `Microsoft.Extensions.Options`, `Logging.Abstractions`, `Hosting.Abstractions` and
  `DependencyInjection.Abstractions` and their central entries are removed: `Microsoft.NETCore.App` 11 contains these
  packages, and restore reports the references as NU1510.

Against the `0.1.0-alpha.649.1` state, the lock files change 82 external package ids, all upgrades. They add two package ids,
`Microsoft.AspNetCore.WebUtilities` 11.0.0 and `Microsoft.Net.Http.Headers` 11.0.0 (Microsoft, MIT; the nuspec of each
declares the MIT expression), which the shared framework supplied before. They remove 13 ids that the shared framework now
contains or that no resolved package requires: the `Microsoft.Extensions` abstractions and `Primitives` packages,
`System.ComponentModel.Annotations`, `System.Diagnostics.DiagnosticSource`, `System.Reflection.TypeExtensions` and
`System.ValueTuple`. Lock files now hold the `net11.0` section.

## Shared website capabilities candidate

For candidate `0.1.0-alpha.716.1` at clean revision `4f1b0325c9073a36103b21301dd80f55cbeaf314`,
the repository owner approved carrying forward the license-metadata exceptions for StreamJsonRpc
`2.25.29` (MIT) and Magick.NET-Q8-AnyCPU `15.1.0` (Apache-2.0). Every resolved lock entry for
each package has the same content hash as the previous candidate. The approval applies to these
two versions and this candidate only. The native redistribution review remains open.

## BFF cache concurrency candidate

On November 22, 2026, the repository owner approved carrying forward the two existing license-metadata exceptions
for backlog preview adoptions with unchanged third-party package versions and content hashes. The approval in
`.config/sharedkernel-repo.json` for this adoption is bound to version `0.1.0-alpha.719.1` and clean library revision
`0567a3ce1101ba19758082a597cd60b26ee6502f`.

Compared with the previous pin, every tracked lock entry for StreamJsonRpc `2.25.29` (3 entries) and
Magick.NET-Q8-AnyCPU `15.1.0` (11 entries) has the same NuGet content hash in the same project and framework.
The exceptions retain the reviewed MIT and Apache-2.0 metadata, respectively. The native redistribution review remains open.
Record the same package version and hash comparison against the last approved pin for each later backlog preview.

## Portable Admin transaction locks candidate

Candidate `0.1.0-alpha.727.1` uses clean library revision `3f3122727c6c4e9627e3e34b9e3c433e4b316932`.
Compared with `0.1.0-alpha.719.1`, all three StreamJsonRpc `2.25.29` lock entries and all eleven
Magick.NET-Q8-AnyCPU `15.1.0` lock entries retain their versions and NuGet content hashes in the same projects
and frameworks. The owner-approved metadata exceptions therefore apply to this exact candidate. The native redistribution
review remains open.
