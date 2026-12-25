# Next delta security audit: view-model state carried in every answer

Date: 2026-12-26. Status: open, an item of the next delta audit before a release (the full audit of 2026-10-28 is the baseline).

## What changed

Before, a page's view-model state travelled to the browser only for the members its XAML named in `a:Web.Keep`. Since the decision "The framework carries a page's view-model state" (architecture), every page carries every state member of its page's and layouts' view models that differs from the loaders' values: the build finds them (GENERATOR-460 to GENERATOR-467) and the web writes them in the sealed `_k` field of every answer (SSR-501 to SSR-508, SSR-680 to SSR-682). Far more data now leaves the server, and far more is restored from the browser, without a developer having chosen it.

## What to check

- **Sealing.** `_k` is Data Protection's time-limited protector under the purpose `Aioros.Keep <path> <visitor> <members>`, with a digest of that purpose written first inside the payload for seals that do not derive keys by purpose. Check that a `_k` from another path, visitor, member list or build never opens, that an expired one never opens, and that no answer writes `_k` without a seal.
- **Confidentiality.** The payload is encrypted, but its length is not hidden: check whether a member's size reveals anything a visitor should not learn, and whether any carried member holds a secret (a token, an internal id, another user's data the view model held only to compute something).
- **Replay.** A visitor can replay an older `_k` of their own on the same path within `KeptStateLifetime`. List the carried members of the lab's apps and of Studio that a replay could abuse (a flag set from claims, a price, an id checked only when it was set), and check that `a:Web.Forget` covers them or that their commands check them.
- **Parsing.** The generated readers parse opened text as untrusted input: numbers and dates in the invariant culture, enums by defined name only, lists and dictionaries up to 1,024 items, records of the exact length, no recursive types. Fuzz them through a test seal (any text, deep JSON, huge numbers, duplicate dictionary keys, unknown cultures in `c`) and check that every failure is a stale `303`, never a `500`, and that nothing is half restored.
- **Quiet writes.** Restores write fields through `[UnsafeAccessor]`, bypassing setters. Check that no app relies on a setter to validate or clamp a value that now arrives restored (a setter's guard runs only for posted fields and commands).
- **Size and cost.** `KeptStateMaxLength` bounds each post's `_k` (64 KiB by default) and each answer leaves over-limit members out. Check the cost of opening a maximal `_k` per post and that region answers (`X-Aioros-Keep`) cannot be used to grow a page's state past the limit.
- **Replayed hooks.** A member whose change hooks build what does not travel is written through its setter on every post that carries it, on the engine's thread (`KeptMember.Replay`); the post names which members its answer left out (`o`). Check that a forged or replayed `o` can only make a hook run again, never skip a check, and that no hook replayed this way has a side effect beyond the view model (a server function that writes, a message sent).
- **Culture.** The culture the view models chose travels as `c`; check that only predefined cultures are accepted and that it never reaches another visitor (SSR-652).
