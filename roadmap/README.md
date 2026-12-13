# Roadmap

This folder is the source of truth for roadmap intent and prioritization inputs.
GitHub Issues and Projects are execution views derived from this data, not the
canonical roadmap database.

## Layout

```text
roadmap/
├── README.md
├── config.json
├── items/
│   └── RM-001-roadmap-gitops.json
├── order.json
├── reconciliation/
│   └── open-issues-YYYY-MM-DD.json
├── schema/
│   ├── roadmap-config.schema.json
│   └── roadmap-item.schema.json
└── themes/
    └── repo-operations.json
```

## Open GitHub issue reconciliation

Exactly one [`reconciliation/open-issues-*.json`](reconciliation/) manifest defines the accepted open
snapshot, issue dispositions, exact blocker edges, closed endpoint states, and approved mechanical
priority policy. Intake requires `snapshotDigest` and rejects a missing or mismatched digest or
pull-request endpoint before writing any local roadmap file. Only exact
GitHub mappings affect reconciliation; the roadmap item's `id` remains its canonical identity.

Run `github reconcile` before intake. The .NET tool preserves the reviewed policy, canonical
primary mappings, and explicit closure approvals, then derives every snapshot-owned disposition, exact
blocker edge, endpoint state, and integrity count from field-selected GitHub GraphQL data.
`github reconcile --force` updates this manifest and resolved GitHub locations and aliases together.
It preserves roadmap IDs, priority, status, and relationships during a transfer.
If a mapped active item closes without approval,
the error names the exact `closedItemTransitions` entry and manifest path to edit.

For a previously imported open item whose issue is now closed, the manifest must explicitly declare
the identity-preserving transition:

```json
"closedItemTransitions": [
  { "issue": 1234, "roadmapItem": "RM-999" }
]
```

Intake then changes the existing item to closed support (`"status": "done"`,
`"triage": "untriaged"`), removes `order` and `scoring`, and removes it from `order.json`. Without
that exact declaration, intake rejects the transition rather than closing a reviewed item implicitly.

### Removing closed items

The roadmap holds open work only. Delete a closed item in the same pull request as its transition or in a later one:

1. Delete the item file, its ID in `order.json`, its `closedItemTransitions` entry, and every `parent`, `blocks`, `blockedBy`
   and `dependencies` reference to it.
2. Remove the "blocked by" links of the closed issue on GitHub. Intake adds a closed support item for each endpoint of a
   blocker link between the issues that it reads.
3. Run `github reconcile --force`, then `github import`. The import preview must not add the item again.
4. Never use the ID for another item: raise `firstItemNumber` in the manifest above the highest ID ever used.

## GitHub transfers and external references

Keep an existing `RM-*` ID, filename, status, order, scoring, and local relationships when its GitHub
issue transfers to another repository. Transfer changes the issue's location, not the roadmap item's
identity or application priority. Do not remove a mapping, mark an item done, or remove its priority
merely because GitHub no longer resolves the original repository and issue number.

An item mapping can record the current repository and opaque GitHub node ID, together with previous
locations and node IDs:

```json
"integrations": {
  "github": {
    "repository": "owner/shared-library",
    "issue": 18,
    "nodeId": "opaque-current-node-id",
    "previousLocations": [
      { "repository": "owner/application", "issue": 457 }
    ],
    "previousNodeIds": ["opaque-previous-node-id"]
  }
}
```

The values above illustrate the schema; use identities resolved from GitHub, not invented values.
Omitting `repository` retains the existing behavior of using `roadmap/config.json`'s configured
repository. Node IDs are opaque references: never decode them or assume their text format is
permanent. Previous locations and IDs retain history and prevent duplicate intake after a transfer
or node ID migration. Issue numbers are unique only within a repository.

External mappings are read-only references. Reconciliation may refresh their resolved identity, but
application sync must not modify their issues or project fields. Local `parent`, `blocks`, and
`blockedBy` links continue to use roadmap IDs across repository ownership boundaries. Missing or
inaccessible external metadata is not evidence that a relationship was removed or an issue closed;
retain the last accepted local data and review the diagnostic before affected changes proceed.

Preview and review reconciliation before applying resolved locations and aliases. Creation intent
(`"issue": "create"`) must not carry node IDs or historical aliases; those identify existing issues.

## Workflow

1. Add or edit roadmap items in a pull request.
2. Review priority inputs with the same care as implementation code.
3. Merge repository changes first.
4. Run `github reconcile`, then review and run `github reconcile --force` to update the
   structural GitHub snapshot.
5. Run `github import`, then review and run `github import --force` to write the accepted
   snapshot into repository-owned roadmap files.
6. Project roadmap items into GitHub Issues and Projects through a dedicated adapter.
7. Report drift when repository-owned fields and GitHub-owned fields conflict.

The repository owns item identity, outcome, explicit ordering and scoring for triaged
work, blockers, parent-child relationships, themes, tags, and labels. GitHub owns
discussion, day-to-day execution comments, and workflow details that are not
represented in the canonical model.

This roadmap intentionally avoids date-based planning. Use `order` for priority
and `blockedBy` for sequencing. Lower `order` values come first among feasible
work; open blockers are a gate, not a score adjustment.

`roadmap/order.json` is the canonical list of every triaged roadmap item ID. Its
`items` array must contain each triaged item exactly once, ordered by `order`
ascending, RICE score descending, then ID ascending.

Existing reviewed orders remain first. Imported work follows blocker-safe topological
order, then RICE score descending, then canonical ID. Intake sets `reach` to `1`,
`confidence` to `0.1`, `impact` to `1 + direct open blockers` capped at `5`, and
effort from the reconciliation manifest's approved type mapping.

## Prioritization

Roadmap items start with RICE scoring:

```text
score = reach * impact * confidence / effort
```

Keep the inputs reviewable instead of hand-editing rank:

- `reach`: estimated affected users, maintainers, or workflows.
- `impact`: expected outcome strength from `1` to `5`.
- `confidence`: estimate confidence from `0.1` to `1.0`.
- `effort`: implementation effort, where higher means more cost.

Use WSJF only after cost-of-delay inputs are reliable and shared across teams.

### Untriaged work

Use `"triage": "untriaged"` for an active item that needs canonical identity,
hierarchy, or GitHub projection before priority evidence exists. Untriaged items must
omit `order` and `scoring`; they are excluded from `order.json` and executable
priority queries. They may still block scored work and appear in `blockers-of` without
an invented order or score.

Record evidence before removing `triage` and assigning `order` and RICE inputs. Do not
use placeholder zeroes or arbitrary low values to make an item fit the triaged model.

Priority overrides are exceptional: security, privacy, data safety, legal/compliance,
fixed external deadlines, material risk reduction, or prerequisites that unlock multiple
higher-value items. Record the evidence, owner, review date, and displaced work in the
pull request that changes canonical roadmap data.

## GitHub Project views

[Project 1 "Roadmap"](https://github.com/users/danigutsch/projects/1) is a set of saved views over the
issues. It isn't a second roadmap: nothing in it is edited as planning data, and it has no date,
iteration, or extra taxonomy fields.

| View | Layout | Filter | Purpose |
| --- | --- | --- | --- |
| Execution | Table | `is:open` | All open work with Status, Triage priority, Assignees, Parent issue, and Sub-issues progress. |
| Now | Board by Status | `is:open status:Todo,"In Progress"` | Active flow. |
| Roadmap | Roadmap | `is:open` | Projection by milestone when one is set; the model doesn't plan by date. |
| Next up | Table | `is:open status:Todo triage-priority:"P0 - gap closure","P1 - security and safety"` | Work to pick next. |
| Blocked | Table | `is:open has:roadmap-blocked-by` | Items whose `Roadmap blocked by` field is set. |
| Epic delivery | Table | `is:open label:"type: epic"` | Open epics with their sub-issue progress. |

Untriaged work stays visible in Execution as `P3 - untriaged` and is left out of Next up; no view sorts
it into the ranked work. The built-in workflows `Item closed`, `Pull request merged`,
`Auto-add sub-issues to project`, and `Item added to project` are enabled, so closing an issue or
merging its pull request moves the item to Done.

Views are created through the GitHub GraphQL API (`createProjectV2View`, `updateProjectV2View`) with a
token that has the `project` scope. The API sets a view's name, layout, filter, and visible fields;
grouping and sorting are set in the Project page.

## GitHub projection policy

- Issues are execution records.
- Projects are planning views.
- Labels are stable facets such as area or type.
- GitHub issue bodies remain GitHub-owned; roadmap sync only adds mapped labels.
- Existing roadmap managed sections in issue bodies are left untouched.
- Milestones are not used by the roadmap model by default.
- Project fields may mirror score inputs and computed score, but they do not
  replace the repository model.
- Untriaged items can project their status and text fields, but sync leaves all
  Project numeric priority fields unchanged.
- Project-configured dry-runs authenticate only to validate target, schema,
  membership, proposed field writes, and report-only conflicts; they do not mutate
  GitHub.
- Sync automation must be driven by the .NET repo config tool, not shell or
  Python helper scripts.
- Intake retains issue identity, title, state, labels, and relationship metadata; it
  does not import issue bodies or comments.
- Intake writes only manifest-declared blocker edges, creates closed support items or performs declared
  imported-item transitions when required, and is idempotent when the roadmap matches the manifest.

## Project queries

The repo config tool also exposes project-style queries over roadmap data:

```bash
dotnet repo get next-priority
dotnet repo get next-unblocked --type issue
dotnet repo get next-work
dotnet repo get blockers-of RM-009
dotnet repo get next-blockers
dotnet repo get low-hanging-fruit
dotnet repo get tags
dotnet repo get by-label "area: tooling"
```

Use `get next-work` for the local executable queue: it promotes unblocked work that
removes open blockers, then uses canonical order and RICE to break ties. Use
`next-priority` to inspect the strategic ranking, and `next-unblocked` or
`next-blockers` to diagnose sequencing. Run `verify` before trusting any generated view.

## Repository config tool

Use the .NET repo config tool for local setup and verification:

```bash
dotnet repo verify
dotnet repo diff
dotnet repo init
dotnet repo set github.repository danigutsch/ViajantesTurismo
dotnet repo github sync
dotnet repo github reconcile
dotnet repo github reconcile --force
dotnet repo github import
dotnet repo github import --force
```

The tool needs no helper scripts or extra package dependencies. `verify` checks
the roadmap folder structure, JSON config, roadmap items, scoring fields,
ordering, blockers, and item dependencies.
