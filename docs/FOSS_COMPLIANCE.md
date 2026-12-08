# FOSS compliance

This repository is licensed under the [MIT license](../LICENSE.txt).

## Dependency license policy

Prefer permissive dependencies with clear provenance and SPDX license evidence.

Allowed for routine dependency updates:

- `MIT`
- `Apache-2.0`
- `BSD-2-Clause`
- `BSD-3-Clause`
- `0BSD`
- `ISC`
- `PostgreSQL`
- `Zlib`
- `Unlicense`
- `CC0-1.0`

Denied for routine dependency updates:

- `AGPL-*`
- `GPL-*`
- `LGPL-*`
- `SSPL-1.0`

Escalate before merging when a dependency has an unknown, custom, mixed, reciprocal, source-available,
copyleft, commercial, or weak-provenance license. Scanner output is evidence, not final legal advice.

The `Dependency Review` workflow enforces the automatable portion for pull requests by failing on
moderate-or-higher advisories and by allowing the routine-license set above for changed dependencies,
subject to the exact preview metadata corrections below. Update this document and
`.github/workflows/dependency-review.yml` together when the routine license set changes.

## Exact preview license evidence

On October 21, 2026, the repository owner approved using the consumed packages' declared licenses
for StreamJsonRpc `2.25.29` (MIT) and Magick.NET-Q8-AnyCPU `15.0.0` (Apache-2.0) while consuming
SharedKernel candidate `1.0.0-alpha.20261021.2` at clean revision
`f5975b60601e245bda6bb8e45559d8ce3a24a8e0`. On November 17, 2026, the owner approved Magick.NET-Q8-AnyCPU `15.1.0`
(Apache-2.0) in place of `15.0.0` for candidate `0.1.0-alpha.649.1`, after the
[15.1.0 native audit](ci/dependency-license-evidence.md#security-release-and-tool-engine-candidate).

The pinned review Action ignores versions in package license exemptions. Before emitting either
package-specific exemption, the workflow therefore checks that exact candidate version, revision,
and clean marker, and validates every occurrence of each package across the reviewed head's tracked
lock files. A changed candidate, stable version, missing approved package, or unexpected dependency
version fails visibly and requires removing or explicitly re-reviewing the exemption.

The [dependency license evidence record](ci/dependency-license-evidence.md) preserves nuspec hashes,
upstream notices, owner approval, and the review deadline. No general MS-PL, NOASSERTION, or LGPL
allowance is granted. Complete snapshots address false dependency additions independently of these
metadata corrections. Magick.NET native notices and inclusion evidence still require a separate
distribution review; the preview correction does not resolve those obligations.

## Vulnerability severity gates

Dependency Review fails pull requests on `moderate` or higher advisories because it evaluates newly
introduced dependency changes. NuGet audit remains at `high` in `Directory.Build.props` because it runs
for all projects during restore/build and may include advisory noise unrelated to the current change.
The preview license corrections do not disable vulnerability checks.

### NuGet audit policy

Decision (owner default, recorded November 29, 2026 for owner review): keep
`NuGetAuditLevel=high` with `NuGetAudit=true` and `NuGetAuditMode=all` in `Directory.Build.props`.
The audit source stays `nuget.org` in `NuGet.Config`. Revisit this decision when the application
publishes its first stable release.

`NuGetAuditLevel` is the minimum severity that restore reports. Restore reports a high advisory as
`NU1903` and a critical one as `NU1904`. The repository sets `TreatWarningsAsErrors`, so either
fails every local and CI restore. A moderate (`NU1902`) or low (`NU1901`) advisory is not reported
by restore at this level.
[NuGet audit configuration and warning codes](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages#configuring-nuget-audit)

Why `high` stays:

- Restore audits all projects on every build. An advisory published against an unchanged package
  would fail every pull request and `main`, including unrelated fixes. NuGet's guidance warns
  against new advisories blocking unrelated work. At `high`, only high and critical advisories
  block, and blocking is the intended outcome for them.
- Moderate advisories are still gated where a change introduces them. Dependency Review fails a
  pull request that adds a dependency with a `moderate` or higher advisory.
- The current graph has no hidden moderate advisories. The recorded comparison below found no
  advisory diagnostics at either `high` or `moderate`.
- Do not use `NuGetAuditSuppress` or `WarningsNotAsErrors` for `NU1903` or `NU1904` to unblock a
  build. Update the package, or add a documented transitive security pin. See
  [CODE_QUALITY](CODE_QUALITY.md).

Re-run the `moderate` comparison below when you update dependencies or the SharedKernel pin. Fix a
moderate advisory it reports by updating the package, and record the result. A change to the
default threshold is a separate owner decision.

### Full-solution audit comparison

On November 21, 2026, locked restores at both thresholds passed for all 53 projects with SDK `11.0.100`.
The run used the `nuget.org` audit source and the graph at
[`6c0b3ad36`](https://github.com/danigutsch/ViajantesTurismo/commit/6c0b3ad36ea3b36cbb44d9a39987f44550918afd).

| Minimum severity | Advisory diagnostics | Audit source diagnostics | Restore |
| --- | ---: | ---: | --- |
| `high` | 0 | 0 | Passed |
| `moderate` | 0 | 0 | Passed |

Use forced locked restores with fresh advisory data to compare thresholds on the same package graph.
Both commands read `NuGetAuditMode=all` from `Directory.Build.props`.
[NuGet audit documentation](https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages)

```sh
dotnet restore ViajantesTurismo.slnx --locked-mode --force --no-http-cache -p:NuGetAuditLevel=high
dotnet restore ViajantesTurismo.slnx --locked-mode --force --no-http-cache -p:NuGetAuditLevel=moderate
```

This comparison records the advisories available at the time of the run. Treat a change to the default
restore threshold as a separate policy decision. [CI warning policy](ci/warning-policy.md)

## Third-party notices and provenance

Do not vendor third-party source, generated files, templates, images, fonts, or binary assets without
recording provenance and license evidence in the same pull request. Preserve upstream notices and
review the actual distribution, including native components, rather than relying only on a package's
declared license. Unknown or incomplete license evidence requires explicit review before release.

SharedKernel package metadata, packaging, API compatibility, SBOM generation, and attribution tooling
belong to the [standalone library repository](https://github.com/danigutsch/PandaBear.SharedKernel).
This application consumes its pinned packages; it does not maintain copies of that release tooling.
The committed candidate manifest and package hashes support application consumption provenance.
Follow the [consumer development workflow](sharedkernel/development.md) for adoption and verification.

## Vendored browser assets

Management Web serves these third-party files from `src/ViajantesTurismo.Management.Web/wwwroot/lib`. They are
static files, not package dependencies, so Dependabot and Dependency Review do not track them. Update one by
replacing its files from the upstream release and recording the new evidence here in the same pull request.

| Asset | Version | License | Source | Files |
| --- | --- | --- | --- | --- |
| [flag-icons](https://github.com/lipis/flag-icons) | 7.0.0 | MIT, copyright 2013 Panayiotis Lipiridis | [npm tarball](https://registry.npmjs.org/flag-icons/-/flag-icons-7.0.0.tgz) | `css/flag-icons.min.css`, the 270 images of `flags/4x3` and `LICENSE` |

flag-icons evidence, recorded November 30, 2026:

- The tarball SHA-256 is `fafc6809f0f75560f3c39d29604dcaea9852986716dca3e31bffb5a9cb98a805`. Its SHA-512 matches the
  integrity value the npm registry publishes for `flag-icons@7.0.0`
  (`sha512-U8nkYAJUHDro4SiKjJgnVJnAr6yMHWG7k6+FnV73dnWf/HkQXOZLxkie8qd4ZWR83+L6hQITEWJYgApN4sfUZA==`).
- The stylesheet and all flag images are byte-identical to the GitHub `v7.0.0` tag archive (SHA-256
  `8c39cd4588e661373e15c897a0ea09e19753373c93763e38599936252de14be6`).
- The stylesheet SHA-256 is `e9a4bf82c214c04e00460ebac02596a2a0d2703fe7a50927c5f6bf134f9f7474`. Its SHA-384 is the
  subresource integrity value `sha384-aQuvIWWIbpu/mSqULLDiUveyYiPoJzPKAWjUmGJ+Elm+N/LJhzfZqsutsfw870JS` that the
  site pinned while it loaded the stylesheet from a content delivery network.
- The upstream `LICENSE` ships next to the files and is served with them. The package metadata declares `MIT`.
- `src/ViajantesTurismo.Management.Web/third-party/flag-icons-7.0.0.sha256` lists the SHA-256 of all 272 files.
  `VendoredFlagIconsTests` fails when a file is added, removed or changed without updating that list.
- The files are unmodified. The square `flags/1x1` images, the unminified stylesheet and the Sass sources are not
  vendored; the same test class fails if the site starts using the square `fis` class.

## Application release evidence

The application [Release Prep workflow](ci/supplemental-workflows.md#release-prep-workflow) calculates
a version and exports a nonempty Aspire resource model at
`artifacts/aspire/release-prep/aspire-manifest.json`. It does not generate application packages,
SBOMs, attribution inventories, library release metadata, or deployment-ready images, and it does
not deploy, tag, or publish. The resource model is review evidence, not a complete distribution
inventory or proof of license compliance.

A future application distribution workflow must define its own component inventory, notices,
provenance, and applicable native-source or relinking obligations before claiming those artifacts.
Public artifact attestations are not provided; no application attestation guarantee is made here.

## Magick.NET native provenance

The pinned `Magick.NET-Q8-AnyCPU` `15.1.2` package bundles eight native ImageMagick libraries. A
static review on December 8, 2026 traced each one to its vendor build and compared the archive and
member digests with the restored package. No native code ran during the check.

- The package archive SHA-256 is `2a212263e72a67a5ed4f97ddaf72ed12eff0437c9b6f8a749b0134b9eb8933ad`.
  It matches the approved digest. All 11 lock contexts resolve this version with the same content
  hash.
- The package names Magick.NET commit `6ae4bd45`. Its native version file pins Magick.Native
  release `2026.1207.1204`, whose tag names commit `98779fb8`.
- The eight native release archives and the metadata archive match, by digest and size, the
  uploads of the successful
  [native build run `47816397244`](https://github.com/dlemstra/Magick.Native/actions/runs/47816397244).
- All four Linux members and the macOS arm64 member match their released binaries byte for byte.
- The three Windows members match after two PE signing fields are restored and the certificate
  table is removed. Their CodeView identities also match.
- The pinned ImageMagick commit downloads the Windows static libraries from ImageMagick
  [Dependencies `2026.12.05.2320`](https://github.com/ImageMagick/Dependencies/releases/tag/2026.12.05.2320).
  This comes from the build source; the hosted job logs were not read.
  The 38 vendor source headings in the native notice match the notice in the package.

The [dependency license evidence](ci/dependency-license-evidence.md#magicknet-q8-anycpu-1512-native-provenance)
lists each member and its digest. The audited artifacts publish no full PDB, linker map or
equivalent record. This evidence therefore proves build lineage, not which object files the static
link included.

## Pending external compliance inputs

These items stay open and cannot be completed inside this repository:

- **Magick.NET vendor records:** an exact linker map, a full PDB or a vendor inventory to attribute
  the statically linked objects.
- **Distribution artifact:** the owner selects the shipped application artifact and its runtime
  platforms. That choice fixes which native members, notices and source or relinking obligations
  apply.
- **Hosted attestation:** the owner authorizes provenance and SBOM attestation of that artifact's
  digest in a hosted workflow. Until then, the application makes no attestation guarantee.
- **Conduct contact:** the owner publishes a dedicated enforcement contact for the
  [code of conduct](../CODE_OF_CONDUCT.md).

The audit policy decision above is an owner default and waits only on owner review.

## Community and support docs

Support routing is documented in [Support](../SUPPORT.md). Security disclosure stays in
[Security](../SECURITY.md). Community conduct is in the [code of conduct](../CODE_OF_CONDUCT.md).

Decision (owner default, recorded November 29, 2026 for owner review): the repository has a
`CODE_OF_CONDUCT.md` at the root, where GitHub recognizes it. Its text is original to this
project, so no third-party text needs a license or attribution. Reports go privately to the
repository owner until a dedicated conduct contact exists. Security reports still follow
`SECURITY.md`. `CODEOWNERS` requires owner review for both files.
