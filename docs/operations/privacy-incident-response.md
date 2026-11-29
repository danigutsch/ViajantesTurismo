# Privacy incident response

| Attribute | Value |
| --- | --- |
| Status | Pending legal review |
| Runbook identifier and version | `PIR-1.0` |
| Incident owner | The Admin |
| Second responder | A different active staff member when the **Staff** directory lists two or more |
| Drill | Tabletop at least once a year and after each material change, recorded with the [drill template](../templates/privacy-incident-tabletop-record.md) |

> This runbook is an operational default. It is not legal advice. Counsel confirms which authority
> and which people must be told, and when, before the runbook is approved. Each default is marked
> for owner or counsel review.

A personal data incident is any confirmed or suspected breach of confidentiality, integrity or
availability of personal data. Examples include a leaked export, a misdirected document, lost
backups, unauthorized access, corrupted records and a restore that reintroduced erased data.

## Roles

One person holding only `Admin` can run every step. With two or more active staff members, the Admin
stays the incident owner. A different active member acts as second responder. That member checks
the evidence log and reviews every external notification before it is sent. Record roles by opaque
subject identifier in the restricted incident record.

## Steps

1. **Triage, within one hour of awareness.** Open a restricted incident record outside this repository
   and note the time the team became aware. Classify what is known: the data classes from the
   [privacy classification](../privacy-classification.md), the approximate number of people, the
   systems and copies involved, and whether the incident is ongoing.
2. **Contain.** Revoke exposed credentials and sessions, pause document maintenance, and disable the
   affected export or route. Place a document hold where records must be preserved. Don't delete
   evidence.
3. **Preserve evidence.** Record bounded facts in the incident record: times, opaque identifiers, the
   correlation IDs from the audit trails, and the matching telemetry queries. Don't copy personal data
   into tickets, chat or this repository. Export the relevant audit and disposition history rows
   through the access-controlled path.
4. **Assess risk.** Decide whether the incident is likely to result in a risk, or a high risk, to the
   people affected. Record the reasoning. Counsel confirms.
5. **Notify.** Use the timing below. Send only facts that were confirmed or are clearly marked as
   provisional.
6. **Recover.** Restore integrity or availability. When the recovery uses a backup, follow the
   [restore suppression](document-retention-and-legal-hold.md#restore-suppression) replay before
   maintenance resumes.
7. **Close.** Record the cause, the actions, the notifications sent and the follow-up issues. Update the
   [records of processing](records-of-processing.md) and run a
   [DPIA and RIPD screening](dpia-ripd-triggers.md) when the incident shows a new risk.

## Notification timing

| Audience | Default timing | Source |
| --- | --- | --- |
| Supervisory authority under GDPR | Within 72 hours of awareness unless the incident is unlikely to result in a risk. State the reasons for any delay, and add information in phases if needed | GDPR Article 33 |
| People affected under GDPR | Without undue delay when the incident is likely to result in a high risk | GDPR Article 34 |
| ANPD and people affected under LGPD | Within three business days when the incident can cause relevant risk or damage, unless a specific law sets another deadline | LGPD Article 48 and ANPD Resolution CD/ANPD nº 15/2024 |
| Controller, when the company acts as processor for someone else | Without undue delay | GDPR Article 33(2) |

Document every incident, including those that aren't notified, with the facts, the effects, the
risk assessment and the response. Keep the records for the period counsel sets. Counsel review of
the ANPD record retention period is pending.

## Communication ownership

The incident owner sends every external communication from the controller's official channel. With
two or more active staff members, the second responder reviews the communication first. Processor
and region facts come from the [records of processing](records-of-processing.md). While that
inventory is pending a platform choice, record the providers involved in the incident record.

## References

- [EDPB guide to personal data breaches](https://www.edpb.europa.eu/sme-data-protection-guide/data-breaches_en)
- [ANPD security incident communication](https://www.gov.br/anpd/pt-br/assuntos/incidente-de-seguranca)
- [GDPR Articles 33 and 34](https://eur-lex.europa.eu/eli/reg/2016/679/oj/eng)
- [Brazil LGPD, Articles 46 to 48](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm)
