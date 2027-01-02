namespace RPGGen.Core

/// Dice expressions such as 2d6+1. Rolling goes through an Rng so stories replay.
type Dice = { Count: int; Sides: int; Bonus: int }

/// Dice of one size as rolled, and what is added to their sum: kept for the page.
type RolledDice =
    {
        Sides: int
        Faces: int list
        Modifier: int
        /// What adds them to a blow (Sneak Attack, Hex, poison); none for the blow's own.
        From: string option
    }

module Dice =
    let d count sides =
        { Count = count
          Sides = sides
          Bonus = 0 }

    let plus bonus dice = { dice with Bonus = dice.Bonus + bonus }

    /// `faces` as `roll dice` gave them.
    let kept (dice: Dice) (faces: int list) : RolledDice =
        { Sides = dice.Sides
          Faces = faces
          Modifier = dice.Bonus
          From = None }

    /// `kept`, for the dice that `source` adds to a blow.
    let keptFrom (source: string) (dice: Dice) (faces: int list) =
        { kept dice faces with
            From = Some source }

    let format dice =
        let bonus =
            if dice.Bonus > 0 then $"+{dice.Bonus}"
            elif dice.Bonus < 0 then string dice.Bonus
            else ""

        $"{dice.Count}d{dice.Sides}{bonus}"

/// Deterministic random numbers. A story's Rng for page n is seeded from (story seed, n),
/// so a page re-run gives the same rolls and the log never needs re-rolling (events store results).
type Rng = { Next: int -> int } // Next sides -> 1..sides

module Rng =
    /// SplitMix64's output mix on its own: a bijection of 64-bit values that scatters nearby inputs.
    let private mix (value: uint64) =
        let mixed = (value ^^^ (value >>> 30)) * 0xBF58476D1CE4E5B9UL
        let mixed = (mixed ^^^ (mixed >>> 27)) * 0x94D049BB133111EBUL
        mixed ^^^ (mixed >>> 31)

    /// SplitMix64: small, fast, and identical on every platform (System.Random's algorithm is not a contract).
    /// An Rng is stateful by nature, and its two generators hold the only mutable state in Core: this counter and the
    /// cursor of `fixedRolls` below, each hidden behind `Next`, so the rules
    /// can take an `Rng` instead of threading generator state through every function.
    let seeded (seed: uint64) =
        let mutable state = seed

        let next () =
            state <- state + 0x9E3779B97F4A7C15UL
            mix state

        { Next = fun sides -> int (next () % uint64 sides) + 1 }

    /// A page's dice (#7). The page number and the story seed are mixed before seeding, so the pages' streams start at
    /// scattered points. A story's rolls are stored on its pages, so loading never re-rolls.
    let forPageMixed (storySeed: uint64) (page: int) = seeded (mix (storySeed ^^^ mix (uint64 page + 1UL)))

    /// FNV-1a over the text's UTF-8 bytes: a hash that is stable across processes, unlike String.GetHashCode.
    let hashText (text: string) =
        System.Text.Encoding.UTF8.GetBytes text
        |> Array.fold (fun hash (byte: byte) -> (hash ^^^ uint64 byte) * 0x100000001B3UL) 0xCBF29CE484222325UL

    /// An eval story's seed (#7) from its scenario name and seed number, so two scenarios with the same seed number do not
    /// share dice.
    let scenarioSeed (scenario: string) (seed: int) = mix (hashText scenario ^^^ uint64 seed)

    /// A stream of its own for one key on one page (round pages: each combatant, and each initiative roll group,
    /// docs/combat-rounds.md §7): `forPageMixed` of the story seed mixed with the key's hash. Draws from one key's
    /// stream never move another key's dice.
    let forKey (storySeed: uint64) (page: int) (key: string) = forPageMixed (storySeed ^^^ mix (hashText key)) page

    /// A fixed sequence, for tests: returns the values in order, cycling. An empty list is allowed (Resolver-set items
    /// with no dice, which normally never roll) but drawing from it raises a clear error, not a division by zero.
    let fixedRolls (values: int list) =
        let rolls = List.toArray values
        let mutable index = -1

        { Next =
            fun _ ->
                if rolls.Length = 0 then
                    invalidArg (nameof values) "fixedRolls was given no values, and a roll was drawn"

                index <- index + 1
                rolls[index % rolls.Length] }

    let roll (rng: Rng) (dice: Dice) =
        let faces = List.init dice.Count (fun _ -> rng.Next dice.Sides)
        faces, List.sum faces + dice.Bonus
