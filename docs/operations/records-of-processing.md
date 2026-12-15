# Records of processing

| Attribute | Value |
| --- | --- |
| Status | Pending legal review |
| Record identifier and version | `ROPA-1.0` |
| Owner | Product, operated by the Admin |
| Reviewer | A different active staff member when the **Staff** directory lists two or more |
| Next review | On every new processing activity, processor or region, and at least once a year |

> This record describes what the application processes. It is not legal advice and makes no claim
> that it meets GDPR Article 30 or LGPD Article 37. Counsel has not reviewed the purposes, legal bases
> or periods below. Each default was chosen because the owner asked for sensible defaults. Each one
> is marked for owner or counsel review.

The controller's name and contact details, the data protection officer or LGPD `encarregado`, and
counsel's analysis stay in the access-controlled governance record. This repository keeps only
non-confidential implementation context. The field classes come from the
[privacy classification](../privacy-classification.md). Document periods come from
[`DOC-RET-1.0`](document-retention-and-legal-hold.md), and request handling comes from
[`DSR-1.0`](data-subject-requests.md).

## Ownership

One person holding only the `Admin` role can maintain this record, run each review and own every
activity below. When two or more staff members are active, a different active member reviews each
change before it is marked reviewed. The review uses the same staffing rule as hold release and
payment approval. Record the reviewer's opaque subject identifier and the date in the governance
record, not here.

## Processing activities

| Activity | Purpose | Data subjects and categories | Retention | Recipients inside the system | Default status |
| --- | --- | --- | --- | --- | --- |
| Customer profiles | Organize tours and bookings for travellers | Customers and companions: identity, contact, address and preferences. Health, allergy and physical data, which are special categories. Emergency contacts: name and mobile | No automatic deletion. A data-subject erasure anonymizes the profile | Staff with the customer read permissions | Owner review pending. Counsel review pending for health data |
| Bookings and payments | Sell tours and record obligations and transfers | Booking, companion and financial records | No automatic deletion. Financial records are a restricted retention exception | Staff with booking and payment permissions | Counsel review pending (accounting and tax periods) |
| Generated travel documents | Issue contracts, briefings and payment instructions | Booking, traveller and financial values in drafts and finalized artifacts | `DOC-RET-1.0`: drafts 30 days, finalized revisions indefinitely | Staff with document permissions | Owner review pending |
| Document audit and disposition history | Account for document decisions and keep purged records suppressed after a restore | Opaque actor, lineage, hold and record identifiers and codes | Audit 24 months. Purge evidence and disposition history indefinitely until backup expiry is approved | Admin | Owner review pending |
| Customer CSV import | Load customer profiles in bulk | Every customer field class in the uploaded file and the error report | The upload is discarded after the request; the staff-downloaded error report is a staff copy | The Admin performing the import | Owner review pending |
| Data-subject requests | Fulfil access and erasure requests | Opaque case references, decisions, actors and counts | `DSR-1.0` | Admin | `Pending legal review` |
| Staff directory and sign-in | Authorize staff and apply the staffing rule | Staff subject identifiers, display names, roles, sessions and tokens | Active members are kept. Deactivated members are kept for the audit trail | Admin; the identity provider holds credentials | Owner review pending |
| Visitor rate limiting | Limit public reads per visitor and protect the public sites | A truncated SHA-256 digest of the visitor's network address in Redis keys (`vt:rate-limit:{policy}:{digest}`); pseudonymous, because an unsalted IPv4 digest can be reversed by enumeration | Keys expire with their rate-limit window | Public Web, Catalog and the Redis cache, which stays private to the application | Owner review pending |
| Telemetry | Operate and diagnose the system | Operational data with personal values redacted before export | Backend retention pending the platform choice | Operators of the chosen backend | Pending platform choice |
| Catalog and Gallery media | Publish tours and gallery images | Images and captions, which can show identifiable people | Until withdrawn | Staff with Catalog permissions; published items are public | Owner review pending |
| Backups and restored copies | Recover from loss or corruption | Copies of every activity above | Pending the backup and WAL expiry decision | Recovery operators | Pending platform choice |

## Processors, regions and transfers

None of these is chosen yet. Every row stays `Pending production platform choice` until hosting is
selected. When a row is chosen, record the provider, the processing region, every sub-processor
region, the contract, the transfer basis and the safeguards. Assess each transfer out of the EEA
under GDPR Articles 44 to 49, and each transfer out of Brazil under LGPD Article 33. Do this before
the provider receives personal data.

| Processor role | Personal data it receives | Region | Transfer basis and safeguards | Status |
| --- | --- | --- | --- | --- |
| Compute hosting for the APIs, web apps and workers | Every activity in transit and in memory | Pending | Pending | Pending production platform choice |
| Managed PostgreSQL for the Admin, Catalog and Management security databases | Every stored activity | Pending | Pending | Pending production platform choice |
| Backup and WAL storage | Copies of every stored activity | Pending | Pending, including key custody | Pending production platform choice |
| Object storage for media and artifacts | Catalog and Gallery media | Pending | Pending | Pending production platform choice |
| Cache | Visitor address digests in rate-limit keys; session state if promoted to durable state | Pending | Pending | Pending production platform choice |
| Identity provider | Staff identities and credentials | Pending | Pending | Pending production platform choice |
| Observability backend | Redacted telemetry | Pending | Pending | Pending production platform choice |
| Malware scanning | Uploaded files while scanned | Runs with the application | Not a separate transfer while self-hosted | Pending production platform choice |

Bank transfers are performed outside the application. The application records them and never sends
data to a bank or payment provider.

## Related records

- [DPIA and RIPD triggers](dpia-ripd-triggers.md)
- [Privacy incident response](privacy-incident-response.md)
- [Privacy classification](../privacy-classification.md)
- [GDPR Article 30](https://eur-lex.europa.eu/eli/reg/2016/679/oj/eng)
- [Brazil LGPD, Articles 33 and 37](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm)
