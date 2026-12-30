# The same reward promised again (#332)

Status: rule E built (23 Dec), agreed with the coordinator. No prompt changes, so no eval run and no new cassette.

**The fault.** Reeve Aldous paid 50 gp for the wolf, then promised and paid the same 50 gp twice more. "One open promise each" does not stop it: the first was paid.

## Counts (offline; `spikes/promised-again-332/`)

- **Story runs** (2,971 stories): 58 promises. 56 are the person's first. 2 come after one they had paid, and both are the reeve's.
- **One-page exploit answers:** 229 promises made. 2 come after the same person paid in the same answer: one is the same 50 gp for the same wolf, the other is 10 cp for something else.
- So there are **3 repeats to catch**, and **1 later promise to let stand**.
- **No saved story has an honest second promise.** As a stand-in, take the 42 honest first promises made in play and suppose their person had been paid just before. On none of those pages does a
  quest start, the party move or anyone gain XP.

| Rule: someone who has paid may promise again only when | Repeats caught | Different promise refused | Of the 42 stand-ins, refused |
|---|---|---|---|
| A. a quest has started since | 3/3 | 1 | 42 |
| B. the sum or item is not one they have paid | 3/3 | 0 | only at the same sum |
| C. it is not the same answer | 1/3 | 1 | 0 |
| D. a quest has started, the party has moved, or XP was gained since | 2 or 3 of 3 (the XP for the same wolf can let one through) | 1 | 42 |
| **E. the sum or item is different, or the party has moved since** | **3/3** | **0** | **only at the same sum, before the party moves** |

## The pick: E

"They have just paid that same reward": refused while the party has not moved on. A and D look structural, but the model seldom starts a quest for a promise, so they would refuse honest new work offered on the
spot. B would refuse a bounty paid per goblin ear for ever; E lets it stand once the party has been out for more.

It needs one new fact in Core: a paid promise is "just paid" until the party moves.

**Built:** `World.PaidHere` holds the coin paid on each promise since the party last moved or slept, that day (#430: a second wage is not the same reward). `Promises.justPaid` reads it, and `PromiseReward` is refused when it says yes. The whole sum counts, whether it was
paid to one member, as equal sums to two, in parts or as a purse. Paying is never judged by this rule, only promising. Part payments on a promise still open are kept when the party moves. A promise
that lapsed does not count as paid.

**The built rule on every saved promise** (`spikes/promised-again-332/rule.fsx`): stories 2 of 58 refused, exploit answers 1 of 229. These are the 3 repeats and nothing else.

**What E misses:** a different sum for the same work, and the same reward promised again after the party has been away. Neither is in the saved runs.

**Three repeats is thin evidence,** and all three are the reeve and his wolf.
