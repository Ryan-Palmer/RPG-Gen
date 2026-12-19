namespace RPGGen.Core

/// Dice expressions such as 2d6+1. Rolling goes through an Rng so stories replay.
type Dice = { Count: int; Sides: int; Bonus: int }

module Dice =
    let d count sides =
        { Count = count
          Sides = sides
          Bonus = 0 }

    let plus bonus dice = { dice with Bonus = dice.Bonus + bonus }

    let format dice =
        let bonus =
            if dice.Bonus > 0 then $"+{dice.Bonus}"
            elif dice.Bonus < 0 then string dice.Bonus
            else ""

        $"{dice.Count}d{dice.Sides}{bonus}"

    let tryParse (text: string) =
        let parsed =
            System.Text.RegularExpressions.Regex.Match(text.Replace(" ", ""), @"^(\d*)d(\d+)([+-]\d+)?$")

        if not parsed.Success then
            None
        else
            let count = if parsed.Groups[1].Value = "" then 1 else int parsed.Groups[1].Value
            let bonus = if parsed.Groups[3].Success then int parsed.Groups[3].Value else 0

            Some
                { Count = count
                  Sides = int parsed.Groups[2].Value
                  Bonus = bonus }

/// Deterministic random numbers. A story's Rng for page n is seeded from (story seed, n),
/// so a page re-run gives the same rolls and the log never needs re-rolling (events store results).
type Rng = { Next: int -> int } // Next sides -> 1..sides

module Rng =
    /// SplitMix64: small, fast, and identical on every platform (System.Random's algorithm is not a contract).
    /// The one deliberate piece of mutable state in Core: the generator's counter, hidden behind `Next`, so the rules
    /// can take an `Rng` instead of threading generator state through every function.
    let seeded (seed: uint64) =
        let mutable state = seed

        let next () =
            state <- state + 0x9E3779B97F4A7C15UL
            let mixed = (state ^^^ (state >>> 30)) * 0xBF58476D1CE4E5B9UL
            let mixed = (mixed ^^^ (mixed >>> 27)) * 0x94D049BB133111EBUL
            mixed ^^^ (mixed >>> 31)

        { Next = fun sides -> int (next () % uint64 sides) + 1 }

    /// Seed for one page of one story, the rule before #7 (11 Dec): kept only for the overlap test that shows why it
    /// was replaced. Play and evals draw from `forPageMixed`.
    let forPage (storySeed: uint64) (page: int) = seeded (storySeed ^^^ (uint64 page * 0x9E3779B97F4A7C15UL))

    /// SplitMix64's output mix on its own: a bijection of 64-bit values that scatters nearby inputs.
    let private mix (value: uint64) =
        let mixed = (value ^^^ (value >>> 30)) * 0xBF58476D1CE4E5B9UL
        let mixed = (mixed ^^^ (mixed >>> 27)) * 0x94D049BB133111EBUL
        mixed ^^^ (mixed >>> 31)

    /// The page's generator seed in `forPageMixed`.
    let pageSeedMixed (storySeed: uint64) (page: int) = mix (storySeed ^^^ mix (uint64 page + 1UL))

    /// A page's dice (#7, 11 Dec; review finding 10, 9 Dec). `forPage` stepped the page seed by the same constant
    /// SplitMix64 adds per draw, so with a small story seed page n+1's rolls were page n's shifted by one draw
    /// (exactly so for seed 0). Here the page number and the story seed are mixed before seeding, so the pages'
    /// streams start at scattered points. A story's rolls are stored on its pages, so loading never re-rolls.
    let forPageMixed (storySeed: uint64) (page: int) = seeded (pageSeedMixed storySeed page)

    /// FNV-1a over the text's UTF-8 bytes: a hash that is stable across processes, unlike String.GetHashCode.
    let hashText (text: string) =
        System.Text.Encoding.UTF8.GetBytes text
        |> Array.fold (fun hash (byte: byte) -> (hash ^^^ uint64 byte) * 0x100000001B3UL) 0xCBF29CE484222325UL

    /// An eval story's seed (#7, the Runner's `run`) from its scenario name and seed number, so two scenarios with
    /// the same seed number do not share dice. FNV-1a over the name's UTF-8 bytes (stable across processes,
    /// unlike String.GetHashCode), mixed with the number.
    let scenarioSeed (scenario: string) (seed: int) = mix (hashText scenario ^^^ uint64 seed)

    /// A stream of its own for one key on one page (round pages: each combatant, and each initiative roll group,
    /// docs/combat-rounds.md §7): `forPageMixed` of the story seed mixed with the key's hash. Draws from one key's
    /// stream never move another key's dice.
    let forKey (storySeed: uint64) (page: int) (key: string) = forPageMixed (storySeed ^^^ mix (hashText key)) page

    /// A fixed sequence, for tests: returns the values in order, cycling. An empty list is allowed (Resolver-set items
    /// with no dice, which normally never roll) but drawing from it raises a clear error, not a division by zero.
    let fixedRolls (values: int list) =
        let rolls = List.toArray values

        // The cycle's position lives in an enumerator, so no `let mutable` is needed.
        let cycle = (Seq.initInfinite (fun index -> index % max 1 rolls.Length)).GetEnumerator()

        { Next =
            fun _ ->
                if rolls.Length = 0 then
                    invalidArg (nameof values) "fixedRolls was given no values, and a roll was drawn"

                cycle.MoveNext() |> ignore
                rolls[cycle.Current] }

    let roll (rng: Rng) (dice: Dice) =
        let faces = List.init dice.Count (fun _ -> rng.Next dice.Sides)
        faces, List.sum faces + dice.Bonus
