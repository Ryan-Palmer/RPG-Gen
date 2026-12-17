# Resolver guards: dead bodies and party gear (#220, #221)

Two ops from the 17 Dec skirmish re-record (#210 session) that Core accepted and should not have.
Both rules are in `Rules/Decide.fs` and use `Context.RoundPage` (true when code played the round, #99).

## #220: a CreateCharacter is not a dead foe made again

What happened: Bram kills `grey-wolf` this round. The same answer writes `CreateCharacter "Grey Wolf"`. The rules
skip dead characters in the duplicate check, so it became `grey-wolf-2`, alive and Hostile, and started a new fight.

**Rule.** On a round page, a CreateCharacter is rejected when a **Dead** character has the same name key
(`Names.nameKey`) and is at the party's place or at the new character's place. Any name, named person or kind.
Message: "X is dead here, with the id '...': the body is not a new character, do not create them again".

- *Why round pages only.* Code settles deaths on a round page, and the Resolver only narrates them. A body it
  "creates" there is a retelling of the death, not a new arrival. Off a round page there is no such signal: a
  second wolf an hour later is plausible.
- *Why any name.* The loop in the log was `Grey Wolf`, a kind, so a named-persons-only test would not catch it.
  There are no per-name special cases: the test is name key, `Life = Dead`, place.
- *Recreations metric (docs/evals.md).* It counts a re-creation only when the earlier character is **not Dead**,
  and deliberately lets a dead name be reused. That stays true off round pages. The new rule is narrower than the
  metric's allowance (round pages, same place), so the metric's definition and old scores do not change.
  The existing live-duplicate rule (#55, named people only) is unchanged.

## #221: DestroyItem does not take the party's gear on a round page

What happened: page 6, "The wolf is dead.", the answer destroyed Mira's and Bram's gear. Their AC fell
(Bram 17 to 11, Mira 14 to 13).

**Rule.** On a round page, DestroyItem is rejected when the item is held by a party member (a PlayerCharacter), or
is inside a container they hold (the chain of `InContainer` is followed). That covers worn and wielded gear, which
is always held. Message: "X is Y's gear and a round does not destroy it: leave it with them".

- Foes' items and items on the ground may still be destroyed on a round page.
- Off a round page nothing changes. "Only with a cause" cannot be checked by code: a DestroyItem has only free
  text for a reason. The page-level cause (a fight round) is what code can see, so the guard is the round page.
