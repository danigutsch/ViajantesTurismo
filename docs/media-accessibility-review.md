# Media accessibility review

Editors review pending descriptions at `/catalog/tours/{id}/images/review`. Each language has its own
review state. The declared language selector accepts the application's explicit BCP 47 allowlist:
`en-US` and `pt-BR`. The API carries the declaration as a language tag string, stored as a SharedKernel
`ContentCulture`; a missing tag or a culture outside that list fails validation. Language is declared by the editor and never detected;
it does not decide whether an editor may approve accessible text. Decorative images may have empty alternative text.

The management response exposes localized accessibility text. Approval uses the narrow
`accessibility-review` command; its request has no storage keys, processing state, variants, or links.
Generated text remains an editable, unapproved draft until the editor approves it.

Language declarations follow [W3C BCP 47 guidance](https://www.w3.org/International/articles/language-tags/).

## Changes by others

`GET /catalog/media/images/{id}`, the draft and the review return the [version](CODING_GUIDELINES.md#record-versions) of
the image as a strong `ETag`. `POST .../accessibility-draft` and `PUT .../accessibility-review` require `If-Match` with
that entity tag, so a reviewer never replaces a description that they did not see.

| Status | Problem code | Meaning |
| --- | --- | --- |
| `428 Precondition Required` | `precondition_required` | `If-Match` is missing. |
| `400 Bad Request` | `invalid_if_match` | `If-Match` is not `*` or a list of entity tags. |
| `412 Precondition Failed` | `precondition_failed` | The image changed after the read, or during the generation of the draft. |
| `409 Conflict` | `concurrency_conflict` | The tour of the image was published or unpublished at the same moment. The image did not change. |

Nothing is stored in all these cases. The review queue returns no entity tag, because its address does not identify one
image. The page reads the image before the first change. When the description in the selected language is still the one
that the page shows, the page continues without a message. Otherwise it keeps the typed text, shows the current
description, and lets the reviewer replace it or use it.
