# DPIA and RIPD triggers

| Attribute | Value |
| --- | --- |
| Status | Pending legal review |
| Procedure identifier and version | `DPIA-1.0` |
| Owner | Product, operated by the Admin |
| Reviewer | A different active staff member when the **Staff** directory lists two or more |

> This procedure decides when to assess a change. It is not legal advice and makes no claim that a
> particular change does or doesn't need a data protection impact assessment (DPIA) under GDPR
> Article 35. It also makes no such claim for a data protection impact report (RIPD) under LGPD
> Article 38. Counsel decides. Each default below is marked for owner or counsel review.

## When a change needs a screening

Screen every change before it ships when it does any of the following:

- Adds a processing activity, a data category, or a purpose to the
  [records of processing](records-of-processing.md).
- Adds or changes processing of health, allergy or physical data, national IDs, or other special
  categories or sensitive data.
- Adds a processor, a region, a cross-border transfer or a new backup location.
- Combines or matches data sets, profiles travellers, or adds automated decisions that affect a
  traveller.
- Publishes personal data, including images of identifiable people in the Gallery.
- Weakens a safeguard in the [privacy classification](../privacy-classification.md): telemetry
  redaction, permissions, retention or restore suppression.

## Decision

| Screening result | Decision | Default status |
| --- | --- | --- |
| Any GDPR Article 35(3) case, or two or more of the EDPB high-risk criteria | Run a DPIA before the change ships. Keep it as the RIPD for LGPD | Counsel review pending |
| The ANPD requests a RIPD, or the change processes sensitive data at a scale counsel deems relevant | Prepare a RIPD with at least the LGPD Article 38 content. That content is the data types, how they are collected, the safeguards and the risk analysis | Counsel review pending |
| A residual high risk remains after the safeguards | Stop the change and ask counsel about prior consultation under GDPR Article 36 | Counsel review pending |
| No trigger applies | Record the negative screening with the change | Owner review pending |

Health and allergy data already sit in the customer profile. Default decision: screen the existing
customer profile activity as the first DPIA and RIPD candidate before production use. This is
marked for counsel review.

## Approval evidence

Keep the screening, the assessment, its approval and its review date in the access-controlled
governance record. The change's pull request carries only an opaque reference to that record and
the result: `Screened, no trigger`, `Assessment approved` or `Blocked`. One person holding only
`Admin` can screen, assess and approve. With two or more active staff members, a different active
member approves the assessment. The approver isn't the person who wrote it.

## References

- [GDPR Articles 35 and 36](https://eur-lex.europa.eu/eli/reg/2016/679/oj/eng)
- [EDPB-endorsed guidelines on DPIA (WP248 rev.01)](https://ec.europa.eu/newsroom/article29/items/611236)
- [Brazil LGPD, Article 38](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm)
